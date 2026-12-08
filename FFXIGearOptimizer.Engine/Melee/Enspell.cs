using FFXIGearOptimizer.Engine.Buffs;
using FFXIGearOptimizer.Engine.Enemies;
using FFXIGearOptimizer.Engine.ItemEffects;
using FFXIGearOptimizer.Engine.WeaponSkills;
using Ws = FFXIGearOptimizer.Engine.WeaponSkills.WeaponSkillCalculator;

namespace FFXIGearOptimizer.Engine.Melee;

/// <summary>Spec 09 §7: the Red Mage enspells. Light and Dark ones are <see cref="EnspellStatus.Unsupported"/> (§3.6).</summary>
public enum EnspellId
{
    Enfire, Enblizzard, Enaero, Enstone, Enthunder, Enwater,
    EnfireII, EnblizzardII, EnaeroII, EnstoneII, EnthunderII, EnwaterII,
    Enlight, Endark, EnlightII, EndarkII,
}

/// <summary>Spec 09 §5.</summary>
public enum EnspellStatus { Ok, Unsupported }

/// <summary>Spec 09 §5: battle conditions for an enspell. Every field defaults to "none".</summary>
public sealed record EnspellConditions
{
    public static EnspellConditions None { get; } = new();

    /// <summary>Composure is active (+200% to N, §3.2; RDM main only).</summary>
    public bool Composure { get; init; }
    /// <summary>RDM Group 2 enspell merit damage, ≥ 0 ([E3]).</summary>
    public int EnspellMerits { get; init; }
    /// <summary>Tier I: Enhancing Magic skill at the time of cast; null = the current skill ([E1]). Ignored by tier II.</summary>
    public int? CastEnhancingSkill { get; init; }
    /// <summary>Tier II growth counter, ≥ 0; null = fully grown (2 × base) ([E6]). Ignored by tier I.</summary>
    public int? Counter { get; init; }
    /// <summary>The current day's element; null = ignore the day.</summary>
    public Element? Day { get; init; }
    /// <summary>Area weather; null = no elemental weather.</summary>
    public WeatherCondition? Weather { get; init; }
    /// <summary>A SCH storm on the player: single weather of its element, replaces <see cref="Weather"/>.</summary>
    public Element? Storm { get; init; }
    /// <summary>Enemy resistance rank % for the enspell's element (one of spec 05's S8 ranks).</summary>
    public int ResistanceRankPercent { get; init; } = 100;
    public int ExtraMagicAccuracy { get; init; }
    public int ExtraAffinityPercent { get; init; }
    /// <summary>Other potency multiplier %, 0–1000 (§4 step 9).</summary>
    public int ExtraPotencyPercent { get; init; }
}

/// <summary>
/// Spec 09 §5, §7: everything about an enspell that does not depend on the enemy, built once per gear set with
/// <see cref="From"/>. Immutable and safe to reuse across <see cref="MeleeRoundCalculator"/> calls.
/// </summary>
public sealed record EnspellSetup
{
    private const int MaxPercentInput = 1000;

    public EnspellId Spell { get; internal init; }
    public EnspellConditions Conditions { get; internal init; } = EnspellConditions.None;

    internal bool Unsupported { get; init; }
    internal bool TierII { get; init; }
    internal Element Element { get; init; }
    /// <summary>Tier I base (§3.1) or tier II base2 (§3.5).</summary>
    internal int Base { get; init; }
    /// <summary>N and Mul without any weapon's own bonus (used for an off hand the gear did not describe).</summary>
    internal int CommonFlat { get; init; }
    internal int CommonMultiplierPercent { get; init; }
    internal int MainFlat { get; init; }
    internal int MainMultiplierPercent { get; init; }
    /// <summary>Null unless the gear dual wields.</summary>
    internal int? SubFlat { get; init; }
    internal int? SubMultiplierPercent { get; init; }
    internal int MagicAccuracy { get; init; }
    /// <summary>Affinity % for <see cref="Element"/> including <see cref="EnspellConditions.ExtraAffinityPercent"/>.</summary>
    internal int AffinityPercent { get; init; }
    internal IReadOnlySet<Element> ObiElements { get; init; } = new HashSet<Element>();
    internal bool TwilightCape { get; init; }
    internal int MagicCritRateII { get; init; }

    private EnspellSetup() { }

