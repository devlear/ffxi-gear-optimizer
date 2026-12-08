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
    List<string>? ExcludedItemNames = null,   // null or empty = no filter applied
    string? SelectedSpell = null,             // the spell the "Spell Damage" objective casts (spells.json name)
    bool MagicBurst = false,                  // whether that spell is cast as a magic burst
    GearAvailability? Availability = null,    // the gear the character can have; null = no filter (tests, legacy).
                                              // Locked slots are not filtered; unlocked seed items it disallows are dropped.
    BuildInputs? Build = null                 // the character the engine computes (merits, levels, job points); null = the
                                              // request's levels and job points with capped merits (BuildInputs.From(request)).
);

public record OptimizationResult(
    Dictionary<string, GearItem?> BestSet,
    double FitnessScore,
    string Status
)
{
    public List<string> OptimizationLog { get; init; } = new();
    public Dictionary<string, GearItem?> BestGear => BestSet;

    /// <summary>
    /// What the run could not compute as asked (a skipped goal, an unknown item, a weapon skill or spell with no figure, a buff
    /// the engine does not take), for the page to show.
    /// </summary>
    public IReadOnlyList<EngineWarning> Warnings { get; init; } = [];
}
