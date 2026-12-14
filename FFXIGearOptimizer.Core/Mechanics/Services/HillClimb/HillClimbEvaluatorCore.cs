using System.Runtime.CompilerServices;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;

public sealed class HillClimbEvaluatorCore(IHillClimbStatSource stats, ISetBonusService? setBonuses = null)
{
    internal const double ConstraintPenaltyBase = 1_000_000;

    internal const double ConstraintPenaltyPerUnit = 10_000;

    public const string SpellDamage = EngineStatNames.SpellDamage;

    private const int StackGoals = 32;

    private readonly IHillClimbStatSource _stats = stats ?? throw new ArgumentNullException(nameof(stats));

    private readonly ConditionalWeakTable<HillClimbRunContext, IHillClimbRunStats> _runs = new();

    private readonly ConditionalWeakTable<HillClimbRunContext, GoalRunScorer> _scorers = new();

    internal GoalRunScorer GoalScorer(HillClimbRunContext ctx) =>
        _scorers.GetValue(ctx, c => new GoalRunScorer(c, setBonuses?.Catalog));

    public IHillClimbRunStats RunStats(HillClimbRunContext ctx)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        return _runs.GetValue(ctx, _stats.ForRun);
    }

    internal void ShareRun(HillClimbRunContext from, HillClimbRunContext to)
    {
        ArgumentNullException.ThrowIfNull(to);
        _runs.AddOrUpdate(to, RunStats(from));
    }

    internal IHillClimbRunStats? RunStatsFor(HillClimbRunContext ctx) => _runs.TryGetValue(ctx, out var run) ? run : null;

    public async Task<double[]?> EvaluateCandidateAsync(HillClimbRunContext ctx, IReadOnlyDictionary<string, GearItem?> bestSet,
        string slot, GearItem? item, Func<Task>? beforeEvaluation = null)
    {
        var testSet = new Dictionary<string, GearItem?>(bestSet);
        testSet[slot] = item;
        bool hasDualWield = ctx.HasDualWield;

        bool replacesPartner = slot is "main" or "ranged";
        if (!replacesPartner && GearCompatibility.ExclusiveWith(testSet, slot, item)) return null;

        if (slot == "ranged")
        {
            if (!GearCompatibility.IsRangedAmmoValid(item, testSet["ammo"]))
            {
                testSet["ammo"] = null;
                if (item != null)
                {
                    string? targetAmmoType = GetRequiredAmmoType(item);
                    if (targetAmmoType != null)
                    {
                        var ammoCandidates = ctx.Candidates["ammo"]
                            .Where(a => a != null && a.Type == targetAmmoType && !GearCompatibility.ExclusiveWith(testSet, "ammo", a)).ToList();
                        double[]? maxAmmoScore = null;
                        GearItem? bestAmmo = null;

                        foreach (var a in ammoCandidates)
                        {
                            var score = await PacedScoreAsync(ctx, new Dictionary<string, GearItem?>(testSet) { ["ammo"] = a }, beforeEvaluation);
                            if (maxAmmoScore == null || HillClimbScore.IsBetter(score, maxAmmoScore)) { maxAmmoScore = score; bestAmmo = a; }
                        }
                        if (bestAmmo != null) testSet["ammo"] = bestAmmo;
                    }
                }
            }
        }
        else if (slot == "ammo")
        {
            if (!GearCompatibility.IsRangedAmmoValid(testSet["ranged"], item)) return null;
        }

        if (slot == "main")
        {
            if (!GearCompatibility.IsWeaponPairValid(item, testSet["sub"], hasDualWield))
            {
                testSet["sub"] = null;
                if (item != null)
                {
                    string? preferredSub = GetPreferredSubType(item, hasDualWield);
                    if (preferredSub != null)
                    {
                        var subCandidates = ctx.Candidates["sub"]
                            .Where(s => s != null && s.Type == preferredSub && !GearCompatibility.ExclusiveWith(testSet, "sub", s)).ToList();
                        double[]? maxSubScore = null;
                        GearItem? bestSub = null;

                        foreach (var s in subCandidates)
                        {
                            var score = await PacedScoreAsync(ctx, new Dictionary<string, GearItem?>(testSet) { ["sub"] = s }, beforeEvaluation);
                            if (maxSubScore == null || HillClimbScore.IsBetter(score, maxSubScore)) { maxSubScore = score; bestSub = s; }
                        }
                        if (bestSub != null) testSet["sub"] = bestSub;
                    }
                }
            }
        }
        else if (slot == "sub")
        {
            if (!GearCompatibility.IsWeaponPairValid(testSet["main"], item, hasDualWield)) return null;
        }

        if (!GearCompatibility.IsRangedAmmoValid(testSet["ranged"], testSet["ammo"])) return null;
        if (!GearCompatibility.IsWeaponPairValid(testSet["main"], testSet["sub"], hasDualWield)) return null;
        if (GearCompatibility.ConflictsAt(testSet, slot)) return null;
        if (replacesPartner && GearCompatibility.ExclusiveAt(testSet, slot)) return null;

        return await PacedScoreAsync(ctx, testSet, beforeEvaluation);
    }

    public async Task<double[]?> EvaluatePairAsync(HillClimbRunContext ctx, IReadOnlyDictionary<string, GearItem?> bestSet,
        string slot1, string slot2, GearItem? a, GearItem? b, Func<Task>? beforeEvaluation = null)
    {
        var testSet = new Dictionary<string, GearItem?>(bestSet)
        {
            [slot1] = a,
            [slot2] = b
        };

        if (!IsSwapPairValid(slot1, slot2, testSet)) return null;

        return await PacedScoreAsync(ctx, testSet, beforeEvaluation);
    }

    public double[] Score(HillClimbRunContext ctx, IReadOnlyDictionary<string, GearItem?> set)
    {
        if (ctx.Request.Goals == null) return [Fitness(ctx, set)];
        var scorer = GoalScorer(ctx);
        return scorer.Score(scorer.Raw(set, RunStats(ctx)));
    }

    public Task<double[]> ScoreAsync(HillClimbRunContext ctx, IReadOnlyDictionary<string, GearItem?> set) =>
        Task.FromResult(Score(ctx, set));

    public Task<double> FitnessAsync(HillClimbRunContext ctx, IReadOnlyDictionary<string, GearItem?> set) =>
        Task.FromResult(Fitness(ctx, set));

    public double Fitness(HillClimbRunContext ctx, IReadOnlyDictionary<string, GearItem?> set)
    {
        var run = RunStats(ctx);
        var request = ctx.Request;
        int count = run.GoalCount;
        Span<double> values = count <= StackGoals ? stackalloc double[StackGoals] : new double[count];
        values = values[..count];
        run.Read(set, values);

        double fitness = 0;
        int goal = 0;
        foreach (var objective in request.Objectives)
        {
            int i = goal++;
            if (run.IsSkipped(i)) continue;
            if (objective.Target == OptimizationTarget.Maximize)
                fitness += values[i] * objective.Weight;
            else
                fitness -= values[i] * objective.Weight;
        }

        foreach (var constraint in request.Constraints)
        {
            int i = goal++;
            if (run.IsSkipped(i)) continue;
            double value = values[i];
            bool satisfied = constraint.Operator switch
            {
                ConstraintOperator.GreaterThanOrEqual => value >= constraint.Value,
                ConstraintOperator.LessThanOrEqual => value <= constraint.Value,
                ConstraintOperator.Equal => Math.Abs(value - constraint.Value) < 0.001,
                _ => true
            };

            if (!satisfied)
            {
                double shortfall = constraint.Operator switch
                {
                    ConstraintOperator.GreaterThanOrEqual => constraint.Value - value,
                    ConstraintOperator.LessThanOrEqual => value - constraint.Value,
                    _ => Math.Abs(value - constraint.Value)
                };
                fitness -= ConstraintPenaltyBase + ConstraintPenaltyPerUnit * shortfall;
            }
        }

        return fitness;
    }

    private async Task<double[]> PacedScoreAsync(HillClimbRunContext ctx, IReadOnlyDictionary<string, GearItem?> set, Func<Task>? beforeEvaluation)
    {
        if (beforeEvaluation != null) await beforeEvaluation();
        return await ScoreAsync(ctx, set);
    }

    internal static bool IsSwapPairValid(string slot1, string slot2, IReadOnlyDictionary<string, GearItem?> testSet) =>
        !GearCompatibility.ExclusiveAt(testSet, slot1) && !GearCompatibility.ExclusiveAt(testSet, slot2)
        && !GearCompatibility.ConflictsAt(testSet, slot1) && !GearCompatibility.ConflictsAt(testSet, slot2);

    internal static string? GetPreferredSubType(GearItem? main, bool hasDualWield)
    {
        if (main == null) return null;
        if (GearCompatibility.Is2H(main)) return "Grip";
        if (GearCompatibility.Is1H(main)) return hasDualWield ? "Weapon" : "Shield";
        return null;
    }

    internal static string? GetRequiredAmmoType(GearItem? ranged)
    {
        if (ranged == null) return null;
        string type = string.IsNullOrEmpty(ranged.Type) || ranged.Type == "Equipment" ? ranged.SkillType : ranged.Type;
        return type switch
        {
            "Bow" => "Arrow",
            "Gun" => "Bullet",
            "Crossbow" => "Bolt",
            _ => null
        };
    }
}
