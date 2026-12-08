using FFXIGearOptimizer.Engine.Buffs;

namespace FFXIGearOptimizer.Engine.ItemEffects;

/// <summary>
/// Spec 07 §8.1: the summed item effects of a gear set in one situation (§7.1 step 3). Immutable.
/// The collections are the resolver's own instances exposed through read-only interfaces (erratum I10 b):
/// callers must not cast them back to mutable types and change them.
/// </summary>
public sealed record ItemEffectTotals
{
    private static readonly IReadOnlyDictionary<ItemEffectStat, decimal> NoStats = new Dictionary<ItemEffectStat, decimal>();
    private static readonly IReadOnlySet<Element> NoElements = new HashSet<Element>();

    /// <summary>No effect at all (an item without an entry, or nothing matched).</summary>
    public static ItemEffectTotals None { get; } = new();

    /// <summary>Non-augmented "Weapon Skill Potency Bonus" as a fraction (0.15 = +15%).</summary>
    public decimal WsPotencyBonus { get; internal init; }
    /// <summary>Augmented "WS: DMG +x%" as a fraction, a separate multiplier (S1).</summary>
    public decimal AugmentedWsPotencyBonus { get; internal init; }
    /// <summary>fTP added to the first hit (copied to later hits when fTP replicates).</summary>
    public decimal FtpBonus { get; internal init; }
    /// <summary>Stats in export units, filtered by phase for the context (a WS context keeps Always and WeaponSkill; a round keeps Always and AutoAttack).</summary>
    public IReadOnlyDictionary<ItemEffectStat, decimal> Stats { get; internal init; } = NoStats;
    public OccasionalAttacks? MainHandOccasionalAttacks { get; internal init; }
    public OccasionalAttacks? OffHandOccasionalAttacks { get; internal init; }
    public IReadOnlyList<OccasionalDamage> OccasionalDamage { get; internal init; } = [];
    public StoreTpToMultiAttackEffect? StoreTpMultiAttack { get; internal init; }
    /// <summary>Spec 05's <c>ObiElements</c>.</summary>
    public IReadOnlySet<Element> ForcedDayWeatherElements { get; internal init; } = NoElements;
    /// <summary>5 with Twilight Cape, else 0 (spec 05's <c>TwilightCape</c>).</summary>
    public int DayWeatherBonusPercent { get; internal init; }
    /// <summary>Orpheus's Sash, every element, integer percent (§5.2).</summary>
    public int AffinityPercent { get; internal init; }
    /// <summary>TP Bonus to subtract for this WS (§3.11).</summary>
    public int TpBonusRemoved { get; internal init; }
    /// <summary>Effects that matched but were not applied because a value is unknown (spec 07 A22). Empty when none.</summary>
    public IReadOnlyList<SkippedItemEffect> Skipped { get; internal init; } = [];

    /// <summary>The part of <see cref="Stats"/> from <c>hand: self</c> effects of the Main weapon (spec 07 §3.3).</summary>
    internal IReadOnlyDictionary<ItemEffectStat, decimal> MainHandOnlyStats { get; init; } = NoStats;
    /// <summary>The part of <see cref="Stats"/> from <c>hand: self</c> effects of the Sub weapon.</summary>
    internal IReadOnlyDictionary<ItemEffectStat, decimal> OffHandOnlyStats { get; init; } = NoStats;
    /// <summary>Store TP added to auto-attack critical hits only (Karambit, <c>when.criticalHitsOnly</c>); not in <see cref="Stats"/>.</summary>
    internal decimal StoreTpOnCriticalHits { get; init; }
    /// <summary>
    /// Erratum I1: the part of <see cref="Stats"/>' Accuracy from <c>during: weaponSkill</c> effects (elemental gorgets and belts).
    /// Spec 02 does not see it; spec 04 adds it to <c>WeaponSkillAccuracy</c>; spec 05 ignores it.
    /// </summary>
    internal decimal WeaponSkillPhaseAccuracy { get; init; }

    /// <summary>The value of one stat (0 when absent).</summary>
    public decimal Stat(ItemEffectStat stat) => Stats.TryGetValue(stat, out var v) ? v : 0;

