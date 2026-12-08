namespace FFXIGearOptimizer.Engine.Melee;

/// <summary>
/// Spec 06 §2.2 + erratum R4: the melee class of the Main weapon (pDIF caps and hit caps). An empty Main is <see cref="HandToHand"/>.
/// Not the same as <see cref="Engine.WeaponClass"/> (spec 01 handedness).
/// </summary>
public enum MeleeWeaponClass { OneHanded, HandToHand, GreatKatana, TwoHanded, Scythe }

/// <summary>Spec 06 §2.2: the items a melee round reads, and the main job (Hasso-Zanshin).</summary>
public sealed record MeleeLoadout(Job MainJob, Item? Main, Item? Sub, Item? Ammo)
{
    /// <summary>Copies the main job and the Main, Sub and Ammo slots.</summary>
    public static MeleeLoadout From(CharacterBuild build, GearSet gear)
    {
        ArgumentNullException.ThrowIfNull(build);
        ArgumentNullException.ThrowIfNull(gear);
        return new MeleeLoadout(build.MainJob, gear[GearSlot.Main], gear[GearSlot.Sub], gear[GearSlot.Ammo]);
    }
}

/// <summary>Spec 06 §2.5.</summary>
public sealed record MeleeOptions
{
    /// <summary>0 &lt; value ≤ 3000.</summary>
    public double TargetTP { get; init; } = 1000;

    /// <summary>≥ 0; at or above <see cref="TargetTP"/> the rounds and seconds to target are 0.</summary>
    public double StartTP { get; init; } = 0;

    /// <summary>&gt; 0 (S1 "often rounded to 60", [M14]).</summary>
    public double DelayPerSecond { get; init; } = 60;

    /// <summary>Spec 09: the enspell whose damage is added to the round; null (the default) = none, spec 06 unchanged.</summary>
    public EnspellSetup? Enspell { get; init; } = null;

    public static MeleeOptions Default { get; } = new();
}

/// <summary>Spec 06 §6.3: the expected result of one melee auto-attack round.</summary>
public sealed record MeleeRoundResult
{
    public MeleeWeaponClass WeaponClass { get; internal init; }
    public bool DualWielding { get; internal init; }
    /// <summary>2 or 1 for hand-to-hand, 0 otherwise.</summary>
    public int Fists { get; internal init; }
    public double BaseDelay { get; internal init; }
    public double ReducedDelay { get; internal init; }
    public double TpDelay { get; internal init; }
    public double RoundDelayRaw { get; internal init; }
    public double RoundDelay { get; internal init; }
    public bool AtDelayCap { get; internal init; }
    public double DelayReduction { get; internal init; }
    public double DelayReductionUncapped { get; internal init; }
    public double SecondsPerRound { get; internal init; }
    /// <summary>TP per landed melee hit (Daken has its own).</summary>
    public int TpPerHit { get; internal init; }
    /// <summary>Index 1…8 = probability of that many swings before the 8-attack limit; [0] = 0.</summary>
    public IReadOnlyList<double> MainSwingDistribution { get; internal init; } = [];
    /// <summary>As <see cref="MainSwingDistribution"/>; empty when there is no off hand or second fist.</summary>
    public IReadOnlyList<double> OffHandSwingDistribution { get; internal init; } = [];
    public MeleeHitKind Main { get; internal init; } = null!;
    /// <summary>The off-hand weapon or the second fist.</summary>
    public MeleeHitKind? OffHand { get; internal init; }
    public MeleeHitKind? Kick { get; internal init; }
    public MeleeHitKind? Zanshin { get; internal init; }
    public MeleeHitKind? Daken { get; internal init; }
    public double ExpectedSwings { get; internal init; }
    public double ExpectedHits { get; internal init; }
    /// <summary>Melee damage plus <see cref="EnspellDamagePerRound"/>.</summary>
    public double DamagePerRound { get; internal init; }
    public double TpPerRound { get; internal init; }
    public double DamagePerSecond { get; internal init; }
    /// <summary>Spec 09: expected enspell damage per round; 0 when <see cref="MeleeOptions.Enspell"/> is null or unsupported.</summary>
    public double EnspellDamagePerRound { get; internal init; }
    /// <summary>Spec 09: the enspell breakdown; null when <see cref="MeleeOptions.Enspell"/> is null.</summary>
    public EnspellBreakdown? Enspell { get; internal init; }
    public double TpPerSecond { get; internal init; }
    /// <summary>Expected rounds (continuous); +∞ when TP is needed and none is gained.</summary>
    public double RoundsToTarget { get; internal init; }
    /// <summary>Ceiling of <see cref="RoundsToTarget"/>; <see cref="int.MaxValue"/> when infinite.</summary>
    public int RoundsToTargetWhole { get; internal init; }
    public double SecondsToTarget { get; internal init; }
}

/// <summary>Spec 06 §6.3: one kind of hit in a round (main hand, off hand or second fist, kick, Zanshin, Daken).</summary>
public sealed record MeleeHitKind
{
    public double ExpectedSwings { get; internal init; }
    /// <summary>Percent.</summary>
    public int HitRate { get; internal init; }
    public double ExpectedHits { get; internal init; }
    /// <summary>Fraction.</summary>
    public double CritRate { get; internal init; }
    /// <summary>D.</summary>
    public double WeaponDamage { get; internal init; }
    public int WeaponRank { get; internal init; }
    /// <summary>fSTR, or fSTR2 for Daken.</summary>
    public double FStr { get; internal init; }
    public int BaseDamage { get; internal init; }
    /// <summary>w, or r for Daken.</summary>
    public double Ratio { get; internal init; }
    public double PdifCap { get; internal init; }
    /// <summary>Daken: <see cref="PdifCap"/> × 1.25.</summary>
    public double CritPdifCap { get; internal init; }
    /// <summary>E_nc (Daken: E_r).</summary>
    public double PdifNonCrit { get; internal init; }
    /// <summary>E_c (Daken: 1.25 × E_r).</summary>
    public double PdifCrit { get; internal init; }
    public double DamagePerHit { get; internal init; }
    public double DamagePerRound { get; internal init; }
    public int TpPerHit { get; internal init; }
    public double TpPerRound { get; internal init; }
}
