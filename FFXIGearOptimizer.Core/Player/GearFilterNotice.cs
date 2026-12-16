using FFXIGearOptimizer.Core.GearSets;

namespace FFXIGearOptimizer.Core.PlayerConfig;

public static class GearFilterNotice
{
    private static readonly GearOwnershipStatus[] Order = [GearOwnershipStatus.Owned, GearOwnershipStatus.WorkingOn, GearOwnershipStatus.Wanted];

    public static string? NothingMarked(Character character, IReadOnlySet<GearOwnershipStatus> statuses)
    {
        if (Marked(character, statuses).Any()) return null;
        var names = string.Join(" or ", Order.Where(statuses.Contains).Select(Label));
        return $"No gear is marked {names} for {character.Name}. Mark items on the Gear tab, or turn off Limit gear to character's inventory.";
    }

    public static string? OnlySetPieces(Character character, IReadOnlySet<GearOwnershipStatus> statuses, IEnumerable<GearSetDefinition> sets)
    {
        var marked = Marked(character, statuses).ToList();
        if (marked.Count == 0) return null;
        var variants = sets.SelectMany(s => s.Pieces).SelectMany(p => p.Variants).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return marked.All(variants.Contains)
            ? $"Only set pieces are marked for {character.Name}. The inventory filter now covers every slot, so mark your other gear on the Gear tab."
            : null;
    }

    private static IEnumerable<string> Marked(Character character, IReadOnlySet<GearOwnershipStatus> statuses) =>
        character.GearOwnership.Where(o => statuses.Contains(o.Status)).Select(o => o.ItemName);

    private static string Label(GearOwnershipStatus status) => status switch
    {
        GearOwnershipStatus.WorkingOn => "Working On",
        _ => status.ToString()
    };
}
