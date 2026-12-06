using PCOpti.Models;

namespace PCOpti.Tweaks.Gaming;

/// <summary>
/// Stops the accessibility pop-ups (Sticky/Filter/Toggle Keys) that appear when you hold or tap Shift, Num Lock
/// and similar keys mid-game. The features themselves still work if switched on in Settings.
/// </summary>
public sealed class DisableStickyKeysShortcutTweak : RegistryTweak
{
    private const string Access = @"Control Panel\Accessibility";

    public DisableStickyKeysShortcutTweak(TweakContext context) : base(context) { }

    public override string Id => "gaming.stickykeys.shortcut.off";
    public override string Name => "Disable Sticky Keys pop-up shortcuts";
    public override TweakCategory Category => TweakCategory.Gaming;
    public override string Group => "Input";
    public override TweakImpact Impact => TweakImpact.QualityOfLife;
    public override RiskLevel RiskLevel => RiskLevel.Safe;

    public override string Description =>
        "Stops the \"Do you want to turn on Sticky Keys?\" box that pops up and minimises your game when you press " +
        "Shift five times, plus the matching Filter Keys (hold right Shift) and Toggle Keys (hold Num Lock) " +
        "shortcuts. The accessibility features themselves stay available in Settings > Accessibility > Keyboard.";

    public override IReadOnlyList<RegistrySetting> Settings { get; } = new[]
    {
        // Windows defaults: StickyKeys "510", Keyboard Response "126", ToggleKeys "62" (shortcut bit set).
        new RegistrySetting(RegHive.CurrentUser, Access + @"\StickyKeys", "Flags", RegValue.Str("506"), RevertTo: RegValue.Str("510")),
        new RegistrySetting(RegHive.CurrentUser, Access + @"\Keyboard Response", "Flags", RegValue.Str("122"), RevertTo: RegValue.Str("126")),
        new RegistrySetting(RegHive.CurrentUser, Access + @"\ToggleKeys", "Flags", RegValue.Str("58"), RevertTo: RegValue.Str("62")),
    };

    public override string? Note => "Fully applies after you sign out and back in.";
}
