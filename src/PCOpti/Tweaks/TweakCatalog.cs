using PCOpti.Tweaks.Gaming;
using PCOpti.Tweaks.SystemServices;
using PCOpti.Tweaks.WindowsSettings;

namespace PCOpti.Tweaks;

/// <summary>
/// The single place every tweak is registered. The Gaming, Windows and Services pages are generated from this
/// list (grouped by each tweak's Group, in the order below), so adding a tweak means writing one class and
/// adding one line here.
/// </summary>
public static class TweakCatalog
{
    public static IReadOnlyList<ITweak> Create(TweakContext ctx) => new ITweak[]
    {
        // ---- Gaming ----
        new HighPerformancePowerPlanTweak(ctx),
        new UltimatePerformancePowerPlanTweak(ctx),
        new DisablePowerThrottlingTweak(ctx),
        new GameModeTweak(ctx),
        new DisableGameDvrTweak(ctx),
        new DisableGameBarTweak(ctx),
        new HardwareGpuSchedulingTweak(ctx),
        new WindowedGameOptimizationsTweak(ctx),
        new DisableMouseAccelerationTweak(ctx),
        new DisableStickyKeysShortcutTweak(ctx),
        new ReduceVisualEffectsTweak(ctx),
        new DisableTransparencyTweak(ctx),
        new DisableBackgroundAppsTweak(ctx),
        new DisableNotificationsTweak(ctx),
        new DisableMemoryIntegrityTweak(ctx),

        // ---- Windows ----
        new DisableStartWebSearchTweak(ctx),
        new DisableWidgetsTweak(ctx),
        new LimitDeliveryOptimizationTweak(ctx),
        new DisableHibernationTweak(ctx),

        // ---- Services (curated, safe to set to Manual) ----
        new PrintSpoolerServiceTweak(ctx),
        new FaxServiceTweak(ctx),
        new RemoteRegistryServiceTweak(ctx),
        new TelemetryServiceTweak(ctx),
        new MapsBrokerServiceTweak(ctx),
        new LinkTrackingServiceTweak(ctx),
        new CompatibilityAssistantServiceTweak(ctx),
    };
}
