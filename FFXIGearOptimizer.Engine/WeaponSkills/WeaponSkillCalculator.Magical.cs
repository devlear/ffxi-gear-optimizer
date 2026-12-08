using FFXIGearOptimizer.Engine.Buffs;
using FFXIGearOptimizer.Engine.Enemies;

namespace FFXIGearOptimizer.Engine.WeaponSkills;

/// <summary>
/// Spec 05: expected damage of one magical weapon skill, or of the magical part of a hybrid weapon skill. Every step
/// of the §4 chain is an exact integer floor; probabilities are decimals (1/3 and 1/5 are not exact).
/// </summary>
public static partial class WeaponSkillCalculator
{
    private static readonly IReadOnlyList<WsWarning> NoWarnings = [];

    /// <summary>S8 resistance ranks and their magic-evasion multipliers (spec 05 §3.10.2).</summary>
    internal static readonly Dictionary<int, decimal> RankMevaMultiplier = new()
    {
        [150] = 0.95m, [130] = 0.96019m, [115] = 0.98m, [100] = 1m, [85] = 1.023m, [70] = 1.049m, [60] = 1.0905m,
        [50] = 1.126m, [40] = 1.2075m, [30] = 1.3475m, [25] = 1.70065m, [20] = 2.141m, [15] = 2.65m, [10] = 5m, [5] = 10m,
    };

    private const int MaxPercentInput = 1000;

    /// <summary>Spec 05: one use of a magical weapon skill.</summary>
    public static WsDamageResult Magical(WeaponSkill ws, WsCaster caster, EnemyStats enemy, int tp, WsConditions conditions)
    {
        ArgumentNullException.ThrowIfNull(ws);
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(enemy);
        ArgumentNullException.ThrowIfNull(conditions);
        if (tp < 1000 || tp > 3000)
            throw new ArgumentOutOfRangeException(nameof(tp), tp, "TP must be 1000…3000.");
        ValidateMagical(ws, caster, conditions);

        // ---- §3.1 status gate, in order.
        if (ws.Kind != WsKind.Magical) return NotOk(WsStatus.Unsupported, "kind");
        if (!FtpComplete(ws)) return NotOk(WsStatus.Unsupported, "ftp");
        bool lightOrDark = IsLightOrDarkRandom(ws);
        if (ws.Element is null && !lightOrDark) return NotOk(WsStatus.Unsupported, "element");
        bool levelPlusTwo = ws.Magical?.BaseFromWeaponLevel == false;
        if (!levelPlusTwo && caster.WeaponLevel is null) return NotOk(WsStatus.MissingData, "WeaponLevel");
        if (ws.Wsc is null) return NotOk(WsStatus.MissingData, "wsc");
        var dstatData = ws.Magical?.DStat;
        if (dstatData is not null && !EnemyHas(dstatData.MonsterAttribute))
            return NotOk(WsStatus.Unsupported, "dstat");

        var warnings = new List<WsWarning>(2);

        // ---- §3.2 effective TP and fTP′.
        int effTp = Math.Min(3000, tp + caster.TpBonus);
        decimal ftp = Interpolate(ws.Ftp[0]!.Value, ws.Ftp[1]!.Value, ws.Ftp[2]!.Value, effTp) + caster.FtpBonus;

        // ---- §3.3 WSC, §3.4 B, §3.5 dSTAT.
        int wsc = MagicalWsc(ws.Wsc, caster);
        int b = levelPlusTwo ? 99 + 2 : WeaponBase(caster.WeaponLevel!.Value);
        int dstat = 0;
        if (dstatData is not null)
        {
            int d = caster.Attribute(dstatData.PlayerAttribute) - EnemyAttribute(enemy, dstatData.MonsterAttribute);
            dstat = (int)Math.Floor(dstatData.Coefficient * d) + dstatData.Offset;
            if (dstatData.Cap is { } cap) dstat = Math.Min(dstat, cap);
            else warnings.Add(WsWarning.DStatCapUnknown);
        }
        if (caster.HasElementalWsDamageGear) warnings.Add(WsWarning.ElementalWsDamageIgnored);

        // ---- §3.7 D0.
        int d0 = Math.Max(0, (int)Math.Floor((b + wsc) * ftp) + dstat + caster.MagicDamage);

        int tmdaPercent = lightOrDark ? conditions.BluntDamageTakenPercent : enemy.MagicDamageTakenPercent;
        var (macc, meva, p, scenarios, expected) = Chain(ws, caster, enemy, conditions, d0, tmdaPercent, lightOrDark);

        var breakdown = new MagicalWsBreakdown(effTp, ftp, b, wsc, dstat, caster.MagicDamage, d0, macc, meva, p, scenarios);
        // Erratum G7: TP of one landed first hit ([Tactical Points]), spec 04's rounding, times the magic hit rate.
        // Erratum G8: a TP delay of 0 (no weapon for that path) returns 0.
        decimal tpReturn = caster.TpDelay > 0 ? FirstHitTp(caster.TpDelay, caster.StoreTp) * p : 0m;
        return new WsDamageResult(WsStatus.Ok, null, expected, 0m, expected, warnings, breakdown) { ExpectedTpReturn = tpReturn };
    }

