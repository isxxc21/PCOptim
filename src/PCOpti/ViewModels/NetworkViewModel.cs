using System.Collections.ObjectModel;
using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PCOpti.Models;
using PCOpti.Services;

namespace PCOpti.ViewModels;

/// <summary>One line of the connection test.</summary>
public sealed record PingRow(string Label, string Address, string Average, string Jitter, string Loss, bool Bad);

/// <summary>One line of the DNS speed test.</summary>
public sealed record DnsRow(string Label, string Server, string Median, bool Fastest, bool Failed);

public partial class NetworkViewModel : PageViewModel
{
    private readonly NetworkService _network;
    private readonly NetworkDiagnostics _diag;
    private readonly SafetyGate _gate;
    private readonly IDialogService _dialogs;

    public NetworkViewModel(NetworkService network, NetworkDiagnostics diag, SafetyGate gate, IDialogService dialogs)
    {
        _network = network;
        _diag = diag;
        _gate = gate;
        _dialogs = dialogs;
    }

    public override string Title => "Network";
    public override string Icon => "";

    public ObservableCollection<NetworkAdapterInfo> Adapters { get; } = new();

    [ObservableProperty] private bool _hasDnsBackup;

    // ---- Diagnostics (read-only: only sends small test packets) ----
    public ObservableCollection<PingRow> PingRows { get; } = new();
    public ObservableCollection<DnsRow> DnsRows { get; } = new();
    [ObservableProperty] private bool _isPinging;
    [ObservableProperty] private bool _isBenchmarking;
    [ObservableProperty] private string? _pingSummary;
    [ObservableProperty] private string? _dnsSummary;

    [RelayCommand]
    private async Task TestConnectionAsync()
    {
        if (IsPinging) return;
        IsPinging = true;
        PingRows.Clear();
        PingSummary = null;
        try
        {
            var targets = new List<(string, IPAddress)>();
            if (NetworkDiagnostics.GetGateway() is { } gw) targets.Add(("Your router", gw));
            targets.Add(("Cloudflare", IPAddress.Parse("1.1.1.1")));
            targets.Add(("Google", IPAddress.Parse("8.8.8.8")));
            targets.Add(("Quad9", IPAddress.Parse("9.9.9.9")));

            var results = await Task.WhenAll(targets.Select(t => _diag.PingAsync(t.Item1, t.Item2)));
            foreach (var r in results)
            {
                var bad = r.Received == 0 || r.LossPercent >= 5 || r.JitterMs >= 20;
                PingRows.Add(new PingRow(r.Label, r.Address,
                    r.AvgMs is { } a ? $"{a:0} ms" : "no reply",
                    r.JitterMs is { } j ? $"{j:0.0} ms" : "-",
                    $"{r.LossPercent:0}%", bad));
            }

            var router = results.FirstOrDefault(r => r.Label == "Your router");
            var internet = results.Where(r => r.Label != "Your router").ToList();
            PingSummary =
                internet.All(r => r.Received == 0) ? "No replies from the internet. Check your connection (or a firewall may block ping)."
                : router is { Received: > 0, AvgMs: > 10 } || router?.LossPercent >= 5
                    ? "Your router itself is slow or dropping packets. That usually means Wi-Fi signal or interference; a cable often fixes it."
                : internet.Any(r => r.LossPercent >= 5) ? "Some packet loss on the way to the internet. If it persists, it's worth asking your provider."
                : internet.Any(r => r.JitterMs >= 20) ? "Latency is jumpy (high jitter). Other devices downloading or Wi-Fi interference are the usual causes."
                : "Looks healthy. Note that game ping depends on the route to each game's servers, which no PC tweak can change.";
        }
        catch (Exception ex)
        {
            PingSummary = $"Test failed: {ex.Message}";
        }
        finally { IsPinging = false; }
    }

