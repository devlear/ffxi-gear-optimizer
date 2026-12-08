using FFXIGearOptimizer.Engine.Buffs;
using FFXIGearOptimizer.Engine.Enemies;
using Ws = FFXIGearOptimizer.Engine.WeaponSkills.WeaponSkillCalculator;

namespace FFXIGearOptimizer.Engine.Spells;

/// <summary>Spec 08 §3.1.</summary>
public enum SpellStatus { Ok, MissingData, Unsupported }

/// <summary>Non-fatal notes on a spell result (spec 08 §5.3).</summary>
public enum SpellWarning
{
    /// <summary>dINT &lt; 0 on a banded spell: band 0's V and M were used ([A1]).</summary>
    NegativeDInt,
    /// <summary>Kaustra's dINT was above its cap (300) and was capped.</summary>
    KaustraDIntCapped,
}

/// <summary>One combination of day/weather procs, resist state and Magic Critical Hit II (spec 08 §4).</summary>
/// <param name="DayWeatherPercent">The capped DW% (40 at the cap; negative for a penalty).</param>
/// <param name="ResistFactor">Resist × RRR (e.g. 0.25 for a 1/2 state at rank 50).</param>
/// <param name="Damage">The floored damage of this scenario.</param>
public sealed record SpellScenario(int DayWeatherPercent, decimal ResistFactor, bool MagicCritII, decimal Probability, int Damage);

/// <summary>The intermediate values of one cast (spec 08 §5.3).</summary>
/// <param name="D">Base damage of §3.2–§3.5.</param>
/// <param name="MagicEvasion">Enemy magic evasion after the resistance-rank multiplier.</param>
/// <param name="HitRate">Magic hit rate as a fraction (0.05…0.95).</param>
/// <param name="MagicBurstPercent">MB% (§3.7), null without a burst.</param>
/// <param name="MagicBurstBonusPercent">MBB% (§3.7), null without a burst.</param>
/// <param name="Mtdr">Multiple-target damage reduction (§3.9); 1 for single-target spells.</param>
public sealed record SpellBreakdown(int D, int MagicAccuracy, int MagicEvasion, decimal HitRate,
    int? MagicBurstPercent, int? MagicBurstBonusPercent, decimal Mtdr, IReadOnlyList<SpellScenario> Scenarios);

/// <summary>
/// The expected damage of one cast on one target (spec 08 §5.3). <see cref="ExpectedDamage"/> is 0 and <see cref="Breakdown"/>
/// null unless <see cref="Status"/> is <see cref="SpellStatus.Ok"/>.
/// </summary>
/// <param name="Reason">Why the status is not Ok (<c>UnknownSpell</c>, <c>QuickDrawNeedsGun</c>, <c>dInt[2].m</c>, …); null when Ok.</param>
public sealed record SpellResult(SpellStatus Status, string? Reason, decimal ExpectedDamage,
    IReadOnlyList<SpellWarning> Warnings, SpellBreakdown? Breakdown);

/// <summary>
/// Spec 08: expected damage of a damage spell. Magic accuracy, evasion, hit rate, resist states, RRR, day and weather and the
/// integer floor helpers are spec 05's (<see cref="WeaponSkills.WeaponSkillCalculator"/>). Every multiplication is floored.
/// </summary>
public static class SpellCalculator
{
    private static readonly IReadOnlyList<SpellWarning> NoWarnings = [];
    private const int MaxPercentInput = 1000;

