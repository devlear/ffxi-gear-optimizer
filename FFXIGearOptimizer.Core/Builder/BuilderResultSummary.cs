using FFXIGearOptimizer.Core.Missions;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Builder;

/// <summary>How a goal ended: a requirement met or missed, a capped stat at or below its cap, or a plain objective.</summary>
public enum GoalLineState { Met, NotMet, AtCap, BelowCap, Objective }

/// <summary>One goal of a builder result as the result panel shows it.</summary>
/// <param name="Value">The total the set reaches (with the stat's unit, e.g. SIRD "77/256 (30.1%)").</param>
/// <param name="Target">What the goal asked for: "≥ 50", "≤ 10", "max · cap 30", "max", "min".</param>
/// <param name="Status">"Met", "Short by 4", "At cap", "6 below cap", "Over cap: 54 counts as 50", "Maximized", "Minimized".</param>
public sealed record BuilderGoalLine(string StatId, string Name, string Value, string Target, string Status, GoalLineState State);

/// <summary>A slot whose item the result changes; null is an empty slot.</summary>
public sealed record BuilderSlotChange(string Slot, string? Before, string? After);

/// <summary>The read-outs of the builder's result panel.</summary>
public static class BuilderResultSummary
{
    /// <summary>The slots in the order the equipment grid lists them.</summary>
    public static IReadOnlyList<string> SlotOrder { get; } =
        ["main", "sub", "ranged", "ammo", "head", "neck", "ear1", "ear2", "body", "hands", "ring1", "ring2", "back", "waist", "legs", "feet"];

    /// <summary>One line per goal, in the result's goal order.</summary>
    public static IReadOnlyList<BuilderGoalLine> Goals(BuilderResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.Totals.Select(Line).ToList();
    }

    private static BuilderGoalLine Line(StatTotal t)
    {
        var id = t.StatId;
        var cap = t.Cap is double c && !double.IsInfinity(c) ? c : (double?)null;
        var value = FormatValue(id, t.Raw);
        string target, status;
        GoalLineState state;

        switch (t.Goal.Kind)
        {
            case StatGoalKind.AtLeast:
            case StatGoalKind.AtMost:
                var required = t.Goal.Value ?? 0;
                target = (t.Goal.Kind == StatGoalKind.AtLeast ? "≥ " : "≤ ") + FormatValue(id, required);
                state = t.Met ? GoalLineState.Met : GoalLineState.NotMet;
                status = t.Met ? "Met" : $"Short by {FormatValue(id, t.Gap)}";
                if (t.Met && t.Goal.Kind == StatGoalKind.AtLeast && cap is double over && t.Raw > over + 1e-9)
                    status = $"Met · over cap, counts as {FormatValue(id, over)}";
                break;
            case StatGoalKind.Maximize when cap is double maxCap:
                target = $"max · cap {FormatValue(id, maxCap)}";
                if (t.Raw > maxCap + 1e-9)
                {
                    state = GoalLineState.AtCap;
                    status = $"Over cap, counts as {FormatValue(id, maxCap)}";
                }
                else if (t.Raw >= maxCap - 1e-9)
                {
                    state = GoalLineState.AtCap;
                    status = "At cap";
                }
                else
                {
                    state = GoalLineState.BelowCap;
                    status = $"{FormatValue(id, maxCap - t.Raw)} below cap";
                }
                break;
            case StatGoalKind.Maximize:
                target = "max";
                state = GoalLineState.Objective;
                status = "Maximized";
                break;
            default:
                target = "min";
                state = GoalLineState.Objective;
                status = "Minimized";
                break;
        }
        return new BuilderGoalLine(id, DisplayName(id), value, target, status, state);
    }

    public static string FormatValue(string statId, double v)
    {
        var def = Definition(statId);
        if (def?.Denominator is int d) return $"{v:0.##}/{d} ({v / d * 100:0.0}%)";
        return v.ToString("0.##") + (IsSeconds(def) ? " s" : "");
    }

