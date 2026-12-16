namespace FFXIGearOptimizer.Core.GearSets.Saved;

public class SavedGearSet
{
    public string Name { get; set; } = "";
    public string MainJob { get; set; } = "";
    public string SubJob { get; set; } = "";
    public Guid? CharacterId { get; set; }
    public DateTimeOffset SavedAt { get; set; }
    public Dictionary<string, string?> Slots { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public bool BelongsTo(Guid? characterId, string mainJob) =>
        CharacterId == characterId && string.Equals(MainJob, mainJob, StringComparison.OrdinalIgnoreCase);

    public bool SameSetAs(SavedGearSet other) =>
        other.BelongsTo(CharacterId, MainJob) && string.Equals(Name, other.Name, StringComparison.OrdinalIgnoreCase);

    public static int RenameItem(IEnumerable<SavedGearSet> sets, string from, string to)
    {
        var changed = 0;
        foreach (var set in sets)
            foreach (var slot in set.Slots.Where(s => string.Equals(s.Value, from, StringComparison.OrdinalIgnoreCase)).Select(s => s.Key).ToList())
            {
                set.Slots[slot] = to;
                changed++;
            }
        return changed;
    }

    public static int CountUses(IEnumerable<SavedGearSet> sets, string name) =>
        sets.Sum(set => set.Slots.Count(s => string.Equals(s.Value, name, StringComparison.OrdinalIgnoreCase)));
}
