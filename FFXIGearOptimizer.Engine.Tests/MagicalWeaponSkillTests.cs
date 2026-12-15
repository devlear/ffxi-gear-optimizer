using AwesomeAssertions;
using FFXIGearOptimizer.Engine.Buffs;
using FFXIGearOptimizer.Engine.Enemies;
using FFXIGearOptimizer.Engine.WeaponSkills;
using Calc = FFXIGearOptimizer.Engine.WeaponSkills.WeaponSkillCalculator;

namespace FFXIGearOptimizer.Engine.Tests;

/// <summary>Spec 05 (magical and hybrid weapon skills): every §5 example, the §6 checks and the edge cases.</summary>
public class MagicalWeaponSkillTests
{
    // ================================================================ helpers

    private static readonly Lazy<WeaponSkillCatalog> LazyCatalog =
        new(() => WeaponSkillCatalog.Load(Path.Combine(TestData.RebuiltDataDirectory, "weaponskills.json")));

    private static WeaponSkillCatalog Catalog => LazyCatalog.Value;

    private static WeaponSkill Ws(string name)
    {
        var ws = Catalog.Find(name);
        ws.Should().NotBeNull($"'{name}' should be in weaponskills.json");
        return ws!;
    }

    private static readonly IReadOnlySet<Element> NoObi = new HashSet<Element>();
    private static readonly Element[] AllElements = Enum.GetValues<Element>();

    private static WsCaster Caster(
        int str = 0, int dex = 0, int vit = 0, int agi = 0, int @int = 0, int mnd = 0, int chr = 0,
        int mab = 0, int macc = 0, int maccSkill = 0, int weaponTypeSkill = 0, int magicDamage = 0, int wsd = 0,
        int tpBonus = 0, decimal ftpBonus = 0, Dictionary<Element, int>? affinity = null, IReadOnlySet<Element>? obi = null,
        bool twilight = false, int mcrit2 = 0, int? weaponLevel = 119, bool elementalWsDamage = false) =>
        new(str, dex, vit, agi, @int, mnd, chr, mab, macc, maccSkill, weaponTypeSkill, magicDamage, wsd, tpBonus, ftpBonus,
            affinity ?? new Dictionary<Element, int>(), obi ?? NoObi, twilight, mcrit2, weaponLevel, elementalWsDamage);

    /// <summary>An enemy with the fields spec 05 reads (others irrelevant).</summary>
    private static EnemyStats Foe(int @int, int magicEvasion, int mdb = 0, int mdt = 0, int mnd = 200) =>
        EnemyCalculator.Apply(new Enemy("Target", 135, 1000, 1000, 200, 200, @int, mnd, 200, magicEvasion, mdb, mdt), DebuffSelection.None);

    /// <summary>§4: expected values within 1e-6 (1/3 is not exact in decimal).</summary>
    private static void Near(decimal actual, decimal expected, string because = "") =>
        Math.Abs(actual - expected).Should().BeLessThanOrEqualTo(1e-6m, $"{because}: expected {expected}, got {actual}");

    private static WsDamageResult Ok(WsDamageResult r)
    {
        r.Status.Should().Be(WsStatus.Ok, r.Reason);
        r.Reason.Should().BeNull();
        r.Breakdown.Should().NotBeNull();
        return r;
    }

    /// <summary>One scenario row: its probability and its exact integer damage.</summary>
    private static void Row(WsDamageResult r, Element element, int dw, decimal resistFactor, bool mcrit, decimal probability, int damage)
    {
        var matches = r.Breakdown!.Scenarios
            .Where(s => s.Element == element && s.DayWeatherPercent == dw && s.ResistFactor == resistFactor && s.MagicCritII == mcrit)
            .ToList();
        matches.Should().ContainSingle($"one scenario {element}/DW {dw}/resist {resistFactor}/MCrit {mcrit}");
        Near(matches[0].Probability, probability, $"probability of {element}/{dw}/{resistFactor}/{mcrit}");
        matches[0].Damage.Should().Be(damage, $"damage of {element}/{dw}/{resistFactor}/{mcrit}");
    }

    private static void Rows(WsDamageResult r, int count)
    {
        r.Breakdown!.Scenarios.Should().HaveCount(count);
        Near(r.Breakdown.Scenarios.Sum(s => s.Probability), 1m, "probabilities sum to 1");
        r.Breakdown.Scenarios.Should().OnlyContain(s => s.Probability > 0);
    }

    // ================================================================ §5 Example 1 — Leaden Salute

    private static WsCaster Ex1Caster => Caster(agi: 380, @int: 230, mab: 210, macc: 280, maccSkill: 250, weaponTypeSkill: 480,
        magicDamage: 217, wsd: 40, tpBonus: 250, affinity: new() { [Element.Dark] = 48 });

    [Fact]
    public void Example1_LeadenSalute_TpOverCap_PotencyBonus()
    {
        var r = Ok(Calc.Magical(Ws("Leaden Salute"), Ex1Caster, Foe(260, 1050), 2800,
            new WsConditions { Day = Element.Fire, WsPotencyPercent = 30 }));
        var b = r.Breakdown!;
        b.EffectiveTp.Should().Be(3000);
        b.Ftp.Should().Be(10.0m);
        b.BaseValue.Should().Be(201);
        b.Wsc.Should().Be(380);
        b.DStat.Should().Be(240);
        b.MagicDamage.Should().Be(217);
        b.D0.Should().Be(6267);
        b.MagicAccuracy.Should().Be(1090);
        b.MagicEvasion.Should().Be(1050);
        b.HitRate.Should().Be(0.90m);

        Rows(r, 4);
        Row(r, Element.Dark, 0, 1m, false, 0.9m, 52327);
        Row(r, Element.Dark, 0, 0.5m, false, 0.09m, 26159);
        Row(r, Element.Dark, 0, 0.25m, false, 0.009m, 13076);
        Row(r, Element.Dark, 0, 0.125m, false, 0.001m, 6536);

        Near(r.ExpectedDamage, 4957283m / 100m, "Example 1");
        r.ExpectedDamage.Should().Be(49572.83m);
        r.PhysicalPart.Should().Be(0m);
        r.MagicalPart.Should().Be(r.ExpectedDamage);
        r.Warnings.Should().Equal(WsWarning.DStatCapUnknown);
    }

    // ================================================================ §5 Example 2 — Aeolian Edge

    private static WsCaster Ex2Caster => Caster(dex: 320, @int: 290, mab: 180, macc: 300, maccSkill: 250, weaponTypeSkill: 470,
        magicDamage: 217, wsd: 30, affinity: new() { [Element.Wind] = 15 });

    [Fact]
    public void Example2_AeolianEdge_InterpolatedFtp_DStatCap_DayProcWithoutObi()
    {
        var r = Ok(Calc.Magical(Ws("Aeolian Edge"), Ex2Caster, Foe(230, 1000, mdb: 10), 1500,
            new WsConditions { Day = Element.Wind }));
        var b = r.Breakdown!;
        b.EffectiveTp.Should().Be(1500);
        b.Ftp.Should().Be(2.5m);
        b.BaseValue.Should().Be(201);
        b.Wsc.Should().Be(244);
        b.DStat.Should().Be(32);
        b.D0.Should().Be(1361);
        b.MagicAccuracy.Should().Be(1147);
        b.HitRate.Should().Be(0.95m);

        Rows(r, 8);
        Row(r, Element.Wind, 10, 1m, false, 19m / 100, 5694);
        Row(r, Element.Wind, 10, 0.5m, false, 19m / 2000, 2845);
        Row(r, Element.Wind, 10, 0.25m, false, 19m / 40000, 1422);
        Row(r, Element.Wind, 10, 0.125m, false, 1m / 40000, 707);
        Row(r, Element.Wind, 0, 1m, false, 19m / 25, 5177);
        Row(r, Element.Wind, 0, 0.5m, false, 19m / 500, 2587);
        Row(r, Element.Wind, 0, 0.25m, false, 19m / 10000, 1293);
        Row(r, Element.Wind, 0, 0.125m, false, 1m / 10000, 644);
        r.Breakdown!.Scenarios.Select(s => s.DayWeatherPercent).Should().Equal([10, 10, 10, 10, 0, 0, 0, 0], "day proc yes before no");

        Near(r.ExpectedDamage, 205797109m / 40000m, "Example 2");
        Near(r.ExpectedDamage, 5144.927725m, "Example 2 decimal");
        r.Warnings.Should().BeEmpty();
    }

    // ================================================================ §5 Example 3 — Sanguine Blade

