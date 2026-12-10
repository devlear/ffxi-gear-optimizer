using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Builder;

/// <summary>When the UI may replace the user's equipped gear with a builder result without asking.</summary>
public static class BuilderResultApply
{
    /// <summary>
    /// True only for a proven-optimal result or a Hill Climb that finished, that equips at least one item in a slot the
    /// request did not lock. A stopped search or an all-empty set is shown, and applied only on the user's request.
    /// </summary>
    public static bool ShouldAutoApply(BuilderResult result, IReadOnlyDictionary<string, GearItem?> lockedGear)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(lockedGear);
        return (result.ProvenOptimal || result.Search == BuilderSearch.HillClimb && !result.Stopped)
            && result.BestSet.Any(kv => kv.Value != null && !lockedGear.ContainsKey(kv.Key));
    }
}
