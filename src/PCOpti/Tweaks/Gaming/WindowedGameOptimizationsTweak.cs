using PCOpti.Models;

namespace PCOpti.Tweaks.Gaming;

/// <summary>
/// Windows 11 "Optimizations for windowed games" (Settings > Display > Graphics > Default graphics settings).
/// It lives inside a shared string value ("VRROptimizeEnable=0;SwapEffectUpgradeEnable=1;"), so only our key is
/// edited and every other setting in the string is preserved.
/// </summary>
public sealed class WindowedGameOptimizationsTweak : TweakBase
{
    internal const string KeyPath = @"Software\Microsoft\DirectX\UserGpuPreferences";
    internal const string ValueName = "DirectXUserGlobalSettings";
    internal const string Setting = "SwapEffectUpgradeEnable";

    public WindowedGameOptimizationsTweak(TweakContext context) : base(context) { }

    public override string Id => "gaming.windowed.optimizations";
    public override string Name => "Optimizations for windowed games";
    public override TweakCategory Category => TweakCategory.Gaming;
    public override string Group => "Graphics";
    public override TweakImpact Impact => TweakImpact.Varies;
    public override RiskLevel RiskLevel => RiskLevel.Safe;

    public override string Description =>
        "Lets older DirectX 10 and 11 games in windowed or borderless mode use the modern \"flip\" presentation model. " +
        "This can lower input latency and lets those games use Auto HDR and variable refresh rate. Full-screen and " +
        "DirectX 12 / Vulkan games already work this way, so they don't change. Recent Windows 11 versions turn it " +
        "on by default.";

    public override string? Note => "Restart your game for it to take effect.";

    public override IReadOnlyList<string> TechnicalDetails => new[]
    {
        $"HKCU\\{KeyPath}\\{ValueName}: sets {Setting}=1, keeping any other settings in the string",
    };

    public override string? GetUnavailableReason() => IsWindows11 ? null : "This setting only exists in Windows 11.";

    private string? Current => Ctx.Registry.GetValue(RegHive.CurrentUser, KeyPath, ValueName)?.Data;

    public override bool IsApplied() => GetSetting(Current, Setting) == "1";

    protected override IEnumerable<string> ApplyCore()
    {
        var current = Ctx.Registry.GetValue(RegHive.CurrentUser, KeyPath, ValueName);
        var added = Ctx.Backups.TryAdd(new TweakBackup
        {
            Id = Id,
            DisplayName = Name,
            Registry = { new RegistrySnapshot { Hive = RegHive.CurrentUser, Path = KeyPath, Name = ValueName, Existed = current is not null, Value = current } },
        });

        var updated = SetSetting(current?.Data, Setting, "1");
        try
        {
            Ctx.Registry.SetValue(RegHive.CurrentUser, KeyPath, ValueName, RegValue.Str(updated));
        }
        catch
        {
            if (added) Ctx.Backups.Remove(Id);
            throw;
        }
        return new[] { $"HKCU\\{KeyPath}\\{ValueName}: \"{current?.Data ?? "(not set)"}\" -> \"{updated}\"" };
    }

    protected override IEnumerable<string> RevertCore()
    {
        var snap = Ctx.Backups.Get(Id)?.Registry.FirstOrDefault();
        string detail;
        if (snap is not null)
        {
            if (snap.Existed && snap.Value is not null) Ctx.Registry.SetValue(RegHive.CurrentUser, KeyPath, ValueName, snap.Value);
            else Ctx.Registry.DeleteValue(RegHive.CurrentUser, KeyPath, ValueName);
            detail = $"Restored original value: \"{snap.Value?.Data ?? "(not set)"}\"";
        }
        else
        {
            var updated = SetSetting(Current, Setting, "0");
            Ctx.Registry.SetValue(RegHive.CurrentUser, KeyPath, ValueName, RegValue.Str(updated));
            detail = $"No backup found; set {Setting}=0 (\"{updated}\")";
        }
        Ctx.Backups.Remove(Id);
        return new[] { detail };
    }

    /// <summary>Reads one key from a "a=1;b=2;" string.</summary>
    internal static string? GetSetting(string? data, string key) =>
        Parse(data).FirstOrDefault(p => p.Key.Equals(key, StringComparison.OrdinalIgnoreCase)).Value;

    /// <summary>Sets one key in a "a=1;b=2;" string, preserving order and every other key.</summary>
    internal static string SetSetting(string? data, string key, string value)
    {
        var pairs = Parse(data);
        var index = pairs.FindIndex(p => p.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
        if (index >= 0) pairs[index] = new(pairs[index].Key, value);
        else pairs.Add(new(key, value));
        return string.Concat(pairs.Select(p => $"{p.Key}={p.Value};"));
    }

    private static List<KeyValuePair<string, string>> Parse(string? data) =>
        (data ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part => part.Split('=', 2, StringSplitOptions.TrimEntries))
            .Where(kv => kv.Length == 2 && kv[0].Length > 0)
            .Select(kv => new KeyValuePair<string, string>(kv[0], kv[1]))
            .ToList();
}
