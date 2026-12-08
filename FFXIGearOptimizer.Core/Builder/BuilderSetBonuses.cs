using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Builder;

/// <summary>
/// The gear set bonuses that matter to a builder run: the tiered sets whose bonus moves an active goal. A set's
/// bonus depends on how many of its pieces the whole set holds, so it is not part of any item's vector. The search
/// tracks piece counts per set, adds the bonus at the leaves, and bounds what a branch can still gain from it.
/// </summary>
internal sealed class BuilderSetBonuses
{
    private readonly SetBonusCatalog _catalog;
    private readonly int[] _localOf;        // catalog set index -> index here, or -1
    private readonly double[][][] _vectors; // [s][pieces][goal]: the set's bonus at that piece count

    private BuilderSetBonuses(SetBonusCatalog catalog, List<int> sets, double[][][] vectors)
    {
        _catalog = catalog;
        _vectors = vectors;
        _localOf = Enumerable.Repeat(-1, catalog.Sets.Count).ToArray();
        for (var s = 0; s < sets.Count; s++) _localOf[sets[s]] = s;
        Count = sets.Count;
    }

    /// <summary>Number of sets tracked.</summary>
    public int Count { get; }

    /// <summary>The most pieces set <paramref name="s"/> can count.</summary>
    public int MaxPieces(int s) => _vectors[s].Length - 1;

    /// <summary>The bonus vector of set <paramref name="s"/> at <paramref name="pieces"/> pieces (contributions per goal).</summary>
    public double[] Vector(int s, int pieces) => _vectors[s][Math.Min(pieces, MaxPieces(s))];

    /// <summary>The sets whose bonus moves an active goal; null when there are none.</summary>
    public static BuilderSetBonuses? Create(SetBonusCatalog? catalog, IReadOnlyList<StatGoal> goals)
    {
        if (catalog == null || catalog.IsEmpty || goals.Count == 0) return null;
        var stats = goals.Select(g => BuilderStatCatalog.Get(g.StatId)).ToArray();
        var kept = new List<int>();
        var vectors = new List<double[][]>();
        for (var s = 0; s < catalog.Sets.Count; s++)
        {
            var maxPieces = catalog.Sets[s].Items.Select(SetBonusCatalog.BaseName)
                .Distinct(StringComparer.OrdinalIgnoreCase).Count();
            var perCount = new double[maxPieces + 1][];
            var moves = false;
            for (var c = 0; c <= maxPieces; c++)
            {
                perCount[c] = new double[goals.Count];
                var tier = catalog.TierAt(s, c);
                if (tier == null) continue;
                // The tier as a pseudo item: each goal reads it like an item's stats.
                var asItem = new GearItem { Name = catalog.Sets[s].Id, AdditionalData = tier.ToDictionary(
                    p => p.Key, p => System.Text.Json.JsonSerializer.SerializeToElement(p.Value)) };
                for (var i = 0; i < goals.Count; i++)
                {
                    perCount[c][i] = GearStatReader.Contribution(asItem, stats[i]);
                    moves |= perCount[c][i] != 0;
                }
            }
            if (!moves) continue;
            kept.Add(s);
            vectors.Add(perCount);
        }
        return kept.Count == 0 ? null : new BuilderSetBonuses(catalog, kept, [.. vectors]);
    }

    /// <summary>Piece counts per tracked set for one choice's items (each distinct piece once).</summary>
    public int[] CountsOf(IEnumerable<GearItem?> items)
    {
        var all = _catalog.PieceCounts(items.Select(i => i?.Name));
        var counts = new int[Count];
        for (var s = 0; s < all.Length; s++)
            if (_localOf[s] >= 0) counts[_localOf[s]] = all[s];
        return counts;
    }
}