    /// <summary>
    /// Spec 09 §3.1–§3.3, §3.5: per-hand N and Mul, magic accuracy, affinity, obis, Twilight Cape and Magic Crit Rate II.
    /// <paramref name="stats"/> is spec 01's sheet for <paramref name="gear"/> and <paramref name="build"/>; with
    /// <paramref name="effects"/>, the elemental gear comes from the spec 07 totals as for spec 08's <c>SpellCaster</c>.
    /// </summary>
    /// <exception cref="ArgumentException">Composure without RDM main, or an unknown spell.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A condition is out of range.</exception>
    /// <exception cref="InvalidOperationException">Totals given but <c>gear.Data.ItemEffects</c> is null (spec 07 erratum I6).</exception>
    public static EnspellSetup From(PlayerStats stats, GearSet gear, CharacterBuild build, EnspellId spell,
        EnspellConditions conditions, ItemEffectTotals? effects = null)
    {
        ArgumentNullException.ThrowIfNull(stats);
        ArgumentNullException.ThrowIfNull(gear);
        ArgumentNullException.ThrowIfNull(build);
        ArgumentNullException.ThrowIfNull(conditions);
        if (!Enum.IsDefined(spell)) throw new ArgumentException("Unknown enspell.", nameof(spell));
        Validate(conditions);
        bool rdmMain = build.MainJob == Job.Rdm;
        if (conditions.Composure && !rdmMain)
            throw new ArgumentException("Composure is not accessible unless Red Mage is the main job (spec 09 §3.2, S2).", nameof(conditions));
        if (effects is not null && !ReferenceEquals(effects, ItemEffectTotals.None) && gear.Data.ItemEffects is null)
            throw new InvalidOperationException(
                "Item effect totals were given but the gear's GameData has no item effect catalog; raw keys spec 07 replaces would be counted twice (spec 07 erratum I6).");

        if (spell >= EnspellId.Enlight)
            return new EnspellSetup { Spell = spell, Conditions = conditions, Unsupported = true };

        bool tierII = spell >= EnspellId.EnfireII;
        var element = (Element)((int)spell % 6); // Fire, Ice, Wind, Earth, Lightning, Water in both tiers

        // §3.1, §3.5 base damage.
        int skill = I(stats[Stat.EnhancingMagicSkill]);
        int @base;
        if (tierII)
        {
            int b = BaseDamage(skill);
            @base = conditions.Counter is { } counter ? Math.Min(b + counter, 2 * b) : 2 * b;
        }
        else @base = BaseDamage(conditions.CastEnhancingSkill ?? skill);

        // §3.2 gifts (RDM main, by JP spent) and gear, split into weapon and non-weapon slots ([E2]).
        int gifts = 0;
        if (rdmMain)
        {
            int spent = build.JobPoints.Spent(Job.Rdm);
            foreach (var (cost, value) in gear.Data.Tables.EnspellGifts[(int)Job.Rdm])
                if (cost <= spent) gifts += value;
        }
        var main = gear[GearSlot.Main];
        var sub = gear[GearSlot.Sub];
        bool dw = stats[Stat.DelayOffHand] > 0 && sub is not null;
        bool subCounts = CountedSlots.SubCounts(main, sub, stats[Stat.DualWield] > 0);
        int nonWeaponFlat = 0, nonWeaponPct = 0;
        for (int s = 0; s < GearSet.SlotCount; s++)
        {
            var slot = (GearSlot)s;
            var item = gear[slot];
            if (item is null || slot == GearSlot.Main || (slot == GearSlot.Sub && (dw || !subCounts))) continue;
            nonWeaponFlat += I(item.GetStat(FlatKey));
            nonWeaponPct += I(item.GetStat(PercentKey));
        }
        int commonFlat = @base + conditions.EnspellMerits + gifts + nonWeaponFlat;
        int commonMul = 100 + (conditions.Composure ? 200 : 0) + nonWeaponPct;

        // §3.3 magic accuracy (no dSTAT, [E4]); spec 05 elemental gear.
        int macc = I(stats[Stat.MagicAccuracy]) + I(stats[Stat.MagicAccuracySkill]) + (rdmMain ? skill : 0) + conditions.ExtraMagicAccuracy;
        var (affinity, obi, twilight, mcrit) = WsCaster.ElementalGear(gear, subCounts, effects);
        int aff = (affinity.TryGetValue(element, out var a) ? a : 0) + conditions.ExtraAffinityPercent;

        return new EnspellSetup
        {
            Spell = spell,
            Conditions = conditions,
            TierII = tierII,
            Element = element,
            Base = @base,
            CommonFlat = commonFlat,
            CommonMultiplierPercent = commonMul,
            MainFlat = commonFlat + Flat(main),
            MainMultiplierPercent = commonMul + Pct(main),
            SubFlat = dw ? commonFlat + Flat(sub) : null,
            SubMultiplierPercent = dw ? commonMul + Pct(sub) : null,
            MagicAccuracy = macc,
            AffinityPercent = aff,
            ObiElements = obi,
            TwilightCape = twilight,
            MagicCritRateII = mcrit,
        };
    }

