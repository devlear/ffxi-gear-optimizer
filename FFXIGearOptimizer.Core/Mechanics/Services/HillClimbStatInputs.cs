using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Spells;
using FFXIGearOptimizer.Engine;

namespace FFXIGearOptimizer.Core.Mechanics.Services;

internal enum InputDirection { Higher, Lower }

internal static class HillClimbStatInputs
{
    private const InputDirection Higher = InputDirection.Higher;
    private const InputDirection Lower = InputDirection.Lower;

    private static readonly string[] MeleeSkills =
    [
        "Hand-to-Hand Skill", "Dagger Skill", "Sword Skill", "Great Sword Skill", "Axe Skill", "Great Axe Skill",
        "Scythe Skill", "Polearm Skill", "Katana Skill", "Great Katana Skill", "Club Skill", "Staff Skill",
    ];

    private static readonly string[] RangedSkills = ["Archery Skill", "Marksmanship Skill", "Throwing Skill"];

    private static IReadOnlyList<(string, InputDirection)> Self(string key) => [(key, Higher)];

    private static IReadOnlyList<(string, InputDirection)> WithRangedSkills(params (string, InputDirection)[] inputs) =>
        [.. inputs, .. RangedSkills.Select(s => (s, Higher)), ("Delay", Higher), ("Delay", Lower)];

    private static IReadOnlyList<(string, InputDirection)> WithMeleeSkills(params (string, InputDirection)[] inputs) =>
        [.. inputs, .. MeleeSkills.Select(s => (s, Higher))];

    private static readonly Dictionary<Stat, IReadOnlyList<(string RawStat, InputDirection WhenHigherIsWanted)>> ByStat = new()
    {
        [Stat.STR] = Self("STR"),
        [Stat.DEX] = Self("DEX"),
        [Stat.VIT] = Self("VIT"),
        [Stat.AGI] = Self("AGI"),
        [Stat.INT] = Self("INT"),
        [Stat.MND] = Self("MND"),
        [Stat.CHR] = Self("CHR"),
        [Stat.HP] = [("HP", Higher), ("HP%", Higher)],
        [Stat.MP] = [("MP", Higher), ("MP%", Higher)],
        [Stat.GearHaste] = Self("Gear Haste"),
        [Stat.Evasion] = [("Evasion", Higher), ("AGI", Higher)],
        [Stat.Attack] = WithMeleeSkills(("Attack", Higher), ("STR", Higher)),
        [Stat.Accuracy] = WithMeleeSkills(("Accuracy", Higher), ("DEX", Higher)),
        [Stat.AttackOffHand] = WithMeleeSkills(("Attack", Higher), ("STR", Higher)),
        [Stat.AccuracyOffHand] = WithMeleeSkills(("Accuracy", Higher), ("DEX", Higher)),
        [Stat.RangedAttack] = WithRangedSkills(("Ranged Attack", Higher), ("STR", Higher)),
        [Stat.RangedAccuracy] = WithRangedSkills(("Ranged Accuracy", Higher), ("AGI", Higher)),
        [Stat.DoubleAttack] = Self("DA"),
        [Stat.TripleAttack] = Self("TA"),
        [Stat.QuadAttack] = Self("QA"),
        [Stat.CritDamage] = Self("Crit Damage"),
        [Stat.DualWield] = Self("Dual Wield"),
        [Stat.FollowUpAttack] = Self("FUA"),
        [Stat.MagicAccuracy] = Self("Magic Accuracy"),
        [Stat.MagicAttackBonus] = Self("Magic Attack"),
        [Stat.MagicDamage] = Self("Magic Damage"),
        [Stat.MagicEvasion] = Self("Magic Evasion"),
        [Stat.MagicDefenseBonus] = Self("Magic Defense"),
        [Stat.StoreTP] = Self("Store TP"),
        [Stat.WeaponSkillDamage] = Self("Weapon Skill Damage"),
        [Stat.PDL] = Self("PDL"),
        [Stat.CritRate] = [("Crit Rate", Higher), ("Fencer", Higher)],
        [Stat.SpellInterruptionRate] = Self("SIRD"),
        [Stat.FastCast] = Self("Fast Cast"),
        [Stat.ConserveMP] = Self("Conserve MP"),
        [Stat.DamageTaken] = [("DT", Lower)],
        [Stat.PhysicalDamageTaken] = [("PDT", Lower), ("DT", Lower), ("PDT2", Lower)],
        [Stat.MagicDamageTaken] = [("MDT", Lower), ("DT", Lower), ("MDT2", Lower)],
        [Stat.BreathDamageTaken] = [("BDT", Lower), ("DT", Lower)],
        [Stat.DivineMagicSkill] = Self("Divine Magic Skill"),
        [Stat.ElementalMagicSkill] = Self("Elemental Magic Skill"),
        [Stat.DarkMagicSkill] = Self("Dark Magic Skill"),
        [Stat.SummoningMagicSkill] = Self("Summoning Magic Skill"),
        [Stat.BlueMagicSkill] = Self("Blue Magic Skill"),
    };

