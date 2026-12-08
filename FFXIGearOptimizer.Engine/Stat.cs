namespace FFXIGearOptimizer.Engine;

/// <summary>Every output of spec 01 §4 (list in §7).</summary>
public enum Stat
{
    // Attributes
    STR, DEX, VIT, AGI, INT, MND, CHR,
    // HP/MP
    HP, MP, HPPercent, MPPercent,
    // Accuracy and attack
    Accuracy, AccuracyOffHand, RangedAccuracy, Attack, AttackOffHand, RangedAttack,
    // Defense and magic
    Evasion, Defense, MagicAttackBonus, MagicAccuracy, MagicEvasion, MagicDefenseBonus, MagicDamage,
    // Haste and delay
    GearHaste, MagicHaste, JobAbilityHaste, HasteTotal, DualWield, DelayMain, DelayOffHand, DelayRanged, DelayReduction,
    // TP and multi-attack
    StoreTP, DoubleAttack, TripleAttack, QuadAttack, TPBonus,
    // Crits, WSD, PDL
    CritRate, CritRateOffHand, CritDamage, WeaponSkillDamage, PDL, DamageLimitTrait,
    // Damage taken
    DamageTaken, PhysicalDamageTaken, MagicDamageTaken, BreathDamageTaken,
    // Other combat and magic
    SubtleBlow, SubtleBlowII, SubtleBlowTotal, Enmity, FastCast, SkillchainBonus, MagicBurstDamage,
    // Hand skills
    MainHandSkill, OffHandSkill, RangedSkill,
    // Combat skills
    HandToHandSkill, DaggerSkill, SwordSkill, GreatSwordSkill, AxeSkill, GreatAxeSkill, ScytheSkill, PolearmSkill,
    KatanaSkill, GreatKatanaSkill, ClubSkill, StaffSkill, ArcherySkill, MarksmanshipSkill, ThrowingSkill,
    ShieldSkill, ParryingSkill, EvasionSkill, GuardSkill,
    // Magic skills
    DivineMagicSkill, HealingMagicSkill, EnhancingMagicSkill, EnfeeblingMagicSkill, ElementalMagicSkill, DarkMagicSkill,
    SummoningMagicSkill, NinjutsuSkill, SingingSkill, StringInstrumentSkill, WindInstrumentSkill, BlueMagicSkill,
    GeomancySkill, HandbellSkill, MagicAccuracySkill,
    // Pass-through
    WeaponSkillAccuracy, Zanshin, Daken, KickAttacks, Counter, ConserveMP, ConserveTP, DoubleShot, TripleShot, TrueShot,
    Snapshot, RapidShot, Barrage, Recycle, Regain, Refresh, Regen, FollowUpAttack, DoubleDamage, DoubleAttackDamage,
    TripleAttackDamage, OA2, OA3, OA4, OA5, OA6, OA7, OA8, Fencer, CurePotency, CurePotencyII, SpellInterruptionRate,
    // Added by spec 06 §2.4 (appended so existing ordinals do not move)
    MartialArts, KickAttacksDamage,
    // Added by spec 01 errata E15–E17 (spells only; appended so existing ordinals do not move)
    ElementalMagicAccuracyMerit, NinjutsuMagicAccuracyMerit, NinjutsuMagicAttack, NinjutsuMagicDamageJp,
}

/// <summary>A computed stat sheet. Allocated once per <see cref="StatCalculator.Compute(CharacterBuild, GearSet, Buffs.BuffSelection)"/>.</summary>
public sealed class PlayerStats
{
    internal static readonly int Count = Enum.GetValues<Stat>().Length;

    // [0, Count): final values; [Count, 2*Count): values before each stat's own cap.
    private readonly double[] _values;

    internal PlayerStats(double[] values) => _values = values;

    /// <summary>The final (capped) value.</summary>
    public double this[Stat stat] => _values[(int)stat];

    /// <summary>The value before this stat's own cap; equal to <see cref="this[Stat]"/> for a stat with no cap.</summary>
    public double Uncapped(Stat stat) => _values[Count + (int)stat];
}
