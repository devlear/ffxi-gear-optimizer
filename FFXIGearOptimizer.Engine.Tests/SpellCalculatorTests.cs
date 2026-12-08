using AwesomeAssertions;
using FFXIGearOptimizer.Engine.Buffs;
using FFXIGearOptimizer.Engine.Enemies;
using FFXIGearOptimizer.Engine.ItemEffects;
using FFXIGearOptimizer.Engine.Spells;
using FFXIGearOptimizer.Engine.WeaponSkills;

namespace FFXIGearOptimizer.Engine.Tests;

/// <summary>Spec 08 (damage spells): every §6 example, the catalog, the status and validation rules, and the edge cases.</summary>
public class SpellCalculatorTests
{
    // ================================================================ helpers

    private static GameData Game => TestData.Game;
    private static SpellCatalog Catalog => Game.Spells!;

    private static Spell S(string name)
    {
        var s = Catalog.Find(name);
        s.Should().NotBeNull($"'{name}' should be in spell_damage.json");
        return s!;
    }

    private static readonly IReadOnlySet<Element> NoObi = new HashSet<Element>();
    private static readonly IReadOnlySet<Element> AllObi = new HashSet<Element>(Enum.GetValues<Element>());

    private static SpellCaster Caster(
        int @int = 0, int agi = 0, int mab = 0, int macc = 0, int maccSkill = 0, int mdmg = 0, int mbd = 0,
        int elemental = 0, int dark = 0, int ninjutsu = 0, Dictionary<Element, int>? affinity = null,
        IReadOnlySet<Element>? obi = null, bool twilight = false, int mcrit2 = 0, int mbAcc = 0, int ebullience = 0,
        int klimaform = 0, int futae = 0, int ninMab = 0, int ninDmg = 0, int qd = 0, int qdPct = 0, int qdMacc = 0,
        int? gun = null, int? bullet = null, bool ninMain = false) =>
        new(@int, agi, mab, macc, maccSkill, mdmg, mbd, elemental, dark, ninjutsu,
            affinity ?? new Dictionary<Element, int>(), obi ?? NoObi, twilight, mcrit2, mbAcc, ebullience, klimaform, futae,
            ninMab, ninDmg, qd, qdPct, qdMacc, gun, bullet, ninMain);

    /// <summary>An enemy with the fields spec 08 reads.</summary>
    private static EnemyStats Foe(int @int, int magicEvasion, int mdb = 0, int mdt = 0, int agi = 200) =>
        EnemyCalculator.Apply(new Enemy("Target", 135, 1000, 1000, 200, agi, @int, 200, 200, magicEvasion, mdb, mdt), DebuffSelection.None);

    private static void Near(decimal actual, decimal expected, string because = "") =>
        Math.Abs(actual - expected).Should().BeLessThanOrEqualTo(1e-6m, $"{because}: expected {expected}, got {actual}");

    private static SpellResult Run(Spell spell, SpellCaster caster, EnemyStats enemy, SpellConditions conditions)
    {
        var r = SpellCalculator.Compute(spell, caster, enemy, conditions);
        r.Status.Should().Be(SpellStatus.Ok, r.Reason);
        r.Reason.Should().BeNull();
        r.Breakdown.Should().NotBeNull();
        r.Breakdown!.Scenarios.Should().OnlyContain(s => s.Probability > 0);
        Near(r.Breakdown.Scenarios.Sum(s => s.Probability), 1m, "probabilities sum to 1");
        Near(r.Breakdown.Scenarios.Sum(s => s.Probability * s.Damage), r.ExpectedDamage, "Σ p × damage");
        SpellCalculator.ExpectedDamage(spell, caster, enemy, conditions).Should().Be(r.ExpectedDamage, "hot path = Compute");
        return r;
    }

    private static void Row(SpellResult r, int dw, decimal resistFactor, bool mcrit, decimal probability, int damage)
    {
        var m = r.Breakdown!.Scenarios
            .Where(s => s.DayWeatherPercent == dw && s.ResistFactor == resistFactor && s.MagicCritII == mcrit).ToList();
        m.Should().ContainSingle($"one scenario DW {dw}/resist {resistFactor}/MCrit {mcrit}");
        Near(m[0].Probability, probability, $"probability of {dw}/{resistFactor}/{mcrit}");
        m[0].Damage.Should().Be(damage, $"damage of {dw}/{resistFactor}/{mcrit}");
    }

    /// <summary>The four resist states (factors 1, 1/2, 1/4, 1/8) for hit rate p, with no DW and no MCrit.</summary>
    private static void States(SpellResult r, decimal p, int dw, decimal pOther, bool mcrit, params int[] damages)
    {
        decimal q = 1 - p;
        decimal[] probs = [p, p * q, p * q * q, q * q * q];
        decimal[] factors = [1m, 0.5m, 0.25m, 0.125m];
        for (int i = 0; i < 4; i++) Row(r, dw, factors[i], mcrit, probs[i] * pOther, damages[i]);
    }

    // ================================================================ catalog

    [Fact]
    public void Catalog_Has76SpellsWithFamilyCounts()
    {
        Catalog.All.Should().HaveCount(76);
        Catalog.All.Select(s => s.Name).Should().OnlyHaveUniqueItems();
        int Count(SpellFamily f) => Catalog.All.Count(s => s.Family == f);
        Count(SpellFamily.Nuke).Should().Be(36);
        Count(SpellFamily.Ja).Should().Be(6);
        Count(SpellFamily.Helix).Should().Be(8);
        Count(SpellFamily.Kaustra).Should().Be(1);
        Count(SpellFamily.Impact).Should().Be(1);
        Count(SpellFamily.Ninjutsu).Should().Be(18);
        Count(SpellFamily.QuickDraw).Should().Be(6);
    }

    [Fact]
    public void Catalog_ParsesFields()
    {
        var thunder = S("Thunder VI");
        thunder.Element.Should().Be(Element.Lightning, "\"Thunder\" maps to Lightning");
        thunder.Skill.Should().Be(SpellSkill.Elemental);
        thunder.Revid.Should().Be(472122);
        thunder.Url.Should().Be("https://www.bg-wiki.com/ffxi/Thunder_VI");
        S("Stone V").MagicAccuracyBonus.Should().Be(25);
        S("Thundaja").Aoe.Should().BeTrue();
        S("Fire VI").DIntBands!.Select(b => (b.From, b.V, b.M)).Should().Equal(
            (0, 1130m, 5.5m), (50, 1405m, 5.7m), (100, 1690m, 4.7m), (200, 2160m, 3.7m), (300, 2530m, 2.85m),
            (400, 2815m, 1.97m), (500, 3012m, 1m), (600, 3112m, 0m));
        S("Raiton: San").Ninjutsu.Should().Be(new NinjutsuCoefficients(134, 1.5m, 275, 475));
        S("Hyoton: Ni").Ninjutsu!.V.Should().Be(69, "category value [C2]");
        S("Kaustra").Kaustra.Should().Be(new KaustraCoefficients(0.067m, 37, 0.67m, 300));
        S("Kaustra").Skill.Should().Be(SpellSkill.Dark);
        S("Fire Shot").QuickDrawGearMultiplier.Should().Be(2);
        S("Fire Shot").Skill.Should().Be(SpellSkill.None);
        S("Impact").DIntBands.Should().Equal(new DIntBand(0, 939m, 2.335m));
        Catalog.Find("raiton: san").Should().BeSameAs(S("Raiton: San"), "names are case-insensitive");
        Catalog.Find("Firaga V").Should().BeNull();
    }

    [Fact]
    public void GameData_LoadsSpellDamage()
    {
        Game.Spells.Should().NotBeNull();
        Game.Spells!.All.Should().HaveCount(76);
        File.Exists(TestData.SpellDamagePath).Should().BeTrue();
        SpellCatalog.Load(TestData.SpellDamagePath).All.Select(x => x.Name).Should().Equal(Game.Spells.All.Select(x => x.Name));
    }

    // ================================================================ Example 1 — Fire VI

    private static SpellCaster Ex1Caster => Caster(@int: 420, mdmg: 340, macc: 320, maccSkill: 255, elemental: 470, mab: 260,
        affinity: new() { [Element.Fire] = 15 });

    [Fact]
    public void Example1_FireVI()
    {
        var r = Run(S("Fire VI"), Ex1Caster, Foe(270, 1050, mdb: 25), SpellConditions.None);
        var b = r.Breakdown!;
        b.D.Should().Be(2265);
        b.MagicAccuracy.Should().Be(1075);
        b.MagicEvasion.Should().Be(1050);
        b.HitRate.Should().Be(0.75m);
        b.Mtdr.Should().Be(1m);
        b.MagicBurstPercent.Should().BeNull();
        b.MagicBurstBonusPercent.Should().BeNull();
        b.Scenarios.Should().HaveCount(4);
        States(r, 0.75m, 0, 1m, false, 7499, 3749, 1874, 936);
        Row(r, 0, 1m, false, 3m / 4, 7499);
        Row(r, 0, 0.125m, false, 1m / 64, 936);
        Near(r.ExpectedDamage, 205749m / 32m, "Example 1");
        r.ExpectedDamage.Should().Be(6429.65625m);
        r.Warnings.Should().BeEmpty();
    }

