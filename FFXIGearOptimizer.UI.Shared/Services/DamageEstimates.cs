using FFXIGearOptimizer.Core.Engine;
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

    public static IReadOnlyList<string> PickRows(string? weaponSkill, string? spell, bool spellDealsDamage)
    {
        var rows = new List<string>();
        if (!string.IsNullOrEmpty(weaponSkill)) rows.Add(WsDamageGoal);
        if (!string.IsNullOrEmpty(spell))
        {
            if (spellDealsDamage) rows.Add(EngineStatNames.SpellDamage);
            rows.Add(SpellTiming.CastTimeGoal);
            rows.Add(SpellTiming.RecastGoal);
        }
        return rows;
    }

    public static string Describe(CalculationStatus? status, double damage, bool hasEnemy)
    {
        if (!hasEnemy) return "no enemy";
        if (status is null) return "–";
        return status == CalculationStatus.Ok ? damage.ToString("N0") : "no figure";
    }
}
