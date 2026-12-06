using PCOpti.Models;

namespace PCOpti.Tweaks.Gaming;

public sealed class DisablePowerThrottlingTweak : RegistryTweak
{
    private const string PowerThrottling = @"SYSTEM\CurrentControlSet\Control\Power\PowerThrottling";

    public DisablePowerThrottlingTweak(TweakContext context) : base(context) { }

    public override string Id => "gaming.powerthrottling.off";
    public override string Name => "Disable power throttling for background apps";
    public override TweakCategory Category => TweakCategory.Gaming;
    public override string Group => "Power";
    public override TweakImpact Impact => TweakImpact.Varies;
    public override RiskLevel RiskLevel => RiskLevel.Moderate;

    public override string Description =>
        "Windows slows down apps it thinks are in the background (EcoQoS) to save power, and on CPUs with " +
        "performance and efficiency cores it moves them to the slower cores. Turning this off can help when a game " +
        "or tool is wrongly treated as background, for example while streaming or alt-tabbed. On desktops the " +
        "difference is usually small. Laptops use more battery.";

    public override string? Warning =>
        "Laptops will use more power and run warmer, because background apps are no longer slowed down to save battery.";

    public override string? Note => "Restart recommended for it to apply everywhere.";

    public override IReadOnlyList<RegistrySetting> Settings { get; } = new[]
    {
        new RegistrySetting(RegHive.LocalMachine, PowerThrottling, "PowerThrottlingOff", RegValue.DWord(1), RevertTo: null),
    };
}
