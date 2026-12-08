namespace FFXIGearOptimizer.Core.GearSwap.Models;

public class GearSwapFile
{
    public string FilePath { get; set; } = string.Empty;
    public string CharacterName { get; set; } = string.Empty;
    public string Job { get; set; } = string.Empty;
    public List<GearSwapSet> Sets { get; set; } = new();
}

public class GearSwapSet
{
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public Dictionary<string, GearSwapSlotItem?> Slots { get; set; } = new();
    public bool IsPartial { get; set; }
    public Dictionary<string, int> StatTotals { get; set; } = new();
}

public class GearSwapSlotItem
{
    public string ItemName { get; set; } = string.Empty;
    public List<string> Augments { get; set; } = new();
    public bool FoundInDatabase { get; set; }
}