    [Fact]
    public void Example3_SanguineBlade_OpposedDoubleWeatherWithoutObi()
    {
        var caster = Caster(str: 330, mnd: 300, @int: 260, mab: 120, macc: 250, maccSkill: 250, weaponTypeSkill: 460,
            magicDamage: 217, wsd: 20, affinity: new() { [Element.Dark] = 33 });
        var r = Ok(Calc.Magical(Ws("Sanguine Blade"), caster, Foe(250, 1100), 1000,
            new WsConditions { Day = Element.Water, Weather = new WeatherCondition(Element.Light, true) }));
        var b = r.Breakdown!;
        b.Ftp.Should().Be(2.75m);
        b.Wsc.Should().Be(249);
        b.DStat.Should().Be(20);
        b.D0.Should().Be(1474);
        b.MagicAccuracy.Should().Be(1070);
        b.HitRate.Should().Be(0.35m);

        Rows(r, 8);
        Row(r, Element.Dark, -25, 1m, false, 7m / 60, 3880);
        Row(r, Element.Dark, -25, 0.5m, false, 91m / 1200, 1940);
        Row(r, Element.Dark, -25, 0.25m, false, 1183m / 24000, 968);
        Row(r, Element.Dark, -25, 0.125m, false, 2197m / 24000, 482);
        Row(r, Element.Dark, 0, 1m, false, 7m / 30, 5174);
        Row(r, Element.Dark, 0, 0.5m, false, 91m / 600, 2587);
        Row(r, Element.Dark, 0, 0.25m, false, 1183m / 12000, 1293);
        Row(r, Element.Dark, 0, 0.125m, false, 2197m / 12000, 646);
        r.Breakdown!.Scenarios.Select(s => s.DayWeatherPercent).Should().Equal([-25, -25, -25, -25, 0, 0, 0, 0], "weather proc yes before no");

        Near(r.ExpectedDamage, 3044387m / 1200m, "Example 3");
        r.Warnings.Should().Equal(WsWarning.DStatCapUnknown);
    }

    // ================================================================ §5 Example 4 — Seraph Blade

    private static WsCaster Ex4Caster => Caster(str: 250, mnd: 220, @int: 200, mab: 100, macc: 150, maccSkill: 0, weaponTypeSkill: 400,
        magicDamage: 0, wsd: 10, mcrit2: 10, affinity: new() { [Element.Light] = 11 }, obi: new HashSet<Element> { Element.Light },
        weaponLevel: 75);

    private static EnemyStats Ex4Foe => Foe(150, 600, mdb: -20, mdt: 25);

    [Fact]
    public void Example4_SeraphBlade_LevelBelow100_KorinObi_MdbDown_MdtUp_MagicCritII()
    {
        var r = Ok(Calc.Magical(Ws("Seraph Blade"), Ex4Caster, Ex4Foe, 2000, new WsConditions { Day = Element.Light }));
        var b = r.Breakdown!;
        b.Ftp.Should().Be(2.625m);
        b.BaseValue.Should().Be(116);
        b.Wsc.Should().Be(188);
        b.DStat.Should().Be(0);
        b.MagicDamage.Should().Be(0);
        b.D0.Should().Be(798);
        b.MagicAccuracy.Should().Be(675);
        b.HitRate.Should().Be(0.95m);

        Rows(r, 8);
        Row(r, Element.Light, 10, 1m, true, 19m / 200, 4180);
        Row(r, Element.Light, 10, 0.5m, true, 19m / 4000, 2086);
        Row(r, Element.Light, 10, 0.25m, true, 19m / 80000, 1041);
        Row(r, Element.Light, 10, 0.125m, true, 1m / 80000, 518);
        Row(r, Element.Light, 10, 1m, false, 171m / 200, 3344);
        Row(r, Element.Light, 10, 0.5m, false, 171m / 4000, 1669);
        Row(r, Element.Light, 10, 0.25m, false, 171m / 80000, 833);
        Row(r, Element.Light, 10, 0.125m, false, 9m / 80000, 414);

        Near(r.ExpectedDamage, 133582363m / 40000m, "Example 4");
        Near(r.ExpectedDamage, 3339.559075m, "Example 4 decimal");
        r.Warnings.Should().BeEmpty();
    }

    // ================================================================ §5 Example 5 — Wildfire

    [Fact]
    public void Example5_Wildfire_ResistanceRank50()
    {
        var caster = Caster(agi: 400, @int: 220, mab: 150, macc: 200, maccSkill: 228, weaponTypeSkill: 490, magicDamage: 217, wsd: 25);
        var r = Ok(Calc.Magical(Ws("Wildfire"), caster, Foe(200, 900), 1000, new WsConditions { ResistanceRankPercent = 50 }));
        var b = r.Breakdown!;
        b.Ftp.Should().Be(5.5m);
        b.Wsc.Should().Be(240);
        b.DStat.Should().Be(400);
        b.D0.Should().Be(3042);
        b.MagicEvasion.Should().Be(1013);
        b.MagicAccuracy.Should().Be(1033);
        b.HitRate.Should().Be(0.70m);

        Rows(r, 4);
        Row(r, Element.Fire, 0, 0.5m, false, 7m / 10, 4752);
        Row(r, Element.Fire, 0, 0.25m, false, 21m / 100, 2375);
        Row(r, Element.Fire, 0, 0.125m, false, 63m / 1000, 1187);
        Row(r, Element.Fire, 0, 0.0625m, false, 27m / 1000, 593);

        Near(r.ExpectedDamage, 1957971m / 500m, "Example 5");
        r.ExpectedDamage.Should().Be(3915.942m);
        r.Warnings.Should().BeEmpty();
    }

    // ================================================================ §5 Example 6 — Starburst

    private static WsCaster Ex6Caster => Caster(str: 200, mnd: 180, @int: 200, mab: 50, macc: 100, maccSkill: 0, weaponTypeSkill: 400,
        affinity: new() { [Element.Light] = 11, [Element.Dark] = 5 }, weaponLevel: null);

    private static WsConditions Ex6Conditions => new() { Day = Element.Fire, BluntDamageTakenPercent = 0 };

    [Fact]
    public void Example6_Starburst_RandomLightDark_LevelPlus2_BluntDt()
    {
        var r = Ok(Calc.Magical(Ws("Starburst"), Ex6Caster, Foe(180, 650, mdt: 25), 2500, Ex6Conditions));
        var b = r.Breakdown!;
        b.EffectiveTp.Should().Be(2500);
        b.Ftp.Should().Be(4.405m);
        b.BaseValue.Should().Be(101);
        b.Wsc.Should().Be(152);
        b.DStat.Should().Be(18);
        b.D0.Should().Be(1132);
        b.MagicAccuracy.Should().Be(615);
        b.HitRate.Should().Be(0.32m);

        Rows(r, 8);
        Row(r, Element.Light, 0, 1m, false, 4m / 25, 1884);
        Row(r, Element.Light, 0, 0.5m, false, 68m / 625, 942);
        Row(r, Element.Light, 0, 0.25m, false, 1156m / 15625, 471);
        Row(r, Element.Light, 0, 0.125m, false, 4913m / 31250, 235);
        Row(r, Element.Dark, 0, 1m, false, 4m / 25, 1782);
        Row(r, Element.Dark, 0, 0.5m, false, 68m / 625, 891);
        Row(r, Element.Dark, 0, 0.25m, false, 1156m / 15625, 445);
        Row(r, Element.Dark, 0, 0.125m, false, 4913m / 31250, 222);
        r.Breakdown!.Scenarios.Take(4).Should().OnlyContain(s => s.Element == Element.Light, "Light before Dark");

        Near(r.ExpectedDamage, 28925233m / 31250m, "Example 6");
        r.ExpectedDamage.Should().Be(925.607456m);
        r.Warnings.Should().BeEmpty();
    }

    [Fact]
    public void Example6_Starburst_LightOnly()
    {
        var r = Ok(Calc.Magical(Ws("Starburst"), Ex6Caster, Foe(180, 650, mdt: 25), 2500,
            Ex6Conditions with { RandomElement = Element.Light }));
        Rows(r, 4);
        Row(r, Element.Light, 0, 1m, false, 8m / 25, 1884);
        Row(r, Element.Light, 0, 0.5m, false, 136m / 625, 942);
        Row(r, Element.Light, 0, 0.25m, false, 2312m / 15625, 471);
        Row(r, Element.Light, 0, 0.125m, false, 4913m / 15625, 235);
        Near(r.ExpectedDamage, 14866307m / 15625m, "Example 6 Light");
        r.ExpectedDamage.Should().Be(951.443648m);
    }

