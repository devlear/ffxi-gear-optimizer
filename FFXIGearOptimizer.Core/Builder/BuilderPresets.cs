namespace FFXIGearOptimizer.Core.Builder;

public static class BuilderPresets
{
    public const double SirdMeritsBase = 25;

    public static IReadOnlyDictionary<string, IReadOnlyList<StatGoal>> All { get; } =
        new Dictionary<string, IReadOnlyList<StatGoal>>
        {
            ["Tanky"] = new List<StatGoal>
            {
                new("Physical Reduction", StatGoalKind.AtLeast, 50),
                new("Magic Reduction", StatGoalKind.AtLeast, 50),
                new("HP", StatGoalKind.Maximize, Priority: 1),
            },
            ["TP"] = new List<StatGoal>
            {
                new("Time to TP", StatGoalKind.Minimize, Priority: 1),
            },
            ["WS Damage"] = new List<StatGoal>
            {
                new("WS Damage", StatGoalKind.Maximize, Priority: 1),
            },
            ["Nuke"] = new List<StatGoal>
            {
                new("Spell Damage", StatGoalKind.Maximize, Priority: 1),
            },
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

    public static bool TurnsOnMagicBurst(string presetName) => presetName == "Nuke";
}