    private const string FlatKey = "EnSpell Damage";
    private const string PercentKey = "EnSpell Damage%";

    private static int Flat(Item? item) => item is null ? 0 : I(item.GetStat(FlatKey));
    private static int Pct(Item? item) => item is null ? 0 : I(item.GetStat(PercentKey));

    /// <summary>§3.1 (S1): fl(s / 9) + 5 up to 180 skill, fl((s − 180) / 8) + 25 above.</summary>
    internal static int BaseDamage(int skill) => skill <= 180 ? (int)Ws.FloorDiv(skill, 9) + 5 : (skill - 180) / 8 + 25;

    private static void Validate(EnspellConditions c)
    {
        if (c.EnspellMerits < 0) throw new ArgumentOutOfRangeException(nameof(c), c.EnspellMerits, "EnspellMerits must be ≥ 0.");
        if (c.CastEnhancingSkill is < 0) throw new ArgumentOutOfRangeException(nameof(c), c.CastEnhancingSkill, "CastEnhancingSkill must be ≥ 0.");
        if (c.Counter is < 0) throw new ArgumentOutOfRangeException(nameof(c), c.Counter, "Counter must be ≥ 0.");
        if (!Ws.RankMevaMultiplier.ContainsKey(c.ResistanceRankPercent))
            throw new ArgumentOutOfRangeException(nameof(c), c.ResistanceRankPercent, "ResistanceRankPercent must be one of the S8 ranks.");
        if (c.ExtraPotencyPercent < 0 || c.ExtraPotencyPercent > MaxPercentInput)
            throw new ArgumentOutOfRangeException(nameof(c), c.ExtraPotencyPercent, "ExtraPotencyPercent must be 0…1000.");
        DefinedOrNull(c.Day, nameof(c.Day));
        DefinedOrNull(c.Storm, nameof(c.Storm));
        DefinedOrNull(c.Weather?.Element, "Weather.Element");
    }

    private static void DefinedOrNull(Element? e, string name)
    {
        if (e is { } x && !Enum.IsDefined(x)) throw new ArgumentOutOfRangeException(name, x, "Unknown element.");
    }

    /// <summary>Spec 01 outputs are whole numbers stored as double; round to the nearest to absorb binary noise.</summary>
    private static int I(double v) => (int)Math.Round(v, MidpointRounding.AwayFromZero);
}

/// <summary>Spec 09 §5: the enspell part of a melee round.</summary>
/// <param name="Base">Tier I base (§3.1) or tier II base2 (§3.5).</param>
/// <param name="MainFlat">N for the main hand (§3.2).</param>
/// <param name="SubFlat">N for a dual-wield off hand; null otherwise (and for tier II).</param>
/// <param name="HitRate">Magic hit rate as a fraction (0.05…0.95).</param>
/// <param name="ExpectedProcsPerRound">Expected landed hits that carry the enspell.</param>
public sealed record EnspellBreakdown(EnspellStatus Status, string? Reason, int Base, int MainFlat, int MainMultiplierPercent,
    int? SubFlat, int? SubMultiplierPercent, int MagicAccuracy, int MagicEvasion, decimal HitRate,
    decimal ExpectedPerHitMain, decimal? ExpectedPerHitSub, double ExpectedProcsPerRound, double DamagePerRound);