    /// <summary>Spec 05 §3.18: the physical part (given, from spec 04) plus the magical duplicate of the first hit.</summary>
    public static WsDamageResult Hybrid(WeaponSkill ws, WsCaster caster, EnemyStats enemy, WsConditions conditions, HybridPhysicalPart physical)
    {
        ArgumentNullException.ThrowIfNull(ws);
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(enemy);
        ArgumentNullException.ThrowIfNull(conditions);
        ArgumentNullException.ThrowIfNull(physical);
        ValidateMagical(ws, caster, conditions);
        if (physical.FirstHitRate < 0 || physical.FirstHitRate > 1)
            throw new ArgumentOutOfRangeException(nameof(physical), physical.FirstHitRate, "FirstHitRate must be 0…1.");
        if (physical.FirstHitBaseTimesPdif < 0)
            throw new ArgumentOutOfRangeException(nameof(physical), physical.FirstHitBaseTimesPdif, "FirstHitBaseTimesPdif must be ≥ 0.");
        if (physical.ExpectedDamage < 0)
            throw new ArgumentOutOfRangeException(nameof(physical), physical.ExpectedDamage, "ExpectedDamage must be ≥ 0.");

        // ---- §3.1 status gate, in order (WeaponLevel is not used by the magical part).
        if (ws.Kind != WsKind.Hybrid) return NotOk(WsStatus.Unsupported, "kind");
        if (!FtpComplete(ws)) return NotOk(WsStatus.Unsupported, "ftp");
        if (ws.Element is null) return NotOk(WsStatus.Unsupported, "element");

        var warnings = new List<WsWarning>(2);
        if (ws.Magical?.DStat is not null) warnings.Add(WsWarning.HybridDStatIgnored);
        if (caster.HasElementalWsDamageGear) warnings.Add(WsWarning.ElementalWsDamageIgnored);

        int d0 = (int)Math.Floor(physical.FirstHitBaseTimesPdif);
        var (macc, meva, p, scenarios, chainExpected) =
            Chain(ws, caster, enemy, conditions, d0, enemy.MagicDamageTakenPercent, lightOrDark: false);
        decimal magicalPart = physical.FirstHitRate * chainExpected;

        var breakdown = new MagicalWsBreakdown(0, 0m, 0, 0, 0, 0, d0, macc, meva, p, scenarios);
        return new WsDamageResult(WsStatus.Ok, null, physical.ExpectedDamage + magicalPart, physical.ExpectedDamage, magicalPart,
            warnings, breakdown) { ExpectedTpReturn = physical.ExpectedTpReturn };   // erratum G7: physical part only
    }

    // ================================================================ validation and status

