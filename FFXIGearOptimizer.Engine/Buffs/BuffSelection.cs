namespace FFXIGearOptimizer.Engine.Buffs;

/// <summary>
/// The buffs a player has (spec 02 §2, §7). Every field is optional; nothing is defaulted from the job.
/// Validation (§2.8) happens in <see cref="BuffResolver.Resolve"/>, which throws <see cref="ArgumentException"/>.
/// </summary>
public sealed class BuffSelection
{
    private readonly IReadOnlyList<SongBuff> _songs = [];
    private readonly IReadOnlyList<RollBuff> _rolls = [];
    private readonly IReadOnlyList<GeoBuff> _geomancy = [];
    private readonly IReadOnlyList<JobAbilityBuff> _jobAbilities = [];

    /// <summary>No buffs: <see cref="StatCalculator.Compute(CharacterBuild, GearSet, BuffSelection)"/> gives the buff-free sheet.</summary>
    public static BuffSelection None { get; } = new();

    public IReadOnlyList<SongBuff> Songs { get => _songs; init => _songs = value ?? []; }
    public IReadOnlyList<RollBuff> Rolls { get => _rolls; init => _rolls = value ?? []; }
    public IReadOnlyList<GeoBuff> Geomancy { get => _geomancy; init => _geomancy = value ?? []; }
    public HasteSpell Haste { get; init; }
    public StatBoost? Boost { get; init; }
    public StatBoost? Gain { get; init; }
    public StormBuff? Storm { get; init; }

    /// <summary>The food's BG Wiki page title, e.g. "Grape Daifuku"; looked up in buffs.json → foods.</summary>
    public string? Food { get; init; }

    public IReadOnlyList<JobAbilityBuff> JobAbilities { get => _jobAbilities; init => _jobAbilities = value ?? []; }

    internal bool IsEmpty =>
        _songs.Count == 0 && _rolls.Count == 0 && _geomancy.Count == 0 && _jobAbilities.Count == 0
        && Haste == HasteSpell.None && Boost is null && Gain is null && Storm is null && Food is null;
}

/// <summary>One song on the player (§2.1).</summary>
public sealed record SongBuff(SongId Song, int SongBonus = 0, SongEnhancer Enhancer = SongEnhancer.None,
                              int MeritLevels = 5, int JobPointLevels = 20);

/// <summary>One Phantom Roll on the player (§2.2).</summary>
public sealed record RollBuff(RollId Roll, int Number, bool Busted = false, int RollBonus = 0,
                              bool CrookedCards = false, bool JobBonus = false, int CorsairLevel = 99);

/// <summary>One Geomancy effect on the player (§2.3).</summary>
public sealed record GeoBuff(GeoSpell Spell, GeoSource Source, int GeomancyBonus = 0,
                             GeoEnhancer Enhancer = GeoEnhancer.None);

/// <summary>Boost-X or Gain-X (§2.4); <c>Potency</c> 5..25.</summary>
public sealed record StatBoost(BaseStat Stat, int Potency = 25);

/// <summary>A Scholar storm (§2.5); <c>StormsurgeMerits</c> ∈ {0, 1, 4, 5}.</summary>
public sealed record StormBuff(Element Element, int StormsurgeMerits = 0);

/// <summary>One job ability effect (§2.7).</summary>
public sealed record JobAbilityBuff(JobAbility Ability, int Level = 99, int JobPointLevels = 20,
                                    int MeritLevels = 5, int Stacks = 0, int Potency = 0);

public enum SongEnhancer { None, Marcato, SoulVoice }
public enum GeoSource { Indi, Geo, EntrustedIndi }
public enum GeoEnhancer { None, Bolster, BlazeOfGlory, EclipticAttrition, BlazeAndEcliptic }
public enum HasteSpell { None, Haste, HasteII }
public enum BaseStat { STR, DEX, VIT, AGI, INT, MND, CHR }
public enum Element { Fire, Ice, Wind, Earth, Lightning, Water, Light, Dark }

