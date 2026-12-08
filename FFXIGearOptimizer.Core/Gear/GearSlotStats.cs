using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Gear;

/// <summary>
/// Slot stats (<see cref="GearItem.SlotStats"/>): the stats an item has only in one slot ("Right ear: "Double Attack"+7%").
/// Slot keys are the gear set's: "ear1" (left ear), "ear2" (right ear), "main" (main hand). The engine
/// adapter's coverage check (<c>EngineMapping</c>) and the gear builder (<c>CandidatePools</c>) read them where the item sits in that
/// slot; hill-climb narrowing never drops an item that has them (its worth depends on the slot).
/// </summary>
public static class GearSlotStats
{
    /// <summary>True when <paramref name="item"/> has stats for some slot.</summary>
    public static bool Has(GearItem? item) =>
        item?.SlotStats is { Count: > 0 } slots && slots.Values.Any(s => s is { Count: > 0 });

    /// <summary>The stats <paramref name="item"/> gains in <paramref name="slot"/>; null when none.</summary>
    public static IReadOnlyDictionary<string, double>? StatsFor(GearItem? item, string? slot)
    {
        if (item?.SlotStats is not { Count: > 0 } slots || slot == null) return null;
        foreach (var (key, stats) in slots)
            if (string.Equals(key, slot, StringComparison.OrdinalIgnoreCase))
                return stats is { Count: > 0 } ? stats : null;
        return null;
    }

    /// <summary>The slot value of one gear key (case-insensitive) in <paramref name="slot"/>; 0 when none.</summary>
    public static double Get(GearItem? item, string key, string? slot)
    {
        var stats = StatsFor(item, slot);
        if (stats == null) return 0;
        double sum = 0;
        foreach (var (k, v) in stats)
            if (string.Equals(k, key, StringComparison.OrdinalIgnoreCase))
                sum += v;
        return sum;
    }

    /// <summary>
    /// <paramref name="item"/> with its <paramref name="slot"/> stats added to its base stats and no slot stats left (so
    /// nothing adds them twice); the same instance when the item has none for that slot. Typed and AdditionalData keys
    /// land as <see cref="GearWeather.Fold(GearItem, string?)"/> puts them.
    /// </summary>
    public static GearItem Fold(GearItem item, string? slot)
    {
        var stats = StatsFor(item, slot);
        return stats == null ? item : GearWeather.AddStats(item with { SlotStats = null }, stats);
    }
}
