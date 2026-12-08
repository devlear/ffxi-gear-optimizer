// FFXIGearOptimizer.Core/GearSets/Model/GearPieceDefinition.cs
namespace FFXIGearOptimizer.Core.GearSets;

public class GearPieceDefinition
{
    // Slot key matches the keys used in OptimizationService.AllSlots: "head", "body", "hands", "legs", "feet", etc.
    public string Slot { get; set; } = "";
    // Exact item names from the gear database, lowest tier first
    public List<string> Variants { get; set; } = new();
}