    private static readonly IReadOnlyList<(string, InputDirection)> CastTime =
        [("Fast Cast", Lower), .. SpellTiming.AllCastTimeKeys.Select(k => (k, Higher))];

    private static readonly IReadOnlyList<(string, InputDirection)> Recast =
        [("Fast Cast", Lower), ("Gear Haste", Lower), ("Magic Haste", Lower), .. SpellTiming.AllRecastKeys.Select(k => (k, Higher))];

    private static readonly IReadOnlyList<(string, InputDirection)> TimeToTp =
    [
        (NarrowingInput.AllStats, Lower),
        ("Dual Wield", Higher), ("Dual Wield", Lower),
        ("Martial Arts", Higher), ("Martial Arts", Lower),
        ("Delay", Higher), ("Delay", Lower),
    ];

    public static IEnumerable<Stat> KnownStats => ByStat.Keys;

    public static IReadOnlyList<(string RawStat, InputDirection WhenHigherIsWanted)>? InputsFor(Stat stat) => ByStat.GetValueOrDefault(stat);

    internal enum GoalInputs
    {
        Listed,
        AllStats,
        None,
        Unknown,
    }

    public static GoalInputs InputsFor(EngineStatTranslation goal, out IReadOnlyList<(string RawStat, InputDirection WhenHigherIsWanted)>? inputs)
    {
        inputs = null;
        switch (goal.Source)
        {
            case EngineStatSource.Stat:
            case EngineStatSource.NegatedStat:
                inputs = ByStat.GetValueOrDefault(goal.Stat!.Value);
                if (inputs is not null && (goal.Source == EngineStatSource.NegatedStat) != IsDamageTaken(goal.Stat.Value)) inputs = null;
                return inputs is null ? GoalInputs.Unknown : GoalInputs.Listed;
            case EngineStatSource.GearTotal:
                inputs = Self(goal.GearKey!);
                return GoalInputs.Listed;
            case EngineStatSource.CastTime:
                inputs = CastTime;
                return GoalInputs.Listed;
            case EngineStatSource.Recast:
                inputs = Recast;
                return GoalInputs.Listed;
            case EngineStatSource.WeaponSkillDamage:
            case EngineStatSource.SpellDamage:
                return GoalInputs.AllStats;
            case EngineStatSource.TimeToTp:
                inputs = TimeToTp;
                return GoalInputs.AllStats;
            case EngineStatSource.NotAvailable:
                return GoalInputs.None;
            default:
                return GoalInputs.Unknown;
        }
    }

    internal static bool IsDamageTaken(Stat stat) =>
        stat is Stat.DamageTaken or Stat.PhysicalDamageTaken or Stat.MagicDamageTaken or Stat.BreathDamageTaken;
}
