namespace FFXIGearOptimizer.Core.Builder;

/// <summary>
/// The WHM presets from spec §5.6. Every goal listed is active; "available but Off" stats are simply
/// omitted (the UI adds them when the user turns them on). Caps use the catalogue defaults.
/// SIRD, wherever a preset uses it, carries BaseAdjustment 25 (merits 5/5, in 256ths);
/// Magic Reduction starts at 0 (the UI suggests Shell V).
/// </summary>
public static class BuilderPresets
{
    public const double SirdMeritsBase = 25;

    public static IReadOnlyDictionary<string, IReadOnlyList<StatGoal>> All { get; } =
        new Dictionary<string, IReadOnlyList<StatGoal>>
        {
            ["WHM Cure"] = new List<StatGoal>
            {
                new("Cure Potency", StatGoalKind.AtLeast, 50),
                new("Physical Reduction", StatGoalKind.AtLeast, 50),
                new("Magic Reduction", StatGoalKind.AtLeast, 50, BaseAdjustment: 0),
                new("Cure Potency II", StatGoalKind.Maximize, Priority: 1),
                new("Healing Magic Skill", StatGoalKind.Maximize, Priority: 2),
                new("MND", StatGoalKind.Maximize, Priority: 3),
                new("Enmity", StatGoalKind.Minimize, Priority: 4),
            },
            ["WHM Idle"] = new List<StatGoal>
            {
                new("Physical Reduction", StatGoalKind.AtLeast, 50),
                new("Magic Reduction", StatGoalKind.AtLeast, 50, BaseAdjustment: 0),
                new("Magic Evasion", StatGoalKind.Maximize, Priority: 1),
                new("Refresh", StatGoalKind.Maximize, Priority: 2),
                new("Magic Defense Bonus", StatGoalKind.Maximize, Priority: 3),
                new("HP", StatGoalKind.Maximize, Priority: 4),
            },
            ["WHM Enhancing"] = new List<StatGoal>
            {
                new("Enhancing Magic Duration", StatGoalKind.Maximize, Priority: 1),
                new("Regen Potency", StatGoalKind.Maximize, Priority: 2),
                new("Regen Duration", StatGoalKind.Maximize, Priority: 3),
            },
        };
}