    /// <summary>Spec 08: one cast of <paramref name="spell"/> on one target, with its breakdown.</summary>
    public static SpellResult Compute(Spell spell, SpellCaster caster, EnemyStats enemy, SpellConditions conditions)
    {
        Validate(spell, caster, enemy, conditions);
        var scenarios = new List<SpellScenario>(32);
        var info = Evaluate(spell, caster, enemy, conditions, scenarios, out decimal expected);
        if (info.Status != SpellStatus.Ok)
            return NotOk(info.Status, info.BandIndex >= 0 ? $"dInt[{info.BandIndex}].{info.Reason}" : info.Reason!);

        IReadOnlyList<SpellWarning> warnings = NoWarnings;
        if (info.NegativeDInt) warnings = [SpellWarning.NegativeDInt];
        else if (info.KaustraCapped) warnings = [SpellWarning.KaustraDIntCapped];
        var breakdown = new SpellBreakdown(info.D, info.MAcc, info.MEva, info.HitRate,
            info.Burst ? info.MbPercent : null, info.Burst ? info.MbbPercent : null, info.MtdrPercent / 100m, scenarios);
        return new SpellResult(SpellStatus.Ok, null, expected, warnings, breakdown);
    }

    /// <summary>
    /// The optimizer's hot path: the same number as <see cref="Compute(Spell, SpellCaster, EnemyStats, SpellConditions)"/>'s
    /// <see cref="SpellResult.ExpectedDamage"/> (0 for a non-Ok status), without allocating.
    /// </summary>
    public static decimal ExpectedDamage(Spell spell, SpellCaster caster, EnemyStats enemy, SpellConditions conditions)
    {
        Validate(spell, caster, enemy, conditions);
        var info = Evaluate(spell, caster, enemy, conditions, null, out decimal expected);
        return info.Status == SpellStatus.Ok ? expected : 0m;
    }

    /// <summary>
    /// Spec 08 erratum S1: one cast of the spell named <paramref name="spellName"/> (case-insensitive) from <see cref="GameData.Spells"/>.
    /// </summary>
    /// <param name="data">The loaded data; its <see cref="GameData.Spells"/> is the spell catalog.</param>
    /// <param name="spellName">The spell's name as in <c>spell_damage.json</c>, e.g. "Fire VI".</param>
    /// <returns>
    /// <see cref="SpellStatus.MissingData"/> with reason <c>spell_damage.json</c> when <paramref name="data"/> was loaded without that
    /// file (checked first); <see cref="SpellStatus.Unsupported"/> with reason <c>UnknownSpell</c> when the name is not in the catalog;
    /// otherwise the same result as <see cref="Compute(Spell, SpellCaster, EnemyStats, SpellConditions)"/>.
    /// </returns>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A caster or condition value is out of range (§5.2, erratum S2); checked
    /// before the lookup, so an unknown name does not hide an invalid input.</exception>
    /// <exception cref="ArgumentException">A condition does not apply to the spell found (Futae/Innin, burst on Quick Draw).</exception>
    public static SpellResult Compute(GameData data, string spellName, SpellCaster caster, EnemyStats enemy, SpellConditions conditions)
    {
        var spell = Lookup(data, spellName, caster, enemy, conditions, out var status, out var reason);
        return spell is null ? NotOk(status, reason!) : Compute(spell, caster, enemy, conditions);
    }

    /// <summary>
    /// Spec 08 erratum S1: the expected damage of the spell named <paramref name="spellName"/>, as
    /// <see cref="Compute(GameData, string, SpellCaster, EnemyStats, SpellConditions)"/>. Returns 0 for <c>spell_damage.json</c>
    /// (no catalog) and <c>UnknownSpell</c>; otherwise the same number as
    /// <see cref="ExpectedDamage(Spell, SpellCaster, EnemyStats, SpellConditions)"/>, without allocating.
    /// </summary>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A caster or condition value is out of range, checked before the lookup.</exception>
    /// <exception cref="ArgumentException">A condition does not apply to the spell found.</exception>
    public static decimal ExpectedDamage(GameData data, string spellName, SpellCaster caster, EnemyStats enemy, SpellConditions conditions)
    {
        var spell = Lookup(data, spellName, caster, enemy, conditions, out _, out _);
        return spell is null ? 0m : ExpectedDamage(spell, caster, enemy, conditions);
    }

