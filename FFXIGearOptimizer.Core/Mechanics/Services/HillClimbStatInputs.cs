using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Spells;
using FFXIGearOptimizer.Engine;

namespace FFXIGearOptimizer.Core.Mechanics.Services;

/// <summary>Which way a raw gear stat must move for the hill-climb stat it feeds to go up.</summary>
internal enum InputDirection { Higher, Lower }

/// <summary>
/// For each hill-climb goal (its engine translation, <see cref="EngineStatNames"/>), the raw item keys that can change it in the
/// engine's stat sheet (spec 01 §4). Candidate narrowing drops an item only when another is at least as good on every listed
/// input, so a missing input would make narrowing unsafe; <c>HillClimbStatInputsDataTests</c> checks the table against the
/// engine on every real item. Items whose effect is not a sum of their raw keys (item effects, set pieces) are never dropped
/// (<see cref="HillClimb.IHillClimbRunStats.AlwaysKeep"/>).
/// </summary>
internal static class HillClimbStatInputs
{
    private const InputDirection Higher = InputDirection.Higher;
    private const InputDirection Lower = InputDirection.Lower;

    /// <summary>Skills a main weapon can use: the main hand's skill feeds Accuracy and Attack.</summary>
    private static readonly string[] MeleeSkills =
    [
        "Hand-to-Hand Skill", "Dagger Skill", "Sword Skill", "Great Sword Skill", "Axe Skill", "Great Axe Skill",
        "Scythe Skill", "Polearm Skill", "Katana Skill", "Great Katana Skill", "Club Skill", "Staff Skill",
    ];

    /// <summary>Skills a ranged weapon or ammo can use: the ranged slot's skill feeds Ranged Accuracy and Ranged Attack.</summary>
    private static readonly string[] RangedSkills = ["Archery Skill", "Marksmanship Skill", "Throwing Skill"];

    private static IReadOnlyList<(string, InputDirection)> Self(string key) => [(key, Higher)];

    /// <summary>
    /// Whether a ranged or ammo item is a weapon of its own (a shuriken, a throwing weapon) or needs its partner (an arrow) is not in
    /// its numbers, so ranged accuracy and attack compare only items of equal Delay (listed both ways: it must be equal).
    /// </summary>
    private static IReadOnlyList<(string, InputDirection)> WithRangedSkills(params (string, InputDirection)[] inputs) =>
        [.. inputs, .. RangedSkills.Select(s => (s, Higher)), ("Delay", Higher), ("Delay", Lower)];

    private static IReadOnlyList<(string, InputDirection)> WithMeleeSkills(params (string, InputDirection)[] inputs) =>
        [.. inputs, .. MeleeSkills.Select(s => (s, Higher))];

    /// <summary>
    /// Engine stat → raw item keys and the direction a higher goal needs them in. Damage taken is negative; its goals read it
    /// negated (the reduction), so a more negative raw key raises the goal.
    /// </summary>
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

    /// <summary>
    /// The selected spell's seconds (SpellTiming): more Fast Cast, and more negative casting-time gear, shorten it. Every
    /// spell's keys are listed (a superset), so an item is never dropped for a key the spell does not read.
    /// </summary>
    private static readonly IReadOnlyList<(string, InputDirection)> CastTime =
        [("Fast Cast", Lower), .. SpellTiming.AllCastTimeKeys.Select(k => (k, Higher))];

    /// <summary>As <see cref="CastTime"/>; recast also falls with gear and magic haste.</summary>
    private static readonly IReadOnlyList<(string, InputDirection)> Recast =
        [("Fast Cast", Lower), ("Gear Haste", Lower), ("Magic Haste", Lower), .. SpellTiming.AllRecastKeys.Select(k => (k, Higher))];

    /// <summary>
    /// Time to TP falls as any raw stat rises, except Dual Wield and Martial Arts (a shorter round but less TP per hit) and
    /// Delay, which must be equal.
    /// </summary>
    private static readonly IReadOnlyList<(string, InputDirection)> TimeToTp =
    [
        (NarrowingInput.AllStats, Lower),
        ("Dual Wield", Higher), ("Dual Wield", Lower),
        ("Martial Arts", Higher), ("Martial Arts", Lower),
        ("Delay", Higher), ("Delay", Lower),
    ];

    /// <summary>The engine stats the table covers.</summary>
    public static IEnumerable<Stat> KnownStats => ByStat.Keys;

    /// <summary>The inputs of one engine stat (as its goal reads it: damage taken negated), or null when the table does not cover it.</summary>
    public static IReadOnlyList<(string RawStat, InputDirection WhenHigherIsWanted)>? InputsFor(Stat stat) => ByStat.GetValueOrDefault(stat);

    /// <summary>How narrowing treats one goal.</summary>
    internal enum GoalInputs
    {
        /// <summary>The goal reads the listed raw keys.</summary>
        Listed,
        /// <summary>
        /// The goal moves one way with any raw stat: compare every numeric key. Weapon skill and spell damage give no inputs (every
        /// key raises the goal); Time to TP gives <see cref="NarrowingInput.AllStats"/> with its direction and its two-way keys.
        /// </summary>
        AllStats,
        /// <summary>The goal is skipped by the fitness; it adds no input.</summary>
        None,
        /// <summary>The table does not cover the goal: narrow nothing.</summary>
        Unknown,
    }

    /// <summary>
    /// How narrowing treats <paramref name="goal"/>, and its inputs when <see cref="GoalInputs.Listed"/> (or
    /// <see cref="GoalInputs.AllStats"/> with keys of their own). Damage taken is listed as its negated goal; any other sign has
    /// no proven direction, so it is <see cref="GoalInputs.Unknown"/>.
    /// </summary>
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
