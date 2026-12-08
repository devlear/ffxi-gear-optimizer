using FFXIGearOptimizer.Engine.Buffs;
using FFXIGearOptimizer.Engine.WeaponSkills;

namespace FFXIGearOptimizer.Engine.ItemEffects;

/// <summary>Spec 07 §8.3: the stats an item effect can add to. Export units (percent stats in percent).</summary>
public enum ItemEffectStat
{
    Accuracy, RangedAccuracy, Attack, RangedAttack, AttackPct, RangedAttackPct, MagicAccuracy, MagicAttackBonus, MagicDamage,
    CritRate, CritDamage, DoubleAttack, TripleAttack, QuadAttack, StoreTP, SubtleBlow, Zanshin, KickAttacks, Snapshot,
    JobAbilityHaste, PDL, SkillchainBonus, MagicBurstBonus, WeaponSkillDamage, TPBonus,
}

/// <summary>Spec 07 §3.6.</summary>
public enum AftermathFamily { Relic, Mythic, Empyrean, Aeonic, Prime }

/// <summary>Spec 07 §3.3 <c>during</c>.</summary>
public enum EffectPhase { Always, WeaponSkill, AutoAttack }

/// <summary>Spec 07 §3.3 / §3.4 <c>hand</c>.</summary>
public enum EffectHand { Both, Self, OffHandOnly }

/// <summary>Spec 07 §3.4 <c>weaponSkills</c>.</summary>
public enum OaOnWs { Never, OncePerWeaponSkill }

/// <summary>Spec 07 §3.5 <c>hits</c>.</summary>
public enum OccasionalDamageHits { FirstMainHandSwing, AllHitsOfWeapon, FirstHitOfWeaponMainHand, FirstRangedShot, AllRangedShots }

/// <summary>Spec 07 §3.3 <c>perUnit.unit</c>: the context field a per-unit value counts (§6.2).</summary>
public enum EffectUnit { BuffCount, SkillchainSteps, CurrentHp }

/// <summary>Spec 07 §3.12 conditions; every present condition must hold. Null members are absent.</summary>
/// <param name="CriticalHitsOnly">Data request §2 (Karambit): the stat applies only to auto-attack critical hits (spec 06).</param>
public sealed record EffectCondition(
    IReadOnlyList<string>? Ws = null,
    IReadOnlyList<string>? WsSkills = null,
    bool? RangedWs = null,
    IReadOnlyList<string>? Skillchain = null,
    Element? Weather = null,
    bool? InFrontOfTarget = null,
    bool? CriticalHitsOnly = null);

/// <summary>Spec 07 §3: one typed effect. <see cref="Gap"/> is non-null when a value is unknown (A22): the effect is skipped.</summary>
public abstract record ItemEffect(IReadOnlyList<GearSlot> Slots, EffectCondition? When)
{
    /// <summary>Why the effect cannot be applied (a <c>null</c> value in the data, spec 07 A22), or null.</summary>
    public string? Gap { get; init; }
}

/// <summary>§3.1 "Weapon Skill Potency Bonus" (<paramref name="Percent"/> in percent).</summary>
public sealed record WsDamageEffect(IReadOnlyList<GearSlot> Slots, EffectCondition? When, IReadOnlyList<string> Ws, decimal Percent, bool Augmented)
    : ItemEffect(Slots, When);

/// <summary>§3.2 fTP added to the first hit; <paramref name="Ws"/> null = every WS.</summary>
public sealed record FtpEffect(IReadOnlyList<GearSlot> Slots, EffectCondition? When, decimal Value, IReadOnlyList<string>? Ws)
    : ItemEffect(Slots, When);

/// <summary>§3.3 a stat bonus.</summary>
public sealed record StatEffect(IReadOnlyList<GearSlot> Slots, EffectCondition? When, ItemEffectStat Stat, EffectValue Value, EffectPhase During, EffectHand Hand)
    : ItemEffect(Slots, When);

/// <summary>§3.4 "occasionally attacks N times": N (2…8) → percent.</summary>
public sealed record OccasionalAttacksEffect(IReadOnlyList<GearSlot> Slots, EffectCondition? When, IReadOnlyDictionary<int, decimal> Distribution,
    EffectHand Hand, OaOnWs WeaponSkills) : ItemEffect(Slots, When);

/// <summary>§3.5 "occasionally deals k× damage": k → percent.</summary>
public sealed record OccasionalDamageEffect(IReadOnlyList<GearSlot> Slots, EffectCondition? When, IReadOnlyDictionary<decimal, decimal> Multipliers,
    OccasionalDamageHits Hits) : ItemEffect(Slots, When);

/// <summary>§3.6 aftermath container.</summary>
public sealed record AftermathEffect(IReadOnlyList<GearSlot> Slots, EffectCondition? When, AftermathFamily Family, string Ws,
    IReadOnlyList<AftermathLevel> Levels) : ItemEffect(Slots, When);

/// <summary>One aftermath band; <paramref name="Effects"/> carry no slots of their own.</summary>
public sealed record AftermathLevel(int Level, int MinTp, int MaxTp, IReadOnlyList<ItemEffect> Effects);

/// <summary>§3.7 elemental obis.</summary>
public sealed record ForceDayWeatherEffect(IReadOnlyList<GearSlot> Slots, EffectCondition? When, IReadOnlyList<Element> Elements)
    : ItemEffect(Slots, When);

/// <summary>§3.8 Twilight Cape.</summary>
public sealed record DayWeatherBonusEffect(IReadOnlyList<GearSlot> Slots, EffectCondition? When, int Percent) : ItemEffect(Slots, When);

