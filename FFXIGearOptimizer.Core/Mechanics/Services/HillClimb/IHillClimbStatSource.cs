using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;

/// <summary>
/// Where the hill climb's fitness reads its goals from: the engine (<see cref="EngineHillClimbStats"/>) in the app, a fake in
/// tests of the search itself. <see cref="HillClimbEvaluatorCore"/> asks once per run and keeps the answer for the run.
/// </summary>
public interface IHillClimbStatSource
{
    /// <summary>The run's gear-independent work (build, buffs, enemy, goals, the candidates' engine items), done once.</summary>
    IHillClimbRunStats ForRun(HillClimbRunContext context);
}

/// <summary>
/// One run's goal reader. The goals are the request's objectives, then its constraints, in request order. Thread-safe: the
/// desktop evaluates a batch in parallel.
/// </summary>
public interface IHillClimbRunStats
{
    /// <summary>The number of goals (objectives, then constraints).</summary>
    int GoalCount { get; }

    /// <summary>
    /// Whether goal <paramref name="goal"/> cannot be read (no engine equivalent, no weapon skill or spell to compute): the
    /// fitness skips it, and <see cref="Warnings"/> says why.
    /// </summary>
    bool IsSkipped(int goal);

    /// <summary>Each goal's value for <paramref name="set"/> (slot key → item, null = empty) into <paramref name="values"/>.</summary>
    void Read(IReadOnlyDictionary<string, GearItem?> set, Span<double> values);

    /// <summary>What the run cannot compute as asked: skipped goals, build and buff warnings, a missing weapon skill or spell.</summary>
    IReadOnlyList<EngineWarning> Warnings { get; }

    /// <summary>
    /// What one set's figures leave out or could not give (an item the engine does not know, the reason a weapon skill or spell
    /// has no figure): for the result of a run, not the search.
    /// </summary>
    IReadOnlyList<EngineWarning> Explain(IReadOnlyDictionary<string, GearItem?> set);

    /// <summary>
    /// The raw numeric stats candidate narrowing compares <paramref name="item"/> on in <paramref name="slot"/>, as the fitness
    /// sees them; null when there is no basis to compare it.
    /// </summary>
    IReadOnlyDictionary<string, double>? NarrowingStats(GearItem item, string slot);

    /// <summary>
    /// Whether narrowing must keep <paramref name="item"/> whatever its stats: its effect on the fitness is not a sum of its raw
    /// stats (conditional item effects, a set bonus).
    /// </summary>
    bool AlwaysKeep(GearItem item, string slot);

    /// <summary>
    /// The combat skill <paramref name="item"/> uses in a weapon, ranged or ammo slot as the fitness sees it (a ranged item's
    /// skill can come from outside its own data), or null. Narrowing compares such items only within one skill.
    /// </summary>
    string? SkillOf(GearItem item, string slot);
}
