using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Engine;

namespace FFXIGearOptimizer.Core.Mechanics.Interfaces;

/// <summary>
/// The target's debuff totals (engine spec 03): the target's own debuffs (<see cref="DebuffState"/>) and the party's Geomancy
/// debuffs (Frailty, Torpor, Malaise, Languor in <see cref="BuffState"/>), as the engine applies them.
/// </summary>
public interface IDebuffService
{
    /// <summary>Total defense down as a fraction (0.23 = 23%), before the engine floors the enemy's defense.</summary>
    double GetTotalDefenseReduction(DebuffState debuffs, BuffState? playerBuffs = null);

    /// <summary>Total evasion down in points.</summary>
    double GetTotalEvasionReduction(DebuffState debuffs, BuffState? playerBuffs = null);

    /// <summary>Total magic defense bonus down in points.</summary>
    double GetTotalMagicDefenseReduction(DebuffState debuffs, BuffState? playerBuffs = null);

    /// <summary>Total magic evasion down in points.</summary>
    double GetTotalMagicEvasionReduction(DebuffState debuffs, BuffState? playerBuffs = null);

    /// <summary>The picks the engine cannot apply as chosen (e.g. Dia IV, Light Shot without Dia), to show beside the totals.</summary>
    IReadOnlyList<EngineWarning> GetWarnings(DebuffState debuffs, BuffState? playerBuffs = null);
}
