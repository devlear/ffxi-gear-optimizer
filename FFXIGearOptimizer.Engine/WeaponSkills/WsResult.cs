namespace FFXIGearOptimizer.Engine.WeaponSkills;

/// <summary>Why a weapon skill has (or has no) damage figure (spec 04 §3).</summary>
public enum WsStatus { Ok, Unsupported, NoDamage, NotPhysical, MissingData, WeaponMismatch }

/// <summary>The swing groups of spec 04 §4.6.</summary>
public enum WsHitGroupKind { MainFirst, MainOther, OffHandFirst, OffHandOther, RangedFirst, RangedOther }

/// <summary>One group of swings that share every number (spec 04 §4.6, §4.11).</summary>
/// <param name="ExpectedCount">Expected swings in this group.</param>
/// <param name="BaseDamage">§4.5, including the Sneak/Trick Attack bonus.</param>
/// <param name="HitRate">Percent, after caps and SA/TA.</param>
/// <param name="CritRate">Percent.</param>
/// <param name="Ratio">cRatio: after attack multiplier, defense ignored and level correction.</param>
/// <param name="PdifNonCrit">Qn, capped, before the 1.025 randomizer.</param>
/// <param name="PdifCrit">Qc (melee) or Qn × 1.25 (ranged), before crit damage.</param>
/// <param name="DamagePerLandedHit">§4.11 "landed".</param>
/// <param name="DamagePerSwing">Landed × hit rate.</param>
/// <param name="ExpectedDamage">ExpectedCount × DamagePerSwing.</param>
/// <param name="AttackCapped">
/// Erratum P14: true when more attack (a higher cRatio) cannot raise this group's expected damage, because every pDIF draw is
/// already at its cap (melee: no spike, LL(cRatio) ≥ capNonCrit and LL(cRatio + 1) ≥ capCrit; ranged: min(LL, UL) ≥ cap;
/// defense' ≤ 0: true). It changes no damage value.
/// </param>
public sealed record WsHitGroup(
    WsHitGroupKind Kind,
    decimal ExpectedCount,
    decimal Ftp,
    int BaseDamage,
    int HitRate,
    int CritRate,
    decimal Ratio,
    decimal PdifNonCrit,
    decimal PdifCrit,
    decimal DamagePerLandedHit,
    decimal DamagePerSwing,
    decimal ExpectedDamage,
    bool AttackCapped);

/// <summary>The expected result of one weapon skill (spec 04 §7). Numbers are 0 / empty unless <see cref="Status"/> is Ok.</summary>
public sealed record WsResult(
    WsStatus Status,
    string? Message,
    IReadOnlyList<string> MissingFields,
    int EffectiveTp,
    decimal FtpFirstHit,
    decimal FtpOtherHits,
    int Wsc,
    IReadOnlyList<WsHitGroup> HitGroups,
    decimal ExpectedSwings,
    decimal ExpectedDamage,
    decimal ExpectedTpReturn,
    decimal ExpectedConserveTp)
{
    /// <summary>Erratum P9: probability (0–1) that the first main-hand / ranged swing lands; 0 unless Ok.</summary>
    public decimal FirstHitRate { get; init; }

    /// <summary>
    /// Erratum P9: expected <c>base × pDIF</c> of the first swing given it lands, crit-weighted
    /// (<c>(1 − c)·Qn + c·Qc·(1 + CritDamage)</c>), before the randomizer / True Shot, WSD and potency; 0 unless Ok.
    /// </summary>
    public decimal FirstHitBaseTimesPdif { get; init; }

    /// <summary>
    /// Erratum P11: one <c>UnknownEffect:&lt;field&gt;</c> per null effect value (e.g. <c>UnknownEffect:effects[critRate].byTp[0]</c>);
    /// that effect was computed at its neutral value. Empty when every value is known.
    /// </summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];
}