    [Fact]
    public void Example6_Starburst_DarkOnly()
    {
        var r = Ok(Calc.Magical(Ws("Starburst"), Ex6Caster, Foe(180, 650, mdt: 25), 2500,
            Ex6Conditions with { RandomElement = Element.Dark }));
        Rows(r, 4);
        Row(r, Element.Dark, 0, 1m, false, 8m / 25, 1782);
        Row(r, Element.Dark, 0, 0.5m, false, 136m / 625, 891);
        Row(r, Element.Dark, 0, 0.25m, false, 2312m / 15625, 445);
        Row(r, Element.Dark, 0, 0.125m, false, 4913m / 15625, 222);
        Near(r.ExpectedDamage, 14058926m / 15625m, "Example 6 Dark");
        r.ExpectedDamage.Should().Be(899.771264m);
    }

    // ================================================================ §5 Example 7 — Tachi: Jinpu (hybrid)

    [Fact]
    public void Example7_TachiJinpu_Hybrid_FurinObiInMatchingWeather()
    {
        var caster = Caster(@int: 150, mab: 40, macc: 120, maccSkill: 228, weaponTypeSkill: 470, wsd: 35,
            obi: new HashSet<Element> { Element.Wind });
        var r = Ok(Calc.Hybrid(Ws("Tachi: Jinpu"), caster, Foe(250, 900),
            new WsConditions { Day = Element.Wind, Weather = new WeatherCondition(Element.Wind, false) },
            new HybridPhysicalPart(5234.75m, 0.97m, 2412.6m)));
        var b = r.Breakdown!;
        b.D0.Should().Be(2412);
        (b.EffectiveTp, b.Ftp, b.BaseValue, b.Wsc, b.DStat, b.MagicDamage).Should().Be((0, 0m, 0, 0, 0, 0));
        b.MagicAccuracy.Should().Be(888);
        b.HitRate.Should().Be(0.44m);

        Rows(r, 4);
        Row(r, Element.Wind, 20, 1m, false, 11m / 25, 5468);
        Row(r, Element.Wind, 20, 0.5m, false, 154m / 625, 2733);
        Row(r, Element.Wind, 20, 0.25m, false, 2156m / 15625, 1366);
        Row(r, Element.Wind, 20, 0.125m, false, 2744m / 15625, 681);

        r.PhysicalPart.Should().Be(5234.75m);
        Near(r.MagicalPart, 3285.7894848m, "Example 7 magical part");
        Near(r.ExpectedDamage, 8520.5394848m, "Example 7");
        r.Warnings.Should().BeEmpty();
    }

    // ================================================================ §5 Example 8 — Blade: Teki (hybrid)

    [Fact]
    public void Example8_BladeTeki_Hybrid_DoubleWeather_Rank130_DStatIgnored()
    {
        var caster = Caster(@int: 210, mab: 70, macc: 200, maccSkill: 242, weaponTypeSkill: 480, wsd: 10);
        var r = Ok(Calc.Hybrid(Ws("Blade: Teki"), caster, Foe(200, 1100),
            new WsConditions { Weather = new WeatherCondition(Element.Water, true), ResistanceRankPercent = 130 },
            new HybridPhysicalPart(1820m, 0.9m, 1650.9m)));
        var b = r.Breakdown!;
        b.D0.Should().Be(1650);
        b.DStat.Should().Be(0);
        b.MagicEvasion.Should().Be(1056);
        b.MagicAccuracy.Should().Be(1032);
        b.HitRate.Should().Be(0.38m);

        Rows(r, 8);
        Row(r, Element.Water, 25, 1m, false, 19m / 150, 3855);
        Row(r, Element.Water, 25, 0.5m, false, 589m / 7500, 1927);
        Row(r, Element.Water, 25, 0.25m, false, 18259m / 375000, 962);
        Row(r, Element.Water, 25, 0.125m, false, 29791m / 375000, 479);
        Row(r, Element.Water, 0, 1m, false, 19m / 75, 3085);
        Row(r, Element.Water, 0, 0.5m, false, 589m / 3750, 1542);
        Row(r, Element.Water, 0, 0.25m, false, 18259m / 187500, 770);
        Row(r, Element.Water, 0, 0.125m, false, 29791m / 187500, 385);
        r.Breakdown!.Scenarios.Select(s => s.DayWeatherPercent).Should().Equal([25, 25, 25, 25, 0, 0, 0, 0], "weather proc yes before no");

        r.PhysicalPart.Should().Be(1820m);
        Near(r.MagicalPart, 1695.9706248m, "Example 8 magical part");
        Near(r.ExpectedDamage, 3515.9706248m, "Example 8");
        r.Warnings.Should().Equal(WsWarning.HybridDStatIgnored);
    }

    // ================================================================ §5 Example 9 — fTP

    [Fact]
    public void Example9a_Trueflight_Tp2250()
    {
        var r = Ok(Calc.Magical(Ws("Trueflight"), Caster(), Foe(200, 600), 2250, WsConditions.None));
        r.Breakdown!.Ftp.Should().Be(7.287109375m);
    }

    [Fact]
    public void Example9b_AeolianEdge_Tp1500_FotiaGorgetAndBelt()
    {
        var r = Ok(Calc.Magical(Ws("Aeolian Edge"), Caster(ftpBonus: 0.09765625m + 0.09765625m), Foe(200, 600), 1500, WsConditions.None));
        r.Breakdown!.Ftp.Should().Be(2.6953125m);
    }

    [Fact]
    public void Example9c_SanguineBlade_Tp2999_Constant()
    {
        var r = Ok(Calc.Magical(Ws("Sanguine Blade"), Caster(), Foe(200, 600), 2999, WsConditions.None));
        r.Breakdown!.Ftp.Should().Be(2.75m);
    }

    // ================================================================ §5 Example 10 — day/weather factor

    private static void Outcomes(IReadOnlyList<(int Percent, decimal Probability)> actual, params (decimal Factor, decimal Probability)[] expected)
    {
        actual.Should().HaveCount(expected.Length);
        foreach (var (factor, probability) in expected)
        {
            var hits = actual.Where(o => (100 + o.Percent) / 100m == factor).ToList();
            hits.Should().ContainSingle($"one outcome with factor {factor}");
            Near(hits[0].Probability, probability, $"factor {factor}");
        }
    }

    [Fact]
    public void Example10a_Firesday_DoubleWater_KarinObi()
    {
        var c = new WsConditions { Day = Element.Fire, Weather = new WeatherCondition(Element.Water, true) };
        Outcomes(Calc.DayWeather(Element.Fire, c, new HashSet<Element> { Element.Fire }, false),
            (1.10m, 2m / 3), (0.85m, 1m / 3));
    }

    [Fact]
    public void Example10b_Firesday_DoubleWater_Hachirin()
    {
        var c = new WsConditions { Day = Element.Fire, Weather = new WeatherCondition(Element.Water, true) };
        Outcomes(Calc.DayWeather(Element.Fire, c, new HashSet<Element>(AllElements), false), (0.85m, 1m));
    }

    [Fact]
    public void Example10c_Firesday_DoubleWater_NoObi()
    {
        var c = new WsConditions { Day = Element.Fire, Weather = new WeatherCondition(Element.Water, true) };
        Outcomes(Calc.DayWeather(Element.Fire, c, NoObi, false),
            (0.85m, 1m / 15), (1.10m, 2m / 15), (0.75m, 4m / 15), (1.00m, 8m / 15));
    }

    [Fact]
    public void Example10d_LightWs_Lightsday_DoubleLight_Hachirin_TwilightCape_AtCap()
    {
        var c = new WsConditions { Day = Element.Light, Weather = new WeatherCondition(Element.Light, true) };
        var o = Calc.DayWeather(Element.Light, c, new HashSet<Element>(AllElements), true);
        Outcomes(o, (1.40m, 1m));
        o[0].Percent.Should().Be(40);
    }

    [Fact]
    public void Example10e_Firestorm_OverridesDoubleWaterAreaWeather()
    {
        var c = new WsConditions { Storm = Element.Fire, Weather = new WeatherCondition(Element.Water, true) };
        Outcomes(Calc.DayWeather(Element.Fire, c, NoObi, false), (1.10m, 1m / 3), (1.00m, 2m / 3));
    }

    // ================================================================ §5 Example 11 — status

