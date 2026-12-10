using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Builder;

internal sealed class BuilderSetBonuses
{
    private readonly SetBonusCatalog _catalog;
    private readonly int[] _localOf;
    private readonly double[][][] _vectors;

    private BuilderSetBonuses(SetBonusCatalog catalog, List<int> sets, double[][][] vectors)
    {
        _catalog = catalog;
        _vectors = vectors;
        _localOf = Enumerable.Repeat(-1, catalog.Sets.Count).ToArray();
        for (var s = 0; s < sets.Count; s++) _localOf[sets[s]] = s;
        Count = sets.Count;
    }

    public int Count { get; }

    public int MaxPieces(int s) => _vectors[s].Length - 1;

    public double[] Vector(int s, int pieces) => _vectors[s][Math.Min(pieces, MaxPieces(s))];

    public static BuilderSetBonuses? Create(SetBonusCatalog? catalog, GoalEvaluator evaluator)
    {
        if (catalog == null || catalog.IsEmpty || evaluator.ActiveGoals.Count == 0) return null;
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
                perCount[c] = new double[evaluator.VectorLength];
                var tier = catalog.TierAt(s, c);
                if (tier == null) continue;
                var asItem = new GearItem { Name = catalog.Sets[s].Id, AdditionalData = tier.ToDictionary(
                    p => p.Key, p => System.Text.Json.JsonSerializer.SerializeToElement(p.Value)) };
                perCount[c] = evaluator.ItemVector(asItem);
                moves |= perCount[c].Any(v => v != 0);
            }
            if (!moves) continue;
            kept.Add(s);
            vectors.Add(perCount);
        }
        return kept.Count == 0 ? null : new BuilderSetBonuses(catalog, kept, [.. vectors]);
    }

    public int[] CountsOf(IEnumerable<GearItem?> items)
    {
        var all = _catalog.PieceCounts(items.Select(i => i?.Name));
        var counts = new int[Count];
        for (var s = 0; s < all.Length; s++)
            if (_localOf[s] >= 0) counts[_localOf[s]] = all[s];
        return counts;
    }
}
