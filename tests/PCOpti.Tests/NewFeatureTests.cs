using System.Net;
using PCOpti.Models;
using PCOpti.Services;
using PCOpti.Tweaks;
using PCOpti.Tweaks.Gaming;
using PCOpti.Tweaks.WindowsSettings;

namespace PCOpti.Tests;

public class WindowedGameOptimizationsTests
{
    private const string Path = WindowedGameOptimizationsTweak.KeyPath;
    private const string Name = WindowedGameOptimizationsTweak.ValueName;

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("SwapEffectUpgradeEnable=1;", "1")]
    [InlineData("VRROptimizeEnable=0;SwapEffectUpgradeEnable=0;", "0")]
    [InlineData("vrroptimizeenable=0; swapeffectupgradeenable = 1 ;", "1")]
    public void GetSetting_ReadsOneKey(string? data, string? expected) =>
        Assert.Equal(expected, WindowedGameOptimizationsTweak.GetSetting(data, "SwapEffectUpgradeEnable"));

    [Fact]
    public void SetSetting_KeepsOtherKeysAndOrder()
    {
        var updated = WindowedGameOptimizationsTweak.SetSetting("VRROptimizeEnable=0;SwapEffectUpgradeEnable=0;AutoHDREnable=1;", "SwapEffectUpgradeEnable", "1");
        Assert.Equal("VRROptimizeEnable=0;SwapEffectUpgradeEnable=1;AutoHDREnable=1;", updated);
    }

    [Fact]
    public void SetSetting_AddsMissingKey()
    {
        Assert.Equal("VRROptimizeEnable=0;SwapEffectUpgradeEnable=1;",
            WindowedGameOptimizationsTweak.SetSetting("VRROptimizeEnable=0;", "SwapEffectUpgradeEnable", "1"));
        Assert.Equal("SwapEffectUpgradeEnable=1;", WindowedGameOptimizationsTweak.SetSetting(null, "SwapEffectUpgradeEnable", "1"));
    }

    [Fact]
    public void ApplyThenRevert_RestoresTheExactOriginalString()
    {
        var env = new TestEnv();
        const string original = "VRROptimizeEnable=0;AutoHDREnable=1;";
        env.Registry.SetValue(RegHive.CurrentUser, Path, Name, RegValue.Str(original));
        var tweak = new WindowedGameOptimizationsTweak(env.Context);

        tweak.Apply();
        Assert.True(tweak.IsApplied());
        Assert.Equal("VRROptimizeEnable=0;AutoHDREnable=1;SwapEffectUpgradeEnable=1;", env.Registry.GetValue(RegHive.CurrentUser, Path, Name)!.Data);

        tweak.Revert();
        Assert.Equal(original, env.Registry.GetValue(RegHive.CurrentUser, Path, Name)!.Data);
        Assert.False(tweak.HasBackup);
    }

    [Fact]
    public void Revert_DeletesTheValue_WhenItDidNotExistBefore()
    {
        var env = new TestEnv();
        var tweak = new WindowedGameOptimizationsTweak(env.Context);
        tweak.Apply();
        tweak.Revert();
        Assert.Null(env.Registry.GetValue(RegHive.CurrentUser, Path, Name));
    }
}

public class HibernationTweakTests
{
    private const string PowerKey = @"SYSTEM\CurrentControlSet\Control\Power";

    /// <summary>Simulates powercfg updating the registry value Windows uses to report hibernation.</summary>
    private static TestEnv EnvWithHibernation(bool enabled, int exitCode = 0)
    {
        var env = new TestEnv();
        env.Registry.SetValue(RegHive.LocalMachine, PowerKey, "HibernateEnabled", RegValue.DWord(enabled ? 1 : 0));
        env.Commands.Handler = (exe, args) =>
        {
            if (exe == "powercfg.exe" && exitCode == 0)
                env.Registry.SetValue(RegHive.LocalMachine, PowerKey, "HibernateEnabled", RegValue.DWord(args.EndsWith("on") ? 1 : 0));
            return new CommandResult(exitCode, "", exitCode == 0 ? "" : "Access denied");
        };
        return env;
    }

    [Fact]
    public void ApplyThenRevert_TurnsHibernationBackOn()
    {
        var env = EnvWithHibernation(enabled: true);
        var tweak = new DisableHibernationTweak(env.Context);

        tweak.Apply();
        Assert.True(tweak.IsApplied());
        Assert.Contains(env.Commands.Calls, c => c == "powercfg.exe /hibernate off");

        tweak.Revert();
        Assert.False(tweak.IsApplied());
        Assert.Contains(env.Commands.Calls, c => c == "powercfg.exe /hibernate on");
        Assert.False(tweak.HasBackup);
    }

