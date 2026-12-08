namespace FFXIGearOptimizer.UI.Shared.Services;

using FFXIGearOptimizer.Core.PlayerConfig;

public static class MeritLimits
{
    public const int JobCategoryCap = 10;

    public static int? GeneralCap(string category) => category switch
    {
        "Other" => 10,
        "Weapon Skills" => 25,
        _ => null,
    };

    public static bool HasMaxAll(string category) =>
        category is "HP/MP" or "Attributes" or "Combat Skills" or "Magic Skills";

    public static IReadOnlyList<MeritDef> JobCategory(IReadOnlyList<MeritDef> jobMerits, int category)
    {
        var prefix = $"g{category}-";
        return jobMerits.Where(m => m.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    public static int Used(IReadOnlyDictionary<string, int> stored, IEnumerable<MeritDef> group) =>
        group.Sum(m => CharacterProgressView.MeritLevel(stored, m));

    public static int Limit(IReadOnlyDictionary<string, int> stored, IReadOnlyList<MeritDef> group, MeritDef merit, int? cap)
    {
        if (cap is not { } total) return merit.MaxLevel;
        var others = Used(stored, group) - CharacterProgressView.MeritLevel(stored, merit);
        return Math.Clamp(total - others, 0, merit.MaxLevel);
    }

    public static bool Set(Dictionary<string, int> stored, IReadOnlyList<MeritDef> group, MeritDef merit, int? cap, int value)
    {
        var current = CharacterProgressView.MeritLevel(stored, merit);
        var target = value <= current
            ? Math.Max(0, value)
            : Math.Min(value, Math.Max(current, Limit(stored, group, merit, cap)));
        if (target == current) return false;
        CharacterProgressView.SetMeritLevel(stored, merit, target);
        return true;
    }

    public static bool MaxAll(Dictionary<string, int> stored, IReadOnlyList<MeritDef> group, int? cap)
    {
        var changed = false;
        foreach (var merit in group)
            changed |= Set(stored, group, merit, cap, merit.MaxLevel);
        return changed;
    }
}
