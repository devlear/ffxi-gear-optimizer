namespace FFXIGearOptimizer.Core.PlayerConfig;

public sealed record GearFilter(List<string>? Excluded, List<string>? Included);

public static class GearExclusions
{
    public static ICollection<string> IgnoredFor(Character? character, OptimizerState state) =>
        character != null ? character.IgnoredItems : state.SessionIgnoredItems;

    public static GearFilter Build(Character? character, bool useInventoryFilter, IReadOnlySet<GearOwnershipStatus> statuses,
        IEnumerable<string> ignored)
    {
        var excluded = ignored.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var included = useInventoryFilter && character != null
            ? character.GearOwnership
                .Where(o => statuses.Contains(o.Status))
                .Select(o => o.ItemName)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList()
            : null;
        return new GearFilter(excluded.Count > 0 ? excluded : null, included);
    }
}
