namespace FFXIGearOptimizer.Core.Gear.Custom;

/// <summary>A character's own augmented piece: a plain shipped base item plus the augment stats read from it.</summary>
public class CustomItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string BaseItem { get; set; } = string.Empty;
    public Dictionary<string, double> Augments { get; set; } = new();
    public List<string> Unread { get; set; } = new();
    public string? Source { get; set; }
}