    [Fact]
    public void Revert_LeavesHibernationOff_IfItWasAlreadyOffBefore()
    {
        var env = EnvWithHibernation(enabled: false);
        var tweak = new DisableHibernationTweak(env.Context);

        tweak.Apply();
        tweak.Revert();
        Assert.DoesNotContain(env.Commands.Calls, c => c.EndsWith("/hibernate on"));
    }

    [Fact]
    public void FailedApply_LeavesNoBackup()
    {
        var env = EnvWithHibernation(enabled: true, exitCode: 1);
        var tweak = new DisableHibernationTweak(env.Context);

        Assert.ThrowsAny<Exception>(tweak.Apply);
        Assert.False(tweak.HasBackup);
        Assert.False(tweak.IsApplied());
    }
}

public class MemoryIntegrityTweakTests
{
    private const string Hvci = @"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity";

    [Fact]
    public void Unavailable_WhenTheSettingDoesNotExist()
    {
        var env = new TestEnv();
        Assert.NotNull(new DisableMemoryIntegrityTweak(env.Context).GetUnavailableReason());
    }

    [Fact]
    public void Unavailable_WhenLockedByPolicy()
    {
        var env = new TestEnv();
        env.Registry.SetValue(RegHive.LocalMachine, Hvci, "Enabled", RegValue.DWord(1));
        env.Registry.SetValue(RegHive.LocalMachine, Hvci, "Locked", RegValue.DWord(1));
        Assert.NotNull(new DisableMemoryIntegrityTweak(env.Context).GetUnavailableReason());
    }

    [Fact]
    public void Available_AndRevertible_WhenOn()
    {
        var env = new TestEnv();
        env.Registry.SetValue(RegHive.LocalMachine, Hvci, "Enabled", RegValue.DWord(1));
        var tweak = new DisableMemoryIntegrityTweak(env.Context);
        Assert.Null(tweak.GetUnavailableReason());

        tweak.Apply();
        Assert.Equal(0, env.Registry.GetValue(RegHive.LocalMachine, Hvci, "Enabled")!.AsInt());
        tweak.Revert();
        Assert.Equal(1, env.Registry.GetValue(RegHive.LocalMachine, Hvci, "Enabled")!.AsInt());
    }
}

public class HealthCheckTests
{
    private static readonly DateTime Now = new(2026, 6, 1);

    /// <summary>A well set-up desktop: no findings expected.</summary>
    private static HealthInputs Good() => new(
        HighPerformancePlanActive: true,
        HasBattery: false,
        BackgroundRecordingOn: false,
        EnabledStartupItems: 3,
        SystemDriveFreePercent: 50,
        SystemDriveFreeBytes: 200L * 1024 * 1024 * 1024,
        Gpus: new[] { new GpuInfo("NVIDIA GeForce RTX 4070", "32.0.15.6094", Now.AddMonths(-1)) },
        RamPercent: 40,
        RamGb: 32,
        MouseAccelerationOn: false,
        Uptime: TimeSpan.FromHours(5),
        Now: Now);

    [Fact]
    public void WellSetUpPc_HasNoFindings() => Assert.Empty(HealthCheck.Evaluate(Good()));

    [Fact]
    public void BasicDisplayDriver_IsAWarning()
    {
        var f = Assert.Single(HealthCheck.Evaluate(Good() with { Gpus = new[] { new GpuInfo("Microsoft Basic Display Adapter", "10.0", null) } }));
        Assert.Equal(FindingSeverity.Warning, f.Severity);
    }

    [Fact]
    public void OldDriver_IsATip_RecentIsNot()
    {
        var old = Good() with { Gpus = new[] { new GpuInfo("AMD Radeon RX 6600", "31.0", Now.AddMonths(-14)) } };
        Assert.Contains(HealthCheck.Evaluate(old), f => f.Title.Contains("months old"));

        var recent = Good() with { Gpus = new[] { new GpuInfo("AMD Radeon RX 6600", "31.0", Now.AddMonths(-6)) } };
        Assert.Empty(HealthCheck.Evaluate(recent));
    }

    [Fact]
    public void PowerPlanFinding_OnlyForDesktops()
    {
        Assert.Contains(HealthCheck.Evaluate(Good() with { HighPerformancePlanActive = false }), f => f.TargetPage == "Gaming Tweaks");
        Assert.Empty(HealthCheck.Evaluate(Good() with { HighPerformancePlanActive = false, HasBattery = true }));
    }

