using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;
using FFXIGearOptimizer.Core.Spells;

namespace FFXIGearOptimizer.UI.Shared.Services;

public sealed class DamageEstimates
{
    public const string WsDamageGoal = "WS Damage";

    public WsCalculationResult? Ws { get; private set; }

    public SpellCalculationResult? Spell { get; private set; }

    public event Action? Changed;

    public void SetWs(WsCalculationResult? result)
    {
        Ws = result;
        Changed?.Invoke();
    }

    public void SetSpell(SpellCalculationResult? result)
    {
        Spell = result;
        Changed?.Invoke();
    }

    public static bool GoalApplies(string goal, string? weaponSkill, string? spell)
    {
        if (string.Equals(goal, WsDamageGoal, StringComparison.OrdinalIgnoreCase)) return !string.IsNullOrEmpty(weaponSkill);
        if (string.Equals(goal, HillClimbEvaluatorCore.SpellDamage, StringComparison.OrdinalIgnoreCase)
            || string.Equals(goal, SpellTiming.CastTimeGoal, StringComparison.OrdinalIgnoreCase)
            || string.Equals(goal, SpellTiming.RecastGoal, StringComparison.OrdinalIgnoreCase))
            return !string.IsNullOrEmpty(spell);
        return true;
    }

    public static string Describe(CalculationStatus? status, double damage, bool hasEnemy)
    {
        if (!hasEnemy) return "no enemy";
        if (status is null) return "–";
        return status == CalculationStatus.Ok ? damage.ToString("N0") : "no figure";
    }
}
