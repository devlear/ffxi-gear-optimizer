using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Engine.Enemies;
using EngineEnemy = FFXIGearOptimizer.Engine.Enemies.Enemy;

namespace FFXIGearOptimizer.Core.Mechanics.Services;

/// <summary>
/// Debuff totals from the engine (spec 03): the debuffs are mapped (<see cref="EngineMapping.MapDebuffs"/>) and applied to a
/// reference target with <see cref="EnemyCalculator.Apply"/>, whose reported totals do not depend on the target's stats.
/// </summary>
public class DebuffService : IDebuffService
{
    // Any valid target: the engine reports each total unclamped, independent of the base stats.
    private static readonly EngineEnemy Reference = new("(reference)", 1, 1000, 1000, 100, 100, 100, 100, 100, 1000, 0, 0);

    private static EnemyStats Apply(DebuffState debuffs, BuffState? playerBuffs) =>
        EnemyCalculator.Apply(Reference, EngineMapping.MapDebuffs(debuffs, playerBuffs).Selection);

    public double GetTotalDefenseReduction(DebuffState debuffs, BuffState? playerBuffs = null) =>
        (double)Apply(debuffs, playerBuffs).DefenseDownTotal;

    public double GetTotalEvasionReduction(DebuffState debuffs, BuffState? playerBuffs = null) =>
        Apply(debuffs, playerBuffs).EvasionDownTotal;

    public double GetTotalMagicDefenseReduction(DebuffState debuffs, BuffState? playerBuffs = null) =>
        Apply(debuffs, playerBuffs).MagicDefenseDownTotal;

    public double GetTotalMagicEvasionReduction(DebuffState debuffs, BuffState? playerBuffs = null) =>
        Apply(debuffs, playerBuffs).MagicEvasionDownTotal;

    public IReadOnlyList<EngineWarning> GetWarnings(DebuffState debuffs, BuffState? playerBuffs = null) =>
        EngineMapping.MapDebuffs(debuffs, playerBuffs).Warnings;
}
