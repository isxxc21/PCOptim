using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using PCOpti.Models;

namespace PCOpti.Services;

public sealed record GpuInfo(string Name, string DriverVersion, DateTime? DriverDate)
{
    /// <summary>The generic driver Windows uses when no real GPU driver is installed.</summary>
    public bool IsBasicDisplayDriver => Name.Contains("Basic Display", StringComparison.OrdinalIgnoreCase)
                                        || Name.Contains("Basic Render", StringComparison.OrdinalIgnoreCase);
}

public sealed record SystemInfo(
    string Os, string Cpu, int LogicalCores, double RamGb, IReadOnlyList<GpuInfo> Gpus,
    bool HasBattery, TimeSpan Uptime, string SystemDrive, long DriveFreeBytes, long DriveTotalBytes)
{
    public double DriveFreePercent => DriveTotalBytes > 0 ? DriveFreeBytes * 100d / DriveTotalBytes : 100;
}

/// <summary>Reads basic hardware and OS facts. Read-only; nothing here changes the system.</summary>
public sealed class SystemInfoService
{
    private readonly IRegistryAccess _reg;
    private readonly ICommandRunner _cmd;

    public SystemInfoService(IRegistryAccess reg, ICommandRunner cmd)
    {
        _reg = reg; _cmd = cmd;
    }

    public SystemInfo Load()
    {
        var drive = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\");
        long free = 0, total = 0;
        try { free = drive.AvailableFreeSpace; total = drive.TotalSize; } catch { }

        return new SystemInfo(
            Os: ReadOsName(),
            Cpu: (_reg.GetValue(RegHive.LocalMachine, @"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString")?.Data ?? "Unknown CPU").Trim(),
            LogicalCores: Environment.ProcessorCount,
            RamGb: ReadRamGb(),
            Gpus: ReadGpus(),
            HasBattery: HasBattery(),
            Uptime: TimeSpan.FromMilliseconds(Environment.TickCount64),
            SystemDrive: drive.Name.TrimEnd('\\'),
            DriveFreeBytes: free,
            DriveTotalBytes: total);
    }

    private string ReadOsName()
    {
        const string key = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
        var product = _reg.GetValue(RegHive.LocalMachine, key, "ProductName")?.Data ?? "Windows";
        var display = _reg.GetValue(RegHive.LocalMachine, key, "DisplayVersion")?.Data;
        var build = Environment.OSVersion.Version.Build;
        // Windows 11 still reports "Windows 10" in ProductName; the build number is the reliable signal.
        if (build >= 22000) product = product.Replace("Windows 10", "Windows 11");
        return $"{product}{(display is null ? "" : $" {display}")} (build {build})";
    }

    private sealed record GpuDto(string? Name, string? Version, string? Date);

    private List<GpuInfo> ReadGpus()
    {
        const string script = """
            $items = Get-CimInstance Win32_VideoController | ForEach-Object {
                [pscustomobject]@{ Name = $_.Name; Version = $_.DriverVersion;
                                   Date = $(if ($_.DriverDate) { $_.DriverDate.ToString('yyyy-MM-dd') } else { '' }) }
            }
            ConvertTo-Json -InputObject @($items) -Compress
            """;
        try
        {
            var r = _cmd.RunPowerShell(script, 30_000);
            if (!r.Success) return new();
            var list = JsonSerializer.Deserialize<List<GpuDto>>(r.StdOut.Trim()) ?? new();
            return list.Where(g => !string.IsNullOrWhiteSpace(g.Name)).Select(g => new GpuInfo(
                g.Name!.Trim(), g.Version ?? "",
                DateTime.TryParseExact(g.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null)).ToList();
        }
        catch { return new(); }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength, dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX buffer);

    private static double ReadRamGb()
    {
        var m = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        return GlobalMemoryStatusEx(ref m) ? m.ullTotalPhys / 1024d / 1024 / 1024 : 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag;
        public int BatteryLifeTime, BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS status);

    /// <summary>True on laptops/tablets. BatteryFlag 128 = "no system battery", 255 = unknown.</summary>
    public static bool HasBattery() =>
        GetSystemPowerStatus(out var s) && s.BatteryFlag != 128 && s.BatteryFlag != 255;
}