    [Fact]
    public void Example11a_EnergyDrain_Unsupported_Ftp()
    {
        var r = Calc.Magical(Ws("Energy Drain"), Caster(), Foe(200, 600), 2000, WsConditions.None);
        r.Status.Should().Be(WsStatus.Unsupported);
        r.Reason.Should().Be("ftp");
        r.ExpectedDamage.Should().Be(0m);
        r.Breakdown.Should().BeNull();
    }

    [Fact]
    public void Example11b_LeadenSalute_NoWeaponLevel_MissingData()
    {
        var r = Calc.Magical(Ws("Leaden Salute"), Caster(weaponLevel: null), Foe(200, 600), 2000, WsConditions.None);
        r.Status.Should().Be(WsStatus.MissingData);
        r.Reason.Should().Be("WeaponLevel");
        r.ExpectedDamage.Should().Be(0m);
        r.Breakdown.Should().BeNull();
    }

    [Fact]
    public void Example11c_SavageBlade_ToMagical_Unsupported_Kind()
    {
        var r = Calc.Magical(Ws("Savage Blade"), Caster(), Foe(200, 600), 2000, WsConditions.None);
        r.Status.Should().Be(WsStatus.Unsupported);
        r.Reason.Should().Be("kind");
        r.ExpectedDamage.Should().Be(0m);
        r.Breakdown.Should().BeNull();
    }

    [Fact]
    public void Example11d_Sunburst_NoWeaponLevel_Ok()
    {
        var r = Ok(Calc.Magical(Ws("Sunburst"), Caster(weaponLevel: null), Foe(200, 600), 2000, WsConditions.None));
        r.Breakdown!.BaseValue.Should().Be(101);
    }

    // ================================================================ §5 Example 12 — TP Bonus attribution

    private static GearSet Gear(params (GearSlot Slot, string Name)[] pieces)
    {
        var gear = new GearSet(TestData.Game);
        foreach (var (slot, name) in pieces)
        {
            var item = TestData.Game.Items.Find(name, slot);
            item.Should().NotBeNull($"item '{name}' should be allowed in {slot}");
            gear[slot] = item;
        }
        return gear;
    }

    private static (PlayerStats Stats, GearSet Gear) Example12Gear()
    {
        var gear = Gear((GearSlot.Main, "Naegling"), (GearSlot.Ranged, "Fomalhaut R15"), (GearSlot.Ear1, "Moonshade Earring"));
        var stats = StatCalculator.Compute(CharacterBuild.Capped(Job.Cor, Job.Nin), gear, BuffSelection.None);
        stats[Stat.TPBonus].Should().Be(750, "spec 01 TPBonus = 0 + 500 + 250");
        return (stats, gear);
    }

    [Fact]
    public void Example12a_LeadenSalute_RangedWs_KeepsRangedTpBonus()
    {
        var (stats, gear) = Example12Gear();
        var ws = Ws("Leaden Salute");
        var caster = WsCaster.From(stats, gear, ws, 119);
        caster.TpBonus.Should().Be(750);
        caster.WeaponTypeSkill.Should().Be((int)stats[Stat.RangedSkill]);
        var r = Ok(Calc.Magical(ws, caster, Foe(200, 600), 2400, WsConditions.None));
        r.Breakdown!.EffectiveTp.Should().Be(3000);
    }

    [Fact]
    public void Example12b_SeraphBlade_MeleeWs_DropsRangedTpBonus()
    {
        var (stats, gear) = Example12Gear();
        var ws = Ws("Seraph Blade");
        var caster = WsCaster.From(stats, gear, ws, 119);
        caster.TpBonus.Should().Be(250);
        caster.WeaponTypeSkill.Should().Be((int)stats[Stat.MainHandSkill]);
        var r = Ok(Calc.Magical(ws, caster, Foe(200, 600), 2400, WsConditions.None));
        r.Breakdown!.EffectiveTp.Should().Be(2650);
    }

    // ================================================================ §5 Example 13 — magic accuracy pieces

    [Theory]
    [InlineData(-100, -30)]
    [InlineData(-50, -25)]
    [InlineData(-30, -20)]
    [InlineData(-11, -10)]
    [InlineData(10, 10)]
    [InlineData(20, 15)]
    [InlineData(60, 27)]
    [InlineData(70, 30)]
    public void Example13_DStatMagicAccuracy(int d, int expected) => Calc.DStatMAcc(d).Should().Be(expected);

    [Theory]
    [InlineData(-25, 37)]
    [InlineData(-35, 32)]
    [InlineData(-200, 5)]
    [InlineData(60, 95)]
    public void Example13_MagicHitRate(int dMAcc, int expectedPercent) => Calc.MagicHitRatePercent(dMAcc).Should().Be(expectedPercent);

    // ================================================================ Edge (a): TP anchors and the 3000 cap

