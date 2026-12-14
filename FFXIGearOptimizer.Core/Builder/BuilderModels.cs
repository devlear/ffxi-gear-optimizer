using FFXIGearOptimizer.Core.Missions;
using System.Text.Json.Serialization;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Spells.Models;

namespace FFXIGearOptimizer.Core.Builder;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum StatGoalKind { Maximize, Minimize, AtLeast, AtMost }

public sealed record StatGoal(string StatId, StatGoalKind Kind, double? Value = null, int Priority = 1,
    [property: JsonNumberHandling(JsonNumberHandling.AllowNamedFloatingPointLiterals)] double? Cap = null,
    double BaseAdjustment = 0);

public sealed record StatTotal(string StatId, double Raw, double Scored, double? Cap, StatGoal Goal, bool Met,
    double Shortfall, double Gap = 0);

public sealed record BuilderStats(long NodesVisited, long BranchesCut,
    Dictionary<string, int> PoolSizeBefore, Dictionary<string, int> PoolSizeAfter, long ElapsedMs);

public sealed record BuilderRequest(string MainJob, string SubJob, int MainJobLevel, int MasterLevel,
    List<StatGoal> Goals, Dictionary<string, GearItem?> LockedGear,
    List<string>? ExcludedItemNames = null, int? TimeBudgetMs = null, string? StormElement = null,
    GearAvailability? Availability = null, Spell? Spell = null, BuffState? Buffs = null,
    IReadOnlyDictionary<string, double>? StatBase = null)
{
    public const int MinTimeBudgetMs = 1;
    public const int MaxTimeBudgetMs = 60_000;
}

public sealed record BuilderProgress(long NodesVisited, long ElapsedMs, IReadOnlyList<StatTotal>? BestTotals, bool HasFeasible,
    IReadOnlyDictionary<string, string>? BestSet = null);

/// <summary>How a result was searched: the Builder's exact search, or the Hill Climb (runs with an engine goal).</summary>
public enum BuilderSearch { Exact, HillClimb }

public sealed record BuilderResult(Dictionary<string, GearItem?> BestSet, List<StatTotal> Totals,
    bool RequirementsMet, bool ProvenOptimal, List<string> Warnings,
    Dictionary<string, List<string>> EquivalentOptions, BuilderStats Stats,
    BuilderSearch Search = BuilderSearch.Exact, bool Stopped = false);
