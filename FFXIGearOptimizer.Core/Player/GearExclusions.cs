using FFXIGearOptimizer.Core.GearSets;

namespace FFXIGearOptimizer.Core.PlayerConfig;

public static class GearExclusions
{
    public static ICollection<string> IgnoredFor(Character? character, OptimizerState state) =>
        character != null ? character.IgnoredItems : state.SessionIgnoredItems;

    public static List<string>? Build(Character? character, bool useInventoryFilter, IReadOnlySet<GearOwnershipStatus> statuses,
        IEnumerable<GearSetDefinition> setDefinitions, IEnumerable<string> ignored)
    {
        var excluded = new HashSet<string>(ignored, StringComparer.OrdinalIgnoreCase);

        if (useInventoryFilter && character != null)
        {
            var available = character.GearOwnership
                .Where(o => statuses.Contains(o.Status))
                .Select(o => o.ItemName)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var variant in setDefinitions.SelectMany(s => s.Pieces).SelectMany(p => p.Variants))
                if (!available.Contains(variant)) excluded.Add(variant);
        }

        return excluded.Count > 0 ? excluded.ToList() : null;
    }
}