    [Theory]
    [InlineData(1000, 0, 1000, "2.0")]
    [InlineData(2000, 0, 2000, "3.0")]
    [InlineData(3000, 0, 3000, "4.5")]
    [InlineData(2500, 1000, 3000, "4.5")]
    [InlineData(3000, 250, 3000, "4.5")]
    [InlineData(1000, 1000, 2000, "3.0")]
    public void EdgeA_AeolianEdge_FtpAtAnchors_AndTpBonusCappedAt3000(int tp, int tpBonus, int expectedTp, string expectedFtp)
    {
        var r = Ok(Calc.Magical(Ws("Aeolian Edge"), Caster(tpBonus: tpBonus), Foe(200, 600), tp, WsConditions.None));
        r.Breakdown!.EffectiveTp.Should().Be(expectedTp);
        r.Breakdown.Ftp.Should().Be(decimal.Parse(expectedFtp, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData(999)]
    [InlineData(3001)]
    public void EdgeA_TpOutside1000To3000_Throws(int tp)
    {
        var act = () => Calc.Magical(Ws("Aeolian Edge"), Caster(), Foe(200, 600), tp, WsConditions.None);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    // ================================================================ Edge (b): null data or unsupported → status, never an exception

    [Theory]
    [InlineData("Flash Nova")]
    [InlineData("Garland of Bliss")]
    [InlineData("Omniscience")]
    [InlineData("Vidohunir")]
    [InlineData("Leaden Salute")]
    [InlineData("Trueflight")]
    public void EdgeB_PageIncompleteMagicalWs_ComputesOk(string name)
    {
        var ws = Ws(name);
        ws.Flags.Should().Contain("pageIncomplete");
        var r = Ok(Calc.Magical(ws, Caster(), Foe(200, 600), 2000, WsConditions.None));
        r.ExpectedDamage.Should().BeGreaterThanOrEqualTo(0m);
    }

    [Theory]
    [InlineData("Energy Drain", "ftp")]
    [InlineData("Energy Steal", "ftp")]
    [InlineData("Spirits Within", "ftp")]
    [InlineData("Atonement", "ftp")]
    public void EdgeB_UnsupportedMagicalWs_Status(string name, string reason)
    {
        var r = Calc.Magical(Ws(name), Caster(), Foe(200, 600), 2000, WsConditions.None);
        r.Status.Should().Be(WsStatus.Unsupported);
        r.Reason.Should().Be(reason);
        r.ExpectedDamage.Should().Be(0m);
        r.Breakdown.Should().BeNull();
        r.Warnings.Should().BeEmpty();
    }

    [Fact]
    public void EdgeB_OneNullFtpAnchor_Unsupported_ForMagicalAndHybrid()
    {
        var magical = Ws("Aeolian Edge") with { Ftp = [2.0m, null, 4.5m] };
        Calc.Magical(magical, Caster(), Foe(200, 600), 2000, WsConditions.None)
            .Should().Match<WsDamageResult>(r => r.Status == WsStatus.Unsupported && r.Reason == "ftp" && r.ExpectedDamage == 0);

        var hybrid = Ws("Tachi: Jinpu") with { Ftp = [null, 1.5m, 2.5m] };
        Calc.Hybrid(hybrid, Caster(), Foe(200, 600), WsConditions.None, new HybridPhysicalPart(100, 1, 50))
            .Should().Match<WsDamageResult>(r => r.Status == WsStatus.Unsupported && r.Reason == "ftp" && r.ExpectedDamage == 0
                                                 && r.PhysicalPart == 0 && r.Breakdown == null);
    }

    [Fact]
    public void EdgeB_NullElement_Unsupported_ExceptStarburstAndSunburst()
    {
        var noElement = Ws("Tachi: Jinpu") with { Element = null };
        var r = Calc.Hybrid(noElement, Caster(), Foe(200, 600), WsConditions.None, new HybridPhysicalPart(100, 1, 50));
        r.Status.Should().Be(WsStatus.Unsupported);
        r.Reason.Should().Be("element");

        Ws("Sunburst").Element.Should().BeNull();
        Ok(Calc.Magical(Ws("Sunburst"), Caster(), Foe(200, 600), 2000, WsConditions.None));
    }

    [Fact]
    public void EdgeB_WrongKind_Unsupported_ForBothEntryPoints()
    {
        var phys = new HybridPhysicalPart(100, 1, 50);
        Calc.Hybrid(Ws("Aeolian Edge"), Caster(), Foe(200, 600), WsConditions.None, phys).Reason.Should().Be("kind");
        Calc.Hybrid(Ws("Savage Blade"), Caster(), Foe(200, 600), WsConditions.None, phys).Reason.Should().Be("kind");
        Calc.Magical(Ws("Tachi: Jinpu"), Caster(), Foe(200, 600), 2000, WsConditions.None).Reason.Should().Be("kind");
        Calc.Magical(Ws("Tachi: Jinpu"), Caster(), Foe(200, 600), 2000, WsConditions.None).Status.Should().Be(WsStatus.Unsupported);
    }

    [Fact]
    public void EdgeB_WholeCatalog_MagicalAndHybrid_NeverThrow()
    {
        var foe = Foe(200, 600);
        int magical = 0, hybrid = 0, ok = 0;
        foreach (var ws in Catalog.All)
        {
            var m = Calc.Magical(ws, Caster(), foe, 2000, WsConditions.None);
            var h = Calc.Hybrid(ws, Caster(), foe, WsConditions.None, new HybridPhysicalPart(1000, 0.9m, 800));
            if (ws.Kind == WsKind.Magical) { magical++; if (m.Status == WsStatus.Ok) ok++; }
            else m.Reason.Should().Be("kind", ws.Name);
            if (ws.Kind == WsKind.Hybrid) { hybrid++; h.Status.Should().Be(WsStatus.Ok, $"{ws.Name}: {h.Reason}"); ok++; }
            else h.Reason.Should().Be("kind", ws.Name);
        }
        (magical, hybrid).Should().Be((38, 9), "REPORT counts");
        ok.Should().Be(38 - 4 + 9, "all but Energy Drain, Energy Steal, Atonement, Spirits Within");
    }

    // ================================================================ Edge (c): day/weather factor at its 1.40 cap

    [Fact]
    public void EdgeC_SeraphBlade_DayWeatherAt140Cap()
    {
        // Example 4 with Hachirin-no-Obi, Twilight Cape, Lightsday and double Light weather: +10 + 25 + 5 = 40 → ×1.40.
        // Resist 1, no MCrit II: 885 → floor(885 × 1.40) = 1239 → ×200/80 = 3097 → ×125/100 = 3871 → ×1.10 = 4258.
        var caster = Ex4Caster with { ObiElements = new HashSet<Element>(AllElements), TwilightCape = true };
        var r = Ok(Calc.Magical(Ws("Seraph Blade"), caster, Ex4Foe, 2000,
            new WsConditions { Day = Element.Light, Weather = new WeatherCondition(Element.Light, true) }));
        Rows(r, 8);
        r.Breakdown!.Scenarios.Should().OnlyContain(s => s.DayWeatherPercent == 40);
        Row(r, Element.Light, 40, 1m, false, 171m / 200, 4258);
        // MCrit II row: 3871 × 5/4 = 4838.75 → 4838 → × 1.10 = 5321.8 → 5321.
        Row(r, Element.Light, 40, 1m, true, 19m / 200, 5321);
    }

    [Fact]
    public void EdgeC_DayWeatherFactor_NeverAbove140()
    {
        var c = new WsConditions { Day = Element.Light, Weather = new WeatherCondition(Element.Light, true) };
        var forced = Calc.DayWeather(Element.Light, c, new HashSet<Element>(AllElements), true);
        forced.Should().OnlyContain(o => o.Percent <= 40);
        var unforced = Calc.DayWeather(Element.Light, c, NoObi, true);
        unforced.Max(o => o.Percent).Should().Be(40);
        Near(unforced.Sum(o => o.Probability), 1m, "probabilities");
    }

    // ================================================================ §6.3 validation

    [Fact]
    public void Validation_NullArguments_Throw()
    {
        var ws = Ws("Aeolian Edge");
        var foe = Foe(200, 600);
        var phys = new HybridPhysicalPart(100, 1, 50);
        ((Action)(() => Calc.Magical(null!, Caster(), foe, 2000, WsConditions.None))).Should().Throw<ArgumentNullException>();
        ((Action)(() => Calc.Magical(ws, null!, foe, 2000, WsConditions.None))).Should().Throw<ArgumentNullException>();
        ((Action)(() => Calc.Magical(ws, Caster(), null!, 2000, WsConditions.None))).Should().Throw<ArgumentNullException>();
        ((Action)(() => Calc.Magical(ws, Caster(), foe, 2000, null!))).Should().Throw<ArgumentNullException>();
        ((Action)(() => Calc.Hybrid(Ws("Tachi: Jinpu"), Caster(), foe, WsConditions.None, null!))).Should().Throw<ArgumentNullException>();
    }

    public static TheoryData<string, WsCaster, WsConditions> OutOfRangeCases => new()
    {
        { "WeaponLevel 0", Caster(weaponLevel: 0), WsConditions.None },
        { "WeaponLevel 120", Caster(weaponLevel: 120), WsConditions.None },
        { "rank 45", Caster(), new WsConditions { ResistanceRankPercent = 45 } },
        { "MCrit II 101", Caster(mcrit2: 101), WsConditions.None },
        { "MCrit II -1", Caster(mcrit2: -1), WsConditions.None },
        { "potency -1", Caster(), new WsConditions { WsPotencyPercent = -1 } },
        { "boost 1001", Caster(), new WsConditions { WsDamageBoostPercent = 1001 } },
        { "augmented -5", Caster(), new WsConditions { AugmentedWsPotencyPercent = -5 } },
        { "blunt DT 1001", Caster(), new WsConditions { BluntDamageTakenPercent = 1001 } },
        { "WSD -1", Caster(wsd: -1), WsConditions.None },
        { "affinity 1001", Caster(affinity: new() { [Element.Wind] = 1001 }), WsConditions.None },
    };

    [Theory]
    [MemberData(nameof(OutOfRangeCases))]
    public void Validation_OutOfRange_Throws(string label, WsCaster caster, WsConditions conditions)
    {
        var act = () => Calc.Magical(Ws("Aeolian Edge"), caster, Foe(200, 600), 2000, conditions);
        act.Should().Throw<ArgumentOutOfRangeException>(label);
    }

    [Theory]
    [InlineData("1.1", "0", "100")]
    [InlineData("-0.1", "0", "100")]
    [InlineData("0.5", "-1", "100")]
    [InlineData("0.5", "10", "-1")]
    public void Validation_HybridPhysicalPartOutOfRange_Throws(string rate, string basePdif, string expected)
    {
        static decimal D(string s) => decimal.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
        var act = () => Calc.Hybrid(Ws("Tachi: Jinpu"), Caster(), Foe(200, 600), WsConditions.None,
            new HybridPhysicalPart(D(expected), D(rate), D(basePdif)));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Validation_RandomElementMisuse_ThrowsArgumentException()
    {
        var foe = Foe(200, 600);
        ((Action)(() => Calc.Magical(Ws("Leaden Salute"), Caster(), foe, 2000, new WsConditions { RandomElement = Element.Dark })))
            .Should().Throw<ArgumentException>();
        ((Action)(() => Calc.Magical(Ws("Starburst"), Caster(), foe, 2000, new WsConditions { RandomElement = Element.Fire })))
            .Should().Throw<ArgumentException>();
        ((Action)(() => Calc.Hybrid(Ws("Tachi: Jinpu"), Caster(), foe, new WsConditions { RandomElement = Element.Light },
            new HybridPhysicalPart(100, 1, 50)))).Should().Throw<ArgumentException>();
    }

    // ================================================================ rules without their own example

    [Fact]
    public void ResistanceRank5_SingleSixteenthState()
    {
        var r = Ok(Calc.Magical(Ws("Wildfire"), Caster(), Foe(200, 600), 1000, new WsConditions { ResistanceRankPercent = 5 }));
        r.Breakdown!.Scenarios.Should().ContainSingle();
        r.Breakdown.Scenarios[0].ResistFactor.Should().Be(0.0625m);
        r.Breakdown.Scenarios[0].Probability.Should().Be(1m);
    }

    [Fact]
    public void ResistanceRank10_HitRateFixedAt5_AndHalfResist()
    {
        var caster = Caster(macc: 5000);
        var r = Ok(Calc.Magical(Ws("Wildfire"), caster, Foe(200, 600), 1000, new WsConditions { ResistanceRankPercent = 10 }));
        r.Breakdown!.HitRate.Should().Be(0.05m);
        r.Breakdown.Scenarios.Select(s => s.ResistFactor).Should().Equal(0.5m, 0.25m, 0.125m, 0.0625m);
    }

    [Fact]
    public void ScenarioOrder_ResistThenMagicCritII()
    {
        var r = Ok(Calc.Magical(Ws("Seraph Blade"), Ex4Caster, Ex4Foe, 2000, new WsConditions { Day = Element.Light }));
        r.Breakdown!.Scenarios.Select(s => (s.ResistFactor, s.MagicCritII)).Should().Equal(
            (1m, true), (1m, false), (0.5m, true), (0.5m, false), (0.25m, true), (0.25m, false), (0.125m, true), (0.125m, false));
    }

    // ================================================================ §6.4 WsCaster.From and the catalog

    [Fact]
    public void WsCasterFrom_AffinityObiTwilightMagicCritAndFtp()
    {
        var gear = Gear((GearSlot.Main, "Naegling"), (GearSlot.Head, "Pixie Hairpin +1"), (GearSlot.Ring1, "Archon Ring"),
            (GearSlot.Waist, "Orpheus's Sash"), (GearSlot.Neck, "Fotia Gorget"), (GearSlot.Ammo, "Sroda Tathlum"),
            (GearSlot.Back, "Twilight Cape"));
        var stats = StatCalculator.Compute(CharacterBuild.Capped(Job.Rdm, Job.Nin), gear, BuffSelection.None);
        var c = WsCaster.From(stats, gear, Ws("Sanguine Blade"), 119);

        c.AffinityPercent[Element.Dark].Should().Be(48);
        c.AffinityPercent[Element.Fire].Should().Be(15);
        c.AffinityPercent[Element.Light].Should().Be(15);
        c.ObiElements.Should().BeEmpty();
        c.TwilightCape.Should().BeTrue();
        c.MagicCritRateII.Should().Be(10);
        c.FtpBonus.Should().Be(0.09765625m);
        c.WeaponLevel.Should().Be(119);
        c.HasElementalWsDamageGear.Should().BeFalse();
        c.MagicDamage.Should().Be((int)stats[Stat.MagicDamage]);
        c.MagicAccuracySkill.Should().Be((int)stats[Stat.MagicAccuracySkill]);
        c.MagicAttackBonus.Should().Be((int)stats[Stat.MagicAttackBonus]);
        c.Int.Should().Be((int)stats[Stat.INT]);
    }

    [Fact]
    public void WsCasterFrom_ObiElements_FromWaistName()
    {
        var korin = Gear((GearSlot.Main, "Naegling"), (GearSlot.Waist, "Korin Obi"));
        var stats = StatCalculator.Compute(CharacterBuild.Capped(Job.Rdm, Job.Nin), korin, BuffSelection.None);
        WsCaster.From(stats, korin, Ws("Seraph Blade"), 119).ObiElements.Should().BeEquivalentTo([Element.Light]);

        var hachirin = Gear((GearSlot.Main, "Naegling"), (GearSlot.Waist, "Hachirin-no-Obi"));
        stats = StatCalculator.Compute(CharacterBuild.Capped(Job.Rdm, Job.Nin), hachirin, BuffSelection.None);
        WsCaster.From(stats, hachirin, Ws("Seraph Blade"), 119).ObiElements.Should().BeEquivalentTo(AllElements);
    }

    [Fact]
    public void WsCasterFrom_ElementalWsDamageGear_GivesWarning()
    {
        var gear = Gear((GearSlot.Main, "Crocea Mors R25C"));
        var stats = StatCalculator.Compute(CharacterBuild.Capped(Job.Rdm, Job.Nin), gear, BuffSelection.None);
        var c = WsCaster.From(stats, gear, Ws("Seraph Blade"), 119);
        c.HasElementalWsDamageGear.Should().BeTrue();
        var r = Ok(Calc.Magical(Ws("Seraph Blade"), c, Foe(200, 600), 2000, WsConditions.None));
        r.Warnings.Should().Contain(WsWarning.ElementalWsDamageIgnored);
    }

    [Fact]
    public void Catalog_LoadsElementAndMagicalData()
    {
        Ws("Raiden Thrust").Element.Should().Be(Element.Lightning, "\"Thunder\" maps to Lightning");
        Ws("Starburst").Element.Should().BeNull();
        Ws("Starburst").Magical!.BaseFromWeaponLevel.Should().BeFalse();
        Ws("Seraph Blade").Magical!.DStat.Should().BeNull();
        Ws("Aeolian Edge").Magical!.DStat.Should().Be(new WsDStat(BaseStat.INT, BaseStat.INT, 0.5m, 8, 32, "(pINT-mINT)/2 + 8"));
        Ws("Leaden Salute").Magical!.DStat!.Cap.Should().BeNull();
        Ws("Savage Blade").Element.Should().BeNull();
    }

    // ================================================================ Fix round 1: erratum G1 (signed Blunt damage taken)

    [Fact]
    public void G1_StarburstLight_NegativeBluntDamageTaken_IsAccepted_AndLowersDamage()
    {
        // Example 6 Light rows with TMDA ×75/100: 1884 → 1413, 942 → 706, 471 → 353, 235 → 176.
        var r = Ok(Calc.Magical(Ws("Starburst"), Ex6Caster, Foe(180, 650, mdt: 25), 2500,
            Ex6Conditions with { RandomElement = Element.Light, BluntDamageTakenPercent = -25 }));
        Rows(r, 4);
        Row(r, Element.Light, 0, 1m, false, 8m / 25, 1413);
        Row(r, Element.Light, 0, 0.5m, false, 136m / 625, 706);
        Row(r, Element.Light, 0, 0.25m, false, 2312m / 15625, 353);
        Row(r, Element.Light, 0, 0.125m, false, 4913m / 15625, 176);
        r.ExpectedDamage.Should().Be(713.358336m);
        r.ExpectedDamage.Should().BeLessThan(951.443648m, "Blunt DT 0 gives 951.443648 (Example 6 Light)");
    }

    [Fact]
    public void G1_BluntDamageTaken_Minus100Accepted_Minus101Throws()
    {
        Ok(Calc.Magical(Ws("Starburst"), Ex6Caster, Foe(180, 650), 2500, Ex6Conditions with { BluntDamageTakenPercent = -100 }))
            .ExpectedDamage.Should().Be(0m, "TMDA ×0");
        var act = () => Calc.Magical(Ws("Starburst"), Ex6Caster, Foe(180, 650), 2500, Ex6Conditions with { BluntDamageTakenPercent = -101 });
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    // ================================================================ Fix round 1: errata G2 and G5 (hybrid from a spec 04 result)

    private static EnemyStats TargetA => EnemyCalculator.Apply(
        new Enemy("Target A", 135, 1000, 1000, 280, 260, 200, 200, 200, 600, 0, 0), DebuffSelection.None);

    /// <summary>Spec 04 tests' neutral Great Katana attacker.</summary>
    private static WsAttacker NeutralGreatKatana => new()
    {
        MainWeapon = new WsWeapon("Great Katana", 100, 240),
        Str = 300, Dex = 300, Vit = 300, Agi = 300, Int = 300, Mnd = 300, Chr = 300,
        Accuracy = 1200, AccuracyOffHand = 1200, Attack = 1200, AttackOffHand = 1200, CritRate = 5, TpDelayMain = 240,
    };

    /// <summary>Spec 04 Example 5 attacker (Fomalhaut R15 + Chrono Bullet, Fotia Gorget + Belt).</summary>
    private static WsAttacker Spec04Ex5Attacker => new()
    {
        RangedWeapon = new WsWeapon("Marksmanship", 176, 600) { ItemType = "Gun" },
        Ammo = new WsWeapon("Marksmanship", 300, 240) { ItemType = "Bullet" },
        Str = 250, Agi = 350, RangedAccuracy = 1300, RangedAttack = 1400, RangedCritRate = 10, WeaponSkillDamage = 30,
        WeaponSkillAccuracy = 20, Pdl = 0, DamageLimitTrait = 77, TpBonusRanged = 750, TrueShot = 23, StoreTp = 20,
        FtpBonus = 0.1953125m,
    };

    /// <summary>INT 200 vs Target A INT 200 → dStatMAcc 0; MAcc 1000 + 100 = 1100 vs MEva 600 → hit 95%.</summary>
    private static WsCaster HybridCaster => Caster(@int: 200, macc: 1000);

    [Fact]
    public void G2_TachiJinpu_EndToEnd_FromSpec04Result_EqualsByHand()
    {
        var physical = Calc.PhysicalPartOfHybrid(NeutralGreatKatana, TargetA, Ws("Tachi: Jinpu"), 2000);
        physical.Status.Should().Be(WsStatus.Ok, physical.Message);
        // Spec 04 test P9 (hand-worked): FirstHitRate 0.95, FirstHitBaseTimesPdif 337.202840625.
        physical.FirstHitRate.Should().Be(0.95m);
        physical.FirstHitBaseTimesPdif.Should().Be(337.202840625m);

        var part = HybridPhysicalPart.From(physical);
        // Erratum G7: From also carries spec 04's TP return.
        part.Should().Be(new HybridPhysicalPart(physical.ExpectedDamage, 0.95m, 337.202840625m) { ExpectedTpReturn = physical.ExpectedTpReturn });

        var endToEnd = Ok(Calc.Hybrid(Ws("Tachi: Jinpu"), HybridCaster, TargetA, WsConditions.None, part));
        var byHand = Ok(Calc.Hybrid(Ws("Tachi: Jinpu"), HybridCaster, TargetA, WsConditions.None,
            new HybridPhysicalPart(physical.ExpectedDamage, 0.95m, 337.202840625m)));
        endToEnd.ExpectedDamage.Should().Be(byHand.ExpectedDamage);
        endToEnd.MagicalPart.Should().Be(byHand.MagicalPart);

        // D0 = 337; p 0.95; states 337, 168, 84, 42 → E = 328.33475; × 0.95 = 311.9180125.
        endToEnd.Breakdown!.D0.Should().Be(337);
        Row(endToEnd, Element.Wind, 0, 1m, false, 0.95m, 337);
        Row(endToEnd, Element.Wind, 0, 0.125m, false, 0.000125m, 42);
        Near(endToEnd.MagicalPart, 311.9180125m, "Jinpu magical part");
        endToEnd.PhysicalPart.Should().Be(physical.ExpectedDamage);
        Near(endToEnd.ExpectedDamage, physical.ExpectedDamage + 311.9180125m, "Jinpu total");
    }

    [Fact]
    public void G2_HotShot_Ranged_EndToEnd_FromSpec04Result_EqualsByHand()
    {
        var physical = Calc.PhysicalPartOfHybrid(Spec04Ex5Attacker, TargetA, Ws("Hot Shot"), 1300);
        physical.Status.Should().Be(WsStatus.Ok, physical.Message);
        // Spec 04 test P9 (hand-worked): FirstHitRate 0.95, FirstHitBaseTimesPdif 162927/95 = 1715.02… → D0 1715.
        physical.FirstHitRate.Should().Be(0.95m);
        Near(physical.FirstHitBaseTimesPdif, 162927m / 95m, "Hot Shot first hit");

        var endToEnd = Ok(Calc.Hybrid(Ws("Hot Shot"), HybridCaster, TargetA, WsConditions.None, HybridPhysicalPart.From(physical)));
        var byHand = Ok(Calc.Hybrid(Ws("Hot Shot"), HybridCaster, TargetA, WsConditions.None,
            new HybridPhysicalPart(physical.ExpectedDamage, 0.95m, physical.FirstHitBaseTimesPdif)));
        endToEnd.ExpectedDamage.Should().Be(byHand.ExpectedDamage);

        // States 1715, 857, 428, 214 → E = 1671.00075; × 0.95 = 1587.4507125.
        endToEnd.Breakdown!.D0.Should().Be(1715);
        Row(endToEnd, Element.Fire, 0, 0.5m, false, 0.0475m, 857);
        Near(endToEnd.MagicalPart, 1587.4507125m, "Hot Shot magical part");
        Near(endToEnd.ExpectedDamage, physical.ExpectedDamage + 1587.4507125m, "Hot Shot total");
    }

    [Fact]
    public void G2_HybridPhysicalPartFrom_NonOkResult_ThrowsArgumentException()
    {
        var notPhysical = Calc.Physical(NeutralGreatKatana, TargetA, Ws("Tachi: Jinpu"), 2000);
        notPhysical.Status.Should().Be(WsStatus.NotPhysical);
        ((Action)(() => HybridPhysicalPart.From(notPhysical))).Should().Throw<ArgumentException>();
        ((Action)(() => HybridPhysicalPart.From(null!))).Should().Throw<ArgumentNullException>();
    }

    // ================================================================ Fix round 1: erratum G3 (gear WSC)

    [Fact]
    public void G3_AeolianEdge_WithGearWsc_RaisesWscInsideOneFloor()
    {
        // Example 2 + Utu-Grip-like DEX +10%: floor(320 × 0.5 + 290 × 0.4) = floor(276.0) = 276 (244 without);
        // floor((201 + 276) × 2.5) = floor(1192.5) = 1192; D0 = 1192 + 32 + 217 = 1441 (1361 without).
        var caster = Ex2Caster with { WscBonus = new Dictionary<string, decimal> { ["DEX"] = 0.10m } };
        var r = Ok(Calc.Magical(Ws("Aeolian Edge"), caster, Foe(230, 1000, mdb: 10), 1500, new WsConditions { Day = Element.Wind }));
        r.Breakdown!.Wsc.Should().Be(276);
        r.Breakdown.D0.Should().Be(1441);
        Ex2Caster.WscBonus.Should().BeEmpty("the default is empty");
    }

    [Fact]
    public void G3_WsCasterFrom_GripUnderTwoHanded_CountsWscBonus()
    {
        var gear = Gear((GearSlot.Main, "Anguta R15"), (GearSlot.Sub, "Utu Grip"));
        var stats = StatCalculator.Compute(CharacterBuild.Capped(Job.Drk, Job.Sam), gear, BuffSelection.None);
        var c = WsCaster.From(stats, gear, Ws("Shadow of Death"), 119);
        c.WscBonus.Should().ContainKey("DEX").WhoseValue.Should().Be(0.10m);
        c.WscBonus.Should().HaveCount(1);
    }

    // ================================================================ Fix round 1: review minors

    [Fact]
    public void Minor5_TwilightCape_AddsFiveOnlyOnce_SingleWeather_Hachirin()
    {
        // Light WS, Lightsday, single Light weather: 10 + 10 + 5 = 25 (30 would count the cape twice).
        var c = new WsConditions { Day = Element.Light, Weather = new WeatherCondition(Element.Light, false) };
        var o = Calc.DayWeather(Element.Light, c, new HashSet<Element>(AllElements), true);
        o.Should().ContainSingle();
        o[0].Percent.Should().Be(25);
        o[0].Probability.Should().Be(1m);
    }

    [Fact]
    public void Minor5_TwilightCape_SingleWeather_NoObi_FourRowsInOrder()
    {
        var c = new WsConditions { Day = Element.Light, Weather = new WeatherCondition(Element.Light, false) };
        var o = Calc.DayWeather(Element.Light, c, NoObi, true);
        o.Select(x => x.Percent).Should().Equal(25, 15, 15, 0);
        Near(o[0].Probability, 1m / 15, "day yes, weather yes");
        Near(o[1].Probability, 2m / 15, "day yes, weather no");
        Near(o[2].Probability, 4m / 15, "day no, weather yes");
        Near(o[3].Probability, 8m / 15, "day no, weather no");
    }

    [Fact]
    public void Minor8_Magical_NullElement_Unsupported_Element()
    {
        var r = Calc.Magical(Ws("Seraph Blade") with { Element = null }, Caster(), Foe(200, 600), 2000, WsConditions.None);
        r.Status.Should().Be(WsStatus.Unsupported);
        r.Reason.Should().Be("element");
        r.Breakdown.Should().BeNull();
    }

    [Fact]
    public void Minor8_Magical_NullWsc_MissingData_Wsc()
    {
        var r = Calc.Magical(Ws("Aeolian Edge") with { Wsc = null }, Caster(), Foe(200, 600), 2000, WsConditions.None);
        r.Status.Should().Be(WsStatus.MissingData);
        r.Reason.Should().Be("wsc");
        r.ExpectedDamage.Should().Be(0m);
    }

    [Fact]
    public void Minor8_Magical_DStatOnEnemyStr_Unsupported_DStat()
    {
        var ws = Ws("Aeolian Edge") with { Magical = new MagicalWsData(new WsDStat(BaseStat.INT, BaseStat.STR, 1, 0, null, ""), null) };
        var r = Calc.Magical(ws, Caster(), Foe(200, 600), 2000, WsConditions.None);
        r.Status.Should().Be(WsStatus.Unsupported);
        r.Reason.Should().Be("dstat");
    }

    [Fact]
    public void Minor9_WsCasterFrom_RangedWs_SubtractsMainWeaponTpBonus()
    {
        var gear = Gear((GearSlot.Main, "Thibron"), (GearSlot.Ranged, "Fomalhaut R15"), (GearSlot.Ear1, "Moonshade Earring"));
        var stats = StatCalculator.Compute(CharacterBuild.Capped(Job.Cor, Job.Nin), gear, BuffSelection.None);
        stats[Stat.TPBonus].Should().Be(1750, "spec 01 TPBonus = Thibron 1000 + Fomalhaut 500 + Moonshade 250");
        WsCaster.From(stats, gear, Ws("Leaden Salute"), 119).TpBonus.Should().Be(1750, "spec 04 P13: Thibron is any-hand, nothing subtracted");
        WsCaster.From(stats, gear, Ws("Seraph Blade"), 119).TpBonus.Should().Be(1250, "1750 − Ranged 500");

        var unlisted = Gear((GearSlot.Main, "Sequence R15"), (GearSlot.Ranged, "Fomalhaut R15"), (GearSlot.Ear1, "Moonshade Earring"));
        var stats2 = StatCalculator.Compute(CharacterBuild.Capped(Job.Cor, Job.Nin), unlisted, BuffSelection.None);
        stats2[Stat.TPBonus].Should().Be(1250, "Sequence 500 + Fomalhaut 500 + Moonshade 250");
        WsCaster.From(stats2, unlisted, Ws("Leaden Salute"), 119).TpBonus.Should().Be(750, "1250 − Main 500");
    }

    [Fact]
    public void Minor9_WsCasterFrom_SubWeaponCountsOnlyWithDualWield()
    {
        var gear = Gear((GearSlot.Main, "Naegling"), (GearSlot.Sub, "Levante Dagger"));
        var noDw = StatCalculator.Compute(CharacterBuild.Capped(Job.Rdm, Job.Whm), gear, BuffSelection.None);
        noDw[Stat.DualWield].Should().Be(0);
        WsCaster.From(noDw, gear, Ws("Aeolian Edge"), 119).Affinity(Element.Wind).Should().Be(0, "Sub weapon ignored without Dual Wield");

        var dw = StatCalculator.Compute(CharacterBuild.Capped(Job.Rdm, Job.Nin), gear, BuffSelection.None);
        dw[Stat.DualWield].Should().BeGreaterThan(0);
        WsCaster.From(dw, gear, Ws("Aeolian Edge"), 119).Affinity(Element.Wind).Should().Be(15, "Sub weapon counts with Dual Wield");
    }

    [Fact]
    public void Minor11_Catalog_UnknownWscAttribute_Throws()
    {
        string dir = Path.Combine(Path.GetTempPath(), "ws-catalog-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string path = Path.Combine(dir, "weaponskills.json");
            File.WriteAllText(path, "[{ \"name\": \"Bad\", \"kind\": \"magical\", \"wsc\": { \"STRR\": 0.5 } }]");
            ((Action)(() => WeaponSkillCatalog.Load(path))).Should().Throw<InvalidDataException>().WithMessage("*STRR*");
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void Question7_BaseFromWeaponLevelFalse_ExactlyStarburstAndSunburst()
    {
        Catalog.All.Where(w => w.Magical?.BaseFromWeaponLevel == false).Select(w => w.Name)
            .Should().BeEquivalentTo(["Starburst", "Sunburst"]);
    }

    // ================================================================ erratum G7: ExpectedTpReturn

    [Fact]
    public void G7_Magical_TpReturn_IsOneFirstHitTimesHitRate()
    {
        // Example 1 caster with a 240-delay main weapon and Store TP 20:
        //   g(240) = 61 + (240 − 180) × 88/360 = 75.67 → 75; + floor(75 × 20/100) = 15 → 90 TP for a landed first hit.
        //   Example 1 hit rate 0.90 → ExpectedTpReturn = 90 × 0.90 = 81.
        var caster = Ex1Caster with { TpDelay = 240m, StoreTp = 20 };
        var r = Ok(Calc.Magical(Ws("Leaden Salute"), caster, Foe(260, 1050), 2800,
            new WsConditions { Day = Element.Fire, WsPotencyPercent = 30 }));
        r.Breakdown!.HitRate.Should().Be(0.90m);
        r.ExpectedTpReturn.Should().Be(81m);
        r.ExpectedDamage.Should().Be(49572.83m, "damage unchanged");

        // Erratum G8 (was 29 × 0.90 = 26.1): a TP delay of 0 (no weapon for that path, or the hand-built default) returns 0 TP.
        Ok(Calc.Magical(Ws("Leaden Salute"), Ex1Caster, Foe(260, 1050), 2800, WsConditions.None)).ExpectedTpReturn.Should().Be(0m);
    }

    [Fact]
    public void G7_Hybrid_TpReturn_IsThePhysicalPartsOnly()
    {
        var part = new HybridPhysicalPart(5234.75m, 0.97m, 2412.6m) { ExpectedTpReturn = 123.45m };
        var caster = Caster(@int: 150, mab: 40, macc: 120, maccSkill: 228, weaponTypeSkill: 470, wsd: 35) with { TpDelay = 480m, StoreTp = 50 };
        var r = Ok(Calc.Hybrid(Ws("Tachi: Jinpu"), caster, Foe(250, 900), WsConditions.None, part));
        r.ExpectedTpReturn.Should().Be(123.45m);

        // HybridPhysicalPart.From carries spec 04's TP return.
        var physical = new WsResult(WsStatus.Ok, null, [], 1000, 1, 1, 0, [], 1, 100m, 77.5m, 0m);
        HybridPhysicalPart.From(physical).ExpectedTpReturn.Should().Be(77.5m);
    }

    [Fact]
    public void G7_NotOk_TpReturnIsZero_AndFromSetsDelayAndStoreTp()
    {
        Calc.Magical(Ws("Savage Blade"), Ex1Caster with { TpDelay = 240m, StoreTp = 20 }, Foe(260, 1050), 1000, WsConditions.None)
            .ExpectedTpReturn.Should().Be(0m);

        var gear = Gear((GearSlot.Main, "Naegling"));
        var stats = StatCalculator.Compute(CharacterBuild.Capped(Job.Rdm, Job.Nin), gear, BuffSelection.None);
        var c = WsCaster.From(stats, gear, Ws("Sanguine Blade"), 119);
        var a = WsAttacker.From(stats, gear);
        c.TpDelay.Should().Be(a.TpDelayMain);
        c.TpDelay.Should().Be(240m, "Naegling, no haste");
        c.StoreTp.Should().Be(a.StoreTp);
    }

    [Fact]
    public void G8_RangedMagicalWs_UsesRangedPlusAmmoDelay()
    {
        // Erratum G8: Leaden Salute (Marksmanship) takes TpDelay = Ranged Delay + Ammo Delay; a melee magical WS keeps the main's.
        var gear = Gear((GearSlot.Main, "Naegling"), (GearSlot.Ranged, "Death Penalty R15"), (GearSlot.Ammo, "Living Bullet"));
        var stats = StatCalculator.Compute(CharacterBuild.Capped(Job.Cor, Job.Nin), gear, BuffSelection.None);
        decimal rangedDelay = (decimal)(gear[GearSlot.Ranged]!.Delay + gear[GearSlot.Ammo]!.Delay);
        rangedDelay.Should().BePositive();
        WsCaster.From(stats, gear, Ws("Leaden Salute"), 119).TpDelay.Should().Be(rangedDelay);
        WsCaster.From(stats, gear, Ws("Seraph Blade"), 119).TpDelay.Should().Be(240m, "Naegling");

        // No ranged weapon → TP delay 0 → TP return 0.
        var melee = Gear((GearSlot.Main, "Naegling"));
        var meleeStats = StatCalculator.Compute(CharacterBuild.Capped(Job.Cor, Job.Nin), melee, BuffSelection.None);
        var c = WsCaster.From(meleeStats, melee, Ws("Leaden Salute"), 119);
        c.TpDelay.Should().Be(0m);
        Ok(Calc.Magical(Ws("Leaden Salute"), c, Foe(260, 1050), 1000, WsConditions.None)).ExpectedTpReturn.Should().Be(0m);
    }
}