    // ================================================================ Example 2 — Stone V burst, Hachirin-no-Obi

    [Fact]
    public void Example2_StoneV_MagicBurst_HachirinOnEarthsday()
    {
        var caster = Caster(@int: 400, mdmg: 300, macc: 400, maccSkill: 255, elemental: 470, mbAcc: 15, mab: 250,
            affinity: new() { [Element.Earth] = 20 }, mbd: 63, obi: AllObi);
        var r = Run(S("Stone V"), caster, Foe(170, 1200),
            new SpellConditions { Day = Element.Earth, MagicBurstSteps = 2, ResistanceRankPercent = 115 });
        var b = r.Breakdown!;
        b.D.Should().Be(1990);
        b.MagicAccuracy.Should().Be(1195);
        b.MagicEvasion.Should().Be(1176);
        b.HitRate.Should().Be(0.69m);
        b.MagicBurstPercent.Should().Be(220);
        b.MagicBurstBonusPercent.Should().Be(163);
        b.Scenarios.Should().HaveCount(4);
        States(r, 0.69m, 10, 1m, false, 32963, 16478, 8239, 4105);
        Row(r, 10, 0.125m, false, 0.029791m, 4105);
        Near(r.ExpectedDamage, 13468863053m / 500000m, "Example 2");
        r.ExpectedDamage.Should().Be(26937.726106m);
    }

    // ================================================================ Example 3 — Thundaja, three targets

    [Fact]
    public void Example3_Thundaja_ThreeTargets()
    {
        var caster = Caster(@int: 180, mdmg: 0, macc: 300, maccSkill: 0, elemental: 424, mab: 110,
            affinity: new() { [Element.Lightning] = 35 }, obi: new HashSet<Element> { Element.Lightning });
        var r = Run(S("Thundaja"), caster, Foe(100, 720, mdb: 25),
            new SpellConditions { Weather = new WeatherCondition(Element.Lightning, false), Targets = 3 });
        var b = r.Breakdown!;
        b.D.Should().Be(1312);
        b.MagicAccuracy.Should().Be(754);
        b.HitRate.Should().Be(0.84m);
        b.Mtdr.Should().Be(0.75m);
        States(r, 0.84m, 10, 1m, false, 2452, 1226, 613, 305);
        Row(r, 10, 0.5m, false, 84m / 625, 1226);
        Row(r, 10, 0.25m, false, 336m / 15625, 613);
        Near(r.ExpectedDamage, 34982588m / 15625m, "Example 3");
        r.ExpectedDamage.Should().Be(2238.885632m);
    }

    // ================================================================ Example 4 — Luminohelix II

    [Fact]
    public void Example4_LuminohelixII_Storm_Ebullience_Klimaform_Merits_MCrit()
    {
        var caster = Caster(@int: 380, mdmg: 341, macc: 420, maccSkill: 255, elemental: 449, mab: 220,
            affinity: new() { [Element.Light] = 26 }, ebullience: 21, klimaform: 25, mcrit2: 10);
        var r = Run(S("Luminohelix II"), caster, Foe(260, 1150),
            new SpellConditions
            {
                Day = Element.Light, Storm = Element.Light, Ebullience = true, Klimaform = true, HelixMerits = 5,
                EbullienceMagicDamage = 0, HelixBaseDamageBonus = 0,
            });
        var b = r.Breakdown!;
        b.D.Should().Be(566);
        b.MagicAccuracy.Should().Be(1169);
        b.HitRate.Should().Be(0.69m);
        b.Scenarios.Should().HaveCount(8);
        b.Scenarios.Should().OnlyContain(s => s.DayWeatherPercent == 20, "helix forces both procs");
        States(r, 0.69m, 20, 0.1m, true, 6629, 3307, 1647, 819);
        States(r, 0.69m, 20, 0.9m, false, 5303, 2647, 1320, 655);
        Near(r.ExpectedDamage, 44405725617m / 10000000m, "Example 4");
        r.ExpectedDamage.Should().Be(4440.5725617m);
    }

    // ================================================================ Example 5 — Kaustra with Ebullience

    [Fact]
    public void Example5_Kaustra_Ebullience()
    {
        var caster = Caster(@int: 400, macc: 380, maccSkill: 255, dark: 450, mab: 250,
            affinity: new() { [Element.Dark] = 48 }, ebullience: 21, mdmg: 999);
        var r = Run(S("Kaustra"), caster, Foe(50, 1000, mdb: 10, mdt: -10),
            new SpellConditions { Ebullience = true, EbullienceMagicDamage = 40 });
        var b = r.Breakdown!;
        b.D.Should().Be(1834, "Magic Damage is not added to Kaustra [A3]");
        b.MagicAccuracy.Should().Be(1115);
        b.HitRate.Should().Be(0.95m);
        r.Warnings.Should().Equal(SpellWarning.KaustraDIntCapped);
        States(r, 0.95m, 0, 1m, false, 10957, 5477, 2736, 1367);
        Row(r, 0, 0.5m, false, 19m / 400, 5477);
        Row(r, 0, 0.25m, false, 19m / 8000, 2736);
        Row(r, 0, 0.125m, false, 1m / 8000, 1367);
        Near(r.ExpectedDamage, 85407811m / 8000m, "Example 5");
        r.ExpectedDamage.Should().Be(10675.976375m);
    }

    // ================================================================ Example 6 — Impact, double Dark weather

    [Fact]
    public void Example6_Impact_DoubleDarkWeather()
    {
        var caster = Caster(@int: 380, mdmg: 248, macc: 400, maccSkill: 255, elemental: 470, mab: 240,
            affinity: new() { [Element.Dark] = 33 });
        var r = Run(S("Impact"), caster, Foe(280, 1180, mdb: 30),
            new SpellConditions { Weather = new WeatherCondition(Element.Dark, true) });
        var b = r.Breakdown!;
        b.D.Should().Be(1420);
        b.MagicAccuracy.Should().Be(1155);
        b.HitRate.Should().Be(0.37m);
        b.Scenarios.Should().HaveCount(8);
        States(r, 0.37m, 25, 1m / 3, false, 6172, 3086, 1543, 771);
        States(r, 0.37m, 0, 2m / 3, false, 4937, 2468, 1234, 617);
        Near(r.ExpectedDamage, 4448659909m / 1500000m, "Example 6");
    }

    // ================================================================ errata S7/S8: merit and job point terms by family

    [Theory]
    [InlineData("Fire VI", 25, 0)]
    [InlineData("Firaja", 25, 0)]
    [InlineData("Pyrohelix II", 25, 0)]
    [InlineData("Impact", 25, 0)]
    [InlineData("Kaustra", 0, 0)]
    [InlineData("Katon: San", 0, 25)]
    [InlineData("Fire Shot", 0, 0)]
    public void S7_S8_MeritMagicAccuracy_ByFamily(string name, int fromElemental, int fromNinjutsu)
    {
        // S7: Nuke, Ja, Helix and Impact add ElementalMagicAccuracyMerit; S8: ninjutsu adds NinjutsuMagicAccuracyMerit.
        var plain = Caster(@int: 300, agi: 300, macc: 300, elemental: 400, dark: 400, ninjutsu: 400, gun: 100, bullet: 100);
        var withMerits = plain with { ElementalMagicAccuracyMerit = 25, NinjutsuMagicAccuracyMerit = 25 };
        var foe = Foe(250, 600, agi: 250);
        var a = SpellCalculator.Compute(S(name), plain, foe, SpellConditions.None);
        var b = SpellCalculator.Compute(S(name), withMerits, foe, SpellConditions.None);
        a.Status.Should().Be(SpellStatus.Ok, a.Reason);
        b.Breakdown!.MagicAccuracy.Should().Be(a.Breakdown!.MagicAccuracy + fromElemental + fromNinjutsu);
    }

