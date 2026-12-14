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
    OptimizationTarget Target,
    double Weight = 1.0
);

public enum ConstraintOperator
{
    GreaterThanOrEqual,
    LessThanOrEqual,
    Equal
}

public record OptimizationConstraint(
    string Stat,
    ConstraintOperator Operator,
    double Value
);

public record OptimizationRequest(
    List<OptimizationObjective> Objectives,
    List<OptimizationConstraint> Constraints,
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
    IReadOnlyDictionary<string, double>? StatBase = null
);

public record OptimizationResult(
    Dictionary<string, GearItem?> BestSet,
    double FitnessScore,
    string Status
)
{
    public List<string> OptimizationLog { get; init; } = new();
    public Dictionary<string, GearItem?> BestGear => BestSet;

    public IReadOnlyList<EngineWarning> Warnings { get; init; } = [];
}
