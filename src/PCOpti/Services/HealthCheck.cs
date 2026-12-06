namespace PCOpti.Services;

public enum FindingSeverity { Info, Tip, Warning }

/// <summary>
/// One fact about this PC worth looking at, and where to fix it. These are real observations, not a score:
/// PCOpti never invents a "health %" number.
/// </summary>
public sealed record Finding(string Title, string Detail, FindingSeverity Severity, string? TargetPage = null, string? ActionText = null);

/// <summary>Everything the health check looks at, gathered once in the background.</summary>
public sealed record HealthInputs(
    bool HighPerformancePlanActive,
    bool HasBattery,
    bool BackgroundRecordingOn,
    int EnabledStartupItems,
    double SystemDriveFreePercent,
    long SystemDriveFreeBytes,
    IReadOnlyList<GpuInfo> Gpus,
    double RamPercent,
    double RamGb,
    bool MouseAccelerationOn,
    TimeSpan Uptime,
    DateTime Now);

/// <summary>Pure rules (no system access), so they are unit-tested directly.</summary>
public static class HealthCheck
{
    public static List<Finding> Evaluate(HealthInputs i)
    {
        var list = new List<Finding>();

        // Real driver missing: the single biggest possible gaming problem.
        if (i.Gpus.Count > 0 && i.Gpus.All(g => g.IsBasicDisplayDriver))
            list.Add(new("No graphics driver installed",
                "Windows is using its generic \"Basic Display\" driver, so games run far slower than they should. Install the driver from your GPU maker (NVIDIA, AMD or Intel).",
                FindingSeverity.Warning));

        foreach (var gpu in i.Gpus.Where(g => !g.IsBasicDisplayDriver && g.DriverDate is not null))
        {
            var months = (i.Now - gpu.DriverDate!.Value).TotalDays / 30.4;
            if (months >= 9)
                list.Add(new($"Graphics driver is about {(int)months} months old",
                    $"{gpu.Name}, driver dated {gpu.DriverDate:yyyy-MM-dd}. New drivers often fix bugs and improve performance in recent games. Get the latest from your GPU maker's website or app.",
                    FindingSeverity.Tip));
        }

        if (i.BackgroundRecordingOn)
            list.Add(new("Background game recording is on",
                "Windows is constantly recording your gameplay (\"Record what happened\"). This costs performance, especially on laptops and weaker GPUs.",
                FindingSeverity.Warning, "Gaming Tweaks", "Open Gaming Tweaks"));

        if (i.SystemDriveFreePercent < 10)
            list.Add(new("System drive is almost full",
                $"Only {i.SystemDriveFreeBytes / 1024d / 1024 / 1024:0.0} GB ({i.SystemDriveFreePercent:0}%) is free. Windows and games can slow down or fail to update when the drive is nearly full.",
                FindingSeverity.Warning, "Cleaner", "Open Cleaner"));
        else if (i.SystemDriveFreePercent < 20)
            list.Add(new("System drive is getting full",
                $"{i.SystemDriveFreeBytes / 1024d / 1024 / 1024:0.0} GB ({i.SystemDriveFreePercent:0}%) free. The Cleaner shows what you can safely remove.",
                FindingSeverity.Tip, "Cleaner", "Open Cleaner"));

        if (i.EnabledStartupItems >= 8)
            list.Add(new($"{i.EnabledStartupItems} programs start with Windows",
                "Each one slows sign-in and many keep running in the background while you play. Turn off the ones you don't need straight away.",
                FindingSeverity.Tip, "Startup Apps", "Review startup apps"));

        if (!i.HighPerformancePlanActive && !i.HasBattery)
            list.Add(new("Desktop PC isn't using High Performance",
                "The High Performance power plan can smooth out small stutters on desktops. The gain is small but costs nothing on a PC that's always plugged in.",
                FindingSeverity.Info, "Gaming Tweaks", "Open Gaming Tweaks"));

        if (i.RamPercent >= 85)
            list.Add(new("Memory is nearly full right now",
                $"{i.RamPercent:0}% of your {i.RamGb:0} GB is in use. Closing background apps before playing (Game Boost) can prevent stutter.",
                FindingSeverity.Tip, "Game Boost", "Open Game Boost"));

        if (i.MouseAccelerationOn)
            list.Add(new("Mouse acceleration is on",
                "\"Enhance pointer precision\" is on, so the pointer distance depends on how fast you move. Many players prefer it off for consistent aim.",
                FindingSeverity.Info, "Gaming Tweaks", "Open Gaming Tweaks"));

        if (i.Uptime.TotalDays >= 7)
            list.Add(new($"PC hasn't restarted in {(int)i.Uptime.TotalDays} days",
                "Shutting down normally doesn't fully restart Windows when Fast Startup is on. An occasional restart finishes updates and clears out leftover background processes.",
                FindingSeverity.Info));

        return list.OrderByDescending(f => f.Severity).ToList();
    }
}