    public static BuilderResult WithBaseWarnings(BuilderResult result, IEnumerable<string> baseWarnings)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(baseWarnings);
        var merged = baseWarnings.Concat(result.Warnings).Distinct(StringComparer.Ordinal).ToList();
        return merged.Count == result.Warnings.Count ? result : result with { Warnings = merged };
    }

    public static bool IsSeconds(BuilderStatDefinition? def) =>
        def?.Id is Spells.SpellTiming.CastTimeGoal or Spells.SpellTiming.RecastGoal or Engine.EngineStatNames.TimeToTp;

    /// <summary>The catalogue's display name, or the id for a stat it does not know.</summary>
    public static string DisplayName(string statId) => Definition(statId)?.DisplayName ?? statId;

    private static BuilderStatDefinition? Definition(string statId) =>
        BuilderStatCatalog.All.FirstOrDefault(s => string.Equals(s.Id, statId, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The slots, in <see cref="SlotOrder"/>, where the result's item differs (by name) from <paramref name="before"/>,
    /// skipping <paramref name="keptSlots"/> (locked or ignored slots, which the builder does not change).
    /// </summary>
    public static IReadOnlyList<BuilderSlotChange> ChangedSlots(IReadOnlyDictionary<string, GearItem?> before,
        BuilderResult result, IEnumerable<string> keptSlots) =>
        CompareSlots(before, result, keptSlots).Where(c => !string.Equals(c.Before, c.After, StringComparison.Ordinal)).ToList();

    /// <summary>
    /// The slots, in <see cref="SlotOrder"/>, where the result kept the item already equipped, skipping empty slots
    /// and <paramref name="keptSlots"/>; these are the run's other picks the user can still ignore.
    /// </summary>
    public static IReadOnlyList<BuilderSlotChange> UnchangedSlots(IReadOnlyDictionary<string, GearItem?> before,
        BuilderResult result, IEnumerable<string> keptSlots) =>
        CompareSlots(before, result, keptSlots)
            .Where(c => c.After != null && string.Equals(c.Before, c.After, StringComparison.Ordinal)).ToList();

    private static IEnumerable<BuilderSlotChange> CompareSlots(IReadOnlyDictionary<string, GearItem?> before,
        BuilderResult result, IEnumerable<string> keptSlots)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(result);
        var kept = new HashSet<string>(keptSlots, StringComparer.OrdinalIgnoreCase);
        return SlotOrder.Where(slot => !kept.Contains(slot))
            .Select(slot => new BuilderSlotChange(slot, before.GetValueOrDefault(slot)?.Name, result.BestSet.GetValueOrDefault(slot)?.Name))
            .ToList();
    }

    /// <summary>The label for an exclusive reward the optimizer chose in no-character mode.</summary>
    public const string SuggestedReward = "Suggested reward";

    /// <summary>
    /// <see cref="SuggestedReward"/> when <paramref name="availability"/> suggests rewards (no character) and
    /// <paramref name="item"/> belongs to a reward group (<see cref="MissionCatalog.GroupOf"/>); otherwise null.
    /// </summary>
    public static string? SuggestedRewardLabel(GearItem? item, GearAvailability? availability) =>
        item != null && availability is { SuggestRewards: true } && MissionCatalog.GroupOf(item.Name) != null
            ? SuggestedReward
            : null;

    /// <summary>
    /// "Proven best" for a finished exact search; "Best found (stopped)" when the user stopped the search; otherwise
    /// "Best found" (a finished Hill Climb, or an exact search that ended unproven).
    /// </summary>
    public static string Outcome(BuilderResult result, bool stoppedByUser) =>
        result.ProvenOptimal ? "Proven best"
        : stoppedByUser || result.Stopped ? "Best found (stopped)"
        : "Best found";

    /// <summary>"850 ms" under a second, else "4.2 s".</summary>
    public static string Elapsed(long ms) => ms < 1000 ? $"{ms} ms" : $"{ms / 1000.0:0.0} s";
}
