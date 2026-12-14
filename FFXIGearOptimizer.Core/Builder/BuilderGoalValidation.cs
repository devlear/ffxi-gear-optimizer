using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Spells.Models;

namespace FFXIGearOptimizer.Core.Builder;

public static class BuilderGoalValidation
{
    public const string NoGoals = "Turn on at least one stat goal (or apply a preset) before building.";

    public const string TwoEngineGoals = "Only one of WS Damage, Spell Damage and Time to TP can be a goal in one run.";

    public static bool DealsDamage(Spell? spell) => spell is { Type: not SpellType.Other };

    public static string? Check(IEnumerable<string> activeStatIds, bool hasSpell, bool hasWeaponSkill = true, bool hasTarget = true,
        bool spellDealsDamage = true)
    {
        ArgumentNullException.ThrowIfNull(activeStatIds);
        var ids = activeStatIds.ToList();
        if (ids.Count == 0) return NoGoals;

        var wantsWs = ids.Contains(EngineStatNames.WsDamage, StringComparer.OrdinalIgnoreCase);
        var wantsSpell = ids.Contains(EngineStatNames.SpellDamage, StringComparer.OrdinalIgnoreCase);
        var wantsTime = ids.Contains(EngineStatNames.TimeToTp, StringComparer.OrdinalIgnoreCase);
        if ((wantsWs ? 1 : 0) + (wantsSpell ? 1 : 0) + (wantsTime ? 1 : 0) > 1) return TwoEngineGoals;
        if (wantsTime && !hasTarget)
            return $"{EngineStatNames.TimeToTp} needs a target selected in the Command Center.";
        if (wantsWs && !(hasWeaponSkill && hasTarget))
            return $"{EngineStatNames.WsDamage} needs a weapon skill and a target selected in the Command Center.";
        if (wantsSpell && !(hasSpell && spellDealsDamage && hasTarget))
            return $"{EngineStatNames.SpellDamage} needs a spell and a target selected in the Command Center.";
        if (hasSpell) return null;

        var needSpell = ids
            .Select(id => BuilderStatCatalog.All.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase)))
            .Where(s => s?.Derived?.NeedsSpell == true)
            .Select(s => s!.DisplayName)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        return needSpell.Count switch
        {
            0 => null,
            1 => $"{needSpell[0]} needs a spell selected in the Command Center.",
            _ => $"{string.Join(", ", needSpell[..^1])} and {needSpell[^1]} need a spell selected in the Command Center.",
        };
    }
}