    [Fact]
    public void S9_ElementalMerit_FollowsTheDataSkill()
    {
        // Erratum S9: the BLM merit applies only when the spell's data skill is Elemental. Impact's data skill is Elemental (+25);
        // the same spell with skill Dark gets nothing, and a Dark-skill Nuke would get nothing either.
        S("Impact").Skill.Should().Be(SpellSkill.Elemental);
        var plain = Caster(@int: 300, macc: 300, elemental: 400, dark: 400);
        var merit = plain with { ElementalMagicAccuracyMerit = 25 };
        var foe = Foe(250, 600);
        int Macc(Spell s, SpellCaster c) => SpellCalculator.Compute(s, c, foe, SpellConditions.None).Breakdown!.MagicAccuracy;
        Macc(S("Impact"), merit).Should().Be(Macc(S("Impact"), plain) + 25);
        var darkImpact = S("Impact") with { Skill = SpellSkill.Dark };
        Macc(darkImpact, merit).Should().Be(Macc(darkImpact, plain));
        var darkNuke = S("Fire VI") with { Skill = SpellSkill.Dark };
        Macc(darkNuke, merit).Should().Be(Macc(darkNuke, plain));
    }

    [Theory]
    [InlineData("Katon: San", 40)]
    [InlineData("Fire VI", 0)]
    [InlineData("Kaustra", 0)]
    public void S8_NinjutsuMagicDamageJp_AddsToNinjutsuDOnly(string name, int delta)
    {
        var plain = Caster(@int: 300, macc: 2000, elemental: 400, dark: 400, ninjutsu: 400);
        var foe = Foe(250, 600);
        var a = SpellCalculator.Compute(S(name), plain, foe, SpellConditions.None);
        var b = SpellCalculator.Compute(S(name), plain with { NinjutsuMagicDamageJp = 40 }, foe, SpellConditions.None);
        b.Breakdown!.D.Should().Be(a.Breakdown!.D + delta);
    }

    // ================================================================ Example 7 — Raiton: San with Futae

    // Erratum S8 (spec 01 E16–E17): a capped main NIN adds NinjutsuMagicDamageJp 40 to D, NinjutsuMagicAccuracyMerit 25 to
    // magic accuracy, and 20 merit points to NinjutsuMagicAttack (gear 43 → 63).
    private static SpellCaster Ex7Caster => Caster(@int: 230, mdmg: 217, macc: 280, maccSkill: 248, ninjutsu: 519, mab: 100,
        ninMab: 43 + 20, futae: 28, ninDmg: 25, ninMain: true) with { NinjutsuMagicAccuracyMerit = 25, NinjutsuMagicDamageJp = 40 };

    [Fact]
    public void Example7_RaitonSan_Futae()
    {
        // Re-derived for erratum S8 (was D 441, MAcc 1047, 57%, 4765/2376/1187/591, 54226527/15625 = 3470.497728):
        //   D = fl(134 + 217 + 40 + 60 × 1.5) = 481.
        //   MAcc = 280 + 248 + 519 + 25 = 1072; dMAcc 1072 − 1040 = 32 → hit 50 + 32 = 82%.
        //   MAB' = 100 + 63 = 163. Chain per state (resist first, then MAB ×263/100, skill ×2, Futae ×178/100, Nin Dmg% ×125/100):
        //   1:   481 → 1265 → 2530 → 4503 → 5628
        //   1/2: 240 →  631 → 1262 → 2246 → 2807
        //   1/4: 120 →  315 →  630 → 1121 → 1401
        //   1/8:  60 →  157 →  314 →  558 →  697
        //   P = 0.82, 0.18 × 0.82 = 0.1476, 0.18² × 0.82 = 0.026568, 0.18³ = 0.005832.
        //   ExpectedDamage = 0.82×5628 + 0.1476×2807 + 0.026568×1401 + 0.005832×697 = 79227498/15625 = 5070.559872.
        var r = Run(S("Raiton: San"), Ex7Caster, Foe(170, 1040),
            new SpellConditions { Futae = true, FutaeMagicDamage = 0 });
        var b = r.Breakdown!;
        b.D.Should().Be(481);
        b.MagicAccuracy.Should().Be(1072);
        b.HitRate.Should().Be(0.82m);
        SpellCalculator.SkillPotency(519, 275, 475).Should().Be(2.0m);
        States(r, 0.82m, 0, 1m, false, 5628, 2807, 1401, 697);
        Row(r, 0, 0.5m, false, 0.1476m, 2807);
        Row(r, 0, 0.25m, false, 0.026568m, 1401);
        Row(r, 0, 0.125m, false, 0.005832m, 697);
        Near(r.ExpectedDamage, 79227498m / 15625m, "Example 7");
        r.ExpectedDamage.Should().Be(5070.559872m);
    }

    // ================================================================ Example 8 — Hyoton: Ni with Innin

    [Fact]
    public void Example8_HyotonNi_Innin_NegativeDInt()
    {
        // Re-derived for erratum S8 (was D 149, MAcc 700, 50%, 716/354/175/84, 3831/8 = 478.875). Capped main NIN:
        //   D = 69 + 100 + 40 (JP) − 20 = 189.
        //   MAcc = 400 + 0 + 300 + 25 = 725; dMAcc 25 → hit 75%.
        //   MAB' = 80 + (18 + 20) = 118; MDB 10. Chain per state (MAB ×218/110, TMDA ×110/100, skill ×375/200, Innin ×130/100):
        //   1:   189 → 374 → 411 → 770 → 1001
        //   1/2:  94 → 186 → 204 → 382 →  496
        //   1/4:  47 →  93 → 102 → 191 →  248
        //   1/8:  23 →  45 →  49 →  91 →  118
        //   P = 3/4, 3/16, 3/64, 1/64. ExpectedDamage = 27431/32 = 857.21875.
        var caster = Caster(@int: 150, mdmg: 100, macc: 400, maccSkill: 0, ninjutsu: 300, mab: 80, ninMab: 18 + 20, ninMain: true)
            with { NinjutsuMagicAccuracyMerit = 25, NinjutsuMagicDamageJp = 40 };
        var r = Run(S("Hyoton: Ni"), caster, Foe(170, 700, mdb: 10, mdt: 10), new SpellConditions { InninPercent = 30 });
        var b = r.Breakdown!;
        b.D.Should().Be(189);
        r.Warnings.Should().BeEmpty("ninjutsu has one M [A1]");
        SpellCalculator.SkillPotency(300, 125, 325).Should().Be(1.875m);
        b.MagicAccuracy.Should().Be(725);
        b.HitRate.Should().Be(0.75m);
        States(r, 0.75m, 0, 1m, false, 1001, 496, 248, 118);
        Row(r, 0, 0.125m, false, 1m / 64, 118);
        r.ExpectedDamage.Should().Be(27431m / 32m);
        r.ExpectedDamage.Should().Be(857.21875m);
    }

    // ================================================================ Example 9 — Fire Shot on Firesday

    private static GearSet Gear(GameData data, params (GearSlot Slot, string Name)[] pieces)
    {
        var gear = new GearSet(data);
        foreach (var (slot, name) in pieces)
        {
            var item = data.Items.Find(name, slot);
            item.Should().NotBeNull($"item '{name}' should be allowed in {slot}");
            gear[slot] = item;
        }
        return gear;
    }

    private static GearSet CorGear(string ranged = "Death Penalty R15", string? ammo = "Living Bullet")
    {
        var pieces = new List<(GearSlot, string)>
        {
            (GearSlot.Ranged, ranged), (GearSlot.Head, "Laksamana's Tricorne +3"), (GearSlot.Feet, "Laksamana's Bottes +3"),
        };
        if (ammo is not null) pieces.Add((GearSlot.Ammo, ammo));
        return Gear(Game, [.. pieces]);
    }

    [Fact]
    public void Example9_FireShot_Firesday()
    {
        var gear = CorGear();
        var build = CharacterBuild.Capped(Job.Cor, Job.Nin);
        var stats = StatCalculator.Compute(build, gear, BuffSelection.None);
        var fromGear = SpellCaster.From(stats, gear, build);
        fromGear.GunDamage.Should().Be(107);
        fromGear.BulletDamage.Should().Be(245);
        fromGear.QuickDrawDamage.Should().Be(40);
        fromGear.QuickDrawDamagePercent.Should().Be(60);
        fromGear.QuickDrawMagicAccuracy.Should().Be(100);
        fromGear.NinMain.Should().BeFalse();

        var caster = fromGear with
        {
            Agi = 350, MagicDamage = 217, MagicAccuracy = 400, MagicAccuracySkill = 0, MagicAttackBonus = 150,
            AffinityPercent = new Dictionary<Element, int> { [Element.Fire] = 15 }, ObiElements = NoObi, TwilightCape = false,
            MagicCritRateII = 0,
        };
        var r = Run(S("Fire Shot"), caster, Foe(200, 500, mdb: 20, agi: 300),
            new SpellConditions { Day = Element.Fire, QuickDrawJobPointDamage = 40 });
        var b = r.Breakdown!;
        b.D.Should().Be(1471);
        b.MagicAccuracy.Should().Be(525);
        b.HitRate.Should().Be(0.75m);
        b.Scenarios.Should().HaveCount(8);
        States(r, 0.75m, 10, 1m / 5, false, 3875, 1935, 964, 480);
        States(r, 0.75m, 0, 4m / 5, false, 3523, 1760, 878, 438);
        r.ExpectedDamage.Should().Be(61611m / 20m);
        r.ExpectedDamage.Should().Be(3080.55m);
    }