    private static void ValidateMagical(WeaponSkill ws, WsCaster caster, WsConditions c)
    {
        if (caster.AffinityPercent is null) throw new ArgumentNullException(nameof(caster), "AffinityPercent is null.");
        if (caster.ObiElements is null) throw new ArgumentNullException(nameof(caster), "ObiElements is null.");
        if (caster.WscBonus is null) throw new ArgumentNullException(nameof(caster), "WscBonus is null.");
        if (caster.WeaponLevel is { } lv && (lv < 1 || lv > 119))
            throw new ArgumentOutOfRangeException(nameof(caster), lv, "WeaponLevel must be 1…119.");
        if (caster.MagicCritRateII < 0 || caster.MagicCritRateII > 100)
            throw new ArgumentOutOfRangeException(nameof(caster), caster.MagicCritRateII, "MagicCritRateII must be 0…100.");
        Percent(caster.WeaponSkillDamage, "WeaponSkillDamage");
        if (caster.WsPotencyBonus < 0 || caster.WsPotencyBonus > MaxPercentInput / 100m)
            throw new ArgumentOutOfRangeException(nameof(caster), caster.WsPotencyBonus, "WsPotencyBonus must be 0…10.");
        if (caster.AugmentedWsPotencyBonus < 0 || caster.AugmentedWsPotencyBonus > MaxPercentInput / 100m)
            throw new ArgumentOutOfRangeException(nameof(caster), caster.AugmentedWsPotencyBonus, "AugmentedWsPotencyBonus must be 0…10.");
        foreach (var (element, v) in caster.AffinityPercent) Percent(v, $"AffinityPercent[{element}]");

        if (!RankMevaMultiplier.ContainsKey(c.ResistanceRankPercent))
            throw new ArgumentOutOfRangeException(nameof(c), c.ResistanceRankPercent, "ResistanceRankPercent must be one of the S8 ranks.");
        // Erratum G1: Blunt damage taken is a signed damage-taken % (−100…1000); the other percents are 0…1000.
        if (c.BluntDamageTakenPercent < -100 || c.BluntDamageTakenPercent > MaxPercentInput)
            throw new ArgumentOutOfRangeException(nameof(c.BluntDamageTakenPercent), c.BluntDamageTakenPercent,
                $"BluntDamageTakenPercent must be −100…{MaxPercentInput}.");
        Percent(c.WsDamageBoostPercent, nameof(c.WsDamageBoostPercent));
        Percent(c.WsPotencyPercent, nameof(c.WsPotencyPercent));
        Percent(c.AugmentedWsPotencyPercent, nameof(c.AugmentedWsPotencyPercent));
        DefinedOrNull(c.Day, nameof(c.Day));
        DefinedOrNull(c.Storm, nameof(c.Storm));
        DefinedOrNull(c.Weather?.Element, "Weather.Element");

        // §3.6: RandomElement only for Starburst/Sunburst, and only Light or Dark.
        if (c.RandomElement is { } re)
        {
            if (!IsLightOrDarkRandom(ws))
                throw new ArgumentException($"RandomElement applies only to Starburst and Sunburst, not {ws.Name}.", nameof(c));
            if (re is not (Element.Light or Element.Dark))
                throw new ArgumentException($"RandomElement must be Light or Dark (got {re}).", nameof(c));
        }
    }

    private static void Percent(int v, string name)
    {
        if (v < 0 || v > MaxPercentInput)
            throw new ArgumentOutOfRangeException(name, v, $"{name} must be 0…{MaxPercentInput}.");
    }

    private static void DefinedOrNull(Element? e, string name)
    {
        if (e is { } x && !Enum.IsDefined(x)) throw new ArgumentOutOfRangeException(name, x, "Unknown element.");
    }

    private static WsDamageResult NotOk(WsStatus status, string reason) => new(status, reason, 0m, 0m, 0m, NoWarnings, null);

    private static bool FtpComplete(WeaponSkill ws) =>
        ws.Ftp.Count >= 3 && ws.Ftp[0] is not null && ws.Ftp[1] is not null && ws.Ftp[2] is not null;

    /// <summary>§3.6: Starburst and Sunburst pick Light or Dark at random.</summary>
    private static bool IsLightOrDarkRandom(WeaponSkill ws) =>
        string.Equals(ws.Name, "Starburst", StringComparison.OrdinalIgnoreCase)
        || string.Equals(ws.Name, "Sunburst", StringComparison.OrdinalIgnoreCase);

    // ================================================================ §3.3–§3.5

    private static readonly BaseStat[] WscAttributes = Enum.GetValues<BaseStat>();

    /// <summary>
    /// §3.3 with erratum G3: floor(Σ attribute × (ws WSC + gear WscBonus)), one floor over the whole sum. The catalog
    /// guarantees the WS keys are "STR".."CHR"; a gear key outside them is ignored, as in spec 04.
    /// </summary>
    private static int MagicalWsc(IReadOnlyDictionary<string, decimal> wsc, WsCaster c)
    {
        decimal sum = 0;
        foreach (var stat in WscAttributes)
        {
            string key = stat.ToString();
            decimal w = (wsc.TryGetValue(key, out var x) ? x : 0) + (c.WscBonus.TryGetValue(key, out var y) ? y : 0);
            if (w != 0) sum += c.Attribute(stat) * w;
        }
        return (int)Math.Floor(sum);
    }

