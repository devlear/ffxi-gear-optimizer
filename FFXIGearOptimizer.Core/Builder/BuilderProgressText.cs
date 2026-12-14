using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Builder;

/// <summary>Formats the live progress line shown while the builder runs.</summary>
public static class BuilderProgressText
{
    public static string Format(BuilderProgress p, Func<string, string> displayName)
    {
        var best = "no set yet";
        if (p.BestTotals is { Count: > 0 })
        {
            best = string.Join(", ", p.BestTotals.Take(3).Select(t => $"{displayName(t.StatId)} {t.Scored:0.##}/{t.Raw:0.##}"));
            if (!p.HasFeasible) best += " (requirements not met)";
        }
        return $"Checked {p.NodesVisited:N0} sets · {p.ElapsedMs / 1000.0:0.0}s · best: {best}";
    }

    /// <summary>The best set so far as (slot, item name) pairs in <see cref="BuilderResultSummary.SlotOrder"/>; empty when the report carries none.</summary>
    public static IReadOnlyList<(string Slot, string Item)> BestSet(BuilderProgress p)
    {
        if (p.BestSet is not { Count: > 0 } set) return [];
        return BuilderResultSummary.SlotOrder
            .Where(set.ContainsKey)
            .Select(slot => (slot, set[slot]))
            .ToList();
    }

    internal static Dictionary<string, string> SetNames(IEnumerable<KeyValuePair<string, GearItem?>> set)
    {
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (slot, item) in set)
            if (item != null) names[slot] = item.Name;
        return names;
    }
}