    // ================================================================ Example 10 — resist floor at rank 50

    [Fact]
    public void Example10_FireVI_Rank50_HitFloor()
    {
        var r = Run(S("Fire VI"), Ex1Caster, Foe(270, 1800, mdb: 25), new SpellConditions { ResistanceRankPercent = 50 });
        var b = r.Breakdown!;
        b.MagicEvasion.Should().Be(2026);
        b.HitRate.Should().Be(0.05m);
        Row(r, 0, 0.5m, false, 1m / 20, 3749);
        Row(r, 0, 0.25m, false, 19m / 400, 1874);
        Row(r, 0, 0.125m, false, 361m / 8000, 936);
        Row(r, 0, 0.0625m, false, 6859m / 8000, 466);
        r.ExpectedDamage.Should().Be(574591m / 800m);
        r.ExpectedDamage.Should().Be(718.23875m);
    }

    // ================================================================ Example 11 — base damage edges

    [Theory]
    [InlineData("Stone VI", -30, 0, 740, true)]
    [InlineData("Stone VI", -200, 0, 0, true)]
    [InlineData("Stone VI", -30, 300, 1040, true)]
    [InlineData("Stone VI", 650, 0, 3100, false)]
    [InlineData("Fire VI", 700, 0, 3112, false)]
    [InlineData("Fire VI", 49, 0, 1399, false)]
    [InlineData("Fire VI", 50, 0, 1405, false)]
    [InlineData("Stone", 300, 0, 160, false)]
    [InlineData("Impact", -40, 0, 845, true)]
    [InlineData("Kaustra", -20, 0, 151, false)]
    [InlineData("Kaustra", 0, 0, 244, false)]
    public void Example11_BaseDamageEdges(string spell, int dInt, int mdmg, int d, bool negativeWarning)
    {
        var caster = Caster(@int: 1000 + dInt, mdmg: mdmg, macc: 2000);
        var r = Run(S(spell), caster, Foe(1000, 500), SpellConditions.None);
        r.Breakdown!.D.Should().Be(d);
        if (negativeWarning) r.Warnings.Should().Equal(SpellWarning.NegativeDInt);
        else r.Warnings.Should().BeEmpty();
    }

    [Fact]
    public void Example11_DIntBelowZero_FirstBandSlope_And_PastLastBand_Flat()
    {
        // dINT −1 uses band 0's v and m: Fire VI 1130 − 5.5 = 1124.5 → 1124.
        Run(S("Fire VI"), Caster(@int: 999, macc: 2000), Foe(1000, 500), SpellConditions.None).Breakdown!.D.Should().Be(1124);
        // Far past the last band D stays at the last band's value.
        Run(S("Fire VI"), Caster(@int: 3000, macc: 2000), Foe(100, 500), SpellConditions.None).Breakdown!.D.Should().Be(3112);
        Run(S("Stone"), Caster(@int: 3000, macc: 2000), Foe(100, 500), SpellConditions.None).Breakdown!.D.Should().Be(160);
        // Impact has no cap (A2): dINT 1000 → 939 + 2335.
        Run(S("Impact"), Caster(@int: 1100, macc: 2000), Foe(100, 500), SpellConditions.None).Breakdown!.D.Should().Be(3274);
        // Ninjutsu: negative dINT keeps M and floors at 0.
        Run(S("Doton: Ichi"), Caster(@int: 100, macc: 2000), Foe(1000, 500), SpellConditions.None).Breakdown!.D.Should().Be(0);
    }

    [Theory]
    [InlineData(2, 100, 195)]
    [InlineData(3, 100, 205)]
    [InlineData(2, 50, 140)]
    [InlineData(4, 40, 155)]
    [InlineData(2, 150, 285)]
    public void Example11_MagicBurstPercent(int steps, int rank, int expected) =>
        SpellCalculator.MagicBurstPercent(steps, rank).Should().Be(expected);

    [Theory]
    [InlineData(1, 1.0)]
    [InlineData(2, 0.8)]
    [InlineData(3, 0.75)]
    [InlineData(9, 0.45)]
    [InlineData(10, 0.4)]
    [InlineData(15, 0.4)]
    public void Example11_Mtdr(int targets, double expected) =>
        SpellCalculator.Mtdr(targets).Should().Be((decimal)expected);

    [Theory]
    [InlineData(40, 1.0)]
    [InlineData(150, 1.5)]
    [InlineData(300, 2.0)]
    public void Example11_IchiSkillPotency(int skill, double expected) =>
        SpellCalculator.SkillPotency(skill, 50, 250).Should().Be((decimal)expected);

    [Fact]
    public void Mtdr_IgnoredForSingleTargetSpells()
    {
        var one = Run(S("Fire VI"), Ex1Caster, Foe(270, 1050, mdb: 25), SpellConditions.None);
        var many = Run(S("Fire VI"), Ex1Caster, Foe(270, 1050, mdb: 25), new SpellConditions { Targets = 5 });
        many.ExpectedDamage.Should().Be(one.ExpectedDamage, "A17");
        many.Breakdown!.Mtdr.Should().Be(1m);
    }

    [Fact]
    public void NinjutsuSkillPotency_NotNinMain_IsOne()
    {
        var nin = Run(S("Raiton: San"), Ex7Caster, Foe(170, 1040), SpellConditions.None);
        var notNin = Run(S("Raiton: San"), Ex7Caster with { NinMain = false }, Foe(170, 1040), SpellConditions.None);
        // Erratum S8 re-derivation (Ex7Caster now carries the capped-NIN terms; was 441 → 1071, hit 0.57, 2677 / 1338):
        // D = 134 + 217 + 40 + 90 = 481, hit 82%. Unresisted: 481 → MAB fl(481 × 263/100) = 1265 → (NIN) ×2 = 2530 → ×1.25 = 3162;
        // (not NIN) 1265 → ×1.25 = 1581.
        Row(nin, 0, 1m, false, 0.82m, 3162);
        Row(notNin, 0, 1m, false, 0.82m, 1581);
    }

    // ================================================================ Example 12 — MBD at and above the gear cap

    private static SpellCaster Ex12aCaster(int mbd) => Caster(@int: 300, mdmg: 200, macc: 400, maccSkill: 255, elemental: 449,
        mab: 200, ebullience: 21, mbd: mbd);

    private static SpellCaster Ex12bCaster(int mbd) => Caster(@int: 240, mdmg: 217, macc: 300, maccSkill: 248, ninjutsu: 500,
        mab: 100, ninMab: 43, futae: 28, ninDmg: 25, ninMain: true, mbd: mbd);

    /// <summary>
    /// Spec 01 term I cap: min(gear MBD I, 40) + uncapped parts. Review M3: the 12a/12b theories below check the spec's numbers
    /// for the stated MagicBurstDamage totals; this helper applies the cap itself, so their 40-vs-52 equality holds by construction.
    /// The cap itself is proven through StatCalculator and SpellCaster.From in Example12_GearMbdAt40And52_SameDamage_ThroughStats.
    /// </summary>
    private static int Mbd(int gearMbdI, int uncapped) => Math.Min(gearMbdI, 40) + uncapped;

    [Theory]
    [InlineData(40)]
    [InlineData(52)]
    public void Example12a_StoneII_ThreeStepBurst_Ebullience(int gearMbdI)
    {
        int mbd = Mbd(gearMbdI, 5 + 13);
        mbd.Should().Be(58);
        var r = Run(S("Stone II"), Ex12aCaster(mbd), Foe(200, 1000),
            new SpellConditions { MagicBurstSteps = 3, Ebullience = true });
        var b = r.Breakdown!;
        b.D.Should().Be(550);
        b.MagicBurstPercent.Should().Be(205);
        b.MagicBurstBonusPercent.Should().Be(158);
        b.HitRate.Should().Be(0.95m);
        States(r, 0.95m, 0, 1m, false, 7529, 3760, 1869, 926);
        r.ExpectedDamage.Should().Be(58685637m / 8000m);
        r.ExpectedDamage.Should().Be(7335.704625m);
    }

    [Theory]
    [InlineData(40)]
    [InlineData(52)]
    public void Example12b_DotonIchi_TwoStepBurst_Futae(int gearMbdI)
    {
        int mbd = Mbd(gearMbdI, 14);
        mbd.Should().Be(54);
        var r = Run(S("Doton: Ichi"), Ex12bCaster(mbd), Foe(200, 1000),
            new SpellConditions { MagicBurstSteps = 2, Futae = true });
        var b = r.Breakdown!;
        b.D.Should().Be(265);
        b.MagicBurstPercent.Should().Be(195);
        b.MagicBurstBonusPercent.Should().Be(154);
        States(r, 0.95m, 0, 1m, false, 8583, 4267, 2126, 1058);
        r.ExpectedDamage.Should().Be(4180857m / 500m);
        r.ExpectedDamage.Should().Be(8361.714m);
    }