    [Theory]
    [InlineData(5, "almost full", FindingSeverity.Warning)]
    [InlineData(15, "getting full", FindingSeverity.Tip)]
    public void DiskSpace_Thresholds(double freePercent, string titlePart, FindingSeverity severity)
    {
        var f = Assert.Single(HealthCheck.Evaluate(Good() with { SystemDriveFreePercent = freePercent }));
        Assert.Contains(titlePart, f.Title);
        Assert.Equal(severity, f.Severity);
        Assert.Equal("Cleaner", f.TargetPage);
    }

    [Fact]
    public void Findings_PointAtRealPages_AndWarningsComeFirst()
    {
        var all = HealthCheck.Evaluate(Good() with
        {
            BackgroundRecordingOn = true, EnabledStartupItems = 12, RamPercent = 92, MouseAccelerationOn = true,
            Uptime = TimeSpan.FromDays(10), SystemDriveFreePercent = 5,
        });
        Assert.Equal(6, all.Count);
        Assert.Equal(FindingSeverity.Warning, all[0].Severity);
        Assert.True(all.SequenceEqual(all.OrderByDescending(f => f.Severity)));

        var pages = new[] { "Home", "Gaming Tweaks", "Windows", "Startup Apps", "Cleaner", "Network", "Services", "Game Boost", "Backup & Restore", "Settings" };
        Assert.All(all.Where(f => f.TargetPage is not null), f =>
        {
            Assert.Contains(f.TargetPage!, pages);
            Assert.False(string.IsNullOrEmpty(f.ActionText));
        });
    }
}

public class NetworkDiagnosticsTests
{
    [Fact]
    public void BuildQuery_ProducesAStandardRfc1035Question()
    {
        var q = NetworkDiagnostics.BuildQuery(0xBEEF, "a.bc");
        var expected = new byte[]
        {
            0xBE, 0xEF, 0x01, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            1, (byte)'a', 2, (byte)'b', (byte)'c', 0,
            0x00, 0x01, 0x00, 0x01,
        };
        Assert.Equal(expected, q);
    }

    [Fact]
    public void BuildQuery_RejectsInvalidLabels()
    {
        Assert.Throws<ArgumentException>(() => NetworkDiagnostics.BuildQuery(1, "a..b"));
        Assert.Throws<ArgumentException>(() => NetworkDiagnostics.BuildQuery(1, new string('x', 64) + ".com"));
    }

    [Fact]
    public void Stats_ComputesAverageRangeAndJitter()
    {
        var (avg, min, max, jitter) = NetworkDiagnostics.Stats(new long[] { 10, 20, 10, 20 });
        Assert.Equal(15, avg);
        Assert.Equal(10, min);
        Assert.Equal(20, max);
        Assert.Equal(10, jitter);
    }

    [Fact]
    public void Stats_HandlesNoAndOneSample()
    {
        Assert.Null(NetworkDiagnostics.Stats(Array.Empty<long>()).Avg);
        Assert.Equal(0, NetworkDiagnostics.Stats(new long[] { 7 }).Jitter);
    }

    [Fact]
    public void PingResult_LossPercent()
    {
        Assert.Equal(25, new PingResult("x", "1.1.1.1", 12, 9, 10, 9, 11, 1).LossPercent);
        Assert.Equal(0, new PingResult("x", "1.1.1.1", 0, 0, null, null, null, null).LossPercent);
    }
}

public class RevertOneTests
{
    [Fact]
    public void RevertOne_RestoresOnlyThatTweak()
    {
        var env = new TestEnv();
        var tweaks = TweakCatalog.Create(env.Context);
        var startup = new StartupService(env.Registry, env.Commands, env.Backups, env.Log, Array.Empty<(string, StartupSource)>());
        var network = new NetworkService(env.Commands, env.Registry, env.Backups, env.Log);
        var service = new RevertAllService(tweaks, env.Backups, startup, network, env.Log);

        var a = tweaks.OfType<DisableStartWebSearchTweak>().Single();
        var b = tweaks.OfType<DisableWidgetsTweak>().Single();
        var before = env.Registry.Dump();
        a.Apply();
        b.Apply();

        service.RevertOne(a.Id);

        Assert.False(a.IsApplied());
        Assert.True(b.IsApplied());
        Assert.False(a.HasBackup);
        Assert.True(b.HasBackup);

        service.RevertOne(b.Id);
        Assert.Equal(before, env.Registry.Dump());
    }

    [Fact]
    public void RevertOne_UnknownId_Throws()
    {
        var env = new TestEnv();
        var tweaks = TweakCatalog.Create(env.Context);
        var service = new RevertAllService(tweaks, env.Backups,
            new StartupService(env.Registry, env.Commands, env.Backups, env.Log, Array.Empty<(string, StartupSource)>()),
            new NetworkService(env.Commands, env.Registry, env.Backups, env.Log), env.Log);

        Assert.Throws<InvalidOperationException>(() => service.RevertOne("does.not.exist"));
    }
}
