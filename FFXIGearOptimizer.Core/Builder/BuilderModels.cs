using FFXIGearOptimizer.Core.Missions;
using System.Text.Json.Serialization;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Builder;

/// <summary>Serialised as its name ("AtLeast"); reading still accepts integers.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum StatGoalKind { Maximize, Minimize, AtLeast, AtMost }

/// <summary>
/// A goal on one builder stat. Cap: null = catalogue default, double.PositiveInfinity = no cap
/// (serialised as the JSON string "Infinity").
/// BaseAdjustment is in the stat's own unit (SIRD: 256ths, merits 5/5 = 25).
/// </summary>
public sealed record StatGoal(string StatId, StatGoalKind Kind, double? Value = null, int Priority = 1,
    [property: JsonNumberHandling(JsonNumberHandling.AllowNamedFloatingPointLiterals)] double? Cap = null,
    double BaseAdjustment = 0);

/// <param name="Shortfall">Normalized gap (gap / max(|required|, 1)) the search ranks by.</param>
/// <param name="Gap">How far an unmet AtLeast/AtMost requirement is from its Value, in the stat's own unit
/// (SIRD: 256ths); 0 when met or for Maximize/Minimize goals.</param>
public sealed record StatTotal(string StatId, double Raw, double Scored, double? Cap, StatGoal Goal, bool Met,
    double Shortfall, double Gap = 0);

public sealed record BuilderStats(long NodesVisited, long BranchesCut,
    Dictionary<string, int> PoolSizeBefore, Dictionary<string, int> PoolSizeAfter, long ElapsedMs);

/// <param name="TimeBudgetMs">Search time budget. null = unlimited: the search stops only when it completes
/// or is cancelled (the HTTP endpoint maps null to <see cref="MaxTimeBudgetMs"/>). A value is clamped to
/// [<see cref="MinTimeBudgetMs"/>, <see cref="MaxTimeBudgetMs"/>]. It starts after the gear is loaded and
/// the pools are built.</param>
/// <param name="StormElement">The element of the player's active Storm / Storm II ("Water", ...; see
/// <see cref="FFXIGearOptimizer.Core.Gear.GearWeather.ActiveElement"/>), or null when no storm is on. Items'
/// weather stats of this element count as their own.</param>
/// <param name="Availability">The gear the character can have (reward picks, Odyssey and Nyame rank caps); items it
/// does not allow are never loaded. null = no filter. <see cref="LockedGear"/> is not filtered: a lock is the user's
/// explicit choice.</param>
public sealed record BuilderRequest(string MainJob, string SubJob, int MainJobLevel, int MasterLevel,
    List<StatGoal> Goals, Dictionary<string, GearItem?> LockedGear,
    List<string>? ExcludedItemNames = null, int? TimeBudgetMs = null, string? StormElement = null,
    GearAvailability? Availability = null)
{
    public const int MinTimeBudgetMs = 1;
    public const int MaxTimeBudgetMs = 60_000;
}

/// <summary>
/// A live sample of a builder run: sent at most every 250 ms while the search runs, plus one final report
/// (matching the returned <see cref="BuilderResult"/>) before BuildAsync returns. None after it returns.
/// </summary>
/// <param name="NodesVisited">Search nodes visited so far (approximate while running, exact in the final report).</param>
/// <param name="ElapsedMs">Search time so far.</param>
/// <param name="BestTotals">Totals of the best set found so far; null before the search has one.</param>
/// <param name="HasFeasible">True when that best set meets every requirement.</param>
public sealed record BuilderProgress(long NodesVisited, long ElapsedMs, IReadOnlyList<StatTotal>? BestTotals, bool HasFeasible);

public sealed record BuilderResult(Dictionary<string, GearItem?> BestSet, List<StatTotal> Totals,
    bool RequirementsMet, bool ProvenOptimal, List<string> Warnings,
    Dictionary<string, List<string>> EquivalentOptions, BuilderStats Stats);