    /// <summary>
    /// Example 12 through the real stat pipeline: gear MBD I of 40 and of 52 give the same PlayerStats.MagicBurstDamage, the same
    /// SpellCaster.MagicBurstDamage and the same burst damage with Ebullience (12a) and Futae (12b) stacked.
    /// </summary>
    [Fact]
    public void Example12_GearMbdAt40And52_SameDamage_ThroughStats()
    {
        var at40 = MbdGear(40);
        var at52 = MbdGear(52);
        foreach (var (job, spell, conditions, template) in new[]
        {
            (Job.Sch, "Stone II", new SpellConditions { MagicBurstSteps = 3, Ebullience = true }, Ex12aCaster(0)),
            (Job.Nin, "Doton: Ichi", new SpellConditions { MagicBurstSteps = 2, Futae = true }, Ex12bCaster(0)),
        })
        {
            var build = CharacterBuild.Capped(job, Job.Rdm);
            var s40 = StatCalculator.Compute(build, at40, BuffSelection.None);
            var s52 = StatCalculator.Compute(build, at52, BuffSelection.None);
            s52[Stat.MagicBurstDamage].Should().Be(s40[Stat.MagicBurstDamage], "gear MBD I caps at 40");
            s52.Uncapped(Stat.MagicBurstDamage).Should().Be(s40.Uncapped(Stat.MagicBurstDamage) + 12);
            var c40 = SpellCaster.From(s40, at40, build);
            var c52 = SpellCaster.From(s52, at52, build);
            c52.MagicBurstDamage.Should().Be(c40.MagicBurstDamage);
            var r40 = Run(S(spell), template with { MagicBurstDamage = c40.MagicBurstDamage }, Foe(200, 1000), conditions);
            var r52 = Run(S(spell), template with { MagicBurstDamage = c52.MagicBurstDamage }, Foe(200, 1000), conditions);
            r52.ExpectedDamage.Should().Be(r40.ExpectedDamage);
            r40.Breakdown!.MagicBurstBonusPercent.Should().Be(100 + c40.MagicBurstDamage);
        }
    }

    /// <summary>A gear set whose summed raw "Magic Burst Damage" (term I) is 40 or 52, with no MBD II.</summary>
    private static GearSet MbdGear(int total)
    {
        var pieces = new List<(GearSlot, string)>
        {
            (GearSlot.Head, "Atrophy Chapeau +3"), (GearSlot.Body, "Agwu's Robe"), (GearSlot.Hands, "Archmage's Gloves +4"),
        };
        if (total == 52) { pieces.Add((GearSlot.Ring1, "Locus Ring")); pieces.Add((GearSlot.Feet, "Jhakri Pigaches +2")); }
        var gear = Gear(Game, [.. pieces]);
        int sum = 0, sum2 = 0;
        foreach (var (slot, _) in pieces)
        {
            sum += (int)gear[slot]!.GetStat("Magic Burst Damage");
            sum2 += (int)gear[slot]!.GetStat("Magic Burst Damage II");
        }
        sum.Should().Be(total);
        sum2.Should().Be(0);
        return gear;
    }

    // ================================================================ Example 13 — status

    private static Spell NullBandSpell => new("Test Nuke", Element.Fire, SpellSkill.Elemental, SpellFamily.Nuke, 1, false, 0,
        [new DIntBand(0, 100m, 2m), new DIntBand(50, 200m, 1m), new DIntBand(100, 250m, null)], null, null, null,
        "https://www.bg-wiki.com/ffxi/Magic_Damage", 0);

    [Fact]
    public void Example13_NullCoefficient_MissingData()
    {
        var caster = Caster(@int: 1150, macc: 2000);
        var r = SpellCalculator.Compute(NullBandSpell, caster, Foe(1000, 500), SpellConditions.None);
        r.Status.Should().Be(SpellStatus.MissingData);
        r.Reason.Should().Be("dInt[2].m");
        r.ExpectedDamage.Should().Be(0m);
        r.Breakdown.Should().BeNull();
        SpellCalculator.ExpectedDamage(NullBandSpell, caster, Foe(1000, 500), SpellConditions.None).Should().Be(0m);
    }

    [Fact]
    public void NullCoefficients_OtherFamilies_MissingData()
    {
        var caster = Caster(@int: 1000, macc: 2000, ninMain: true, gun: 100, bullet: 100);
        var foe = Foe(1000, 500);
        var nin = new Spell("Test Nin", Element.Ice, SpellSkill.Ninjutsu, SpellFamily.Ninjutsu, 1, false, 0, null,
            new NinjutsuCoefficients(28, null, 50, 250), null, null, "", 0);
        SpellCalculator.Compute(nin, caster, foe, SpellConditions.None).Reason.Should().Be("ninjutsu.m");
        var ninSkill = nin with { Ninjutsu = new NinjutsuCoefficients(28, 0.5m, null, 250) };
        SpellCalculator.Compute(ninSkill, caster, foe, SpellConditions.None).Reason.Should().Be("ninjutsu.skillMin");
        var kaustra = S("Kaustra") with { Kaustra = new KaustraCoefficients(null, 37, 0.67m, 300) };
        SpellCalculator.Compute(kaustra, caster, foe, SpellConditions.None).Reason.Should().Be("kaustra.levelFactor");
        var qd = S("Fire Shot") with { QuickDrawGearMultiplier = null };
        SpellCalculator.Compute(qd, caster, foe, SpellConditions.None).Reason.Should().Be("quickDraw.gearMultiplier");
        var noBands = S("Fire VI") with { DIntBands = null };
        var r = SpellCalculator.Compute(noBands, caster, foe, SpellConditions.None);
        r.Status.Should().Be(SpellStatus.MissingData);
        r.Reason.Should().Be("dInt");
        var nullV = NullBandSpell with { DIntBands = [new DIntBand(0, null, 2m)] };
        SpellCalculator.Compute(nullV, caster, foe, SpellConditions.None).Reason.Should().Be("dInt[0].v");
    }

    [Fact]
    public void Example13_QuickDraw_NeedsGunAndBullet()
    {
        var build = CharacterBuild.Capped(Job.Cor, Job.Nin);
        var noAmmo = CorGear(ammo: null);
        var c1 = SpellCaster.From(StatCalculator.Compute(build, noAmmo, BuffSelection.None), noAmmo, build);
        c1.BulletDamage.Should().BeNull();
        var r1 = SpellCalculator.Compute(S("Fire Shot"), c1, Foe(200, 500), SpellConditions.None);
        r1.Status.Should().Be(SpellStatus.Unsupported);
        r1.Reason.Should().Be("QuickDrawNeedsBullet");
        r1.ExpectedDamage.Should().Be(0m);

        var bow = Game.Items.Items.First(i => i.Family == ItemFamily.Ranged && i.Type == "Bow");
        var bowGear = CorGear();
        bowGear[GearSlot.Ranged] = bow;
        var c2 = SpellCaster.From(StatCalculator.Compute(build, bowGear, BuffSelection.None), bowGear, build);
        c2.GunDamage.Should().BeNull();
        var r2 = SpellCalculator.Compute(S("Fire Shot"), c2, Foe(200, 500), SpellConditions.None);
        r2.Status.Should().Be(SpellStatus.Unsupported);
        r2.Reason.Should().Be("QuickDrawNeedsGun");
        SpellCalculator.ExpectedDamage(S("Fire Shot"), c2, Foe(200, 500), SpellConditions.None).Should().Be(0m);
    }

    [Fact]
    public void Example13_UnknownSpell()
    {
        var r = SpellCalculator.Compute(Game, "Firaga V", Ex1Caster, Foe(270, 1050), SpellConditions.None);
        r.Status.Should().Be(SpellStatus.Unsupported);
        r.Reason.Should().Be("UnknownSpell");
        r.ExpectedDamage.Should().Be(0m);
        r.Breakdown.Should().BeNull();
        SpellCalculator.ExpectedDamage(Game, "Firaga V", Ex1Caster, Foe(270, 1050), SpellConditions.None).Should().Be(0m);

        var ok = SpellCalculator.Compute(Game, "Fire VI", Ex1Caster, Foe(270, 1050, mdb: 25), SpellConditions.None);
        ok.ExpectedDamage.Should().Be(6429.65625m);
        SpellCalculator.ExpectedDamage(Game, "Fire VI", Ex1Caster, Foe(270, 1050, mdb: 25), SpellConditions.None)
            .Should().Be(6429.65625m);
    }

    // ================================================================ GameData without spell_damage.json

