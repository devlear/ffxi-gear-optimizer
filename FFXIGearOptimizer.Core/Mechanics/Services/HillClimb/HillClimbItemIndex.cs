using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;

/// <summary>
/// The page side's lookup from an item to its index in a run's candidate list for one slot (<see cref="HillClimbRunContext.Candidates"/>),
/// by reference identity, so a batch message can name an item by index instead of carrying its JSON. Built once per run.
/// A duplicate keeps its first index; a null entry is the empty choice, never an index.
/// </summary>
public sealed class HillClimbItemIndex
{
    /// <summary>No lists: every item travels as full JSON.</summary>
    public static HillClimbItemIndex Empty { get; } = new(new Dictionary<string, Dictionary<GearItem, int>>());

    private readonly Dictionary<string, Dictionary<GearItem, int>> _bySlot;

    private HillClimbItemIndex(Dictionary<string, Dictionary<GearItem, int>> bySlot) => _bySlot = bySlot;

    public static HillClimbItemIndex For(HillClimbRunContext context)
    {
        var bySlot = new Dictionary<string, Dictionary<GearItem, int>>(context.Candidates.Count);
        foreach (var (slot, list) in context.Candidates)
        {
            var indices = new Dictionary<GearItem, int>(list.Count, ReferenceEqualityComparer.Instance);
            for (int i = 0; i < list.Count; i++)
                if (list[i] is { } item) indices.TryAdd(item, i);
            bySlot[slot] = indices;
        }
        return new HillClimbItemIndex(bySlot);
    }

    /// <summary>The first index of this very instance in <paramref name="slot"/>'s list; false when it is not in that list.</summary>
    public bool TryGetIndex(string slot, GearItem item, out int index)
    {
        index = -1;
        return _bySlot.TryGetValue(slot, out var indices) && indices.TryGetValue(item, out index);
    }
}
