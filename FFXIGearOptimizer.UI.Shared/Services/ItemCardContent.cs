namespace FFXIGearOptimizer.UI.Shared.Services;

using System.Text.Json;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Models;

/// <summary>One set the item belongs to, as the card's set page shows it.</summary>
/// <param name="Text">The set's own text ("Enhances \"Cure\" potency II effect").</param>
/// <param name="Equipped">Distinct pieces of the set equipped now.</param>
/// <param name="Tiers">Each tier in piece order; <see cref="SetTierLine.Reached"/> marks the one that applies now.</param>
public sealed record SetPageEntry(string Text, int Equipped, IReadOnlyList<SetTierLine> Tiers);

/// <summary>One tier of a set: its piece count and its total bonus, written as the card writes stats.</summary>
public sealed record SetTierLine(int Pieces, string Bonus, bool Reached);

/// <summary>
/// The content of the item card's pages that is not plain stats: the base item a variant comes from, the variant's
/// augments (variant minus base), and the set-bonus page. Pure functions, so the card and the tests share them.
/// </summary>
public static class ItemCardContent
{
    /// <summary>The name the game shows: <see cref="GearItem.Name2"/> for a variant ("Coiste Bodhar R15"), else the name.</summary>
    public static string DisplayName(GearItem item) =>
        string.IsNullOrWhiteSpace(item.Name2) ? item.Name : item.Name2;

    /// <summary>Up to two initials of the item's name ("Sworn Crown (R30)" -> "SC"), shown when it has no icon file.</summary>
    public static string Initials(GearItem item) =>
        string.Concat(SetBonusCatalog.BaseName(item.Name)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => char.IsLetter(w[0]))
            .Take(2)
            .Select(w => char.ToUpperInvariant(w[0])));

    /// <summary>
    /// The base item <paramref name="item"/> is a variant of, or null when it is not a variant. The base is the entry
    /// with the same <see cref="GearItem.Name"/> whose <see cref="GearItem.Name2"/> equals its name ("Coiste Bodhar"
    /// for "Coiste Bodhar R15"). Items whose own name carries the variant ("Sworn Crown (R30)", "Kaykaus Mitra +1
    /// (Path A)") have no such entry; their base is the entry named without the trailing " (...)".
    /// </summary>
    public static GearItem? FindBase(GearItem item, IEnumerable<GearItem> all)
    {
        var candidates = all as IReadOnlyCollection<GearItem> ?? all.ToList();

        if (!string.IsNullOrEmpty(item.Name2) && !Same(item.Name2, item.Name))
        {
            var direct = candidates.FirstOrDefault(c => !ReferenceEquals(c, item) && Same(c.Name, item.Name) && IsPlain(c));
            if (direct != null) return direct;
        }

        var baseName = SetBonusCatalog.BaseName(item.Name);
        if (Same(baseName, item.Name)) return null;
        return candidates.FirstOrDefault(c => !ReferenceEquals(c, item) && Same(c.Name, baseName) && IsPlain(c));
    }

    /// <summary>
    /// The augment lines of a variant: every stat where it differs from its base ("Accuracy+30"), in the card's
    /// stat order. When the item lists its augment slots (an "Augments" array of strings), those are used instead,
    /// numbered as the game numbers them ("[1] Accuracy+30 Mag. Acc.+30").
    /// </summary>
    public static IReadOnlyList<string> Augments(GearItem variant, GearItem? baseItem)
    {
        var listed = ListedAugments(variant);
        if (listed.Count > 0)
            return listed.Select((text, i) => $"[{i + 1}] {text}").ToList();
        if (baseItem == null) return [];

        var mine = GearStatFormatter.ReadStats(variant);
        var theirs = GearStatFormatter.ReadStats(baseItem).ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase);
        var keys = mine.Select(p => p.Key)
            .Concat(theirs.Keys.Where(k => !mine.Any(p => Same(p.Key, k))))
            .ToList();
        var values = mine.ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase);

        return keys
            .Select((key, position) => (key, position, diff: values.GetValueOrDefault(key) - theirs.GetValueOrDefault(key)))
            .Where(p => Math.Abs(p.diff) > 1e-9)
            .OrderBy(p => GearStatFormatter.SortRank(p.key))
            .ThenBy(p => p.position)
            .Select(p => GearStatFormatter.FormatStat(p.key, p.diff))
            .ToList();
    }

    /// <summary>
    /// The set page: each tiered set the item belongs to, how many distinct pieces of it are equipped now, and its
    /// tiers. Empty when the item is in no set with tiers.
    /// </summary>
    public static IReadOnlyList<SetPageEntry> SetPage(SetBonusCatalog catalog, string? itemName, IEnumerable<string?> equippedNames)
    {
        var sets = catalog.SetsOf(itemName);
        if (sets.Count == 0) return [];
        var counts = catalog.PieceCounts(equippedNames);

        var entries = new List<SetPageEntry>(sets.Count);
        foreach (var s in sets)
        {
            var set = catalog.Sets[s];
            var reached = catalog.TierAt(s, counts[s]);
            var tiers = set.Tiers
                .Select(t => (ok: int.TryParse(t.Key, out var n), n, stats: t.Value))
                .Where(t => t.ok)
                .OrderBy(t => t.n)
                .Select(t => new SetTierLine(
                    t.n,
                    string.Join(" ", t.stats.Select(kv => GearStatFormatter.FormatStat(kv.Key, kv.Value))),
                    ReferenceEquals(t.stats, reached)))
                .ToList();
            entries.Add(new SetPageEntry(set.Text, counts[s], tiers));
        }
        return entries;
    }

    private static IReadOnlyList<string> ListedAugments(GearItem item)
    {
        if (item.AdditionalData is not { } data) return [];
        foreach (var (key, element) in data)
            if (Same(key, "Augments") && element.ValueKind == JsonValueKind.Array)
                return element.EnumerateArray()
                    .Where(e => e.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(e.GetString()))
                    .Select(e => e.GetString()!)
                    .ToList();
        return [];
    }

    private static bool IsPlain(GearItem item) => string.IsNullOrEmpty(item.Name2) || Same(item.Name2, item.Name);

    private static bool Same(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
