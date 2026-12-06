using System.Collections.ObjectModel;
using System.Security.Principal;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PCOpti.Models;
using PCOpti.Services;
using PCOpti.Tweaks;

namespace PCOpti.ViewModels;

/// <summary>
/// Home: live usage with short history graphs, facts about this PC, and things worth checking.
/// Deliberately has no "optimise everything" button and no made-up health score.
/// </summary>
public partial class HomeViewModel : PageViewModel
{
    private const int HistoryLength = 60; // 60 samples x 1.5 s = 90 seconds

    private readonly SystemStatsService _stats;
    private readonly IBackupStore _backups;
    private readonly SystemInfoService _info;
    private readonly StartupService _startup;
    private readonly IRegistryAccess _registry;
    private readonly IReadOnlyList<ITweak> _tweaks;
    private readonly Action<string> _navigate;

    private readonly Queue<double> _cpuHist = new(), _ramHist = new(), _diskHist = new(), _gpuHist = new();
    private SystemStats? _last;

    public HomeViewModel(SystemStatsService stats, IBackupStore backups, SystemInfoService info, StartupService startup,
        IRegistryAccess registry, IReadOnlyList<ITweak> tweaks, Action<string> navigate)
    {
        _stats = stats; _backups = backups; _info = info; _startup = startup;
        _registry = registry; _tweaks = tweaks; _navigate = navigate;

        _stats.Updated += (_, s) => Application.Current?.Dispatcher.BeginInvoke(() => Apply(s));
        _backups.Changed += (_, _) => Application.Current?.Dispatcher.BeginInvoke(UpdateActiveChanges);
        UpdateActiveChanges();
        IsAdmin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
    }

    public override string Title => "Home";
    public override string Icon => "";

    public bool IsAdmin { get; }

    // ---- Live usage ----
    [ObservableProperty] private double _cpu;
    [ObservableProperty] private double _ram;
    [ObservableProperty] private double _disk;
    [ObservableProperty] private double _gpu;
    [ObservableProperty] private string _cpuText = "...";
    [ObservableProperty] private string _ramText = "...";
    [ObservableProperty] private string _ramDetail = "";
    [ObservableProperty] private string _diskText = "...";
    [ObservableProperty] private string _gpuText = "...";
    [ObservableProperty] private IReadOnlyList<double> _cpuHistory = Array.Empty<double>();
    [ObservableProperty] private IReadOnlyList<double> _ramHistory = Array.Empty<double>();
    [ObservableProperty] private IReadOnlyList<double> _diskHistory = Array.Empty<double>();
    [ObservableProperty] private IReadOnlyList<double> _gpuHistory = Array.Empty<double>();
    [ObservableProperty] private int _activeChanges;

    // ---- This PC ----
    [ObservableProperty] private string _osText = "Loading...";
    [ObservableProperty] private string _cpuName = "";
    [ObservableProperty] private string _gpuNames = "";
    [ObservableProperty] private string _memoryText = "";
    [ObservableProperty] private string _driveText = "";
    [ObservableProperty] private string _deviceText = "";
    [ObservableProperty] private string _uptimeText = "";

    // ---- Things worth checking ----
    public ObservableCollection<Finding> Findings { get; } = new();
    [ObservableProperty] private bool _isChecking;
    [ObservableProperty] private bool _allClear;

    protected override Task LoadAsync() => CheckAsync();

    private void Apply(SystemStats s)
    {
        _last = s;
        Cpu = s.CpuPercent; CpuText = $"{s.CpuPercent:0}%";
        Ram = s.RamPercent; RamText = $"{s.RamPercent:0}%"; RamDetail = $"{s.RamUsedGb:0.0} of {s.RamTotalGb:0.0} GB in use";
        Disk = s.DiskPercent; DiskText = $"{s.DiskPercent:0}%";
        if (s.GpuPercent is { } g) { Gpu = g; GpuText = $"{g:0}%"; }
        else if (GpuText == "...") GpuText = "n/a";

        CpuHistory = Push(_cpuHist, s.CpuPercent);
        RamHistory = Push(_ramHist, s.RamPercent);
        DiskHistory = Push(_diskHist, s.DiskPercent);
        if (s.GpuPercent is { } gp) GpuHistory = Push(_gpuHist, gp);
    }

