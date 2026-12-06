using PCOpti.Models;

namespace PCOpti.Tweaks.Gaming;

/// <summary>
/// Turns off Memory Integrity (HVCI). Microsoft itself documents this as an option for gamers who want
/// maximum performance, with a clear security trade-off. Advanced, with a strong warning.
/// </summary>
public sealed class DisableMemoryIntegrityTweak : RegistryTweak
{
    private const string Hvci = @"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity";

    public DisableMemoryIntegrityTweak(TweakContext context) : base(context) { }

    public override string Id => "gaming.memoryintegrity.off";
    public override string Name => "Turn off Memory Integrity (security trade-off)";
    public override TweakCategory Category => TweakCategory.Gaming;
    public override string Group => "Security trade-offs";
    public override TweakImpact Impact => TweakImpact.Varies;
    public override RiskLevel RiskLevel => RiskLevel.Advanced;

    public override string Description =>
        "Memory Integrity (Core isolation) uses virtualisation to stop malicious drivers from tampering with Windows. " +
        "It costs some CPU performance, and Microsoft confirms that turning it off can improve gaming performance. " +
        "Independent tests show anything from no difference to roughly 5-10% in some CPU-heavy games. " +
        "Only consider this if you keep your PC up to date and only install drivers and software you trust.";

    public override string? Warning =>
        "This lowers your PC's protection against malicious drivers and some kinds of malware. Some anti-cheat " +
        "systems and work/school PCs require Memory Integrity to stay on. A restart is needed. You can turn it back " +
        "on with Revert, or in Windows Security > Device security > Core isolation.";

    public override string? Note => "Restart required. Can also be changed in Windows Security > Device security > Core isolation.";

    public override string? GetUnavailableReason()
    {
        if (Ctx.Registry.GetValue(RegHive.LocalMachine, Hvci, "Locked")?.AsInt() == 1)
            return "Memory Integrity is locked on by your PC's firmware or by your organisation, so it can't be changed here.";
        if (Ctx.Registry.GetValue(RegHive.LocalMachine, Hvci, "Enabled") is null)
            return "Memory Integrity isn't turned on on this PC, so there's nothing to turn off.";
        return null;
    }

    public override IReadOnlyList<RegistrySetting> Settings { get; } = new[]
    {
        // RevertTo is null on purpose: without a backup we never switch it ON blindly, because enabling HVCI with
        // incompatible drivers can cause problems. Use Windows Security to turn it on in that case.
        new RegistrySetting(RegHive.LocalMachine, Hvci, "Enabled", RegValue.DWord(0), RevertTo: null),
    };
}