    [RelayCommand]
    private async Task TestDnsAsync()
    {
        if (IsBenchmarking) return;
        IsBenchmarking = true;
        DnsRows.Clear();
        DnsSummary = null;
        try
        {
            var servers = new List<(string Label, IPAddress Ip)>();
            var current = Adapters.Select(a => a.CurrentDns)
                .SelectMany(d => d.Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries))
                .Select(x => IPAddress.TryParse(x, out var ip) ? ip : null)
                .FirstOrDefault(ip => ip is { AddressFamily: System.Net.Sockets.AddressFamily.InterNetwork });
            if (current is not null) servers.Add(("Your current DNS", current));
            servers.Add(("Cloudflare", IPAddress.Parse("1.1.1.1")));
            servers.Add(("Google", IPAddress.Parse("8.8.8.8")));
            servers.Add(("Quad9", IPAddress.Parse("9.9.9.9")));
            // Skip duplicates (e.g. if you already use Cloudflare).
            servers = servers.GroupBy(s => s.Ip.ToString()).Select(g => g.First()).ToList();

            var results = new List<DnsResult>();
            foreach (var s in servers) results.Add(await _diag.BenchmarkDnsAsync(s.Label, s.Ip)); // one at a time, for fair timing

            var fastest = results.Where(r => r.MedianMs is not null).OrderBy(r => r.MedianMs).FirstOrDefault();
            foreach (var r in results)
                DnsRows.Add(new DnsRow(r.Label, r.Server,
                    r.MedianMs is { } m ? $"{m:0} ms" : "no answer",
                    ReferenceEquals(r, fastest), r.MedianMs is null));

            var cur = results.FirstOrDefault(r => r.Label == "Your current DNS");
            DnsSummary = fastest is null ? "No DNS server answered. Your network may block outside DNS servers."
                : cur?.MedianMs is { } c && fastest.MedianMs is { } f && c - f < 10
                    ? "Your current DNS is already about as fast as the alternatives. No need to switch."
                : $"{fastest.Label} was fastest here. Differences of a few ms only affect how quickly pages and logins start, never in-game ping.";
        }
        catch (Exception ex)
        {
            DnsSummary = $"Test failed: {ex.Message}";
        }
        finally { IsBenchmarking = false; }
    }

    protected override Task LoadAsync() => RefreshAsync();

    [RelayCommand]
    private async Task RefreshAsync()
    {
        IsBusy = true;
        try
        {
            var list = await Task.Run(_network.GetAdapters);
            Adapters.Clear();
            foreach (var a in list) Adapters.Add(a);
            HasDnsBackup = _network.HasDnsBackup;
            if (list.Count == 0) SetStatus("No connected network adapters found.", true);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, true);
        }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private Task FlushDnsAsync() => RunAsync(_network.FlushDns, refresh: false);

    [RelayCommand]
    private Task ResetWinsockAsync()
    {
        if (!_gate.ConfirmRisk("Reset Winsock", RiskLevel.Advanced,
                "Resets Windows' network socket settings to their defaults. This can fix \"connected but no internet\" " +
                "problems caused by broken network software. It does not make a working connection faster.",
                "This can't be undone by PCOpti (it resets to Windows defaults). VPNs, proxies or security software that " +
                "hook into networking may need reinstalling. You must restart your PC afterwards."))
            return Task.CompletedTask;
        return RunAsync(_network.ResetWinsock, refresh: false);
    }

    [RelayCommand]
    private Task UseCloudflareAsync() => SetDnsAsync(DnsProvider.Cloudflare);

    [RelayCommand]
    private Task UseGoogleAsync() => SetDnsAsync(DnsProvider.Google);

    [RelayCommand]
    private Task UseQuad9Async() => SetDnsAsync(DnsProvider.Quad9);

    [RelayCommand]
    private async Task UseAutomaticAsync()
    {
        await _gate.OfferRestorePointAsync();
        await RunAsync(_network.SetAutomatic, refresh: true);
    }

    [RelayCommand]
    private Task RestoreOriginalAsync() => RunAsync(_network.RestoreOriginalDns, refresh: true);

    private async Task SetDnsAsync(DnsProvider provider)
    {
        if (!_dialogs.Confirm($"Switch DNS to {provider.Name}?",
                $"All connected adapters will use {provider.Name} DNS ({string.Join(", ", provider.Servers.Take(2))}).\n\n" +
                "Your current DNS settings are saved first, so \"Restore original DNS\" puts them back exactly.",
                confirmText: "Switch DNS"))
            return;
        await _gate.OfferRestorePointAsync();
        await RunAsync(() => _network.SetDns(provider), refresh: true);
    }

    private async Task RunAsync(Func<string> action, bool refresh)
    {
        IsBusy = true;
        SetStatus(null);
        try
        {
            var message = await Task.Run(action);
            SetStatus(message);
            ToastService.Success(message);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, true);
        }
        finally { IsBusy = false; }
        if (refresh)
        {
            var msg = (StatusMessage, StatusIsError);
            await RefreshAsync();
            if (!StatusIsError) SetStatus(msg.StatusMessage, msg.StatusIsError);
        }
    }
}
