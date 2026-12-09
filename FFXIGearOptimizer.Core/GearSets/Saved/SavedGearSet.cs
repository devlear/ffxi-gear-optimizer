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
}