    private static IReadOnlyList<double> Push(Queue<double> q, double v)
    {
        q.Enqueue(v);
        while (q.Count > HistoryLength) q.Dequeue();
        return q.ToArray(); // new instance so the graph redraws
    }

    private void UpdateActiveChanges()
    {
        ActiveChanges = _backups.GetAll().Count;
    }

    /// <summary>Reads system facts and evaluates the checks. Read-only, on a background thread.</summary>
    [RelayCommand]
    private async Task CheckAsync()
    {
        if (IsChecking) return;
        IsChecking = true;
        try
        {
            var (info, inputs) = await Task.Run(() =>
            {
                var info = _info.Load();
                bool Applied(string id) { try { return _tweaks.FirstOrDefault(t => t.Id == id)?.IsApplied() == true; } catch { return false; } }

                int startupCount;
                try { startupCount = _startup.GetEntries().Count(e => e.Enabled); } catch { startupCount = 0; }

                var historical = _registry.GetValue(RegHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "HistoricalCaptureEnabled")?.AsInt() == 1;
                var dvrMaster = _registry.GetValue(RegHive.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled")?.AsInt() != 0;
                var mouseSpeed = _registry.GetValue(RegHive.CurrentUser, @"Control Panel\Mouse", "MouseSpeed")?.Data;

                var inputs = new HealthInputs(
                    HighPerformancePlanActive: Applied("gaming.powerplan.high") || Applied("gaming.powerplan.ultimate"),
                    HasBattery: info.HasBattery,
                    BackgroundRecordingOn: historical && dvrMaster,
                    EnabledStartupItems: startupCount,
                    SystemDriveFreePercent: info.DriveFreePercent,
                    SystemDriveFreeBytes: info.DriveFreeBytes,
                    Gpus: info.Gpus,
                    RamPercent: _last?.RamPercent ?? 0,
                    RamGb: info.RamGb,
                    MouseAccelerationOn: mouseSpeed is not null && mouseSpeed != "0",
                    Uptime: info.Uptime,
                    Now: DateTime.Now);
                return (info, inputs);
            });

            OsText = info.Os;
            CpuName = $"{info.Cpu} · {info.LogicalCores} threads";
            GpuNames = info.Gpus.Count == 0 ? "Unknown" : string.Join("\n", info.Gpus.Select(g =>
                g.DriverDate is null ? g.Name : $"{g.Name} · driver {g.DriverDate:yyyy-MM-dd}"));
            MemoryText = $"{Math.Round(info.RamGb):0} GB";
            DriveText = info.DriveTotalBytes > 0
                ? $"{info.SystemDrive} {Format.Bytes(info.DriveFreeBytes)} free of {Format.Bytes(info.DriveTotalBytes)}"
                : info.SystemDrive;
            DeviceText = info.HasBattery ? "Laptop / tablet (battery detected)" : "Desktop (no battery)";
            UptimeText = info.Uptime.TotalDays >= 1
                ? $"{(int)info.Uptime.TotalDays} d {info.Uptime.Hours} h"
                : $"{info.Uptime.Hours} h {info.Uptime.Minutes} min";

            Findings.Clear();
            foreach (var f in HealthCheck.Evaluate(inputs)) Findings.Add(f);
            AllClear = Findings.Count == 0;
        }
        catch (Exception ex)
        {
            SetStatus($"Couldn't read system information: {ex.Message}", true);
        }
        finally
        {
            IsChecking = false;
        }
    }

    [RelayCommand]
    private void GoTo(Finding? finding)
    {
        if (finding?.TargetPage is { } page) _navigate(page);
    }
}