    /// <summary>§3.4.1 (S1): weapon base value from the weapon's item level.</summary>
    internal static int WeaponBase(int weaponLevel) => weaponLevel >= 100
        ? 152 + (int)Math.Floor((weaponLevel - 99) * 2.45m)
        : 5 + (int)Math.Floor((weaponLevel - 1) * 1.5m);

    private static bool EnemyHas(BaseStat stat) => stat is BaseStat.VIT or BaseStat.AGI or BaseStat.INT or BaseStat.MND or BaseStat.CHR;

    private static int EnemyAttribute(EnemyStats e, BaseStat stat) => stat switch
    {
        BaseStat.VIT => e.Vit, BaseStat.AGI => e.Agi, BaseStat.INT => e.Int, BaseStat.MND => e.Mnd, BaseStat.CHR => e.Chr,
        _ => 0,
    };

    // ================================================================ §3.10 magic accuracy and hit rate

    /// <summary>§3.10.1 / S5: the dINT term of magic accuracy (truncation toward zero).</summary>
    internal static int DStatMAcc(int d) => d switch
    {
        <= -70 => -30,
        < -30 => -20 + (d + 30) / 4,
        < -10 => -10 + (d + 10) / 2,
        <= 10 => d,
        <= 30 => 10 + (d - 10) / 2,
        < 70 => 20 + (d - 30) / 4,
        _ => 30,
    };

    /// <summary>§3.10.3 / S7: magic hit rate in percent, 5…95.</summary>
    internal static int MagicHitRatePercent(int dMAcc)
    {
        int hit = dMAcc < 0 ? 50 + FloorDiv(dMAcc, 2) : 50 + dMAcc;
        return Math.Clamp(hit, 5, 95);
    }

    // ================================================================ §3.12 day and weather

    /// <summary>§3.12.1 (S15): Fire → Ice → Wind → Earth → Lightning → Water → Fire; Light and Dark oppose each other.</summary>
    private static bool Penalizes(Element source, Element target) => (source, target) switch
    {
        (Element.Light, Element.Dark) or (Element.Dark, Element.Light) => true,
        (Element.Fire, Element.Ice) or (Element.Ice, Element.Wind) or (Element.Wind, Element.Earth)
            or (Element.Earth, Element.Lightning) or (Element.Lightning, Element.Water) or (Element.Water, Element.Fire) => true,
        _ => false,
    };

    /// <summary>
    /// §3.12: every day/weather outcome for a WS of <paramref name="element"/> as (capped DW%, probability), in the order
    /// day proc (yes, no), weather proc (yes, no). Outcomes with probability 0 are left out.
    /// </summary>
    internal static IReadOnlyList<(int Percent, decimal Probability)> DayWeather(Element element, WsConditions conditions,
        IReadOnlySet<Element> obiElements, bool twilightCape)
    {
        Span<(int, decimal)> buffer = stackalloc (int, decimal)[4];
        int n = DayWeather(element, conditions.Day, conditions.Weather, conditions.Storm, obiElements, twilightCape, false, buffer);
        var result = new List<(int, decimal)>(n);
        for (int i = 0; i < n; i++) result.Add(buffer[i]);
        return result;
    }