    private static Spell? Lookup(GameData data, string spellName, SpellCaster caster, EnemyStats enemy, SpellConditions conditions,
        out SpellStatus status, out string? reason)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(spellName);
        ValidateInputs(caster, enemy, conditions);   // review M1: before the lookup
        status = SpellStatus.Ok;
        reason = null;
        if (data.Spells is null) { status = SpellStatus.MissingData; reason = "spell_damage.json"; return null; }
        var spell = data.Spells.Find(spellName);
        if (spell is null) { status = SpellStatus.Unsupported; reason = "UnknownSpell"; }
        return spell;
    }

    private static SpellResult NotOk(SpellStatus status, string reason) => new(status, reason, 0m, NoWarnings, null);

    // ================================================================ unit pieces (spec 08 §3.4, §3.7, §3.9)

    /// <summary>§3.7: MB% = 135 + 10 × (steps − 2) + the resistance-rank bonus.</summary>
    internal static int MagicBurstPercent(int steps, int rank) => 135 + 10 * (steps - 2) + rank switch
    {
        150 => 150, 130 => 115, 115 => 85, 100 => 60, 85 => 50, 70 => 40, 60 => 15, 50 => 5, _ => 0,
    };

    /// <summary>§3.9 in percent: 100 for one target, 90 − 5T for 2–9, 40 from 10.</summary>
    private static int MtdrPercent(int targets) => targets <= 1 ? 100 : targets < 10 ? 90 - 5 * targets : 40;

    /// <summary>§3.9: MTDR of an area spell on <paramref name="targets"/> targets.</summary>
    internal static decimal Mtdr(int targets) => MtdrPercent(targets) / 100m;

    /// <summary>§3.4: (200 + clamp(skill, min, max) − min) / 200.</summary>
    internal static decimal SkillPotency(int skill, int min, int max) => SkillPotencyNumerator(skill, min, max) / 200m;

    private static int SkillPotencyNumerator(int skill, int min, int max) => 200 + Math.Clamp(skill, min, max) - min;

    // ================================================================ validation (§5.2, §7)

    private static void Validate(Spell spell, SpellCaster caster, EnemyStats enemy, SpellConditions c)
    {
        ArgumentNullException.ThrowIfNull(spell);
        ValidateInputs(caster, enemy, c);
        if (spell.Family != SpellFamily.Ninjutsu && (c.Futae || c.InninPercent != 0))
            throw new ArgumentException("Futae and Innin apply only to ninjutsu.", nameof(c));
        if (spell.Family == SpellFamily.QuickDraw && c.MagicBurstSteps is not null)
            throw new ArgumentException("Quick Draw cannot magic burst (spec 08 [A16]).", nameof(c));
    }

    /// <summary>The checks that do not depend on the spell (§5.2 with erratum S2).</summary>
    private static void ValidateInputs(SpellCaster caster, EnemyStats enemy, SpellConditions c)
    {
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(enemy);
        ArgumentNullException.ThrowIfNull(c);
        if (caster.AffinityPercent is null) throw new ArgumentNullException(nameof(caster), "AffinityPercent is null.");
        if (caster.ObiElements is null) throw new ArgumentNullException(nameof(caster), "ObiElements is null.");
        if (caster.MagicCritRateII < 0 || caster.MagicCritRateII > 100)
            throw new ArgumentOutOfRangeException(nameof(caster), caster.MagicCritRateII, "MagicCritRateII must be 0…100.");

        if (!Ws.RankMevaMultiplier.ContainsKey(c.ResistanceRankPercent))
            throw new ArgumentOutOfRangeException(nameof(c), c.ResistanceRankPercent, "ResistanceRankPercent must be one of the S8 ranks.");
        if (c.MagicBurstSteps is { } steps) Range(steps, 2, 10, nameof(c.MagicBurstSteps));
        Range(c.Targets, 1, int.MaxValue, nameof(c.Targets));
        Range(c.EbullienceMagicDamage, 0, 40, nameof(c.EbullienceMagicDamage));
        Range(c.FutaeMagicDamage, 0, int.MaxValue, nameof(c.FutaeMagicDamage));
        if (c.InninPercent != 0) Range(c.InninPercent, 10, 30, nameof(c.InninPercent));
        Range(c.CumulativeMagicPercent, 0, 25, nameof(c.CumulativeMagicPercent));
        if (c.CumulativeMagicPercent % 5 != 0)
            throw new ArgumentOutOfRangeException(nameof(c), c.CumulativeMagicPercent, "CumulativeMagicPercent must be a multiple of 5.");
        Range(c.HelixMerits, 0, 5, nameof(c.HelixMerits));
        Range(c.HelixBaseDamageBonus, 0, int.MaxValue, nameof(c.HelixBaseDamageBonus));
        Range(c.QuickDrawJobPointDamage, 0, 40, nameof(c.QuickDrawJobPointDamage));
        Range(c.ExtraPotencyPercent, -100, MaxPercentInput, nameof(c.ExtraPotencyPercent));
        Range(c.ExtraAffinityPercent, -100, int.MaxValue, nameof(c.ExtraAffinityPercent));
        Range(c.ExtraMagicAttackBonus, -100, int.MaxValue, nameof(c.ExtraMagicAttackBonus));
        Range(c.ExtraMagicAccuracy, -1000, 1000, nameof(c.ExtraMagicAccuracy));
        Range(c.ExtraMagicDamage, -1000, 1000, nameof(c.ExtraMagicDamage));
        DefinedOrNull(c.Day, nameof(c.Day));
        DefinedOrNull(c.Storm, nameof(c.Storm));
        DefinedOrNull(c.Weather?.Element, "Weather.Element");
        DefinedOrNull(c.CumulativeElement, nameof(c.CumulativeElement));
    }

    private static void Range(int v, int min, int max, string name)
    {
        if (v < min || v > max) throw new ArgumentOutOfRangeException(name, v, $"{name} must be {min}…{max}.");
    }

    private static void DefinedOrNull(Element? e, string name)
    {
        if (e is { } x && (uint)x > (uint)Element.Dark) throw new ArgumentOutOfRangeException(name, x, "Unknown element.");
    }

    // ================================================================ evaluation

    private struct Info
    {
        public SpellStatus Status;
        public string? Reason;      // a literal; the band field name when BandIndex ≥ 0
        public int BandIndex;
        public int D, MAcc, MEva, MbPercent, MbbPercent, MtdrPercent;
        public decimal HitRate;
        public bool Burst, NegativeDInt, KaustraCapped;
    }

    private static Info Fail(SpellStatus status, string reason, int bandIndex = -1) =>
        new() { Status = status, Reason = reason, BandIndex = bandIndex };

    private static bool IsBlackMagic(SpellFamily f) =>
        f is SpellFamily.Nuke or SpellFamily.Ja or SpellFamily.Helix or SpellFamily.Kaustra or SpellFamily.Impact;

    /// <summary>§3–§4. Adds scenarios to <paramref name="sink"/> when given; allocates nothing itself.</summary>
    private static Info Evaluate(Spell spell, SpellCaster caster, EnemyStats enemy, SpellConditions c, List<SpellScenario>? sink,
        out decimal expected)
    {
        expected = 0;
        var family = spell.Family;
        var element = spell.Element;
        int dInt = caster.Int - enemy.Int;
        var info = new Info { BandIndex = -1 };

        // ---- §3.2–§3.5 base damage D.
        long d;
        switch (family)
        {
            case SpellFamily.Nuke or SpellFamily.Ja or SpellFamily.Helix or SpellFamily.Impact:
            {
                var bands = spell.DIntBands;
                if (bands is null || bands.Count == 0) return Fail(SpellStatus.MissingData, "dInt");
                int idx = 0;
                if (dInt >= 0)
                    for (int i = 1; i < bands.Count; i++)
                        if (bands[i].From <= dInt) idx = i;
                var band = bands[idx];
                if (band.V is not { } v) return Fail(SpellStatus.MissingData, "v", idx);
                if (band.M is not { } m) return Fail(SpellStatus.MissingData, "m", idx);
                int extra = c.ExtraMagicDamage + (c.Ebullience ? c.EbullienceMagicDamage : 0)
                            + (family == SpellFamily.Helix ? c.HelixBaseDamageBonus : 0);
                d = Math.Max(0, (long)Math.Floor(caster.MagicDamage + extra + v + (dInt - band.From) * m));   // erratum S3
                if (dInt < 0) info.NegativeDInt = true;   // [A1]
                break;
            }
            case SpellFamily.Kaustra:
            {
                var k = spell.Kaustra;
                if (k is null) return Fail(SpellStatus.MissingData, "kaustra");
                if (k.LevelFactor is not { } lf) return Fail(SpellStatus.MissingData, "kaustra.levelFactor");
                if (k.Constant is not { } constant) return Fail(SpellStatus.MissingData, "kaustra.constant");
                if (k.DIntFactor is not { } df) return Fail(SpellStatus.MissingData, "kaustra.dIntFactor");
                if (k.DIntCap is not { } cap) return Fail(SpellStatus.MissingData, "kaustra.dIntCap");
                decimal level = Math.Floor(lf * 99 * 10) / 10;                                   // S12: floored to one decimal
                if (dInt > cap) info.KaustraCapped = true;
                int extraK = (c.Ebullience ? c.EbullienceMagicDamage : 0) + c.ExtraMagicDamage;   // [A3]
                d = Math.Max(0, (long)Math.Floor(level * (constant + extraK + Math.Floor(df * Math.Min(dInt, cap)))));
                break;
            }
            case SpellFamily.Ninjutsu:
            {
                var n = spell.Ninjutsu;
                if (n is null) return Fail(SpellStatus.MissingData, "ninjutsu");
                if (n.V is not { } v) return Fail(SpellStatus.MissingData, "ninjutsu.v");
                if (n.M is not { } m) return Fail(SpellStatus.MissingData, "ninjutsu.m");
                if (caster.NinMain && n.SkillMin is null) return Fail(SpellStatus.MissingData, "ninjutsu.skillMin");
                if (caster.NinMain && n.SkillMax is null) return Fail(SpellStatus.MissingData, "ninjutsu.skillMax");
                int extra = c.ExtraMagicDamage + (c.Futae ? c.FutaeMagicDamage : 0);
                // Erratum S8: + the "Elemental Ninjutsu Effect" job point magic damage.
                d = Math.Max(0, (long)Math.Floor(v + caster.MagicDamage + caster.NinjutsuMagicDamageJp + extra + dInt * m));
                break;
            }
            default: // QuickDraw
            {
                if (caster.GunDamage is not { } gun) return Fail(SpellStatus.Unsupported, "QuickDrawNeedsGun");
                if (caster.BulletDamage is not { } bullet) return Fail(SpellStatus.Unsupported, "QuickDrawNeedsBullet");
                if (spell.QuickDrawGearMultiplier is not { } mult) return Fail(SpellStatus.MissingData, "quickDraw.gearMultiplier");
                long qd = caster.QuickDrawDamage + c.QuickDrawJobPointDamage;
                long inner = ((long)(gun + bullet) * mult + qd) * (100 + caster.QuickDrawDamagePercent);
                d = Ws.FloorDiv(inner + 100L * caster.MagicDamage, 100);
                break;
            }
        }
        info.D = checked((int)d);   // erratum S2 / review M4

        // ---- §3.6 magic accuracy and hit rate.
        bool black = IsBlackMagic(family);
        bool quickDraw = family == SpellFamily.QuickDraw;
        Element? weatherElement = c.Storm ?? c.Weather?.Element;
        bool klimaform = black && c.Klimaform && weatherElement == element;   // [A8]
        bool burst = c.MagicBurstSteps is not null;
        int skillTerm = spell.Skill switch
        {
            SpellSkill.Elemental => caster.ElementalMagicSkill,
            SpellSkill.Dark => caster.DarkMagicSkill,
            SpellSkill.Ninjutsu => caster.NinjutsuSkill,
            _ => 0,
        };
        int dStat = family switch
        {
            SpellFamily.Ninjutsu => 0,
            SpellFamily.QuickDraw => Ws.DStatMAcc(caster.Agi - enemy.Agi),
            _ => Ws.DStatMAcc(dInt),
        };
        int macc = caster.MagicAccuracy + caster.MagicAccuracySkill + skillTerm + dStat + spell.MagicAccuracyBonus
                   + (quickDraw ? caster.QuickDrawMagicAccuracy : 0)
                   + (klimaform ? 15 : 0)
                   + (burst ? caster.MagicBurstAccuracy : 0)
                   + c.ExtraMagicAccuracy
                   // Errata S7–S9: the BLM merit follows the spell's data skill (Elemental only); the NIN merit applies to ninjutsu.
                   + (spell.Skill == SpellSkill.Elemental ? caster.ElementalMagicAccuracyMerit : 0)
                   + (family == SpellFamily.Ninjutsu ? caster.NinjutsuMagicAccuracyMerit : 0);
        int rank = c.ResistanceRankPercent;
        int meva = Ws.ElementalMagicEvasion(enemy.MagicEvasion, rank);
        decimal p = Ws.MagicHitRate(macc, meva, rank);
        info.MAcc = macc;
        info.MEva = meva;
        info.HitRate = p;

        // ---- §3.7 magic burst, §3.9 MTDR.
        info.Burst = burst;
        if (burst)
        {
            info.MbPercent = MagicBurstPercent(c.MagicBurstSteps!.Value, rank);
            info.MbbPercent = 100 + caster.MagicBurstDamage;
        }
        info.MtdrPercent = spell.Aoe ? MtdrPercent(c.Targets) : 100;   // [A17]

        // ---- resist states (spec 05 §3.11): (halvings, probability); RRR adds one at rank ≤ 50; rank 5 is a fixed 1/16.
        Span<(int Shift, decimal P)> states = stackalloc (int, decimal)[4];
        int stateCount = Ws.ResistStates(rank, p, states);

        // ---- §3.8 day and weather.
        Span<(int Percent, decimal Probability)> dws = stackalloc (int, decimal)[4];
        int dwCount = Ws.DayWeather(element, c.Day, c.Weather, c.Storm, caster.ObiElements, caster.TwilightCape,
            forceAll: family == SpellFamily.Helix, dws);

        // ---- terms of §3.10, §4.
        int affinity = caster.Affinity(element) + c.ExtraAffinityPercent;
        int mab = caster.MagicAttackBonus + c.ExtraMagicAttackBonus + (family == SpellFamily.Ninjutsu ? caster.NinjutsuMagicAttack : 0);
        int mdb = enemy.MagicDefense;
        int tmda = enemy.MagicDamageTakenPercent;
        int cumulative = c.CumulativeElement == element ? c.CumulativeMagicPercent : 0;
        decimal mcritP = quickDraw ? 0m : caster.MagicCritRateII / 100m;   // [A16]

        long start = d;
        if (!quickDraw)
        {
            if (spell.Aoe) start = Ws.MulFloor(start, info.MtdrPercent, 100);   // 2 MTDR
            start = Ws.MulFloor(start, 100 + affinity, 100);                     // 4 affinity (3: staff ×1)
        }

        for (int di = 0; di < dwCount; di++)
        {
            var (dw, pdw) = dws[di];
            for (int si = 0; si < stateCount; si++)
            {
                var (shift, ps) = states[si];
                long x = Ws.Resist(start, shift, rank);                                             // resist, RRR
                decimal resistFactor = 1m / (1L << shift);
                if (quickDraw)
                {
                    // S10 order: resist, RRR, staff, day & weather, MAB/MDB, affinity, then potencies.
                    x = Ws.MulFloor(x, 100 + dw, 100);
                    x = Ws.MulFloor(x, 100 + mab, 100 + mdb);
                    x = Ws.MulFloor(x, 100 + affinity, 100);
                    x = Ws.MulFloor(x, 100 + cumulative, 100);
                    x = Ws.MulFloor(x, 100 + c.ExtraPotencyPercent, 100);
                    Add(sink, ref expected, dw, resistFactor, false, pdw * ps, x);
                    continue;
                }
                if (burst)
                {
                    x = Ws.MulFloor(x, info.MbPercent, 100);                     // 7 MB
                    x = Ws.MulFloor(x, info.MbbPercent, 100);                    // 8 MBB
                }
                x = Ws.MulFloor(x, 100 + dw, 100);                               // 9 day & weather
                x = Ws.MulFloor(x, 100 + mab, 100 + mdb);                        // 10 MAB/MDB
                x = Ws.MulFloor(x, 100 + tmda, 100);                             // 11 TMDA
                for (int mc = 1; mc >= 0; mc--)
                {
                    decimal pm = mc == 1 ? mcritP : 1 - mcritP;
                    long y = mc == 1 ? Ws.MulFloor(x, 5, 4) : x;                  // 12 MCrit II
                    y = family == SpellFamily.Ninjutsu
                        ? NinjutsuPotency(y, spell, caster, c, cumulative)
                        : SpellPotency(y, family, caster, c, klimaform, cumulative);
                    Add(sink, ref expected, dw, resistFactor, mc == 1, pdw * ps * pm, y);
                }
            }
        }
        return info;
    }

    /// <summary>§4 step 13+, spells: Ebullience, Klimaform, Cumulative, Helix merits, Extra ([A7]).</summary>
    private static long SpellPotency(long y, SpellFamily family, SpellCaster caster, SpellConditions c, bool klimaform, int cumulative)
    {
        if (c.Ebullience) y = Ws.MulFloor(y, 120 + caster.EbullienceBonus, 100);   // [A9]: every family here is Black Magic
        if (klimaform) y = Ws.MulFloor(y, 100 + caster.KlimaformDamagePercent, 100);
        y = Ws.MulFloor(y, 100 + cumulative, 100);
        if (family == SpellFamily.Helix) y = Ws.MulFloor(y, 100 + 2 * c.HelixMerits, 100);
        return Ws.MulFloor(y, 100 + c.ExtraPotencyPercent, 100);
    }

    /// <summary>§4 step 13+, ninjutsu: Skill Potency, Futae, Innin, Ninjutsu Damage%, Cumulative, Extra ([A7]).</summary>
    private static long NinjutsuPotency(long y, Spell spell, SpellCaster caster, SpellConditions c, int cumulative)
    {
        var n = spell.Ninjutsu!;
        if (caster.NinMain) y = Ws.MulFloor(y, SkillPotencyNumerator(caster.NinjutsuSkill, n.SkillMin!.Value, n.SkillMax!.Value), 200);
        if (c.Futae) y = Ws.MulFloor(y, 150 + caster.FutaeBonus, 100);
        y = Ws.MulFloor(y, 100 + c.InninPercent, 100);
        y = Ws.MulFloor(y, 100 + caster.NinjutsuDamagePercent, 100);
        y = Ws.MulFloor(y, 100 + cumulative, 100);
        return Ws.MulFloor(y, 100 + c.ExtraPotencyPercent, 100);
    }

    private static void Add(List<SpellScenario>? sink, ref decimal expected, int dw, decimal resistFactor, bool mcrit, decimal prob, long damage)
    {
        if (prob <= 0) return;
        int dmg = checked((int)damage);   // erratum S2 / review M4: fail loudly, never wrap
        expected += prob * dmg;
        sink?.Add(new SpellScenario(dw, resistFactor, mcrit, prob, dmg));
    }
}
