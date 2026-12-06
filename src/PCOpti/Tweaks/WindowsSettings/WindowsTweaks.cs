using PCOpti.Models;

namespace PCOpti.Tweaks.WindowsSettings;

public sealed class DisableStartWebSearchTweak : RegistryTweak
{
    public DisableStartWebSearchTweak(TweakContext c) : base(c) { }

    public override string Id => "windows.startsearch.local";
    public override string Name => "Keep Start menu search local (no Bing results)";
    public override TweakCategory Category => TweakCategory.Windows;
    public override string Group => "Start & search";
    public override TweakImpact Impact => TweakImpact.QualityOfLife;
    public override RiskLevel RiskLevel => RiskLevel.Safe;

    public override string Description =>
        "Stops the Start menu sending what you type to Bing and mixing web results into your app and file results. " +
        "Searching for apps and settings feels quicker and more predictable, and your typing stays on your PC. " +
        "It doesn't change game performance.";

    public override string? Note => "Takes effect after you sign out and back in (or restart Explorer).";

    public override IReadOnlyList<RegistrySetting> Settings { get; } = new[]
    {
        new RegistrySetting(RegHive.CurrentUser, @"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions",
            RegValue.DWord(1), RevertTo: null),
    };
}

public sealed class DisableWidgetsTweak : RegistryTweak
{
    public DisableWidgetsTweak(TweakContext c) : base(c) { }

    public override string Id => "windows.widgets.off";
    public override string Name => "Disable Widgets / News and interests";
    public override TweakCategory Category => TweakCategory.Windows;
    public override string Group => "Background activity";
    public override TweakImpact Impact => TweakImpact.Small;
    public override RiskLevel RiskLevel => RiskLevel.Safe;

    public override string Description =>
        "Turns off the Widgets board (Windows 11) or News and interests (Windows 10) on the taskbar. These keep " +
        "web-based processes running in the background that can use a few hundred MB of memory and some network " +
        "traffic. It's a small saving, most useful on PCs with 8 GB of RAM or less.";

    public override string? Note => "Takes effect after you sign out and back in.";

    public override IReadOnlyList<RegistrySetting> Settings { get; } = new[]
    {
        // Windows 11 Widgets policy, and the Windows 10 News and interests policy. Each OS ignores the other's.
        new RegistrySetting(RegHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", RegValue.DWord(0), RevertTo: null),
        new RegistrySetting(RegHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\Windows Feeds", "EnableFeeds", RegValue.DWord(0), RevertTo: null),
    };
}

public sealed class LimitDeliveryOptimizationTweak : RegistryTweak
{
    public LimitDeliveryOptimizationTweak(TweakContext c) : base(c) { }

    public override string Id => "windows.deliveryoptimization.nopeers";
    public override string Name => "Stop sharing Windows updates with other PCs";
    public override TweakCategory Category => TweakCategory.Windows;
    public override string Group => "Updates & network";
    public override TweakImpact Impact => TweakImpact.Varies;
    public override RiskLevel RiskLevel => RiskLevel.Safe;

    public override string Description =>
        "By default Windows can upload parts of updates it downloaded to other PCs (Delivery Optimization). This " +
        "makes Windows download updates only from Microsoft and never upload them, so your upload bandwidth isn't " +
        "used in the background. On slow connections that can help with lag spikes; on fast ones you won't notice. " +
        "Updates still install normally.";

    public override IReadOnlyList<RegistrySetting> Settings { get; } = new[]
    {
        // DODownloadMode 0 = HTTP only, no peer-to-peer.
        new RegistrySetting(RegHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode",
            RegValue.DWord(0), RevertTo: null),
    };
}

/// <summary>
/// Turns hibernation off with powercfg, which deletes hiberfil.sys (often several GB). Turning it back on
/// recreates the file. This also disables Fast Startup, which is mentioned in the warning.
/// </summary>
public sealed class DisableHibernationTweak : TweakBase
{
    private const string PowerKey = @"SYSTEM\CurrentControlSet\Control\Power";

    public DisableHibernationTweak(TweakContext c) : base(c) { }

    public override string Id => "windows.hibernation.off";
    public override string Name => "Turn off hibernation (frees disk space)";
    public override TweakCategory Category => TweakCategory.Windows;
    public override string Group => "Disk space";
    public override TweakImpact Impact => TweakImpact.DiskSpace;
    public override RiskLevel RiskLevel => RiskLevel.Moderate;

    public override string Description =>
        "Deletes the hibernation file (hiberfil.sys), which reserves space on drive C: roughly 40% of your RAM " +
        "(for example about 6 GB with 16 GB of RAM). Useful if your system drive is nearly full. It doesn't make " +
        "the PC faster. You lose the Hibernate option and Windows Fast Startup.";

    public override string? Warning =>
        "Laptops lose Hibernate, so a laptop left asleep may drain its battery fully. Windows Fast Startup is also " +
        "turned off, so cold boots can take a few seconds longer (restarts are unaffected).";

    public override string? Note
    {
        get
        {
            var size = HiberfilSize();
            return size is > 0 ? $"hiberfil.sys currently uses {FormatGb(size.Value)} on drive C:." : null;
        }
    }

    public override IReadOnlyList<string> TechnicalDetails => new[]
    {
        "powercfg /hibernate off   (revert: powercfg /hibernate on)",
        $"Detected from HKLM\\{PowerKey}\\HibernateEnabled",
    };

    private static string PowerCfg => Path.Combine(Environment.SystemDirectory, "powercfg.exe");

    public override bool IsApplied() =>
        Ctx.Registry.GetValue(RegHive.LocalMachine, PowerKey, "HibernateEnabled")?.AsInt() == 0;

    protected override IEnumerable<string> ApplyCore()
    {
        var added = Ctx.Backups.TryAdd(new TweakBackup { Id = Id, DisplayName = Name, State = { ["WasEnabled"] = IsApplied() ? "0" : "1" } });
        var r = Ctx.Commands.Run(PowerCfg, "/hibernate off");
        if (!r.Success)
        {
            if (added) Ctx.Backups.Remove(Id);
            throw new TweakException($"powercfg couldn't turn hibernation off: {r.ErrorText}");
        }
        return new[] { "powercfg /hibernate off (hiberfil.sys removed)" };
    }

    protected override IEnumerable<string> RevertCore()
    {
        var wasEnabled = Ctx.Backups.Get(Id)?.State.GetValueOrDefault("WasEnabled") ?? "1";
        if (wasEnabled == "1")
        {
            var r = Ctx.Commands.Run(PowerCfg, "/hibernate on");
            if (!r.Success) throw new TweakException($"powercfg couldn't turn hibernation back on: {r.ErrorText}");
        }
        Ctx.Backups.Remove(Id);
        return new[] { wasEnabled == "1" ? "powercfg /hibernate on" : "Hibernation was already off before PCOpti; left off." };
    }

    private static long? HiberfilSize()
    {
        try
        {
            var root = Path.GetPathRoot(Environment.SystemDirectory) ?? @"C:\";
            // Enumerating avoids opening the (locked, hidden) file itself.
            return new DirectoryInfo(root).EnumerateFiles("hiberfil.sys", new EnumerationOptions { AttributesToSkip = 0 })
                .FirstOrDefault()?.Length;
        }
        catch { return null; }
    }

    private static string FormatGb(long bytes) => $"{bytes / 1024d / 1024 / 1024:0.0} GB";
}
