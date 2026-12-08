using System.Text.Json;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Builder;

/// <summary>Reads a stat value from a <see cref="GearItem"/>: AdditionalData first, then typed properties.</summary>
public static class GearStatReader
{
    private const string UnquantifiedKey = "Unquantified";
    private const string Sird256Key = "SIRD/256";

    private static readonly Dictionary<string, Func<GearItem, int>> Typed =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["HP"] = i => i.HP,
            ["MP"] = i => i.MP,
            ["STR"] = i => i.STR,
            ["DEX"] = i => i.DEX,
            ["VIT"] = i => i.VIT,
            ["AGI"] = i => i.AGI,
            ["INT"] = i => i.INT,
            ["MND"] = i => i.MND,
            ["CHR"] = i => i.CHR,
            ["Evasion"] = i => i.Evasion,
            ["Magic Evasion"] = i => i.MagicEvasion,
            ["Magic Defense"] = i => i.MagicDefense,
            ["DT"] = i => i.DT,
            ["PDT"] = i => i.PDT,
            ["MDT"] = i => i.MDT,
            ["SIRD"] = i => i.SIRD,
            ["Enhancing Magic Duration"] = i => i.EnhancingMagicDuration,
        };

    /// <summary>AdditionalData lookup: exact key first, then case-insensitive.</summary>
    private static bool TryGetAdditional(GearItem item, string key, out JsonElement element)
    {
        element = default;
        var data = item.AdditionalData;
        if (data == null || data.Count == 0) return false;
        if (data.TryGetValue(key, out element)) return true;
        foreach (var kv in data)
        {
            if (string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                element = kv.Value;
                return true;
            }
        }
        return false;
    }

    private static bool TryGetNumber(GearItem item, string key, out double value)
    {
        if (TryGetAdditional(item, key, out var el) &&
            el.ValueKind == JsonValueKind.Number && el.TryGetDouble(out value))
            return true;

        if (Typed.TryGetValue(key, out var getter))
        {
            value = getter(item);
            return true;
        }
        value = 0;
        return false;
    }

    /// <summary>Value of a gear key; 0 for a null item or a missing key.</summary>
    public static double Get(GearItem? item, string key)
        => item != null && TryGetNumber(item, key, out var v) ? v : 0;

    public static bool IsUnquantified(GearItem? item, string key)
    {
        if (item == null || !TryGetAdditional(item, UnquantifiedKey, out var el) ||
            el.ValueKind != JsonValueKind.Array)
            return false;

        foreach (var entry in el.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.String &&
                string.Equals(entry.GetString(), key, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Value of a gear key with the item's weather stats for <paramref name="weather"/> (a storm element, see
    /// <see cref="GearWeather"/>) added; the same as <see cref="Get(GearItem?, string)"/> when <paramref name="weather"/> is null.
    /// </summary>
    public static double Get(GearItem? item, string key, string? weather)
        => Get(item, key) + GearWeather.Get(item, key, weather);

    /// <summary>
    /// Value of a gear key with the item's weather stats for <paramref name="weather"/> and its slot stats for
    /// <paramref name="slot"/> (<see cref="GearSlotStats"/>: "ear2" adds a right-ear stat) added.
    /// </summary>
    public static double Get(GearItem? item, string key, string? weather, string? slot)
        => Get(item, key, weather) + GearSlotStats.Get(item, key, slot);

    /// <summary>The item's contribution to a builder stat (sign and denominator applied).</summary>
    public static double Contribution(GearItem? item, BuilderStatDefinition stat) => Contribution(item, stat, null);

    /// <summary>
    /// The item's contribution to a builder stat (sign and denominator applied), with its weather stats for
    /// <paramref name="weather"/> (the run's storm element; null for none) counted as its own.
    /// </summary>
    public static double Contribution(GearItem? item, BuilderStatDefinition stat, string? weather)
        => Contribution(item, stat, weather, null);

    /// <summary>
    /// The item's contribution to a builder stat in <paramref name="slot"/> (the gear set's slot key; null for none): its
    /// weather stats for <paramref name="weather"/> and its slot stats for that slot (<see cref="GearSlotStats"/>) count as its own.
    /// </summary>
    public static double Contribution(GearItem? item, BuilderStatDefinition stat, string? weather, string? slot)
    {
        if (item == null) return 0;

        if (stat.Denominator is int denom)
        {
            // An explicit 256ths value wins; otherwise floor(printed% * denom / 100).
            if (TryGetAdditional(item, Sird256Key, out var exact) &&
                exact.ValueKind == JsonValueKind.Number && exact.TryGetDouble(out var exactValue))
                return exactValue * stat.Sign + 0.0;

            return Math.Floor(Get(item, stat.SourceKeys[0], weather, slot) * denom / 100.0) * stat.Sign + 0.0;
        }

        double sum = 0;
        for (var k = 0; k < stat.SourceKeys.Count; k++)
            sum += Get(item, stat.SourceKeys[k], weather, slot) * (stat.SourceWeights?[k] ?? 1);
        var value = sum * stat.Sign + 0.0; // + 0.0 normalises -0
        // A chance is never negative; keeping Max stats >= 0 makes 0 the "no item" value of a max.
        return stat.Aggregation == StatAggregation.Max ? Math.Max(0, value) : value;
    }

    public static bool HasUnquantified(GearItem? item, BuilderStatDefinition stat)
        => item != null && stat.SourceKeys.Any(k => IsUnquantified(item, k));
}