/// <summary>Spec 09 §3.3–§4: the enspell's expected damage in a melee round. Allocates only the breakdown.</summary>
internal static class EnspellCalculator
{
    /// <param name="mainHitRate">Spec 06 HitRate_Main, percent.</param>
    /// <param name="offHits">Expected landed off-hand hits (dual-wield weapon or second fist).</param>
    internal static EnspellBreakdown Evaluate(EnspellSetup s, EnemyStats enemy, bool dualWielding, int mainHitRate,
        double mainHits, double offHits, double kickHits, double zanshinHits)
    {
        if (s.Unsupported)
            return new EnspellBreakdown(EnspellStatus.Unsupported, "DecayingEnspell", 0, 0, 0, null, null, 0, 0, 0m, 0m, null, 0, 0);

        var c = s.Conditions;
        int rank = c.ResistanceRankPercent;
        int meva = Ws.ElementalMagicEvasion(enemy.MagicEvasion, rank);
        decimal p = Ws.MagicHitRate(s.MagicAccuracy, meva, rank);
        int tmda = enemy.MagicDamageTakenPercent;

        decimal eMain = ExpectedPerHit(s, s.MainFlat, s.MainMultiplierPercent, p, tmda);
        if (s.TierII)
        {
            // §3.5, [E7]: only the first main-hand swing, when it lands.
            double procs = mainHitRate / 100.0;
            double dpr = procs * (double)eMain;
            return new EnspellBreakdown(EnspellStatus.Ok, null, s.Base, s.MainFlat, s.MainMultiplierPercent, null, null,
                s.MagicAccuracy, meva, p, eMain, null, procs, dpr);
        }

        // §3.4: every melee strike; a dual-wield off hand uses the Sub weapon's values, a second fist the Main's.
        int? subFlat = null, subMul = null;
        decimal? eSub = null;
        decimal eOff = eMain;
        if (dualWielding)
        {
            subFlat = s.SubFlat ?? s.CommonFlat;
            subMul = s.SubMultiplierPercent ?? s.CommonMultiplierPercent;
            eOff = ExpectedPerHit(s, subFlat.Value, subMul.Value, p, tmda);
            eSub = eOff;
        }
        double mainSide = mainHits + kickHits + zanshinHits;
        double perRound = mainSide * (double)eMain + offHits * (double)eOff;
        return new EnspellBreakdown(EnspellStatus.Ok, null, s.Base, s.MainFlat, s.MainMultiplierPercent, subFlat, subMul,
            s.MagicAccuracy, meva, p, eMain, eSub, mainSide + offHits, perRound);
    }

    /// <summary>§4: E_hit for one hand, exact in decimal (at most 4 day/weather × 4 resist × 2 MCrit II scenarios).</summary>
    internal static decimal ExpectedPerHit(EnspellSetup s, int flat, int multiplierPercent, decimal hitRate, int tmdaPercent)
    {
        var c = s.Conditions;
        int rank = c.ResistanceRankPercent;
        long x0 = Ws.MulFloor(flat, multiplierPercent, 100);                       // 1
        long afterAffinity = Ws.MulFloor(x0, 100 + s.AffinityPercent, 100);         // 2 staff ×1, 3 affinity

        Span<(int Shift, decimal P)> states = stackalloc (int, decimal)[4];
        int stateCount = Ws.ResistStates(rank, hitRate, states);
        Span<(int Percent, decimal Probability)> dws = stackalloc (int, decimal)[4];
        int dwCount = Ws.DayWeather(s.Element, c.Day, c.Weather, c.Storm, s.ObiElements, s.TwilightCape, false, dws);
        decimal mcritP = s.MagicCritRateII / 100m;

        decimal expected = 0;
        for (int di = 0; di < dwCount; di++)
        {
            var (dw, pdw) = dws[di];
            for (int si = 0; si < stateCount; si++)
            {
                var (shift, ps) = states[si];
                for (int mc = 1; mc >= 0; mc--)
                {
                    decimal prob = pdw * ps * (mc == 1 ? mcritP : 1 - mcritP);
                    if (prob <= 0) continue;
                    expected += prob * ScenarioDamage(afterAffinity, shift, rank, dw, tmdaPercent, mc == 1, c.ExtraPotencyPercent);
                }
            }
        }
        return expected;
    }

    /// <summary>§4 steps 4–9 for one scenario, from the damage after affinity.</summary>
    internal static long ScenarioDamage(long afterAffinity, int shift, int rank, int dayWeatherPercent, int tmdaPercent,
        bool magicCritII, int extraPotencyPercent)
    {
        long x = Ws.Resist(afterAffinity, shift, rank);                // 4 resist, 5 RRR
        x = Ws.MulFloor(x, 100 + dayWeatherPercent, 100);              // 6 day & weather (DW% already capped at 40)
        x = Ws.MulFloor(x, 100 + tmdaPercent, 100);                    // 7 TMDA
        if (magicCritII) x = Ws.MulFloor(x, 5, 4);                     // 8 MCrit II [E8]
        return Ws.MulFloor(x, 100 + extraPotencyPercent, 100);         // 9 extra potency
    }
}
