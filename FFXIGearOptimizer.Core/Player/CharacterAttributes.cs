namespace FFXIGearOptimizer.Core.PlayerConfig;

public record CharacterAttributes
{
    public int STR { get; init; }
    public int DEX { get; init; }
    public int VIT { get; init; }
    public int AGI { get; init; }
    public int INT { get; init; }
    public int MND { get; init; }
    public int CHR { get; init; }
    public int MaxHP { get; init; }
    public int MaxMP { get; init; }

    // Combat Stats
    public int Attack { get; init; }
    public int Accuracy { get; init; }
    public int RangedAttack { get; init; }
    public int RangedAccuracy { get; init; }
    public int MagicAttack { get; init; }
    public int MagicAccuracy { get; init; }

    // Defensive Stats
    public int Defense { get; init; }
    public int Evasion { get; init; }
    public int MagicEvasion { get; init; }
    public int MagicDefense { get; init; }
    public int PDT { get; init; }
    public int MDT { get; init; }
    public int DT { get; init; }
    public int SIRD { get; init; }

    // Advanced Stats
    public int Haste { get; init; }
    public int GearHaste { get; init; }
    public int MagicHaste { get; init; }
    public int JaHaste { get; init; }
    public double DelayReduction { get; init; }
    public int DualWield { get; init; }
    public int MartialArts { get; init; }
    public int StoreTP { get; init; }
    public int DoubleAttack { get; init; }
    public int TripleAttack { get; init; }
    public int QuadrupleAttack { get; init; }
    public int Daken { get; init; }
    public int Zanshin { get; init; }
    public int KickAttacks { get; init; }
    public int DoubleShot { get; init; }
    public int TripleShot { get; init; }
    public int QuadShot { get; init; }
    public int CriticalHitRate { get; init; }
    public int CriticalHitDamage { get; init; }
    public int PDL { get; init; }
    public int PDLTrait { get; init; }
    public int WeaponSkillDamage { get; init; }
    public int SkillchainBonus { get; init; }
    public int MagicDamage { get; init; }
    public int MagicBurstDamage { get; init; }
    public int MagicBurstDamage2 { get; init; }
    public int MagicBurstDamageTrait { get; init; }
    public int SubtleBlow { get; init; }
    public int SubtleBlow2 { get; init; }
    public int TPBonus { get; init; }
    public int Regain { get; init; }

    // Magic Skills
    public int EnhancingMagicSkill { get; init; }
    public int ElementalMagicSkill { get; init; }
    public int DarkMagicSkill { get; init; }
    public int DivineMagicSkill { get; init; }
    public int EnfeeblingMagicSkill { get; init; }
    public int EnhancingMagicDuration { get; init; }
}