/// <summary>The in-scope songs (§3.1). Member names equal the <c>id</c> fields in buffs.json.</summary>
public enum SongId
{
    ValorMinuet, ValorMinuetII, ValorMinuetIII, ValorMinuetIV, ValorMinuetV,
    AdvancingMarch, VictoryMarch, HonorMarch,
    SwordMadrigal, BladeMadrigal,
    HuntersPrelude, ArchersPrelude,
    KnightsMinne, KnightsMinneII, KnightsMinneIII, KnightsMinneIV, KnightsMinneV,
    SheepfoeMambo, DragonfoeMambo,
    SinewyEtude, DextrousEtude, VivaciousEtude, QuickEtude, LearnedEtude, SpiritedEtude, EnchantingEtude,
    HerculeanEtude, UncannyEtude, VitalEtude, SwiftEtude, SageEtude, LogicalEtude, BewitchingEtude,
    ArmysPaeon, ArmysPaeonII, ArmysPaeonIII, ArmysPaeonIV, ArmysPaeonV, ArmysPaeonVI,
    MagesBallad, MagesBalladII, MagesBalladIII,
    AriaOfPassion, // erratum B9
}

/// <summary>The 26 in-scope rolls (§3.2.2). Member names equal the <c>id</c> fields in buffs.json.</summary>
public enum RollId
{
    ChaosRoll, SamuraiRoll, FightersRoll, RoguesRoll, HuntersRoll, NinjaRoll, WizardsRoll,
    WarlocksRoll, MagussRoll, RuneistsRoll, GallantsRoll, MonksRoll, TacticiansRoll, AlliesRoll,
    CastersRoll, CoursersRoll, BlitzersRoll, ScholarsRoll, EvokersRoll, DancersRoll, HealersRoll,
    ChoralRoll, BeastRoll, DrachenRoll, PuppetRoll, CompanionsRoll,
}

/// <summary>The 18 player-side Geomancy effects (§3.3). Member names equal the <c>id</c> fields in buffs.json.</summary>
public enum GeoSpell
{
    Fury, Barrier, Haste, Precision, Acumen, Focus, Voidance, Attunement, Fend, Refresh, Regen,
    STR, DEX, VIT, AGI, INT, MND, CHR,
}

/// <summary>Job abilities (§3.7). <c>DesperateBlows</c> only carries <c>MeritLevels</c> for Last Resort's haste.</summary>
public enum JobAbility
{
    Berserk, Warcry, Aggressor, Defender, BloodRage, BrazenRush, MightyStrikes, LastResort,
    DesperateBlows, Souleater, DiabolicEye, Hasso, Focus, Dodge, Counterstance, Footwork,
    Impetus, Innin, Yonin, Composure, SaberDance, HasteSamba, Swordplay, VelocityShot, Sharpshot,
}

/// <summary>
/// Stats a buff can change (§7). <c>TripleAttack</c> and <c>Enmity</c> are additions: foods in buffs.json carry them
/// (Behemoth Steak "Triple Attack +1%", a flat rate; Dorado Sushi "Enmity +4", reported only: erratum B4).
/// </summary>
public enum BuffStat
{
    STR, DEX, VIT, AGI, INT, MND, CHR, HP, MP, HPPct, MPPct,
    AttackFlat, AttackPct, RangedAttackFlat, RangedAttackPct, AccuracyFlat, RangedAccuracyFlat,
    DefenseFlat, DefensePct, EvasionFlat, MagicAccuracy, MagicAttackBonus, MagicDefenseBonus,
    MagicEvasion, DoubleAttack, CriticalHitRate, StoreTP, SubtleBlow, FastCast, Snapshot,
    ConserveMP, Regain, Regen, Refresh, SkillchainBonus, SkillchainAccuracy, Counter,
    KickAttacks, CurePotencyReceivedPct, SpellInterruptionPct,
    PetAttackPct, PetRangedAttackPct, PetAccuracyFlat, PetRangedAccuracyFlat,
    PetMagicAccuracy, PetMagicAttackBonus, PetRegain, PetRegen,
    TripleAttack, Enmity,
    /// <summary>Physical Damage Limit, percent (erratum B9: Aria of Passion); added to spec 01 <c>PDL</c> like gear PDL.</summary>
    PDL,
}