    /// <summary>
    /// §3.12 without allocation (shared with spec 08): writes the outcomes into <paramref name="dest"/> (length ≥ 4) in the same
    /// order and returns their count. <paramref name="forceAll"/> forces the day and weather procs of every element (spec 08 Helix).
    /// </summary>
    internal static int DayWeather(Element element, Element? day, WeatherCondition? areaWeather, Element? storm,
        IReadOnlySet<Element> obiElements, bool twilightCape, bool forceAll, Span<(int Percent, decimal Probability)> dest)
    {
        // Day source.
        int dayTerm = 0; decimal dayP = 0; bool dayMatches = false;
        if (day is { } d)
        {
            if (d == element) { dayTerm = 10; dayMatches = true; }
            else if (Penalizes(d, element)) dayTerm = -10;
            if (dayTerm != 0) dayP = forceAll || obiElements.Contains(d) ? 1m : 1m / 5m;
        }

        // Weather source: a storm replaces area weather as single weather (§2.4, A10).
        Element? weatherElement = storm ?? areaWeather?.Element;
        bool isDouble = storm is null && areaWeather is not null && areaWeather.Double;
        int weatherTerm = 0; decimal weatherP = 0; bool weatherMatches = false;
        if (weatherElement is { } we)
        {
            int size = isDouble ? 25 : 10;
            if (we == element) { weatherTerm = size; weatherMatches = true; }
            else if (Penalizes(we, element)) weatherTerm = -size;
            if (weatherTerm != 0) weatherP = forceAll || obiElements.Contains(we) ? 1m : 1m / 3m;
        }

        int n = 0;
        for (int dy = 1; dy >= 0; dy--)
        {
            decimal pd = dy == 1 ? dayP : 1 - dayP;
            if (pd <= 0) continue;
            for (int wy = 1; wy >= 0; wy--)
            {
                decimal pw = wy == 1 ? weatherP : 1 - weatherP;
                if (pw <= 0) continue;
                bool dayProc = dy == 1, weatherProc = wy == 1;
                int dw = (dayProc ? dayTerm : 0) + (weatherProc ? weatherTerm : 0);
                if (twilightCape && ((dayProc && dayMatches) || (weatherProc && weatherMatches))) dw += 5;
                dest[n++] = (Math.Min(40, dw), pd * pw);
            }
        }
        return n;
    }

    // ================================================================ §4 chain and expected value

    private static (int MAcc, int MEva, decimal P, IReadOnlyList<WsScenario> Scenarios, decimal Expected) Chain(
        WeaponSkill ws, WsCaster caster, EnemyStats enemy, WsConditions c, int d0, int tmdaPercent, bool lightOrDark)
    {
        // §3.10 magic accuracy and hit rate.
        int macc = caster.MagicAccuracy + caster.MagicAccuracySkill + caster.WeaponTypeSkill + DStatMAcc(caster.Int - enemy.Int) + 100;
        int meva = ElementalMagicEvasion(enemy.MagicEvasion, c.ResistanceRankPercent);
        int rank = c.ResistanceRankPercent;
        decimal p = MagicHitRate(macc, meva, rank);

        // §3.11 resist states: (divisor as a power of two, probability). RRR adds one more halving at rank ≤ 50.
        Span<(int Shift, decimal P)> states = stackalloc (int, decimal)[4];
        int stateCount = ResistStates(rank, p, states);

        // §3.15 Magic Critical Hit II.
        decimal mcritP = caster.MagicCritRateII / 100m;

        // §3.6 elements.
        Span<(Element E, decimal P)> elements = stackalloc (Element, decimal)[2];
        int elementCount;
        if (lightOrDark && c.RandomElement is null) { elements[0] = (Element.Light, 0.5m); elements[1] = (Element.Dark, 0.5m); elementCount = 2; }
        else { elements[0] = (lightOrDark ? c.RandomElement!.Value : ws.Element!.Value, 1m); elementCount = 1; }

        var scenarios = new List<WsScenario>(elementCount * 4 * stateCount * 2);
        decimal expected = 0;
        for (int ei = 0; ei < elementCount; ei++)
        {
            var (element, pe) = elements[ei];
            long afterAffinity = MulFloor(d0, 100 + caster.Affinity(element), 100);   // step 2
            long afterStaff = afterAffinity;                                           // step 3: Staff 1.0 (§3.9)
            var dws = DayWeather(element, c, caster.ObiElements, caster.TwilightCape);
            for (int di = 0; di < dws.Count; di++)
            {
                var (dw, pdw) = dws[di];
                for (int si = 0; si < stateCount; si++)
                {
                    var (shift, ps) = states[si];
                    // Steps 4 and 5: resist then RRR, each a halving (or ×1/16 at rank 5).
                    long x = Resist(afterStaff, shift, rank);
                    x = MulFloor(x, 100 + dw, 100);                                     // 6 day & weather
                    x = MulFloor(x, 100 + caster.MagicAttackBonus, 100 + enemy.MagicDefense); // 7 MAB/MDB
                    x = MulFloor(x, 100 + tmdaPercent, 100);                           // 8 TMDA
                    decimal resistFactor = 1m / (1L << shift);
                    for (int mc = 1; mc >= 0; mc--)
                    {
                        decimal pm = mc == 1 ? mcritP : 1 - mcritP;
                        decimal prob = pe * pdw * ps * pm;
                        if (prob <= 0) continue;
                        long y = mc == 1 ? MulFloor(x, 5, 4) : x;                       // 9 MCrit II
                        y = MulFloor(y, 100 + caster.WeaponSkillDamage, 100);           // 10 WSD
                        //                                                                 11 potency multipliers: 1.0
                        y = MulFloor(y, 100 + c.WsDamageBoostPercent, 100);             // 12 WSD Boost JT
                        if (caster.WsPotencyBonus == 0 && caster.AugmentedWsPotencyBonus == 0)
                        {
                            y = MulFloor(y, 100 + c.WsPotencyPercent, 100);             // 13 WS potency
                            y = MulFloor(y, 100 + c.AugmentedWsPotencyPercent, 100);    // 14 augmented potency
                        }
                        else                                                             // 13–14 with spec 07 item terms (X3)
                            y = ItemEffects.ItemEffectResolver.ApplyPotency(y,
                                c.WsPotencyPercent / 100m + caster.WsPotencyBonus,
                                c.AugmentedWsPotencyPercent / 100m + caster.AugmentedWsPotencyBonus);
                        int damage = (int)y;
                        scenarios.Add(new WsScenario(element, dw, resistFactor, mc == 1, prob, damage));
                        expected += prob * damage;
                    }
                }
            }
        }
        return (macc, meva, p, scenarios, expected);
    }

