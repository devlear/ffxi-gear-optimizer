using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Missions;
using FFXIGearOptimizer.Core.Models;
using System.Collections.Generic;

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
    List<string>? IncludedItemNames = null
);
