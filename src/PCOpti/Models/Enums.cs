namespace PCOpti.Models;

/// <summary>How careful the user should be before applying a tweak.</summary>
public enum RiskLevel
{
    /// <summary>Harmless and easy to undo. Applied without an extra warning.</summary>
    Safe,
    /// <summary>Can change behaviour the user may rely on. Requires confirmation.</summary>
    Moderate,
    /// <summary>System-level change; only for users who know what it does. Requires confirmation.</summary>
    Advanced,
}

/// <summary>The sidebar page a tweak appears on.</summary>
public enum TweakCategory
{
    Gaming,
    Windows,
    Services,
}

/// <summary>
/// Honest expectation of what a tweak achieves. Shown as a badge on every card so nobody expects
/// an FPS miracle from a comfort setting.
/// </summary>
public enum TweakImpact
{
    /// <summary>Removes an annoyance; no performance change.</summary>
    QualityOfLife,
    /// <summary>A small, real gain (often a few percent or less).</summary>
    Small,
    /// <summary>A gain most people with the matching setup will notice.</summary>
    Noticeable,
    /// <summary>Depends heavily on hardware, drivers and games: can help, do nothing, or rarely hurt.</summary>
    Varies,
    /// <summary>Frees disk space; no speed change.</summary>
    DiskSpace,
}

public static class TweakImpactText
{
    public static string Of(TweakImpact impact) => impact switch
    {
        TweakImpact.QualityOfLife => "Comfort, not FPS",
        TweakImpact.Small => "Small gain",
        TweakImpact.Noticeable => "Noticeable gain",
        TweakImpact.Varies => "Varies by PC",
        TweakImpact.DiskSpace => "Frees disk space",
        _ => impact.ToString(),
    };
}