    /// <summary>§3.10.2: enemy magic evasion after the resistance-rank multiplier, floored (shared with specs 08, 09).</summary>
    internal static int ElementalMagicEvasion(int magicEvasion, int rank) =>
        (int)Math.Floor(magicEvasion * RankMevaMultiplier[rank]);

    /// <summary>§3.10.3 as a fraction: rank 10 is a fixed 5%, otherwise <see cref="MagicHitRatePercent"/> / 100 (shared with specs 08, 09).</summary>
    internal static decimal MagicHitRate(int magicAccuracy, int magicEvasion, int rank) =>
        rank == 10 ? 0.05m : MagicHitRatePercent(magicAccuracy - magicEvasion) / 100m;

    /// <summary>
    /// §3.11 resist states for hit rate <paramref name="p"/> (shared with specs 08, 09): writes (halvings, probability) into
    /// <paramref name="dest"/> (length ≥ 4) and returns the count. RRR adds one halving at rank ≤ 50; rank 5 is a fixed 1/16.
    /// </summary>
    internal static int ResistStates(int rank, decimal p, Span<(int Shift, decimal P)> dest)
    {
        if (rank == 5) { dest[0] = (4, 1m); return 1; }
        int rrr = rank <= 50 ? 1 : 0;
        decimal q = 1 - p;
        dest[0] = (0 + rrr, p);
        dest[1] = (1 + rrr, p * q);
        dest[2] = (2 + rrr, p * q * q);
        dest[3] = (3 + rrr, q * q * q);
        return 4;
    }

    /// <summary>§4 steps 4–5 for one resist state of <see cref="ResistStates"/>: ×1/16 at rank 5, else <see cref="Halve"/>.</summary>
    internal static long Resist(long x, int shift, int rank) => rank == 5 ? FloorDiv(x, 16) : Halve(x, shift, rank <= 50);

    /// <summary>Resist (shift − rrr halvings) then RRR (one halving), each floored separately (§4 steps 4 and 5).</summary>
    internal static long Halve(long x, int shift, bool rrr)
    {
        int resistShift = rrr ? shift - 1 : shift;
        x = FloorDiv(x, 1L << resistShift);
        if (rrr) x = FloorDiv(x, 2);
        return x;
    }

    internal static long MulFloor(long x, long num, long den) => FloorDiv(x * num, den);

    internal static long FloorDiv(long a, long b)
    {
        long q = a / b;
        return (a % b != 0 && (a < 0) != (b < 0)) ? q - 1 : q;
    }

    private static int FloorDiv(int a, int b) => (int)FloorDiv((long)a, b);
}