    private static readonly Lazy<GameData> NoSpellsGame = new(() =>
    {
        string dir = Path.Combine(Path.GetTempPath(), "ffxigo-nospells-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        foreach (var f in Directory.GetFiles(TestData.RebuiltDataDirectory, "*.json"))
        {
            string name = Path.GetFileName(f);
            if (!string.Equals(name, "spell_damage.json", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(name, "item_effects.json", StringComparison.OrdinalIgnoreCase))
                File.Copy(f, Path.Combine(dir, name));
        }
        return GameData.Load(TestData.GearDataDirectory, dir);
    });

    [Fact]
    public void WithoutSpellDamageFile_MissingData()
    {
        var data = NoSpellsGame.Value;
        data.Spells.Should().BeNull();
        var r = SpellCalculator.Compute(data, "Fire VI", Ex1Caster, Foe(270, 1050), SpellConditions.None);
        r.Status.Should().Be(SpellStatus.MissingData);
        r.Reason.Should().Be("spell_damage.json");
        r.ExpectedDamage.Should().Be(0m);
        SpellCalculator.ExpectedDamage(data, "Fire VI", Ex1Caster, Foe(270, 1050), SpellConditions.None).Should().Be(0m);
    }

    // ================================================================ SpellCaster.From

    [Fact]
    public void From_TotalsWithoutCatalog_Throw()
    {
        var data = NoSpellsGame.Value;
        data.ItemEffects.Should().BeNull();
        var gear = Gear(data, (GearSlot.Waist, "Orpheus's Sash"));
        var build = CharacterBuild.Capped(Job.Blm, Job.Rdm);
        var stats = StatCalculator.Compute(build, gear, BuffSelection.None);
        var totals = new ItemEffectTotals { AffinityPercent = 15 };
        ((Action)(() => SpellCaster.From(stats, gear, build, totals))).Should().Throw<InvalidOperationException>();
        SpellCaster.From(stats, gear, build, ItemEffectTotals.None).Should().NotBeNull();
        SpellCaster.From(stats, gear, build).Should().NotBeNull();
    }

    [Fact]
    public void From_ReadsStatsAndGearKeys()
    {
        var gear = Gear(Game, (GearSlot.Hands, "Hattori Tekko +3"), (GearSlot.Feet, "Mochizuki Kyahan +3"),
            (GearSlot.Waist, "Hachirin-no-Obi"), (GearSlot.Back, "Twilight Cape"), (GearSlot.Ammo, "Sroda Tathlum"));
        var build = CharacterBuild.Capped(Job.Nin, Job.War);
        var stats = StatCalculator.Compute(build, gear, BuffSelection.None);
        var c = SpellCaster.From(stats, gear, build);
        c.NinMain.Should().BeTrue();
        c.Int.Should().Be((int)Math.Round(stats[Stat.INT]));
        c.NinjutsuSkill.Should().Be((int)Math.Round(stats[Stat.NinjutsuSkill]));
        c.ElementalMagicSkill.Should().Be((int)Math.Round(stats[Stat.ElementalMagicSkill]));
        c.MagicBurstDamage.Should().Be((int)Math.Round(stats[Stat.MagicBurstDamage]));
        int G(string key) => (int)(gear[GearSlot.Hands]!.GetStat(key) + gear[GearSlot.Feet]!.GetStat(key));
        c.FutaeBonus.Should().Be(G("Futae Bonus"));
        c.FutaeBonus.Should().BeGreaterThan(0);
        // Erratum S8 / spec 01 E16: the capped main NIN's +20 merit is part of NinjutsuMagicAttack.
        c.NinjutsuMagicAttack.Should().Be(G("Ninjutsu Magic Attack") + 20);
        c.NinjutsuDamagePercent.Should().Be(G("Ninjutsu Damage%"));
        c.ObiElements.Should().BeEquivalentTo(Enum.GetValues<Element>());
        c.TwilightCape.Should().BeTrue();
        c.MagicCritRateII.Should().Be(10);
        c.GunDamage.Should().BeNull();
        c.BulletDamage.Should().BeNull();

        var withTotals = SpellCaster.From(stats, Gear(Game, (GearSlot.Waist, "Orpheus's Sash")), build,
            ItemEffectResolver.Resolve(Game.ItemEffects!, Gear(Game, (GearSlot.Waist, "Orpheus's Sash")), EffectContext.Default));
        withTotals.AffinityPercent[Element.Fire].Should().Be(15, "spec 07 totals replace Orpheus's raw key, once");
    }

    // ================================================================ magic accuracy far above / below evasion

    [Theory]
    [InlineData(5000, 100, 0.95)]
    [InlineData(100, 5000, 0.05)]
    public void HitRate_Clamped_StatesSumToOne(int macc, int meva, double expected)
    {
        foreach (int rank in new[] { 150, 100, 50, 10, 5 })
        {
            var r = Run(S("Fire VI"), Caster(@int: 400, macc: macc, mdmg: 100), Foe(300, meva),
                new SpellConditions { ResistanceRankPercent = rank });
            if (rank == 10) r.Breakdown!.HitRate.Should().Be(0.05m);
            else if (rank != 5) r.Breakdown!.HitRate.Should().Be((decimal)expected);
            if (rank == 5)
            {
                r.Breakdown!.Scenarios.Should().ContainSingle();
                r.Breakdown.Scenarios[0].ResistFactor.Should().Be(1m / 16);
            }
            else r.Breakdown!.Scenarios.Should().HaveCount(4);
        }
    }

    // ================================================================ day / weather, Klimaform, cumulative, potency

    [Fact]
    public void Helix_ForcesOpposedDayAndWeatherPenalty()
    {
        // Pyrohelix II on Watersday in Water weather: both forced as penalties (−10 −10).
        var caster = Caster(@int: 400, mdmg: 100, macc: 2000, elemental: 400);
        var r = Run(S("Pyrohelix II"), caster, Foe(300, 500),
            new SpellConditions { Day = Element.Water, Weather = new WeatherCondition(Element.Water, false) });
        r.Breakdown!.Scenarios.Should().OnlyContain(s => s.DayWeatherPercent == -20);
        r.Breakdown.Scenarios.Should().HaveCount(4);
    }

    [Fact]
    public void Klimaform_NeedsMatchingWeather()
    {
        var caster = Caster(@int: 400, mdmg: 100, macc: 600, elemental: 400, klimaform: 25);
        var plain = Run(S("Fire VI"), caster, Foe(300, 1200), SpellConditions.None);
        var noWeather = Run(S("Fire VI"), caster, Foe(300, 1200), new SpellConditions { Klimaform = true });
        noWeather.ExpectedDamage.Should().Be(plain.ExpectedDamage);
        noWeather.Breakdown!.MagicAccuracy.Should().Be(plain.Breakdown!.MagicAccuracy);
        var storm = Run(S("Fire VI"), caster, Foe(300, 1200), new SpellConditions { Klimaform = true, Storm = Element.Fire });
        storm.Breakdown!.MagicAccuracy.Should().Be(plain.Breakdown.MagicAccuracy + 15);
        // Fire VI dINT 100 → D 1790; storm +10 with p 1/3; Klimaform ×1.25 after MAB/MDB (1.0 here).
        Row(storm, 10, 1m, false, storm.Breakdown.HitRate / 3, (int)Math.Floor(Math.Floor(1790 * 1.1m) * 1.25m));
    }

    [Fact]
    public void Cumulative_ExtraPotency_ExtraTerms()
    {
        var caster = Caster(@int: 400, mdmg: 100, macc: 3000, elemental: 400);
        var r = Run(S("Fire VI"), caster, Foe(300, 500), new SpellConditions
        {
            CumulativeElement = Element.Fire, CumulativeMagicPercent = 25, ExtraPotencyPercent = 10,
            ExtraMagicDamage = 10, ExtraMagicAttackBonus = 20, ExtraAffinityPercent = 5, ExtraMagicAccuracy = 7,
        });
        // D = 100 + 10 + 1690 + 0 = 1800 at dINT 100 → Aff 1890 → MAB 1.2 → 2268 → Cumulative 2835 → Extra 3118.
        r.Breakdown!.D.Should().Be(1800);
        r.Breakdown.MagicAccuracy.Should().Be(3000 + 400 + 30 + 7);
        Row(r, 0, 1m, false, 0.95m, 3118);
        var otherElement = Run(S("Fire VI"), caster, Foe(300, 500), new SpellConditions { CumulativeElement = Element.Ice, CumulativeMagicPercent = 25 });
        Row(otherElement, 0, 1m, false, 0.95m, 1790);
    }

    [Fact]
    public void MagicCritII_NotAppliedToQuickDraw()
    {
        var caster = Caster(agi: 300, mdmg: 100, macc: 3000, gun: 100, bullet: 100, mcrit2: 50);
        var r = Run(S("Fire Shot"), caster, Foe(300, 500, mdt: 50), SpellConditions.None);
        r.Breakdown!.Scenarios.Should().OnlyContain(s => !s.MagicCritII);
        // D = (200 × 2) × 1 + 100 = 500, TMDA ignored.
        Row(r, 0, 1m, false, 0.95m, 500);
    }

    // ================================================================ validation

    [Fact]
    public void Validation()
    {
        var foe = Foe(270, 1050);
        var fire = S("Fire VI");
        Action Call(SpellConditions c, Spell? s = null) => () => SpellCalculator.Compute(s ?? fire, Ex1Caster, foe, c);

        ((Action)(() => SpellCalculator.Compute(null!, Ex1Caster, foe, SpellConditions.None))).Should().Throw<ArgumentNullException>();
        ((Action)(() => SpellCalculator.Compute(fire, null!, foe, SpellConditions.None))).Should().Throw<ArgumentNullException>();
        ((Action)(() => SpellCalculator.Compute(fire, Ex1Caster, null!, SpellConditions.None))).Should().Throw<ArgumentNullException>();
        ((Action)(() => SpellCalculator.Compute(fire, Ex1Caster, foe, null!))).Should().Throw<ArgumentNullException>();
        ((Action)(() => SpellCalculator.ExpectedDamage(fire, Ex1Caster, foe, null!))).Should().Throw<ArgumentNullException>();

        Call(new SpellConditions { MagicBurstSteps = 1 }).Should().Throw<ArgumentOutOfRangeException>();
        Call(new SpellConditions { Targets = 0 }).Should().Throw<ArgumentOutOfRangeException>();
        Call(new SpellConditions { ResistanceRankPercent = 99 }).Should().Throw<ArgumentOutOfRangeException>();
        Call(new SpellConditions { EbullienceMagicDamage = 41 }).Should().Throw<ArgumentOutOfRangeException>();
        Call(new SpellConditions { FutaeMagicDamage = -1 }).Should().Throw<ArgumentOutOfRangeException>();
        Call(new SpellConditions { InninPercent = 5 }).Should().Throw<ArgumentOutOfRangeException>();
        Call(new SpellConditions { InninPercent = 31 }).Should().Throw<ArgumentOutOfRangeException>();
        Call(new SpellConditions { CumulativeMagicPercent = 7 }).Should().Throw<ArgumentOutOfRangeException>();
        Call(new SpellConditions { CumulativeMagicPercent = 30 }).Should().Throw<ArgumentOutOfRangeException>();
        Call(new SpellConditions { HelixMerits = 6 }).Should().Throw<ArgumentOutOfRangeException>();
        Call(new SpellConditions { HelixBaseDamageBonus = -1 }).Should().Throw<ArgumentOutOfRangeException>();
        Call(new SpellConditions { QuickDrawJobPointDamage = 41 }).Should().Throw<ArgumentOutOfRangeException>();
        Call(new SpellConditions { ExtraPotencyPercent = 1001 }).Should().Throw<ArgumentOutOfRangeException>();
        Call(new SpellConditions { ExtraPotencyPercent = -101 }).Should().Throw<ArgumentOutOfRangeException>();
        Call(new SpellConditions { Day = (Element)99 }).Should().Throw<ArgumentOutOfRangeException>();

        Call(new SpellConditions { Futae = true }).Should().Throw<ArgumentException>();
        Call(new SpellConditions { InninPercent = 10 }).Should().Throw<ArgumentException>();
        Call(new SpellConditions { MagicBurstSteps = 2 }, S("Fire Shot")).Should().Throw<ArgumentException>();
        Call(new SpellConditions { InninPercent = 10 }, S("Raiton: San")).Should().NotThrow();

        ((Action)(() => SpellCalculator.Compute(fire, Ex1Caster with { MagicCritRateII = 101 }, foe, SpellConditions.None)))
            .Should().Throw<ArgumentOutOfRangeException>();
        ((Action)(() => SpellCalculator.Compute(fire, Ex1Caster with { AffinityPercent = null! }, foe, SpellConditions.None)))
            .Should().Throw<ArgumentNullException>();
    }

    // ================================================================ fix round 1: errata S1-S3, S6, review M1, M2, M4

    [Fact]
    public void S1_ByName_ExactReasons()
    {
        var unknown = SpellCalculator.Compute(Game, "Firaga V", Ex1Caster, Foe(270, 1050), SpellConditions.None);
        unknown.Status.Should().Be(SpellStatus.Unsupported);
        unknown.Reason.Should().Be("UnknownSpell");
        unknown.ExpectedDamage.Should().Be(0m);
        unknown.Breakdown.Should().BeNull();
        unknown.Warnings.Should().BeEmpty();
        var noFile = SpellCalculator.Compute(NoSpellsGame.Value, "Fire VI", Ex1Caster, Foe(270, 1050), SpellConditions.None);
        noFile.Status.Should().Be(SpellStatus.MissingData);
        noFile.Reason.Should().Be("spell_damage.json");
        noFile.ExpectedDamage.Should().Be(0m);
        noFile.Breakdown.Should().BeNull();
        // The file check comes first: an unknown name without the file is MissingData.
        SpellCalculator.Compute(NoSpellsGame.Value, "Firaga V", Ex1Caster, Foe(270, 1050), SpellConditions.None).Reason
            .Should().Be("spell_damage.json");
        // By-name and record overloads agree for a known spell, including the breakdown.
        var byName = SpellCalculator.Compute(Game, "fire vi", Ex1Caster, Foe(270, 1050, mdb: 25), SpellConditions.None);
        var byRecord = SpellCalculator.Compute(S("Fire VI"), Ex1Caster, Foe(270, 1050, mdb: 25), SpellConditions.None);
        byName.ExpectedDamage.Should().Be(byRecord.ExpectedDamage);
        byName.Breakdown!.Scenarios.Should().Equal(byRecord.Breakdown!.Scenarios);
        ((Action)(() => SpellCalculator.Compute(null!, "Fire VI", Ex1Caster, Foe(270, 1050), SpellConditions.None)))
            .Should().Throw<ArgumentNullException>();
        ((Action)(() => SpellCalculator.ExpectedDamage(Game, null!, Ex1Caster, Foe(270, 1050), SpellConditions.None)))
            .Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void M1_ByName_ValidatesConditionsBeforeLookup()
    {
        var bad = new SpellConditions { Targets = 0 };
        ((Action)(() => SpellCalculator.Compute(Game, "Firaga V", Ex1Caster, Foe(270, 1050), bad)))
            .Should().Throw<ArgumentOutOfRangeException>();
        ((Action)(() => SpellCalculator.ExpectedDamage(Game, "Firaga V", Ex1Caster, Foe(270, 1050), bad)))
            .Should().Throw<ArgumentOutOfRangeException>();
        ((Action)(() => SpellCalculator.Compute(NoSpellsGame.Value, "Fire VI", Ex1Caster, Foe(270, 1050), bad)))
            .Should().Throw<ArgumentOutOfRangeException>();
        ((Action)(() => SpellCalculator.Compute(Game, "Firaga V", Ex1Caster with { MagicCritRateII = 101 }, Foe(270, 1050),
            SpellConditions.None))).Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void S2_InputRanges()
    {
        var foe = Foe(270, 1050);
        Action Call(SpellConditions c) => () => SpellCalculator.Compute(S("Fire VI"), Ex1Caster, foe, c);

        // MagicBurstSteps null or 2-10.
        Call(new SpellConditions { MagicBurstSteps = 2 }).Should().NotThrow();
        Call(new SpellConditions { MagicBurstSteps = 10 }).Should().NotThrow();
        Call(new SpellConditions { MagicBurstSteps = 11 }).Should().Throw<ArgumentOutOfRangeException>();
        Call(new SpellConditions { MagicBurstSteps = int.MaxValue }).Should().Throw<ArgumentOutOfRangeException>();
        // Extra*Percent and ExtraMagicAttackBonus >= -100.
        Call(new SpellConditions { ExtraAffinityPercent = -100, ExtraPotencyPercent = -100, ExtraMagicAttackBonus = -100 })
            .Should().NotThrow();
        Call(new SpellConditions { ExtraAffinityPercent = -101 }).Should().Throw<ArgumentOutOfRangeException>();
        Call(new SpellConditions { ExtraPotencyPercent = -101 }).Should().Throw<ArgumentOutOfRangeException>();
        Call(new SpellConditions { ExtraMagicAttackBonus = -101 }).Should().Throw<ArgumentOutOfRangeException>();
        // ExtraMagicAccuracy and ExtraMagicDamage -1000..1000.
        Call(new SpellConditions { ExtraMagicAccuracy = -1000, ExtraMagicDamage = 1000 }).Should().NotThrow();
        Call(new SpellConditions { ExtraMagicAccuracy = 1000, ExtraMagicDamage = -1000 }).Should().NotThrow();
        Call(new SpellConditions { ExtraMagicAccuracy = 1001 }).Should().Throw<ArgumentOutOfRangeException>();
        Call(new SpellConditions { ExtraMagicAccuracy = -1001 }).Should().Throw<ArgumentOutOfRangeException>();
        Call(new SpellConditions { ExtraMagicDamage = 1001 }).Should().Throw<ArgumentOutOfRangeException>();
        Call(new SpellConditions { ExtraMagicDamage = -1001 }).Should().Throw<ArgumentOutOfRangeException>();
        // Targets >= 1 for every spell, single-target included.
        Call(new SpellConditions { Targets = 0 }).Should().Throw<ArgumentOutOfRangeException>();
        ((Action)(() => SpellCalculator.Compute(S("Thundaja"), Ex1Caster, foe, new SpellConditions { Targets = 0 })))
            .Should().Throw<ArgumentOutOfRangeException>();

        // The -100 extreme gives zero damage, never negative.
        var zero = Run(S("Fire VI"), Ex1Caster, foe, new SpellConditions { ExtraPotencyPercent = -100 });
        zero.ExpectedDamage.Should().Be(0m);
        zero.Breakdown!.Scenarios.Should().OnlyContain(s => s.Damage == 0);
    }

    [Fact]
    public void M4_DamageCastIsChecked()
    {
        // D past the int range fails loudly instead of wrapping.
        var huge = Ex1Caster with { MagicDamage = int.MaxValue };
        ((Action)(() => SpellCalculator.Compute(S("Fire VI"), huge, Foe(270, 1050), SpellConditions.None)))
            .Should().Throw<OverflowException>();
        ((Action)(() => SpellCalculator.ExpectedDamage(S("Fire VI"), huge, Foe(270, 1050), SpellConditions.None)))
            .Should().Throw<OverflowException>();
        // A scenario damage past the int range after the multipliers.
        var big = Ex1Caster with { MagicDamage = 200_000_000, MagicAttackBonus = 2000 };
        ((Action)(() => SpellCalculator.Compute(S("Fire VI"), big, Foe(270, 1050), new SpellConditions { ExtraPotencyPercent = 1000 })))
            .Should().Throw<OverflowException>();
    }

    [Theory]
    [InlineData("Fire VI", 100, -2000, false)]   // dINT >= 0: 1690 - 2000 < 0 -> 0 (S3)
    [InlineData("Fire VI", -30, -2000, true)]    // dINT < 0 line, unchanged
    [InlineData("Impact", 0, -1000, false)]      // single band: 939 - 1000 -> 0
    [InlineData("Luminohelix II", 120, -300, false)]
    public void S3_BandedD_FlooredAtZero_ForEveryDInt(string spell, int dInt, int mdmg, bool negativeWarning)
    {
        var r = Run(S(spell), Caster(@int: 1000 + dInt, mdmg: mdmg, macc: 2000), Foe(1000, 500), SpellConditions.None);
        r.Breakdown!.D.Should().Be(0);
        r.ExpectedDamage.Should().Be(0m);
        r.Breakdown.Scenarios.Should().OnlyContain(s => s.Damage == 0);
        if (negativeWarning) r.Warnings.Should().Equal(SpellWarning.NegativeDInt);
        else r.Warnings.Should().BeEmpty("the NegativeDInt warning is unchanged (S3)");
        Run(S(spell), Caster(@int: 1000 + dInt, mdmg: mdmg, macc: 2000), Foe(1000, 500),
            new SpellConditions { ExtraMagicDamage = -1000 }).Breakdown!.D.Should().Be(0);
    }

    [Fact]
    public void S4_From_NullTotalsByName_NoneMeansNoEffects()
    {
        var gear = Gear(Game, (GearSlot.Waist, "Orpheus's Sash"), (GearSlot.Back, "Twilight Cape"));
        var obiGear = Gear(Game, (GearSlot.Waist, "Hachirin-no-Obi"));
        var build = CharacterBuild.Capped(Job.Blm, Job.Rdm);
        var stats = StatCalculator.Compute(build, gear, BuffSelection.None);

        var byName = SpellCaster.From(stats, gear, build);
        byName.TwilightCape.Should().BeTrue();
        byName.AffinityPercent[Element.Fire].Should().Be(15, "null: Orpheus's raw Elemental Bonus is counted");
        SpellCaster.From(stats, obiGear, build).ObiElements.Should().HaveCount(8, "null: obis by item name");

        var none = SpellCaster.From(stats, gear, build, ItemEffectTotals.None);
        none.TwilightCape.Should().BeFalse();
        none.AffinityPercent.Should().NotContainKey(Element.Fire, "None: Orpheus's replaced raw key is skipped");
        SpellCaster.From(stats, obiGear, build, ItemEffectTotals.None).ObiElements.Should().BeEmpty("None: no item effects");

        var totals = ItemEffectResolver.Resolve(Game.ItemEffects!, gear, EffectContext.Default with { TargetDistance = 13 });
        var resolved = SpellCaster.From(stats, gear, build, totals);
        resolved.TwilightCape.Should().BeTrue();
        resolved.AffinityPercent[Element.Fire].Should().Be(1, "totals: Orpheus at 13 yalms, from the caller's context");
    }

    [Fact]
    public void S6_SpellMagicAccuracyBonus_AppliesToEveryFamily()
    {
        // Data-driven: the bonus is a spell property; a ninjutsu record with a bonus adds it like a nuke does.
        var foe = Foe(170, 1040);
        var raiton = S("Raiton: San");
        raiton.MagicAccuracyBonus.Should().Be(0);
        var plain = Run(raiton, Ex7Caster, foe, SpellConditions.None);
        var bonus = Run(raiton with { MagicAccuracyBonus = 25 }, Ex7Caster, foe, SpellConditions.None);
        bonus.Breakdown!.MagicAccuracy.Should().Be(plain.Breakdown!.MagicAccuracy + 25);
        Catalog.All.Where(s => s.Family is not (SpellFamily.Nuke or SpellFamily.Ja or SpellFamily.Helix or SpellFamily.Impact))
            .Should().OnlyContain(s => s.MagicAccuracyBonus == 0);
    }

    // ================================================================ hot path

    [Fact]
    public void ExpectedDamage_DoesNotAllocate()
    {
        var caster = Caster(@int: 380, mdmg: 341, macc: 420, maccSkill: 255, elemental: 449, mab: 220,
            affinity: new() { [Element.Light] = 26 }, ebullience: 21, klimaform: 25, mcrit2: 10);
        var foe = Foe(260, 1150);
        var conditions = new SpellConditions
        {
            Day = Element.Light, Weather = new WeatherCondition(Element.Light, true), Ebullience = true, Klimaform = true,
            HelixMerits = 5, MagicBurstSteps = 3,
        };
        var spells = new[] { S("Luminohelix II"), S("Fire VI"), S("Thundaja"), S("Kaustra"), S("Impact") };
        var ninSpell = S("Raiton: San");
        var ninCaster = Ex7Caster;
        var ninConditions = new SpellConditions { Futae = true, InninPercent = 20, Day = Element.Lightning };
        var qdCaster = Caster(agi: 300, mdmg: 217, macc: 400, gun: 107, bullet: 245, qd: 40, qdPct: 60);
        var qd = S("Fire Shot");
        var qdConditions = new SpellConditions { Day = Element.Fire, Weather = new WeatherCondition(Element.Fire, false) };

        decimal sink = 0;
        void All()
        {
            foreach (var s in spells) sink += SpellCalculator.ExpectedDamage(s, caster, foe, conditions);
            sink += SpellCalculator.ExpectedDamage(ninSpell, ninCaster, foe, ninConditions);
            sink += SpellCalculator.ExpectedDamage(qd, qdCaster, foe, qdConditions);
        }
        All();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) All();
        long after = GC.GetAllocatedBytesForCurrentThread();
        (after - before).Should().Be(0);
        sink.Should().BeGreaterThan(0);
    }

    [Fact]
    public void ExpectedDamage_EqualsCompute_ForEveryCatalogSpell()
    {
        var caster = Caster(@int: 400, agi: 300, mdmg: 200, macc: 500, maccSkill: 255, elemental: 450, dark: 450, ninjutsu: 450,
            mab: 200, affinity: new() { [Element.Fire] = 10 }, mcrit2: 10, gun: 100, bullet: 200, ninMain: true);
        var foe = Foe(300, 1000, mdb: 10, mdt: 5);
        var c = new SpellConditions { Day = Element.Fire, Weather = new WeatherCondition(Element.Ice, true), Targets = 4 };
        foreach (var s in Catalog.All)
        {
            var r = Run(s, caster, foe, c);
            r.ExpectedDamage.Should().BeGreaterThan(0, s.Name);
        }
    }
}
