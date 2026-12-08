using System.Runtime.CompilerServices;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;

/// <summary>
/// The hill-climb's fitness code: one candidate, one swap pair, or one set, evaluated against a run's fixed inputs.
/// Pure evaluation with no page state, so the local search and the browser's workers run the same code. The goals' values
/// come from <see cref="IHillClimbStatSource"/> (the engine, <see cref="EngineHillClimbStats"/>, in the app).
/// </summary>
public sealed class HillClimbEvaluatorCore(IHillClimbStatSource stats)
{
    /// <summary>The penalty for any unmet constraint, before its shortfall.</summary>
    internal const double ConstraintPenaltyBase = 1_000_000;

    /// <summary>The added penalty per unit an unmet constraint falls short by.</summary>
    internal const double ConstraintPenaltyPerUnit = 10_000;

    /// <summary>
    /// The objective (or constraint) stat for the run's spell damage: the engine's cast of the run's spell
    /// (<see cref="HillClimbRunContext.Spell"/>) on the run's enemy, with its buffs, storm and magic burst switch.
    /// Skipped (with a warning) when the run has no spell or enemy.
    /// </summary>
    public const string SpellDamage = EngineStatNames.SpellDamage;

    /// <summary>The most goals read into a stack buffer; more use an array.</summary>
    private const int StackGoals = 32;

    private readonly IHillClimbStatSource _stats = stats ?? throw new ArgumentNullException(nameof(stats));

    /// <summary>
    /// Each run's gear-independent work, done once per run: keyed by the run's context instance, whose inputs (job, build,
    /// buffs, debuffs, enemy, weapon skill, TP, spell, magic burst, candidates) are fixed for the run, and dropped with it.
    /// </summary>
    private readonly ConditionalWeakTable<HillClimbRunContext, IHillClimbRunStats> _runs = new();

    /// <summary>The goal reader of <paramref name="ctx"/>'s run, made on first use and kept for the run.</summary>
    public IHillClimbRunStats RunStats(HillClimbRunContext ctx)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        return _runs.GetValue(ctx, _stats.ForRun);
    }

    /// <summary>
    /// Lets <paramref name="to"/> (the same run with other candidate lists, e.g. the narrowed ones) use <paramref name="from"/>'s
    /// run reader, so the run's setup and item mapping are made once. Every other input of the two contexts must be the same.
    /// </summary>
    internal void ShareRun(HillClimbRunContext from, HillClimbRunContext to)
    {
        ArgumentNullException.ThrowIfNull(to);
        _runs.AddOrUpdate(to, RunStats(from));
    }

    /// <summary>The run reader made for <paramref name="ctx"/> so far, or null (tests).</summary>
    internal IHillClimbRunStats? RunStatsFor(HillClimbRunContext ctx) => _runs.TryGetValue(ctx, out var run) ? run : null;

    /// <summary>
    /// The fitness of <paramref name="bestSet"/> with <paramref name="item"/> in <paramref name="slot"/> (and the best
    /// ammo/sub to go with a new ranged/main weapon), or null when the combination breaks a gear guard.
    /// <paramref name="beforeEvaluation"/> runs before each fitness evaluation (pacing and counting).
    /// </summary>
    public async Task<double?> EvaluateCandidateAsync(HillClimbRunContext ctx, IReadOnlyDictionary<string, GearItem?> bestSet,
        string slot, GearItem? item, Func<Task>? beforeEvaluation = null)
    {
        var testSet = new Dictionary<string, GearItem?>(bestSet);
        testSet[slot] = item;
        bool hasDualWield = ctx.HasDualWield;

        // The candidate can't join an item of another slot it is exclusive with: a rare duplicate, the JSE earring / Balder
        // pair, or another item of its reward group in any slot (Aesir Torque in neck, Aesir Mantle in back). A new main or
        // ranged weapon may replace the sub or ammo below, so those two slots are checked after that.
        bool replacesPartner = slot is "main" or "ranged";
        if (!replacesPartner && GearCompatibility.ExclusiveWith(testSet, slot, item)) return null;

        // Ranged and Ammo compatibility heuristic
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
                        double maxAmmoFitness = -1e9;
                        GearItem? bestAmmo = null;

                        foreach (var a in ammoCandidates)
                        {
                            double f = await PacedFitnessAsync(ctx, new Dictionary<string, GearItem?>(testSet) { ["ammo"] = a }, beforeEvaluation);
                            if (f > maxAmmoFitness) { maxAmmoFitness = f; bestAmmo = a; }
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

        // Main and Sub compatibility heuristic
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
                        double maxSubFitness = -1e9;
                        GearItem? bestSub = null;

                        foreach (var s in subCandidates)
                        {
                            double f = await PacedFitnessAsync(ctx, new Dictionary<string, GearItem?>(testSet) { ["sub"] = s }, beforeEvaluation);
                            if (f > maxSubFitness) { maxSubFitness = f; bestSub = s; }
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
        // A slot-blocking item (a cloak, Onca Suit) and an item in a slot it blocks never go together. Only the
        // moved slot is checked, so a conflict between locked items doesn't stop every other slot's moves.
        if (GearCompatibility.ConflictsAt(testSet, slot)) return null;
        if (replacesPartner && GearCompatibility.ExclusiveAt(testSet, slot)) return null;

        return await PacedFitnessAsync(ctx, testSet, beforeEvaluation);
    }

    /// <summary>
    /// The fitness of <paramref name="bestSet"/> with <paramref name="a"/> in <paramref name="slot1"/> and
    /// <paramref name="b"/> in <paramref name="slot2"/>, or null when the pair is invalid (skipped).
    /// </summary>
    public async Task<double?> EvaluatePairAsync(HillClimbRunContext ctx, IReadOnlyDictionary<string, GearItem?> bestSet,
        string slot1, string slot2, GearItem? a, GearItem? b, Func<Task>? beforeEvaluation = null)
    {
        var testSet = new Dictionary<string, GearItem?>(bestSet)
        {
            [slot1] = a,
            [slot2] = b
        };

        if (!IsSwapPairValid(slot1, slot2, testSet)) return null;

        return await PacedFitnessAsync(ctx, testSet, beforeEvaluation);
    }

    /// <summary>The fitness of <paramref name="set"/> (see <see cref="Fitness"/>).</summary>
    public Task<double> FitnessAsync(HillClimbRunContext ctx, IReadOnlyDictionary<string, GearItem?> set) =>
        Task.FromResult(Fitness(ctx, set));

    /// <summary>
    /// The fitness of <paramref name="set"/>: weighted objectives minus graded penalties for unmet constraints. A goal the run
    /// cannot read (<see cref="IHillClimbRunStats.IsSkipped"/>) adds nothing and is never unmet.
    /// </summary>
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
                // Graded, so a set nearer the constraint scores higher and the hill-climb can climb to it.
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

    private async Task<double> PacedFitnessAsync(HillClimbRunContext ctx, IReadOnlyDictionary<string, GearItem?> set, Func<Task>? beforeEvaluation)
    {
        if (beforeEvaluation != null) await beforeEvaluation();
        return await FitnessAsync(ctx, set);
    }

    /// <summary>
    /// False when the pair breaks a gear guard, for either of the two changed slots: an item exclusive with the item of
    /// any other slot (exclusive earrings or rings, two items of one reward group), or a slot-blocking item (a cloak, Onca
    /// Suit) beside an item in a slot it blocks.
    /// </summary>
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