    internal decimal MainHandOnly(ItemEffectStat stat) => MainHandOnlyStats.TryGetValue(stat, out var v) ? v : 0;
    internal decimal OffHandOnly(ItemEffectStat stat) => OffHandOnlyStats.TryGetValue(stat, out var v) ? v : 0;
}

/// <summary>
/// Spec 07 §7: resolves the effects of the equipped items for a situation.
/// Accepted limit (erratum I10 a): a <c>never</c> and a <c>oncePerWeaponSkill</c> occasionally-attacks table in the same hand
/// merge into one table, which then counts once per WS; no current data has both in one hand.
/// </summary>
public static class ItemEffectResolver
{
    /// <summary>
    /// §7.1. Counted slots follow spec 01 §5.3 with an off-hand weapon taken as counted (the effect context has no Dual Wield;
    /// no effect in the data depends on it). Returns <see cref="ItemEffectTotals.None"/> when nothing applies.
    /// </summary>
    public static ItemEffectTotals Resolve(ItemEffectCatalog catalog, GearSet gear, EffectContext context)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(gear);
        ArgumentNullException.ThrowIfNull(context);

        var main = gear.Get(GearSlot.Main);
        bool subCounts = CountedSlots.SubCounts(main, gear.Get(GearSlot.Sub), dualWieldActive: true);
        Builder? b = null;
        for (int s = 0; s < GearSet.SlotCount; s++)
        {
            var slot = (GearSlot)s;
            var item = gear.Get(slot);
            if (item is null || (slot == GearSlot.Sub && !subCounts)) continue;
            var effects = catalog.EffectsOf(item);
            if (effects is null) continue;
            for (int i = 0; i < effects.Length; i++)
            {
                var e = effects[i];
                if (!Contains(e.Slots, slot)) continue;
                Apply(e, slot, item, context, null, ref b);
            }
        }
        return b?.Build() ?? ItemEffectTotals.None;
    }

    /// <summary>§5.2: Orpheus's Sash affinity at <paramref name="distance"/> yalms: near value, far value, or floored linear between.</summary>
    internal static int AffinityValue(AffinityEffect a, decimal distance)
    {
        if (distance <= a.NearYalms) return a.NearValue;
        if (distance >= a.FarYalms) return a.FarValue;
        return (int)Math.Floor(a.NearValue - (a.NearValue - a.FarValue) * (distance - a.NearYalms) / (a.FarYalms - a.NearYalms));
    }

    /// <summary>
    /// S1 "Weapon Skill Potency Bonus × Augmented Weapon Skill Potency Bonus", floored after each step (spec 07 §3.1; spec 05 steps 13–14).
    /// </summary>
    internal static long ApplyPotency(long damage, decimal potency, decimal augmented)
    {
        long x = (long)Math.Floor(damage * (1 + potency));
        return (long)Math.Floor(x * (1 + augmented));
    }

    private static bool Contains(IReadOnlyList<GearSlot> slots, GearSlot slot)
    {
        for (int i = 0; i < slots.Count; i++) if (slots[i] == slot) return true;
        return false;
    }

    private static bool Has(IReadOnlyList<string>? list, string? value)
    {
        if (list is null || value is null) return false;
        for (int i = 0; i < list.Count; i++) if (string.Equals(list[i], value, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    /// <summary>§3.12: every present condition must hold. WS conditions fail when no WS is being computed.</summary>
    private static bool Holds(EffectCondition? c, EffectContext ctx)
    {
        if (c is null) return true;
        var ws = ctx.WeaponSkill;
        if (c.Ws is not null && !Has(c.Ws, ws?.Name)) return false;
        if (c.WsSkills is not null && !Has(c.WsSkills, ws?.WeaponType)) return false;
        if (c.RangedWs is { } r && (ws is null || ws.Ranged != r)) return false;
        if (c.Skillchain is not null)
        {
            if (ws is null) return false;
            bool any = false;
            for (int i = 0; i < ws.Skillchain.Count && !any; i++) any = Has(c.Skillchain, ws.Skillchain[i]);
            if (!any) return false;
        }
        if (c.Weather is { } w && ctx.Weather?.Element != w) return false;
        if (c.InFrontOfTarget is { } f && ctx.InFrontOfTarget != f) return false;
        return true;
    }

    private static void Apply(ItemEffect e, GearSlot slot, Item item, EffectContext ctx, int? aftermathTp, ref Builder? b)
    {
        if (!Holds(e.When, ctx)) return;
        var ws = ctx.WeaponSkill;

        if (e is AftermathEffect am)
        {
            if (ctx.Aftermath is null || slot != ctx.Aftermath.Slot) return; // erratum I3: only that weapon's aftermath
            int tp = ctx.Aftermath.Tp;
            for (int i = 0; i < am.Levels.Count; i++)
            {
                var level = am.Levels[i];
                if (tp < level.MinTp || tp > level.MaxTp) continue;
                for (int k = 0; k < level.Effects.Count; k++) Apply(level.Effects[k], slot, item, ctx, tp, ref b);
                break;
            }
            return;
        }

        // Phase and WS filters first, so a gap is only reported when the effect would otherwise apply.
        switch (e)
        {
            case WsDamageEffect wd when ws is null || !Has(wd.Ws, ws.Name): return;
            case FtpEffect f when ws is null || (f.Ws is not null && !Has(f.Ws, ws.Name)): return;
            case StatEffect st when !PhaseHolds(st.During, ws is not null): return;
            case StatEffect st2 when st2.When?.CriticalHitsOnly == true && ws is not null: return;
        }

        b ??= new Builder();
        if (e.Gap is not null)
        {
            b.Skipped.Add(new SkippedItemEffect(item.Name2, Describe(e), e.Gap));
            return;
        }

        switch (e)
        {
            case WsDamageEffect wd:
                if (wd.Augmented) b.Augmented += wd.Percent / 100m; else b.Potency += wd.Percent / 100m;
                break;
            case FtpEffect f:
                b.Ftp += f.Value;
                break;
            case StatEffect st:
            {
                int tp = aftermathTp ?? (st.During == EffectPhase.WeaponSkill || (st.During == EffectPhase.Always && ws is not null)
                    ? ctx.TpSpent : ctx.CurrentTp);
                decimal v = Evaluate(st.Value, tp, ctx);
                if (st.When?.CriticalHitsOnly == true)
                {
                    if (st.Stat == ItemEffectStat.StoreTP) b.CritStoreTp += v;
                    break;
                }
                Add(b.Stats, st.Stat, v);
                if (st.Stat == ItemEffectStat.Accuracy && st.During == EffectPhase.WeaponSkill) b.WsAccuracy += v; // erratum I1
                if (st.Hand == EffectHand.Self)
                {
                    if (slot == GearSlot.Sub) Add(b.OffOnly ??= [], st.Stat, v);
                    else Add(b.MainOnly ??= [], st.Stat, v);
                }
                break;
            }
            case OccasionalAttacksEffect oa:
            {
                bool off = oa.Hand == EffectHand.OffHandOnly || slot == GearSlot.Sub;
                ref var target = ref off ? ref b.OffOa : ref b.MainOa;
                target ??= new OaBuilder();
                foreach (var (n, pct) in oa.Distribution)
                    target.Distribution[n] = (target.Distribution.TryGetValue(n, out var x) ? x : 0) + pct;
                if (oa.WeaponSkills == OaOnWs.OncePerWeaponSkill) target.OnWs = OaOnWs.OncePerWeaponSkill;
                break;
            }
            case OccasionalDamageEffect od:
                b.Damage.Add(new OccasionalDamage(od.Multipliers, od.Hits, slot));
                break;
            case ForceDayWeatherEffect fw:
                for (int i = 0; i < fw.Elements.Count; i++) b.Forced.Add(fw.Elements[i]);
                break;
            case DayWeatherBonusEffect dw:
                b.DayWeather = Math.Max(b.DayWeather, dw.Percent);
                break;
            case AffinityEffect af:
                b.Affinity += AffinityValue(af, ctx.TargetDistance);
                break;
            case StoreTpToMultiAttackEffect stm:
                b.StoreTpMulti = stm;
                break;
            case RestrictTpBonusEffect rt:
                if (ws is not null && !Has(rt.Skills, ws.WeaponType)) b.TpBonusRemoved += (int)Math.Round(item.GetStat("TP Bonus"));
                break;
        }
    }

    private static bool PhaseHolds(EffectPhase phase, bool weaponSkill) => phase switch
    {
        EffectPhase.WeaponSkill => weaponSkill,
        EffectPhase.AutoAttack => !weaponSkill,
        _ => true,
    };

    /// <summary>§3.3 value forms.</summary>
    internal static decimal Evaluate(EffectValue value, int tp, EffectContext ctx)
    {
        switch (value)
        {
            case ConstantEffectValue c:
                return c.Value;
            case TpFormulaEffectValue f:
            {
                decimal v = f.Slope * tp + f.Intercept;
                return f.Floor ? Math.Floor(v) : v;
            }
            case TpAnchorsEffectValue a:
            {
                var xs = a.Anchors;
                if (xs.Count == 0) return 0;
                if (tp <= xs[0].Tp) return xs[0].Value;
                for (int i = 1; i < xs.Count; i++)
                {
                    if (tp > xs[i].Tp) continue;
                    var (t0, v0) = xs[i - 1];
                    var (t1, v1) = xs[i];
                    return v0 + (v1 - v0) * (tp - t0) / (t1 - t0);
                }
                return xs[^1].Value;
            }
            case PerUnitEffectValue p:
            {
                int units = p.Unit switch
                {
                    EffectUnit.BuffCount => ctx.BuffCount,
                    EffectUnit.SkillchainSteps => ctx.SkillchainSteps,
                    _ => ctx.CurrentHp,
                };
                decimal v = p.UnitValue * units;
                if (p.Floor) v = Math.Floor(v);
                if (p.Cap is { } cap) v = Math.Min(v, cap);
                return v;
            }
            default:
                return 0;
        }
    }

    private static string Describe(ItemEffect e) => e switch
    {
        StatEffect s => $"stat {s.Stat}",
        OccasionalAttacksEffect => "occasionalAttacks",
        OccasionalDamageEffect => "occasionalDamage",
        WsDamageEffect w => $"wsDamage {string.Join("/", w.Ws)}",
        FtpEffect => "ftp",
        AffinityEffect => "affinity",
        DayWeatherBonusEffect => "dayWeatherBonus",
        _ => e.GetType().Name,
    };

    private static void Add(Dictionary<ItemEffectStat, decimal> d, ItemEffectStat stat, decimal v) =>
        d[stat] = (d.TryGetValue(stat, out var x) ? x : 0) + v;

    private sealed class OaBuilder
    {
        public readonly Dictionary<int, decimal> Distribution = [];
        public OaOnWs OnWs = OaOnWs.Never;
        public OccasionalAttacks Build() => new(Distribution, OnWs);
    }

    private sealed class Builder
    {
        public decimal Potency, Augmented, Ftp, CritStoreTp, WsAccuracy;
        public readonly Dictionary<ItemEffectStat, decimal> Stats = [];
        public Dictionary<ItemEffectStat, decimal>? MainOnly, OffOnly;
        public OaBuilder? MainOa, OffOa;
        public readonly List<OccasionalDamage> Damage = [];
        public StoreTpToMultiAttackEffect? StoreTpMulti;
        public readonly HashSet<Element> Forced = [];
        public int DayWeather, Affinity, TpBonusRemoved;
        public readonly List<SkippedItemEffect> Skipped = [];

        public ItemEffectTotals Build() => new()
        {
            WsPotencyBonus = Potency,
            AugmentedWsPotencyBonus = Augmented,
            FtpBonus = Ftp,
            Stats = Stats,
            MainHandOnlyStats = (IReadOnlyDictionary<ItemEffectStat, decimal>?)MainOnly ?? ItemEffectTotals.None.Stats,
            OffHandOnlyStats = (IReadOnlyDictionary<ItemEffectStat, decimal>?)OffOnly ?? ItemEffectTotals.None.Stats,
            StoreTpOnCriticalHits = CritStoreTp,
            WeaponSkillPhaseAccuracy = WsAccuracy,
            MainHandOccasionalAttacks = MainOa?.Build(),
            OffHandOccasionalAttacks = OffOa?.Build(),
            OccasionalDamage = Damage,
            StoreTpMultiAttack = StoreTpMulti,
            ForcedDayWeatherElements = Forced,
            DayWeatherBonusPercent = DayWeather,
            AffinityPercent = Affinity,
            TpBonusRemoved = TpBonusRemoved,
            Skipped = Skipped,
        };
    }
}
