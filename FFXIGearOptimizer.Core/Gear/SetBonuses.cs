using System.Text.Json;
using FFXIGearOptimizer.Core.Data.StaticData;

namespace FFXIGearOptimizer.Core.Gear;

/// <summary>
/// One gear set from <c>data/set_bonuses.json</c>. <see cref="Tiers"/> maps a piece count to the set's total bonus
/// at that count (not an increment): {"2": {"Cure Potency II": 4}, "3": {"Cure Potency II": 6}}. A set without
/// tiers is listed but gives nothing.
/// </summary>
public sealed record SetBonus(string Id, string Text, List<string> Jobs, List<string> Items,
    Dictionary<string, Dictionary<string, double>> Tiers);

/// <summary>
/// The gear sets, indexed by item name. An item's variants ("Kaykaus Mitra +1 (Path A)") count as that item:
/// a trailing " (...)" is ignored. Each distinct piece counts once; a set gives the highest tier its piece count reaches.
/// </summary>
public sealed class SetBonusCatalog
{
    public static SetBonusCatalog Empty { get; } = new([]);

    private readonly Dictionary<string, List<int>> _setsByItem = new(StringComparer.OrdinalIgnoreCase);

    public SetBonusCatalog(IEnumerable<SetBonus> sets)
    {
        // Only sets with tiers give anything; the rest are kept for reference but never indexed.
        Sets = sets.Where(s => s.Tiers is { Count: > 0 }).ToList();
        for (var s = 0; s < Sets.Count; s++)
            foreach (var item in Sets[s].Items.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!_setsByItem.TryGetValue(item, out var list)) _setsByItem[item] = list = [];
                list.Add(s);
            }
    }

    /// <summary>The sets that give a bonus (those with tiers), in file order.</summary>
    public IReadOnlyList<SetBonus> Sets { get; }

    public bool IsEmpty => Sets.Count == 0;

    /// <summary>"Kaykaus Mitra +1 (Path A)" -> "Kaykaus Mitra +1".</summary>
    public static string BaseName(string name)
    {
        if (!name.EndsWith(')')) return name;
        var open = name.LastIndexOf(" (", StringComparison.Ordinal);
        return open > 0 ? name[..open] : name;
    }

    /// <summary>Indexes into <see cref="Sets"/> of the tiered sets this item (or its base item) belongs to.</summary>
    public IReadOnlyList<int> SetsOf(string? itemName)
    {
        if (string.IsNullOrEmpty(itemName) || IsEmpty) return [];
        if (_setsByItem.TryGetValue(itemName, out var direct)) return direct;
        var baseName = BaseName(itemName);
        return !ReferenceEquals(baseName, itemName) && _setsByItem.TryGetValue(baseName, out var viaBase) ? viaBase : [];
    }

    /// <summary>True when the item is a piece of a set that gives a bonus.</summary>
    public bool IsSetPiece(string? itemName) => SetsOf(itemName).Count > 0;

    /// <summary>The total bonus of set <paramref name="set"/> at <paramref name="pieces"/> pieces: the highest tier reached, or none.</summary>
    public IReadOnlyDictionary<string, double>? TierAt(int set, int pieces)
    {
        Dictionary<string, double>? best = null;
        var bestCount = 0;
        foreach (var (key, stats) in Sets[set].Tiers)
            if (int.TryParse(key, out var count) && count <= pieces && count > bestCount)
            {
                best = stats;
                bestCount = count;
            }
        return best;
    }

    /// <summary>Piece counts per set for the equipped item names (each distinct base name once).</summary>
    public int[] PieceCounts(IEnumerable<string?> itemNames)
    {
        var counts = new int[Sets.Count];
        if (IsEmpty) return counts;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in itemNames)
        {
            if (string.IsNullOrEmpty(name)) continue;
            var sets = SetsOf(name);
            if (sets.Count == 0 || !seen.Add(BaseName(name))) continue;
            foreach (var s in sets) counts[s]++;
        }
        return counts;
    }

    /// <summary>The summed set bonuses of the equipped items; null when no set reaches a tier.</summary>
    public Dictionary<string, double>? BonusFor(IEnumerable<string?> itemNames)
    {
        if (IsEmpty) return null;
        var counts = PieceCounts(itemNames);
        Dictionary<string, double>? total = null;
        for (var s = 0; s < counts.Length; s++)
        {
            var tier = TierAt(s, counts[s]);
            if (tier == null) continue;
            total ??= new(StringComparer.OrdinalIgnoreCase);
            foreach (var (key, value) in tier)
                total[key] = total.GetValueOrDefault(key) + value;
        }
        return total;
    }

    public static SetBonusCatalog Parse(string json)
    {
        var sets = JsonSerializer.Deserialize<List<SetBonus>>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
        return new SetBonusCatalog(sets.Select(s => s with
        {
            Jobs = s.Jobs ?? [],
            Items = s.Items ?? [],
            Tiers = s.Tiers ?? [],
        }));
    }
}

/// <summary>The set bonuses from the static data (<c>data/set_bonuses.json</c>).</summary>
public interface ISetBonusService
{
    SetBonusCatalog Catalog { get; }
}

public sealed class SetBonusService : ISetBonusService
{
    public const string DataFile = "data/set_bonuses.json";

    private readonly Lazy<SetBonusCatalog> _catalog;

    public SetBonusService(StaticDataStore store)
    {
        // PublicationOnly: a read before the store has loaded throws without caching the exception.
        // A store without the file (a test's partial store) has no set bonuses; the shipped data always has it.
        _catalog = new(() => store.TryGetText(DataFile, out var json) ? SetBonusCatalog.Parse(json) : SetBonusCatalog.Empty,
            LazyThreadSafetyMode.PublicationOnly);
    }

    public SetBonusCatalog Catalog => _catalog.Value;
}
