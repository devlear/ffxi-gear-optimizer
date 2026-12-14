using FFXIGearOptimizer.Core.Engine;

namespace FFXIGearOptimizer.Core.Builder;

public static class EngineGoalLine
{
    private static readonly string[] EngineGoalIds =
    [
        EngineStatNames.WsDamage,
        EngineStatNames.SpellDamage,
        EngineStatNames.TimeToTp,
    ];

    public static string? Describe(
        IEnumerable<string> activeGoalIds, string? weaponSkill, int tp, string? spell, bool magicBurst, string? targetName)
    {
        var goal = activeGoalIds.FirstOrDefault(id => EngineGoalIds.Contains(id));
        if (goal is null)
            return null;

        var target = $"Target: {OrNone(targetName)}";
        var uses = goal switch
        {
            EngineStatNames.WsDamage => $"Weapon skill: {OrNone(weaponSkill)}, TP {tp}, {target}",
            EngineStatNames.SpellDamage => $"Spell: {OrNone(spell)}, {(magicBurst ? "Magic Burst, " : "")}{target}",
            _ => $"TP {tp}, {target}",
        };
        return $"Engine goal: {goal} (uses {uses})";
    }

    private static string OrNone(string? value) => string.IsNullOrWhiteSpace(value) ? "none" : value;
}