/// <summary>§3.9 Orpheus's Sash.</summary>
public sealed record AffinityEffect(IReadOnlyList<GearSlot> Slots, EffectCondition? When, IReadOnlyList<Element> Elements,
    decimal NearYalms, int NearValue, decimal FarYalms, int FarValue) : ItemEffect(Slots, When);

/// <summary>One §3.10 tier: Store TP in [From, To] (To null = no upper bound) adds 1 per point to <paramref name="Stat"/>.</summary>
public sealed record StoreTpTier(int From, int? To, ItemEffectStat Stat);

/// <summary>§3.10 Hachimonji.</summary>
public sealed record StoreTpToMultiAttackEffect(IReadOnlyList<GearSlot> Slots, EffectCondition? When, IReadOnlyList<StoreTpTier> Tiers)
    : ItemEffect(Slots, When)
{
    /// <summary>The stat each tier gives for a total Store TP of <paramref name="storeTp"/>.</summary>
    public decimal Converted(ItemEffectStat stat, decimal storeTp)
    {
        decimal sum = 0;
        foreach (var t in Tiers)
        {
            if (t.Stat != stat) continue;
            decimal v = storeTp - t.From + 1;
            if (v <= 0) continue;
            if (t.To is { } to) v = Math.Min(v, to - t.From + 1);
            sum += v;
        }
        return sum;
    }
}

/// <summary>§3.11 Fail-Not, Fomalhaut: the item's own TP Bonus counts only for WS of <paramref name="Skills"/>.</summary>
public sealed record RestrictTpBonusEffect(IReadOnlyList<GearSlot> Slots, EffectCondition? When, IReadOnlyList<string> Skills)
    : ItemEffect(Slots, When);

/// <summary>§3.3 value forms.</summary>
public abstract record EffectValue;

/// <summary>A constant.</summary>
public sealed record ConstantEffectValue(decimal Value) : EffectValue;

/// <summary><c>slope × TP + intercept</c>, floored when <paramref name="Floor"/>.</summary>
public sealed record TpFormulaEffectValue(decimal Slope, decimal Intercept, bool Floor) : EffectValue;

/// <summary>Linear between anchors (TP ascending), constant outside them, no rounding.</summary>
public sealed record TpAnchorsEffectValue(IReadOnlyList<(int Tp, decimal Value)> Anchors) : EffectValue;

/// <summary><c>unitValue × units</c>, floored when <paramref name="Floor"/>, then capped at <paramref name="Cap"/> when given.</summary>
public sealed record PerUnitEffectValue(EffectUnit Unit, decimal UnitValue, decimal? Cap, bool Floor) : EffectValue;

/// <summary>A value BG Wiki does not give (<c>null</c> in the data, spec 07 A22). The effect carries a <see cref="ItemEffect.Gap"/>.</summary>
public sealed record UnknownEffectValue : EffectValue;

/// <summary>Spec 07 §6.2 aftermath (erratum I3): <paramref name="Tp"/> is the TP of the WS that created it, before TP Bonus,
/// 1000…3000. <paramref name="Slot"/> is the slot of the weapon whose aftermath is active, <see cref="GearSlot.Main"/> or
/// <see cref="GearSlot.Ranged"/>; only that slot's aftermath table applies.</summary>
public sealed record ActiveAftermath(int Tp, GearSlot Slot = GearSlot.Main)
{
    public int Tp { get; } = Tp is >= 1000 and <= 3000
        ? Tp : throw new ArgumentOutOfRangeException(nameof(Tp), Tp, "Aftermath TP must be 1000…3000.");

    public GearSlot Slot { get; } = Slot is GearSlot.Main or GearSlot.Ranged
        ? Slot : throw new ArgumentException($"Aftermath slot must be Main or Ranged, not {Slot}.", nameof(Slot));
}

/// <summary>Spec 07 §6.2: the situation the effects are resolved for. Every field has the spec's default.</summary>
/// <param name="WeaponSkill">The WS being computed, or null for a melee round.</param>
/// <param name="TpSpent">TP spent on the WS, before TP Bonus.</param>
/// <param name="Weather">Spec 05's effective weather (Storm if set, else area weather).</param>
/// <param name="TargetDistance">Yalms (Orpheus's Sash).</param>
public sealed record EffectContext(
    WeaponSkill? WeaponSkill = null,
    int TpSpent = 1000,
    ActiveAftermath? Aftermath = null,
    int BuffCount = 0,
    int SkillchainSteps = 0,
    int CurrentHp = 0,
    int CurrentTp = 0,
    WeatherCondition? Weather = null,
    decimal TargetDistance = 0,
    bool InFrontOfTarget = false)
{
    /// <summary>Every default: a melee round, no aftermath.</summary>
    public static EffectContext Default { get; } = new();
}

/// <summary>An "occasionally attacks" table for one hand (spec 07 §8.1): N → percent.</summary>
public sealed record OccasionalAttacks(IReadOnlyDictionary<int, decimal> Distribution, OaOnWs WeaponSkills);

/// <summary>An "occasionally deals k× damage" effect (spec 07 §8.1): k → percent, which hits, and the slot of the weapon.</summary>
public sealed record OccasionalDamage(IReadOnlyDictionary<decimal, decimal> Multipliers, OccasionalDamageHits Hits, GearSlot Slot)
{
    /// <summary>Expected damage factor of an affected hit: <c>1 + Σ p × (k − 1)</c>.</summary>
    public decimal ExpectedFactor
    {
        get
        {
            decimal f = 1;
            foreach (var (k, pct) in Multipliers) f += pct / 100m * (k - 1);
            return f;
        }
    }
}

/// <summary>An effect that matched the gear and situation but was not applied because a value is unknown (spec 07 A22).</summary>
public sealed record SkippedItemEffect(string Item, string Effect, string Reason);
