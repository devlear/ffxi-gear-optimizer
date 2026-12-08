// FFXIGearOptimizer.Core/GearSets/Model/GearSetDefinition.cs
namespace FFXIGearOptimizer.Core.GearSets;

public class GearSetDefinition
{
    public string SetName { get; set; } = "";
    public List<GearPieceDefinition> Pieces { get; set; } = new();
}
