using FFXIGearOptimizer.Core.Missions;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Gear;

public static class GearCandidates
{
    public static bool JobCanWear(GearItem item, string job) =>
        string.Equals(job, "All", StringComparison.OrdinalIgnoreCase)
        || item.Jobs.Any(j => string.Equals(j, "All", StringComparison.OrdinalIgnoreCase) || string.Equals(j, job, StringComparison.OrdinalIgnoreCase));

    public static bool IsWearable(GearItem item, string slot, string job) =>
        GearCompatibility.CanEquipIn(item, slot) && JobCanWear(item, job);

    public static HashSet<string>? Excluded(IReadOnlyCollection<string>? names) =>
        names is { Count: > 0 } ? new HashSet<string>(names, StringComparer.OrdinalIgnoreCase) : null;

    public static HashSet<string>? Included(IReadOnlyCollection<string>? names) =>
        names == null ? null : new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);

    public static List<GearItem> For(IEnumerable<GearItem?> items, string slot, string job, HashSet<string>? excluded, GearAvailability? availability,
        HashSet<string>? included = null) =>
        items.OfType<GearItem>()
            .Where(i => IsWearable(i, slot, job))
            .Where(i => excluded == null || !excluded.Contains(i.Name))
            .Where(i => included == null || included.Contains(i.Name))
            .Where(i => availability?.Allows(i) ?? true)
            .ToList();
}
