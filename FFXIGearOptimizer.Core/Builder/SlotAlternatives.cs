using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Builder;

public static class SlotAlternatives
{
    public const int PerSlot = 3;

    private const int YieldEvery = 32;

    private static readonly Dictionary<string, string> PairedSlot = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ear1"] = "ear2", ["ear2"] = "ear1", ["ring1"] = "ring2", ["ring2"] = "ring1",
    };

    public static async Task<Dictionary<string, List<SlotAlternative>>> FindAsync(
        IReadOnlyDictionary<string, GearItem?> bestSet,
        Func<string, IEnumerable<GearItem?>> itemsFor,
        Func<IReadOnlyDictionary<string, GearItem?>, double[]> rawOf,
        GoalEvaluator evaluator,
        Func<Task>? yieldAsync = null,
        CancellationToken ct = default,
        int perSlot = PerSlot)
    {
        var best = evaluator.Totals(rawOf(bestSet));
        var result = new Dictionary<string, List<SlotAlternative>>(StringComparer.OrdinalIgnoreCase);
        var evaluations = 0;
        foreach (var slot in GearBuilderService.AllSlots)
        {
            var current = bestSet.GetValueOrDefault(slot);
            var paired = PairedSlot.TryGetValue(slot, out var pair) ? bestSet.GetValueOrDefault(pair) : null;
            var scored = new List<(GearItem Item, double[] Raw, double Shortfall, double[] Objective)>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in itemsFor(slot))
            {
                if (item == null || !seen.Add(item.Name)) continue;
                if (string.Equals(item.Name, current?.Name, StringComparison.OrdinalIgnoreCase)) continue;
                if (string.Equals(item.Name, paired?.Name, StringComparison.OrdinalIgnoreCase)) continue;
                var swapped = new Dictionary<string, GearItem?>(bestSet, StringComparer.OrdinalIgnoreCase) { [slot] = item };
                if (!Fits(swapped, slot, item)) continue;
                ct.ThrowIfCancellationRequested();
                if (yieldAsync != null && ++evaluations % YieldEvery == 0) await yieldAsync();
                var raw = rawOf(swapped);
                scored.Add((item, raw, evaluator.Shortfall(raw), evaluator.Objective(raw)));
            }
            if (scored.Count == 0) continue;

            var ranked = scored
                .OrderBy(s => s.Shortfall)
                .ThenByDescending(s => s.Objective, Comparer<double[]>.Create(GoalEvaluator.Compare))
                .Take(perSlot)
                .Select(s => Describe(s.Item, evaluator.Totals(s.Raw), best))
                .ToList();
            result[slot] = ranked;
        }
        return result;
    }

    public static double[] StatRaw(GoalEvaluator evaluator, IReadOnlyDictionary<string, GearItem?> set, string? weather)
    {
        var raw = evaluator.BaseVector();
        foreach (var (slot, item) in set)
            if (item != null) evaluator.Combine(raw, evaluator.ItemVector(item, weather, slot), raw);
        if (evaluator.SetBonuses is { } bonuses)
        {
            var counts = bonuses.CountsOf(set.Values);
            for (var s = 0; s < counts.Length; s++)
                if (counts[s] > 0) evaluator.Combine(raw, bonuses.Vector(s, counts[s]), raw);
        }
        return raw;
    }

    private static bool Fits(IReadOnlyDictionary<string, GearItem?> set, string slot, GearItem item)
    {
        foreach (var (other, worn) in set)
        {
            if (worn == null || string.Equals(other, slot, StringComparison.OrdinalIgnoreCase)) continue;
            if (GearCompatibility.BlocksSlot(item, other) || GearCompatibility.BlocksSlot(worn, slot)) return false;
            if (GearCompatibility.AreExclusive(item, worn)) return false;
        }
        return true;
    }

    private static SlotAlternative Describe(GearItem item, IReadOnlyList<StatTotal> totals, IReadOnlyList<StatTotal> best)
    {
        var deltas = new List<StatDelta>();
        var misses = new List<string>();
        for (var i = 0; i < totals.Count; i++)
        {
            var id = totals[i].StatId;
            var delta = totals[i].Raw - best[i].Raw;
            if (Math.Abs(delta) > 1e-9)
            {
                var text = BuilderResultSummary.FormatValue(id, delta);
                var lowerIsBetter = totals[i].Goal.Kind is StatGoalKind.Minimize or StatGoalKind.AtMost;
                deltas.Add(new StatDelta(id, BuilderResultSummary.DisplayName(id), delta, delta > 0 ? "+" + text : text,
                    lowerIsBetter ? delta < 0 : delta > 0));
            }
            if (best[i].Met && !totals[i].Met) misses.Add(BuilderResultSummary.DisplayName(id));
        }
        return new SlotAlternative(item.Name, deltas, misses);
    }
}
