using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Missions;
using FFXIGearOptimizer.Core.Models;
using System.Collections.Generic;
using System.Linq;

namespace FFXIGearOptimizer.Core.Mechanics.Models;

public enum OptimizationTarget
{
    Maximize,
    Minimize
}

public record OptimizationObjective(
    string Stat,
    OptimizationTarget Target
);

public record OptimizationRequest(
    List<OptimizationObjective> Objectives,
    List<string> LockedSlots,
    string MainJob,
    string SubJob,
    int MainJobLevel,
    int MasterLevel,
    int JobPoints,
    Dictionary<string, GearItem?> CurrentGear,
    string? SelectedWeaponSkill = null,
    int SelectedTpLevel = 1000,
    string? SelectedEnemyId = null,
    List<string>? ExcludedItemNames = null,
    string? SelectedSpell = null,
    bool MagicBurst = false,
    GearAvailability? Availability = null,
    BuildInputs? Build = null,
    List<StatGoal>? Goals = null,
    IReadOnlyDictionary<string, double>? StatBase = null,
    List<string>? IncludedItemNames = null,
    List<CustomGearEntry>? CustomItems = null,
    bool FindAlternatives = false
);

/// <summary>A character's custom item as a run candidate: <paramref name="Slot"/> is the gear slot key of its base item.</summary>
public record CustomGearEntry(GearItem Item, string BaseItem, string Slot)
{
    public static IReadOnlyList<(GearItem Item, string BaseItem)> ForEngine(IEnumerable<CustomGearEntry>? entries) =>
        entries?.Select(e => (e.Item, e.BaseItem)).ToList() ?? [];

    public bool Fits(string slot) => Group(Slot) == Group(slot) || (slot == "sub" && Group(Slot) == "main");

    private static string Group(string slot) => slot.ToLowerInvariant() switch
    {
        "ring1" or "ring2" or "ring" => "ring",
        "ear1" or "ear2" or "ear" => "ear",
        var s => s,
    };
}
