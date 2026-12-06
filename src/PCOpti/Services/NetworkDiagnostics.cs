using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

namespace PCOpti.Services;

public sealed record PingResult(string Label, string Address, int Sent, int Received, double? AvgMs, double? MinMs, double? MaxMs, double? JitterMs)
{
    public double LossPercent => Sent == 0 ? 0 : (Sent - Received) * 100d / Sent;
}

public sealed record DnsResult(string Label, string Server, double? MedianMs, int Answered, int Asked);

/// <summary>
/// Read-only network measurements: ping (latency, jitter, packet loss) and DNS lookup speed.
/// These only send small test packets; nothing is changed.
/// </summary>
public sealed class NetworkDiagnostics
{
    // Popular gaming-related names, so the test reflects lookups you actually make.
    private static readonly string[] TestDomains =
    {
        "store.steampowered.com", "www.epicgames.com", "discord.com", "www.youtube.com", "www.microsoft.com", "www.twitch.tv",
    };

    /// <summary>The router (default gateway) of the first connected adapter, if any.</summary>
    public static IPAddress? GetGateway()
    {
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .SelectMany(n => n.GetIPProperties().GatewayAddresses)
                .Select(g => g.Address)
                .FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && !a.Equals(IPAddress.Any));
        }
        catch { return null; }
    }

    public async Task<PingResult> PingAsync(string label, IPAddress address, int count = 12, CancellationToken ct = default)
    {
        using var ping = new Ping();
        var times = new List<long>();
        for (var i = 0; i < count; i++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var reply = await ping.SendPingAsync(address, 1500);
                if (reply.Status == IPStatus.Success) times.Add(reply.RoundtripTime);
            }
            catch (PingException) { /* counts as lost */ }
            await Task.Delay(150, ct);
        }
        var (avg, min, max, jitter) = Stats(times);
        return new PingResult(label, address.ToString(), count, times.Count, avg, min, max, jitter);
    }

    /// <summary>Average, min, max and jitter (mean absolute difference between consecutive samples).</summary>
    internal static (double? Avg, double? Min, double? Max, double? Jitter) Stats(IReadOnlyList<long> samples)
    {
        if (samples.Count == 0) return (null, null, null, null);
        double? jitter = samples.Count > 1
            ? samples.Zip(samples.Skip(1), (a, b) => Math.Abs(b - a)).Average()
            : 0;
        return (samples.Average(), samples.Min(), samples.Max(), jitter);
    }

    /// <summary>Times real DNS lookups against one server. Median of the answered queries.</summary>
    public async Task<DnsResult> BenchmarkDnsAsync(string label, IPAddress server, CancellationToken ct = default)
    {
        var times = new List<double>();
        foreach (var domain in TestDomains)
        {
            ct.ThrowIfCancellationRequested();
            var t = await QueryAsync(server, domain, ct);
            if (t is not null) times.Add(t.Value);
        }
        times.Sort();
        double? median = times.Count == 0 ? null : times.Count % 2 == 1 ? times[times.Count / 2] : (times[times.Count / 2 - 1] + times[times.Count / 2]) / 2;
        return new DnsResult(label, server.ToString(), median, times.Count, TestDomains.Length);
    }

    private static async Task<double?> QueryAsync(IPAddress server, string name, CancellationToken ct)
    {
        try
        {
            using var udp = new UdpClient(server.AddressFamily);
            udp.Connect(server, 53);
            var id = (ushort)Random.Shared.Next(1, ushort.MaxValue);
            var packet = BuildQuery(id, name);
            var sw = Stopwatch.StartNew();
            await udp.SendAsync(packet, ct);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(2000);
            var response = await udp.ReceiveAsync(timeout.Token);
            sw.Stop();
            var buf = response.Buffer;
            // Must be a response (QR bit) to our id.
            if (buf.Length < 12 || (buf[0] << 8 | buf[1]) != id || (buf[2] & 0x80) == 0) return null;
            return sw.Elapsed.TotalMilliseconds;
        }
        catch { return null; }
    }

    /// <summary>Builds a minimal standard DNS query for an A record (RFC 1035).</summary>
    internal static byte[] BuildQuery(ushort id, string name)
    {
        var bytes = new List<byte>
        {
            (byte)(id >> 8), (byte)id,
            0x01, 0x00, // standard query, recursion desired
            0x00, 0x01, // 1 question
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
        };
        foreach (var label in name.TrimEnd('.').Split('.'))
        {
            var l = Encoding.ASCII.GetBytes(label);
            if (l.Length is 0 or > 63) throw new ArgumentException($"Invalid DNS label in {name}");
            bytes.Add((byte)l.Length);
            bytes.AddRange(l);
        }
        bytes.Add(0);
        bytes.AddRange(new byte[] { 0x00, 0x01, 0x00, 0x01 }); // QTYPE A, QCLASS IN
        return bytes.ToArray();
    }
}
