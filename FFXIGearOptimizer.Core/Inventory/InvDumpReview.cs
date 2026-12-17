using FFXIGearOptimizer.Core.Gear.Custom;
using FFXIGearOptimizer.Core.PlayerConfig;

namespace FFXIGearOptimizer.Core.Inventory;

/// <summary>What the InvDump review dialog hands back: the Owned names to drop and the new custom items to add.</summary>
public sealed record InvDumpReviewResult(IReadOnlyList<string> ToRemove, IReadOnlyList<CustomItem> NewCustom)
{
    public static InvDumpReviewResult From(InvDumpImportPlan plan, IReadOnlySet<string> remove, IReadOnlySet<Guid> keepCustom) =>
        new(plan.Missing.Where(remove.Contains).ToList(),
            plan.NewCustom.Select(n => n.Item).Where(i => keepCustom.Contains(i.Id)).ToList());
}

public static class InvDumpReview
{
    /// <summary>The "No longer in the file" names ticked at first: none for an equip-only file, else all but hand-made custom items.</summary>
    public static HashSet<string> InitialRemovals(IEnumerable<string> missing, Character character, bool equipOnly)
    {
        var ticked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (equipOnly) return ticked;
        var handMade = character.CustomItems.Where(c => c.Source == null).Select(c => c.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        ticked.UnionWith(missing.Where(n => !handMade.Contains(n)));
        return ticked;
    }
}
