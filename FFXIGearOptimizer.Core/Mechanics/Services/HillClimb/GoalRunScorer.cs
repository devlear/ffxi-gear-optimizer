using System.Collections.Concurrent;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;

internal sealed class GoalRunScorer
{
    private readonly GoalEvaluator _evaluator;
    private readonly string? _weather;
    private readonly IReadOnlyDictionary<string, IReadOnlyList<GearItem?>> _candidates;
    private readonly ConcurrentDictionary<string, HashSet<GearItem>> _listed = new();
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<GearItem, double[]>> _itemVectors = new();
    private readonly ConcurrentDictionary<(string Slot, string Name), double[]> _late = new();

    public GoalRunScorer(HillClimbRunContext ctx, SetBonusCatalog? setBonuses)
    {
        var request = ctx.Request;
        _evaluator = new GoalEvaluator(request.Goals ?? [], setBonuses, new DerivedContext(ctx.Spell, ctx.Buffs),
            request.StatBase);
        _weather = GearWeather.ActiveElement(ctx.Buffs);
        _candidates = ctx.Candidates;
    }

    public GoalEvaluator Evaluator => _evaluator;

    public static OptimizationRequest PrepareRequest(OptimizationRequest request)
    {
        if (request.Goals == null) return request;
        var engineGoals = request.Goals
            .Where(g => BuilderStatCatalog.Get(g.StatId).EngineGoal)
            .Select(g => new OptimizationObjective(g.StatId,
                BuilderStatCatalog.Get(g.StatId).EngineGoalLowerIsBetter ? OptimizationTarget.Minimize : OptimizationTarget.Maximize))
            .ToList();
        var nuke = engineGoals.Any(g => string.Equals(g.Stat, EngineStatNames.SpellDamage, StringComparison.OrdinalIgnoreCase));
        return request with
        {
            Objectives = engineGoals, Constraints = [],
            SelectedWeaponSkill = nuke ? null : request.SelectedWeaponSkill,
        };
    }

    public double[] Raw(IReadOnlyDictionary<string, GearItem?> set, IHillClimbRunStats run)
    {
        var raw = _evaluator.BaseVector();
        foreach (var (slot, item) in set)
        {
            if (item == null) continue;
            _evaluator.Combine(raw, ItemVector(slot, item), raw);
        }

        if (_evaluator.SetBonuses is { } bonuses)
        {
            var counts = bonuses.CountsOf(set.Values);
            for (var s = 0; s < counts.Length; s++)
                if (counts[s] > 0) _evaluator.Combine(raw, bonuses.Vector(s, counts[s]), raw);
        }

        var engineGoals = _evaluator.EngineGoals;
        if (engineGoals.Count > 0)
        {
            Span<double> values = stackalloc double[Math.Max(run.GoalCount, 1)];
            values = values[..run.GoalCount];
            run.Read(set, values);
            for (var k = 0; k < engineGoals.Count; k++)
                raw[engineGoals[k]] = k < run.GoalCount && !run.IsSkipped(k) ? values[k]
                    : _evaluator.LowerIsBetter(engineGoals[k]) ? EngineHillClimbStats.NoTimeToTp : 0;
        }
        return raw;
    }

    public double[] Score(ReadOnlySpan<double> raw)
    {
        var objective = _evaluator.Objective(raw);
        var score = new double[objective.Length + 1];
        score[0] = -_evaluator.Shortfall(raw);
        objective.CopyTo(score, 1);
        return score;
    }

    /// <summary>
    /// The item's goal vector in <paramref name="slot"/>, computed once per item: a candidate of the slot by reference, any other
    /// item (locked or kept gear, which a worker decodes as a new copy in every batch) by slot and name.
    /// </summary>
    public double[] ItemVector(string slot, GearItem item)
    {
        var listed = _listed.GetOrAdd(slot, s => new HashSet<GearItem>(
            _candidates.TryGetValue(s, out var items) ? items.OfType<GearItem>() : [], ReferenceEqualityComparer.Instance));
        if (!listed.Contains(item)) return _late.GetOrAdd((slot, item.Name), _ => _evaluator.ItemVector(item, _weather, slot));
        var bySlot = _itemVectors.GetOrAdd(slot, _ => new ConcurrentDictionary<GearItem, double[]>(ReferenceEqualityComparer.Instance));
        return bySlot.GetOrAdd(item, i => _evaluator.ItemVector(i, _weather, slot));
    }
}
