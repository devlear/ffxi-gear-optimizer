using AwesomeAssertions;
using FFXIGearOptimizer.Engine.Buffs;
using FFXIGearOptimizer.Engine.Enemies;
using FFXIGearOptimizer.Engine.ItemEffects;
using FFXIGearOptimizer.Engine.Melee;
using FFXIGearOptimizer.Engine.WeaponSkills;
using Calc = FFXIGearOptimizer.Engine.WeaponSkills.WeaponSkillCalculator;

namespace FFXIGearOptimizer.Engine.Tests;

/// <summary>Spec 07 (item effects): §11 worked examples, §8.4 tests, the X1–X6 wiring into specs 04/05/06, gaps and regressions.</summary>
public class ItemEffectTests
{
    private static GameData Game => TestData.Game;
    private static ItemEffectCatalog Catalog => Game.ItemEffects!;

    private static readonly Lazy<WeaponSkillCatalog> LazyWs =
        new(() => WeaponSkillCatalog.Load(Path.Combine(TestData.RebuiltDataDirectory, "weaponskills.json")));

    private static WeaponSkill Ws(string name)
    {
        var ws = LazyWs.Value.Find(name);
        ws.Should().NotBeNull($"'{name}' should be in weaponskills.json");
        return ws!;
    }

    private static GearSet Gear(params (GearSlot Slot, string Name)[] pieces)
    {
        var gear = new GearSet(Game);
        foreach (var (slot, name) in pieces)
        {
            var item = Game.Items.Find(name, slot);
            item.Should().NotBeNull($"item '{name}' should be allowed in {slot}");
            gear[slot] = item;
        }
        return gear;
    }

    private static ItemEffectTotals Resolve(GearSet gear, EffectContext? ctx = null) =>
        ItemEffectResolver.Resolve(Catalog, gear, ctx ?? EffectContext.Default);

    private static ItemEffectTotals Resolve(string main, EffectContext? ctx = null, GearSlot slot = GearSlot.Main) =>
        Resolve(Gear((slot, main)), ctx);

    private static EffectContext WsCtx(string ws, int tp = 1000) => new(WeaponSkill: Ws(ws), TpSpent: tp);

    private static EffectContext Am(int tp, string? ws = null) =>
        new(WeaponSkill: ws is null ? null : Ws(ws), TpSpent: tp, Aftermath: new ActiveAftermath(tp));

    private static EnemyStats TargetA => EnemyCalculator.Apply(
        new Enemy("Target A", 135, 1000, 1000, 280, 260, 200, 200, 200, 600, 0, 0), DebuffSelection.None);

    private static EnemyStats E1 =>
        EnemyCalculator.Apply(new Enemy("E1", 135, 1200, 1000, 280, 250, 0, 0, 0, 0, 0, 0), DebuffSelection.None);

    private static void Rel(decimal actual, decimal expected, string because = "")
    {
        decimal tol = expected == 0 ? 1e-9m : Math.Abs(expected) * 1e-6m;
        Math.Abs(actual - expected).Should().BeLessThanOrEqualTo(tol, $"{because}: expected {expected}, got {actual}");
    }

    private static void Near(double actual, double expected, string because = "") =>
        actual.Should().BeApproximately(expected, 1e-9 * Math.Max(1, Math.Abs(expected)), because);

    /// <summary>Spec 04 Example 1 attacker (Naegling, Fotia Gorget), given directly.</summary>
    private static WsAttacker Spec04Ex1Attacker => new()
    {
        MainWeapon = new WsWeapon("Sword", 166, 240),
        Str = 330, Dex = 250, Mnd = 250, Accuracy = 1250, Attack = 1500, CritRate = 20, CritDamage = 18,
        WeaponSkillDamage = 45, WeaponSkillAccuracy = 10, Pdl = 10, DamageLimitTrait = 51, TpBonusMelee = 1230,
        DoubleAttack = 40, StoreTp = 20, TpDelayMain = 240, FtpBonus = 0.09765625m,
    };

    // ================================================================ §11 Example 1 — Naegling + Savage Blade

    [Fact]
    public void Example1_Naegling_SavageBlade()
    {
        var t = Resolve("Naegling", new EffectContext(WeaponSkill: Ws("Savage Blade"), TpSpent: 2000, BuffCount: 6));

        t.WsPotencyBonus.Should().Be(0.15m);
        t.AugmentedWsPotencyBonus.Should().Be(0m);
        t.Stat(ItemEffectStat.AttackPct).Should().Be(6m);

        // Spec 02 step 4: B = 1500, ΣPct = Berserk 89/256 + 0.06.
        BuffMath.ApplyToStat(1500, 0, 89m / 256m + t.Stat(ItemEffectStat.AttackPct) / 100m, 1m, []).Should().Be(2111);

        long h1 = ItemEffectResolver.ApplyPotency(18437, t.WsPotencyBonus, t.AugmentedWsPotencyBonus);
        long h2 = ItemEffectResolver.ApplyPotency(7204, t.WsPotencyBonus, t.AugmentedWsPotencyBonus);
        h1.Should().Be(21202);
        h2.Should().Be(8284);
        (h1 + h2).Should().Be(29486);
    }

    [Fact]
    public void Example1_Variants_KajaMainNaeglingSub_AndRangedWs()
    {
        var kaja = Resolve(Gear((GearSlot.Main, "Kaja Sword"), (GearSlot.Sub, "Naegling")),
            new EffectContext(WeaponSkill: Ws("Savage Blade"), TpSpent: 2000, BuffCount: 6));
        kaja.WsPotencyBonus.Should().Be(0.15m, "Kaja only");
        kaja.Stat(ItemEffectStat.AttackPct).Should().Be(0m);

        var ranged = Ws("Empyreal Arrow");
        ranged.Ranged.Should().BeTrue();
        var r = Resolve("Naegling", new EffectContext(WeaponSkill: ranged, TpSpent: 2000, BuffCount: 6));
        r.Stat(ItemEffectStat.AttackPct).Should().Be(0m);
        r.WsPotencyBonus.Should().Be(0m);
    }

    // ================================================================ §11 Example 2 — Mandau R15 + Mercy Stroke

    [Fact]
    public void Example2_MandauR15_MercyStroke_TwoTerms()
    {
        var t = Resolve("Mandau R15", WsCtx("Mercy Stroke"));
        t.WsPotencyBonus.Should().Be(0.40m);
        t.AugmentedWsPotencyBonus.Should().Be(0.20m);
        ItemEffectResolver.ApplyPotency(10000, t.WsPotencyBonus, t.AugmentedWsPotencyBonus).Should().Be(16800);
        ItemEffectResolver.ApplyPotency(10000, t.WsPotencyBonus, 0).Should().Be(14000);

        var round = Resolve("Mandau R15");
        round.OccasionalDamage.Should().HaveCount(1);
        var od = round.OccasionalDamage[0];
        od.Hits.Should().Be(OccasionalDamageHits.FirstMainHandSwing);
        od.Multipliers.Should().BeEquivalentTo(new Dictionary<decimal, decimal> { [3m] = 13m });
        od.Slot.Should().Be(GearSlot.Main);
    }

    // ================================================================ §11 Example 3 — Mythic aftermath (Nagi)

    [Theory]
    [InlineData(1000, "Accuracy", 30)]
    [InlineData(1999, "Accuracy", 49)]
    [InlineData(2000, "Attack", 40)]
    [InlineData(2500, "Attack", 70)]
    [InlineData(2999, "Attack", 99)]
    public void Example3_NagiAftermath_Lv1Lv2(int tp, string stat, int expected)
    {
        var t = Resolve("Nagi", Am(tp));
        t.Stats.Should().HaveCount(1);
        t.Stat(Enum.Parse<ItemEffectStat>(stat)).Should().Be(expected);
        t.MainHandOccasionalAttacks.Should().BeNull();
    }

    [Fact]
    public void Example3_NagiAftermath_Lv3_OccasionalAttacks()
    {
        var t = Resolve("Nagi", Am(3000));
        t.Stats.Should().BeEmpty();
        t.MainHandOccasionalAttacks.Should().NotBeNull();
        t.MainHandOccasionalAttacks!.Distribution.Should().BeEquivalentTo(new Dictionary<int, decimal> { [2] = 40m, [3] = 20m });
        t.MainHandOccasionalAttacks.WeaponSkills.Should().Be(OaOnWs.OncePerWeaponSkill);
        t.OffHandOccasionalAttacks.Should().BeNull();
    }

    [Fact]
    public void Example3_Lv3_RoundWithoutMultiAttack_ExpectsOnePointEightMainAttacks()
    {
        var x = new MeleeInputs
        {
            WeaponClass = MeleeWeaponClass.OneHanded, MainDamage = 142, MainDelay = 227, MainJob = Job.Nin,
            Str = 300, Dex = 300, Accuracy = 1300, Attack = 1300, CritRate = 5,
        }.WithItemEffects(Resolve("Nagi", Am(3000)));
        var r = MeleeRoundCalculator.Compute(x, E1, MeleeOptions.Default);

        Near(r.Main.ExpectedSwings, 0.4 * 1 + 0.4 * 2 + 0.2 * 3, "1.8");
        Near(r.MainSwingDistribution[1], 0.4);
        Near(r.MainSwingDistribution[2], 0.4);
        Near(r.MainSwingDistribution[3], 0.2);
    }

    [Fact]
    public void Example3_Lv3_BladeKamu_OneExtraOaProcOnTheWs()
    {
        var t = Resolve("Nagi", Am(3000, "Blade: Kamu"));
        var attacker = new WsAttacker
        {
            MainWeapon = new WsWeapon("Katana", 142, 227), Str = 300, Dex = 300, Int = 250, Accuracy = 1300, Attack = 1300,
            CritRate = 5, TpDelayMain = 227,
        };
        var withOa = attacker with { MainHandWsOccasionalAttacks = WsAttacker.From(DummyStats(), Gear((GearSlot.Main, "Nagi")), t).MainHandWsOccasionalAttacks };
        withOa.MainHandWsOccasionalAttacks.Should().NotBeNull();

        var plain = Calc.Physical(attacker, TargetA, Ws("Blade: Kamu"), 3000);
        var r = Calc.Physical(withOa, TargetA, Ws("Blade: Kamu"), 3000);
        plain.ExpectedSwings.Should().Be(1m);
        r.ExpectedSwings.Should().Be(1m + 0.4m * 1 + 0.2m * 2, "1.8");
        r.ExpectedDamage.Should().BeGreaterThan(plain.ExpectedDamage);
    }

    [Fact]
    public void Example3_AftermathTpExcludesTpBonus_MoonshadeStillLv2()
    {
        // WS at 2500 TP with +250 TP Bonus: the aftermath it creates is ActiveAftermath(2500), not 2750.
        var t = Resolve("Nagi", Am(2500));
        t.Stat(ItemEffectStat.Attack).Should().Be(70m);
    }

    [Fact]
    public void Example3_NagiR15_BladeKamu_TwoTerms()
    {
        var t = Resolve("Nagi R15", WsCtx("Blade: Kamu"));
        t.WsPotencyBonus.Should().Be(0.30m);
        t.AugmentedWsPotencyBonus.Should().Be(0.15m);
        ItemEffectResolver.ApplyPotency(20000, t.WsPotencyBonus, 0).Should().Be(26000);
        ItemEffectResolver.ApplyPotency(20000, t.WsPotencyBonus, t.AugmentedWsPotencyBonus).Should().Be(29900);
    }

    // ================================================================ §11 Example 4 — Empyrean aftermath (Masamune)

    [Fact]
    public void Example4_MasamuneAftermath_TripleDamage()
    {
        var t = Resolve("Masamune", Am(2400));
        t.OccasionalDamage.Should().HaveCount(1);
        var od = t.OccasionalDamage[0];
        od.Hits.Should().Be(OccasionalDamageHits.AllHitsOfWeapon);
        od.Multipliers.Should().BeEquivalentTo(new Dictionary<decimal, decimal> { [3m] = 40m });

        decimal noProc = Math.Floor(330m * 1 * 2.5m), proc = Math.Floor(330m * 3 * 2.5m);
        noProc.Should().Be(825m);
        proc.Should().Be(2475m);
        (0.6m * noProc + 0.4m * proc).Should().Be(1485m);
        (noProc * od.ExpectedFactor).Should().Be(1485m);

        Resolve("Masamune", Am(1500)).OccasionalDamage[0].Multipliers[3m].Should().Be(30m);
        Resolve("Masamune", Am(3000)).OccasionalDamage[0].Multipliers[3m].Should().Be(50m);
    }

    [Fact]
    public void Example4_WsHitNotAffected_RoundHitsAre()
    {
        var gear = Gear((GearSlot.Main, "Masamune"));
        var build = CharacterBuild.Capped(Job.Sam, Job.War);
        var stats = StatCalculator.Compute(build, gear, BuffSelection.None);
        var ws = Ws("Tachi: Fudo");
        var wsTotals = Resolve(gear, Am(2400, "Tachi: Fudo"));
        Calc.Physical(WsAttacker.From(stats, gear, wsTotals), TargetA, ws, 2400).ExpectedDamage
            .Should().Be(Calc.Physical(WsAttacker.From(stats, gear), TargetA, ws, 2400).ExpectedDamage, "k = 1 on WS hits");

        var roundTotals = Resolve(gear, Am(2400));
        var plain = MeleeRoundCalculator.Compute(stats, E1, MeleeLoadout.From(build, gear), BuffEffects.None);
        var am = MeleeRoundCalculator.Compute(stats, E1, MeleeLoadout.From(build, gear), BuffEffects.None, roundTotals);
        Near(am.Main.DamagePerHit, plain.Main.DamagePerHit * 1.8, "every main hit × (0.6 + 0.4 × 3)");
        Near(am.Main.DamagePerRound, plain.Main.DamagePerRound * 1.8);
        am.Zanshin.Should().NotBeNull();
        Near(am.Zanshin!.DamagePerRound, plain.Zanshin!.DamagePerRound * 1.8, "Zanshin hits can proc (S5)");
    }

    // ================================================================ §11 Example 5 — Aeonic aftermath (Chango R15)

    [Theory]
    [InlineData(1000, 3)]
    [InlineData(2450, 7)]
    [InlineData(3000, 10)]
    public void Example5_ChangoAftermath_SkillchainAndMagicBurst(int tp, int expected)
    {
        var t = Resolve("Chango R15", Am(tp));
        t.Stat(ItemEffectStat.SkillchainBonus).Should().Be(expected);
        t.Stat(ItemEffectStat.MagicBurstBonus).Should().Be(expected);
    }

    [Theory]
    [InlineData(1000, 48, 48)]
    [InlineData(3000, 50, 55)]
    public void Example5_ChangoAftermath_RawSumReported_CapByConsumer(int tp, double capped, double raw)
    {
        var gear = Gear((GearSlot.Main, "Chango R15"));
        var build = CharacterBuild.Capped(Job.War, Job.Sam);
        var gear45 = new BuffEffects { Flat = new Dictionary<BuffStat, decimal> { [BuffStat.SkillchainBonus] = 45 } };
        StatCalculator.Compute(build, gear, gear45).Uncapped(Stat.SkillchainBonus).Should().Be(45, "the 45 from 'gear'");

        var s = StatCalculator.Compute(build, gear, gear45, Resolve(gear, Am(tp)));
        s.Uncapped(Stat.SkillchainBonus).Should().Be(raw);
        s[Stat.SkillchainBonus].Should().Be(capped);
    }

    [Fact]
    public void Example5_ChangoR15_Upheaval_AugmentedOnly()
    {
        var t = Resolve("Chango R15", WsCtx("Upheaval"));
        t.AugmentedWsPotencyBonus.Should().Be(0.10m);
        t.WsPotencyBonus.Should().Be(0m);
    }

    // ================================================================ §11 Example 6 — obi, Twilight Cape (spec 05 inputs)

    public static TheoryData<string?, bool, Element, Element?, bool, decimal> Example6Rows => new()
    {
        { "Hachirin-no-Obi", true, Element.Fire, Element.Fire, false, 5000m },
        { "Hachirin-no-Obi", true, Element.Fire, Element.Fire, true, 5600m },
        { null, true, Element.Fire, Element.Fire, false, 12920m / 3m },
        { "Karin Obi", true, Element.Fire, Element.Water, true, 12800m / 3m },
        { "Hachirin-no-Obi", true, Element.Fire, Element.Water, true, 3600m },
        { "Karin Obi", false, Element.Water, null, false, 3920m },
    };

    [Theory]
    [MemberData(nameof(Example6Rows))]
    public void Example6_WeatherObi_RedLotusBlade(string? obi, bool cape, Element day, Element? weather, bool dbl, decimal expected)
    {
        var pieces = new List<(GearSlot, string)> { (GearSlot.Main, "Naegling") };
        if (obi is not null) pieces.Add((GearSlot.Waist, obi));
        if (cape) pieces.Add((GearSlot.Back, "Twilight Cape"));
        var ws = Ws("Red Lotus Blade");
        var t = Resolve(Gear([.. pieces]), WsCtx("Red Lotus Blade"));

        var forced = obi switch
        {
            "Hachirin-no-Obi" => Enum.GetValues<Element>(),
            "Karin Obi" => [Element.Fire],
            _ => Array.Empty<Element>(),
        };
        t.ForcedDayWeatherElements.Should().BeEquivalentTo(forced);
        t.DayWeatherBonusPercent.Should().Be(cape ? 5 : 0);

        var cond = new WsConditions { Day = day, Weather = weather is { } w ? new WeatherCondition(w, dbl) : null };
        var outcomes = Calc.DayWeather(ws.Element!.Value, cond, t.ForcedDayWeatherElements, t.DayWeatherBonusPercent == 5);
        decimal e = 0;
        foreach (var (pct, p) in outcomes) e += p * Math.Floor(4000m * (100 + pct) / 100m);
        Math.Abs(e - expected).Should().BeLessThan(1e-20m, $"E[damage] {e} vs {expected}");
    }

    // ================================================================ §11 Example 7 — gorget and belt

    [Fact]
    public void Example7_BreezeGorget_SoilBelt_SavageBlade()
    {
        var t = Resolve(Gear((GearSlot.Neck, "Breeze Gorget"), (GearSlot.Waist, "Soil Belt")), WsCtx("Savage Blade", 2000));
        t.FtpBonus.Should().Be(0.1953125m);
        t.Stat(ItemEffectStat.Accuracy).Should().Be(20m);

        var a = new WsAttacker { MainWeapon = new WsWeapon("Sword", 166, 240), Str = 300, Mnd = 250, Accuracy = 1200, Attack = 1400, FtpBonus = t.FtpBonus };
        var r = Calc.Physical(a, TargetA, Ws("Savage Blade"), 2000);
        r.FtpFirstHit.Should().Be(10.4453125m);
        r.FtpOtherHits.Should().Be(1m);

        Resolve(Gear((GearSlot.Neck, "Flame Gorget"), (GearSlot.Waist, "Soil Belt")), WsCtx("Savage Blade", 2000))
            .FtpBonus.Should().Be(0.09765625m, "belt only");
        Resolve(Gear((GearSlot.Neck, "Breeze Gorget")), EffectContext.Default).FtpBonus.Should().Be(0m, "no WS: no skillchain match");
    }

    [Fact]
    public void Example7_FotiaGorget_MatchesEveryWs_RawFtpSkipped()
    {
        var gear = Gear((GearSlot.Main, "Naegling"), (GearSlot.Neck, "Fotia Gorget"));
        var fotia = gear[GearSlot.Neck]!;
        Catalog.ReplacedRawKeys(fotia).Should().Contain("ftp");
        fotia.GetStat("ftp").Should().Be(0.09765625);

        var t = Resolve(gear, WsCtx("Savage Blade"));
        t.FtpBonus.Should().Be(0.09765625m);
        t.Stat(ItemEffectStat.Accuracy).Should().Be(0m, "Fotia's WS accuracy stays the raw key (X6)");
        var stats = StatCalculator.Compute(CharacterBuild.Capped(Job.War, Job.Sam), gear, BuffSelection.None, t);
        WsAttacker.From(stats, gear, t).FtpBonus.Should().Be(0.09765625m, "spec 07's value, raw key not added again");
        WsAttacker.From(stats, gear).FtpBonus.Should().Be(0.09765625m, "legacy path reads the raw key");
        WsCaster.From(stats, gear, Ws("Red Lotus Blade"), 119, Resolve(gear, WsCtx("Red Lotus Blade"))).FtpBonus.Should().Be(0.09765625m);
    }

    // ================================================================ §11 Example 8 — Prime and Orpheus

    [Fact]
    public void Example8_PrimePdl()
    {
        Resolve("Caliburnus V", Am(1500)).Stat(ItemEffectStat.PDL).Should().Be(7.5m);
        Resolve("Caliburnus IV", Am(3000)).Stat(ItemEffectStat.PDL).Should().Be(10m);
    }

    [Theory]
    [InlineData("1.5", 15)]
    [InlineData("13", 1)]
    [InlineData("7", 8)]
    [InlineData("0", 15)]
    [InlineData("1.93", 15)]
    [InlineData("20", 1)]
    public void Example8_OrpheusAffinity(string distance, int expected)
    {
        Resolve(Gear((GearSlot.Waist, "Orpheus's Sash")), new EffectContext(TargetDistance: decimal.Parse(distance, System.Globalization.CultureInfo.InvariantCulture)))
            .AffinityPercent.Should().Be(expected);
    }

    // ================================================================ §8.4 tests

    [Fact]
    public void ItemWithoutEntry_YieldsNone()
    {
        var gear = Gear((GearSlot.Main, "Gleti's Knife R30"));
        Catalog.For(gear[GearSlot.Main]!).Should().BeEmpty();
        Resolve(gear, WsCtx("Evisceration")).Should().BeSameAs(ItemEffectTotals.None);
        Resolve(new GearSet(Game)).Should().BeSameAs(ItemEffectTotals.None);
    }

    [Fact]
    public void UltimateWeaponInSub_NoAftermathNoWsBonus()
    {
        var gear = Gear((GearSlot.Main, "Gleti's Knife R30"), (GearSlot.Sub, "Mandau R15"));
        Resolve(gear, Am(3000, "Mercy Stroke")).Should().BeSameAs(ItemEffectTotals.None);
        var sub = Gear((GearSlot.Main, "Gleti's Knife R30"), (GearSlot.Sub, "Almace (sub)"));
        Resolve(sub, Am(3000, "Chant du Cygne")).Should().BeSameAs(ItemEffectTotals.None);
    }

    [Fact]
    public void ActiveAftermath_OutsideRange_Throws()
    {
        ((Action)(() => _ = new ActiveAftermath(999))).Should().Throw<ArgumentOutOfRangeException>();
        ((Action)(() => _ = new ActiveAftermath(3001))).Should().Throw<ArgumentOutOfRangeException>();
        new ActiveAftermath(1000).Tp.Should().Be(1000);
    }

    [Fact]
    public void ReplacedRawKeys_FotiaGorgetAndOrpheus()
    {
        Catalog.ReplacedRawKeys(Game.Items.Find("Fotia Gorget", GearSlot.Neck)!).Should().Contain("ftp");
        Catalog.ReplacedRawKeys(Game.Items.Find("Fotia Belt", GearSlot.Waist)!).Should().Contain("ftp");
        Catalog.ReplacedRawKeys(Game.Items.Find("Orpheus's Sash", GearSlot.Waist)!).Should().BeEquivalentTo(["Elemental Bonus"]);
        Catalog.ReplacedRawKeys(Game.Items.Find("Naegling", GearSlot.Main)!).Should().BeEmpty();
    }

    [Fact]
    public void Catalog_LoadsEveryEntryThroughGameData()
    {
        Game.ItemEffects.Should().NotBeNull();
        var loaded = ItemEffectCatalog.Load(Path.Combine(TestData.RebuiltDataDirectory, "item_effects.json"), Game.Items);
        int withEffects = Game.Items.Items.Count(i => loaded.For(i).Count > 0);
        withEffects.Should().BeGreaterThanOrEqualTo(224, "227 entries, 3 with no effects, plus WeatherStats items");
    }

    // ================================================================ X1 — Orpheus / obi / Twilight changing a spec 05 result

    [Fact]
    public void X1_OrpheusDistance_ChangesMagicalWs()
    {
        var gear = Gear((GearSlot.Main, "Naegling"), (GearSlot.Waist, "Orpheus's Sash"), (GearSlot.Back, "Twilight Cape"));
        var stats = StatCalculator.Compute(CharacterBuild.Capped(Job.Rdm, Job.Nin), gear, BuffSelection.None);
        var ws = Ws("Red Lotus Blade");
        var legacy = WsCaster.From(stats, gear, ws, 119);
        var near = WsCaster.From(stats, gear, ws, 119, Resolve(gear, new EffectContext(WeaponSkill: ws, TargetDistance: 1.5m)));
        var far = WsCaster.From(stats, gear, ws, 119, Resolve(gear, new EffectContext(WeaponSkill: ws, TargetDistance: 7m)));

        legacy.Affinity(Element.Fire).Should().Be(15);
        near.Affinity(Element.Fire).Should().Be(15, "at melee range spec 07 equals spec 05's 15");
        far.Affinity(Element.Fire).Should().Be(8, "raw 15 skipped; distance rule");
        far.Affinity(Element.Ice).Should().Be(8, "every element");
        near.TwilightCape.Should().BeTrue();

        var cond = new WsConditions { Day = Element.Fire };
        var rLegacy = Calc.Magical(ws, legacy, TargetA, 2000, cond);
        var rNear = Calc.Magical(ws, near, TargetA, 2000, cond);
        var rFar = Calc.Magical(ws, far, TargetA, 2000, cond);
        rNear.ExpectedDamage.Should().Be(rLegacy.ExpectedDamage);
        rFar.ExpectedDamage.Should().BeLessThan(rNear.ExpectedDamage);
    }

    [Fact]
    public void X1_Obi_ChangesMagicalWs()
    {
        var ws = Ws("Red Lotus Blade");
        var plainGear = Gear((GearSlot.Main, "Naegling"));
        var obiGear = Gear((GearSlot.Main, "Naegling"), (GearSlot.Waist, "Karin Obi"));
        var stats = StatCalculator.Compute(CharacterBuild.Capped(Job.Rdm, Job.Nin), plainGear, BuffSelection.None);
        var plain = WsCaster.From(stats, plainGear, ws, 119, Resolve(plainGear, WsCtx("Red Lotus Blade")));
        var obi = WsCaster.From(stats, obiGear, ws, 119, Resolve(obiGear, WsCtx("Red Lotus Blade")));
        obi.ObiElements.Should().BeEquivalentTo([Element.Fire]);
        WsCaster.From(stats, obiGear, ws, 119).ObiElements.Should().BeEquivalentTo(obi.ObiElements, "same as spec 05's name rule");

        var cond = new WsConditions { Weather = new WeatherCondition(Element.Fire, false) };
        Calc.Magical(ws, obi, TargetA, 2000, cond).ExpectedDamage.Should().BeGreaterThan(Calc.Magical(ws, plain, TargetA, 2000, cond).ExpectedDamage);
    }

    // ================================================================ X2/X6 — elemental gorget fTP and WS accuracy

    [Fact]
    public void X2_X6_ElementalGorget_ChangesPhysicalWs()
    {
        var plainGear = Gear((GearSlot.Main, "Naegling"));
        var gorgetGear = Gear((GearSlot.Main, "Naegling"), (GearSlot.Neck, "Breeze Gorget"));
        var build = CharacterBuild.Capped(Job.War, Job.Sam);
        var t = Resolve(gorgetGear, WsCtx("Savage Blade"));
        var stats = StatCalculator.Compute(build, gorgetGear, BuffSelection.None, t);
        var statsNoEffects = StatCalculator.Compute(build, gorgetGear, BuffSelection.None);
        // Erratum I1: WS-phase Accuracy is not routed through spec 02; spec 04 adds it to WeaponSkillAccuracy, once.
        stats[Stat.Accuracy].Should().Be(statsNoEffects[Stat.Accuracy], "I1: not on the stat sheet");

        var a = WsAttacker.From(stats, gorgetGear, t);
        a.FtpBonus.Should().Be(0.09765625m);
        var legacy = WsAttacker.From(statsNoEffects, gorgetGear);
        legacy.FtpBonus.Should().Be(0m, "the export has no fTP on elemental gorgets");
        a.WeaponSkillAccuracy.Should().Be(legacy.WeaponSkillAccuracy + 10, "I1: gorget +10 into WeaponSkillAccuracy");
        a.Accuracy.Should().Be(legacy.Accuracy);

        var r = Calc.Physical(a, TargetA, Ws("Savage Blade"), 2000);
        var r0 = Calc.Physical(legacy, TargetA, Ws("Savage Blade"), 2000);
        (r.FtpFirstHit - r0.FtpFirstHit).Should().Be(0.09765625m);
        r.ExpectedDamage.Should().BeGreaterThan(r0.ExpectedDamage);
    }

    // ================================================================ X3 — named WS damage bonus changing spec 04

    [Fact]
    public void X3_NaeglingSavageBlade_FromSpec07_EqualsSpec04Example1()
    {
        var t = Resolve("Naegling", WsCtx("Savage Blade"));
        var noBonus = Calc.Physical(Spec04Ex1Attacker, TargetA, Ws("Savage Blade"), 1000);
        var fed = Calc.Physical(Spec04Ex1Attacker with { WsPotencyBonus = t.WsPotencyBonus }, TargetA, Ws("Savage Blade"), 1000);

        Rel(fed.ExpectedDamage, 13837.432888m, "spec 04 Example 1 (potency 15 as a caller option)");
        Rel(fed.ExpectedDamage / noBonus.ExpectedDamage, 1.15m, "every hit × 1.15");
        Calc.Physical(Spec04Ex1Attacker with { WsPotencyBonus = 0.15m }, TargetA, Ws("Savage Blade"), 1000,
            new WsOptions { WeaponSkillPotencyPercent = 15 }).ExpectedDamage
            .Should().Be(noBonus.ExpectedDamage * 1.30m, "item and option bonuses add (A3)");
    }

    [Fact]
    public void X3_AugmentedTerm_MultipliesAfterPotency_Spec04AndSpec05()
    {
        var t = Resolve("Nagi R15", WsCtx("Blade: Kamu"));
        var a = new WsAttacker { MainWeapon = new WsWeapon("Katana", 156, 227), Str = 300, Int = 250, Accuracy = 1300, Attack = 1300, TpDelayMain = 227 };
        var plain = Calc.Physical(a, TargetA, Ws("Blade: Kamu"), 2000);
        var bonus = Calc.Physical(a with { WsPotencyBonus = t.WsPotencyBonus, AugmentedWsPotencyBonus = t.AugmentedWsPotencyBonus },
            TargetA, Ws("Blade: Kamu"), 2000);
        Rel(bonus.ExpectedDamage, plain.ExpectedDamage * 1.495m, "1.30 × 1.15");

        // Spec 05 chain: steps 13 and 14 floor separately, the same as the conditions' percentages.
        var gear = Gear((GearSlot.Main, "Naegling"));
        var stats = StatCalculator.Compute(CharacterBuild.Capped(Job.Rdm, Job.Nin), gear, BuffSelection.None);
        var ws = Ws("Red Lotus Blade");
        var caster = WsCaster.From(stats, gear, ws, 119);
        var viaConditions = Calc.Magical(ws, caster, TargetA, 2000, new WsConditions { WsPotencyPercent = 30, AugmentedWsPotencyPercent = 15 });
        var viaCaster = Calc.Magical(ws, caster with { WsPotencyBonus = 0.30m, AugmentedWsPotencyBonus = 0.15m }, TargetA, 2000, WsConditions.None);
        viaCaster.ExpectedDamage.Should().Be(viaConditions.ExpectedDamage);
    }

    // ================================================================ X5 — aftermath and first-swing damage changing spec 06

    [Fact]
    public void X5_MythicAftermath_ChangesMeleeRound()
    {
        var gear = Gear((GearSlot.Main, "Nagi"));
        var build = CharacterBuild.Capped(Job.Nin, Job.War);
        var loadout = MeleeLoadout.From(build, gear);
        var stats = StatCalculator.Compute(build, gear, BuffSelection.None);
        var legacy = MeleeRoundCalculator.Compute(stats, E1, loadout, BuffEffects.None);

        var lv3 = Resolve(gear, Am(3000));
        var r = MeleeRoundCalculator.Compute(StatCalculator.Compute(build, gear, BuffSelection.None, lv3), E1, loadout, BuffEffects.None, lv3);
        var p1 = legacy.MainSwingDistribution[1];
        Near(r.MainSwingDistribution[1], p1 * 0.4);
        Near(r.MainSwingDistribution[2], legacy.MainSwingDistribution[2] + p1 * 0.4);
        Near(r.MainSwingDistribution[3], legacy.MainSwingDistribution[3] + p1 * 0.2);
        r.DamagePerRound.Should().BeGreaterThan(legacy.DamagePerRound);

        // Lv2: Attack +70 through the stat sheet (spec 02 step 3).
        var lv2 = Resolve(gear, Am(2500));
        var s2 = StatCalculator.Compute(build, gear, BuffSelection.None, lv2);
        (s2[Stat.Attack] - stats[Stat.Attack]).Should().Be(70);
        MeleeRoundCalculator.Compute(s2, E1, loadout, BuffEffects.None, lv2).DamagePerRound.Should().BeGreaterThan(legacy.DamagePerRound);
    }

    [Fact]
    public void X5_RelicFirstSwing_AddsToTheRoundsFirstMainHit()
    {
        var x = new MeleeInputs
        {
            WeaponClass = MeleeWeaponClass.OneHanded, MainDamage = 124, MainDelay = 176, MainJob = Job.Thf,
            Str = 300, Dex = 300, Accuracy = 1300, Attack = 1300, CritRate = 5, DoubleAttack = 20, TripleAttack = 10,
        };
        var plain = MeleeRoundCalculator.Compute(x, E1, MeleeOptions.Default);
        var t = Resolve("Mandau");
        var r = MeleeRoundCalculator.Compute(x.WithItemEffects(t), E1, MeleeOptions.Default);

        double dph = plain.Main.DamagePerHit, h = plain.Main.HitRate / 100.0;
        Near(r.Main.DamagePerRound, plain.Main.DamagePerRound + h * dph * 0.13 * 2, "first swing × (1 + 0.13 × (3 − 1))");
        Near(r.Main.ExpectedSwings, plain.Main.ExpectedSwings, "no extra swings");
        Near(r.Main.DamagePerHit * r.Main.ExpectedHits, r.Main.DamagePerRound);
    }

    [Fact]
    public void X5_KenkonkenLv3_OffHandOnly_SecondFist()
    {
        var t = Resolve("Kenkonken", Am(3000));
        t.MainHandOccasionalAttacks.Should().BeNull();
        t.OffHandOccasionalAttacks!.Distribution.Should().BeEquivalentTo(new Dictionary<int, decimal> { [2] = 40m, [3] = 20m });

        var x = new MeleeInputs
        {
            WeaponClass = MeleeWeaponClass.HandToHand, Fists = 2, MainDamage = 144, MainDelay = 79, MainJob = Job.Mnk,
            MainHandSkill = 500, Str = 300, Dex = 300, Accuracy = 1300, Attack = 1300, CritRate = 5,
        }.WithItemEffects(t);
        var r = MeleeRoundCalculator.Compute(x, E1, MeleeOptions.Default);
        Near(r.MainSwingDistribution[1], 1, "main fist untouched");
        Near(r.OffHandSwingDistribution[1], 0.4);
        Near(r.OffHand!.ExpectedSwings, 1.8);
    }

    [Fact]
    public void X5_Hachimonji_StoreTpBecomesMultiAttack()
    {
        var t = Resolve("Hachimonji");
        t.StoreTpMultiAttack.Should().NotBeNull();
        t.StoreTpMultiAttack!.Converted(ItemEffectStat.DoubleAttack, 137).Should().Be(100);
        t.StoreTpMultiAttack.Converted(ItemEffectStat.TripleAttack, 137).Should().Be(37);
        t.StoreTpMultiAttack.Converted(ItemEffectStat.QuadAttack, 137).Should().Be(0);
        t.StoreTpMultiAttack.Converted(ItemEffectStat.QuadAttack, 250).Should().Be(50);

        var x = new MeleeInputs
        {
            WeaponClass = MeleeWeaponClass.GreatKatana, MainDamage = 318, MainDelay = 450, MainJob = Job.Sam,
            Str = 300, Dex = 300, Accuracy = 1300, Attack = 1300, CritRate = 5, StoreTP = 137,
        }.WithItemEffects(t);
        var r = MeleeRoundCalculator.Compute(x, E1, MeleeOptions.Default);
        Near(r.MainSwingDistribution[3], 0.37);
        Near(r.MainSwingDistribution[2], 0.63);
        Near(r.MainSwingDistribution[1], 0);
        int tp0 = MeleeRoundCalculator.TpPerHit(450, 0);
        Near(r.Main.TpPerRound, r.Main.HitRate / 100.0 * (0.37 * 3 + 0.63 * 2) * tp0, "multi-attack hits gain no Store TP (I9)");
    }

    [Fact]
    public void X5_Karambit_StoreTpOnCriticalHitsOnly()
    {
        var round = Resolve("Karambit");
        round.Stat(ItemEffectStat.StoreTP).Should().Be(0m, "conditional on critical hits: not a plain stat");
        round.StoreTpOnCriticalHits.Should().Be(50m);
        Resolve("Karambit", WsCtx("Asuran Fists")).StoreTpOnCriticalHits.Should().Be(0m);

        var x = new MeleeInputs
        {
            WeaponClass = MeleeWeaponClass.HandToHand, Fists = 2, MainDamage = 180, MainDelay = 96, MainJob = Job.Mnk,
            MainHandSkill = 500, Str = 300, Dex = 300, Accuracy = 1300, Attack = 1300, CritRate = 20, StoreTP = 10,
        };
        var plain = MeleeRoundCalculator.Compute(x, E1, MeleeOptions.Default);
        var r = MeleeRoundCalculator.Compute(x.WithItemEffects(round), E1, MeleeOptions.Default);
        double c = plain.Main.CritRate;
        int tpCrit = MeleeRoundCalculator.TpPerHit((decimal)plain.TpDelay, 60);
        Near(r.Main.TpPerRound, plain.Main.ExpectedHits * ((1 - c) * plain.TpPerHit + c * tpCrit));
        r.DamagePerRound.Should().Be(plain.DamagePerRound);
    }

    // ================================================================ named-weapon extras

    [Fact]
    public void ShiningOne_CritRateByTp_PolearmWsOnly()
    {
        Resolve("Shining One", WsCtx("Impulse Drive", 1500)).Stat(ItemEffectStat.CritRate).Should().Be(7.5m);
        Resolve("Shining One", WsCtx("Impulse Drive", 3000)).Stat(ItemEffectStat.CritRate).Should().Be(15m);
        Resolve("Shining One").Stat(ItemEffectStat.CritRate).Should().Be(0m, "not on auto-attacks");
        Resolve("Shining One", WsCtx("Impulse Drive", 2000)).WsPotencyBonus.Should().Be(0.40m);
    }

    [Fact]
    public void Tauret_CritRateByCurrentTp_AutoAttackMainHandOnly()
    {
        var t = Resolve("Tauret", new EffectContext(CurrentTp: 1500));
        t.Stat(ItemEffectStat.CritRate).Should().Be(25m);
        Resolve("Tauret", new EffectContext(CurrentTp: 0)).Stat(ItemEffectStat.CritRate).Should().Be(50m);
        Resolve("Tauret", WsCtx("Evisceration")).Stat(ItemEffectStat.CritRate).Should().Be(0m, "not during WS");

        var gear = Gear((GearSlot.Main, "Tauret"), (GearSlot.Sub, "Gleti's Knife R30"));
        var build = CharacterBuild.Capped(Job.Thf, Job.Nin);
        var s0 = StatCalculator.Compute(build, gear, BuffSelection.None);
        var s = StatCalculator.Compute(build, gear, BuffSelection.None, Resolve(gear, new EffectContext(CurrentTp: 1500)));
        (s[Stat.CritRate] - s0[Stat.CritRate]).Should().Be(25, "hand: self → Tauret's hand");
        s[Stat.CritRateOffHand].Should().Be(s0[Stat.CritRateOffHand]);
    }

    [Fact]
    public void Lycurgos_Dolichenus_PerUnit()
    {
        var ctx = new EffectContext(WeaponSkill: Ws("Steel Cyclone"), CurrentHp: 3333);
        Resolve("Lycurgos", ctx).Stat(ItemEffectStat.TPBonus).Should().Be(666m);
        Resolve("Lycurgos", ctx with { CurrentHp = 6000 }).Stat(ItemEffectStat.TPBonus).Should().Be(1000m, "cap");
        Resolve("Dolichenus", new EffectContext(WeaponSkill: Ws("Decimation"), SkillchainSteps: 2)).Stat(ItemEffectStat.WeaponSkillDamage).Should().Be(6m);
    }

    [Fact]
    public void FailNot_TpBonusOnlyForArchery()
    {
        var gear = Gear((GearSlot.Ranged, "Fail-not R15"));
        Resolve(gear, WsCtx("Apex Arrow")).TpBonusRemoved.Should().Be(0);
        Resolve(gear, WsCtx("Last Stand")).TpBonusRemoved.Should().Be(500);
        var stats = StatCalculator.Compute(CharacterBuild.Capped(Job.Rng, Job.War), gear, BuffSelection.None);
        WsAttacker.From(stats, gear, Resolve(gear, WsCtx("Last Stand"))).TpBonusRanged
            .Should().Be(WsAttacker.From(stats, gear).TpBonusRanged - 500);
    }

    [Fact]
    public void WeatherStats_ConvertedToWeatherConditionedStats()
    {
        var gear = Gear((GearSlot.Hands, "Shigure Tekko +1"));
        var water = Resolve(gear, new EffectContext(Weather: new WeatherCondition(Element.Water, true)));
        water.Stat(ItemEffectStat.Accuracy).Should().Be(30m);
        water.Stat(ItemEffectStat.Attack).Should().Be(30m);
        Resolve(gear, new EffectContext(Weather: new WeatherCondition(Element.Fire, false))).Should().BeSameAs(ItemEffectTotals.None);
        Resolve(gear).Should().BeSameAs(ItemEffectTotals.None);
    }

    [Fact]
    public void RelicAftermath_JobAbilityHaste_In1024ths()
    {
        var gear = Gear((GearSlot.Main, "Apocalypse"));
        var t = Resolve(gear, Am(2000));
        t.Stat(ItemEffectStat.JobAbilityHaste).Should().Be(10m);
        t.Stat(ItemEffectStat.Accuracy).Should().Be(15m);
        var build = CharacterBuild.Capped(Job.Drk, Job.Sam);
        var s = StatCalculator.Compute(build, gear, BuffSelection.None, t);
        s.Uncapped(Stat.JobAbilityHaste).Should().Be(102 * 100.0 / 1024, "floor(10 × 1024 / 100) = 102");
    }

    // ================================================================ gaps

    [Fact]
    public void Gaps_AreSkippedAndReported_NoException()
    {
        var xoanon = Resolve("Xoanon");
        xoanon.Stats.Should().BeEmpty();
        xoanon.Skipped.Should().ContainSingle(s => s.Item == "Xoanon" && s.Effect == "stat MagicDamage");

        var blurred = Resolve("Blurred Sword +1");
        blurred.MainHandOccasionalAttacks.Should().BeNull();
        blurred.Skipped.Should().ContainSingle(s => s.Effect == "occasionalAttacks");

        Resolve("Tenkomaru").Should().BeSameAs(ItemEffectTotals.None, "condition not met: nothing to skip");
        Resolve("Tenkomaru", new EffectContext(InFrontOfTarget: true)).Skipped.Should().ContainSingle();

        var opashoro = Resolve("Opashoro IV", Am(1500));
        opashoro.Stats.Should().BeEmpty();
        opashoro.Skipped.Should().HaveCount(2);
        var op3 = Resolve("Opashoro IV", Am(3000));
        op3.Skipped.Should().BeEmpty();
        op3.Stat(ItemEffectStat.MagicAttackBonus).Should().Be(30m);
        op3.Stat(ItemEffectStat.MagicDamage).Should().Be(50m);

        var gastra = Resolve(Gear((GearSlot.Ranged, "Gastraphetes")), Am(1500) with { Aftermath = new ActiveAftermath(1500, GearSlot.Ranged) }); // I3: a Ranged weapon's aftermath
        gastra.Stats.Should().BeEmpty();
        gastra.Skipped.Should().ContainSingle(s => s.Effect == "stat RangedAccuracy");
    }

    [Fact]
    public void Gaps_FlowThroughCalculatorsWithoutEffect()
    {
        var gear = Gear((GearSlot.Main, "Xoanon"));
        var build = CharacterBuild.Capped(Job.Smn, Job.Rdm);
        var t = Resolve(gear);
        StatCalculator.Compute(build, gear, BuffSelection.None, t)[Stat.MagicDamage]
            .Should().Be(StatCalculator.Compute(build, gear, BuffSelection.None)[Stat.MagicDamage]);

        var bs = Gear((GearSlot.Main, "Blurred Sword +1"));
        var bb = CharacterBuild.Capped(Job.Rdm, Job.Nin);
        var stats = StatCalculator.Compute(bb, bs, BuffSelection.None);
        var loadout = MeleeLoadout.From(bb, bs);
        MeleeRoundCalculator.Compute(stats, E1, loadout, BuffEffects.None, Resolve(bs)).DamagePerRound
            .Should().Be(MeleeRoundCalculator.Compute(stats, E1, loadout, BuffEffects.None).DamagePerRound);
    }

    // ================================================================ regression: no spec 07 item → spec 01/04/05/06 unchanged

    [Fact]
    public void Regression_NoSpec07Item_NewPathsEqualLegacy()
    {
        var gear = Gear((GearSlot.Main, "Gleti's Knife R30"), (GearSlot.Head, "Sakpata's Helm"), (GearSlot.Body, "Sakpata's Breastplate"),
            (GearSlot.Ring1, "Regal Ring"), (GearSlot.Ear1, "Moonshade Earring"));
        var build = CharacterBuild.Capped(Job.Thf, Job.Nin);
        var t = Resolve(gear, WsCtx("Evisceration", 2000));
        t.Should().BeSameAs(ItemEffectTotals.None);

        var legacyStats = StatCalculator.Compute(build, gear, BuffSelection.None);
        var stats = StatCalculator.Compute(build, gear, BuffSelection.None, t);
        foreach (var s in Enum.GetValues<Stat>()) stats.Uncapped(s).Should().Be(legacyStats.Uncapped(s), s.ToString());

        var ws = Ws("Evisceration");
        Calc.Physical(WsAttacker.From(stats, gear, t), TargetA, ws, 2000).Should()
            .BeEquivalentTo(Calc.Physical(WsAttacker.From(legacyStats, gear), TargetA, ws, 2000));

        var loadout = MeleeLoadout.From(build, gear);
        MeleeRoundCalculator.Compute(stats, E1, loadout, BuffEffects.None, t).Should()
            .BeEquivalentTo(MeleeRoundCalculator.Compute(legacyStats, E1, loadout, BuffEffects.None));
    }

    [Fact]
    public void Regression_Spec06ExampleGear_RoundTotalsAreNone()
    {
        // Spec 06 Example A gear (spec 01 (d)): Chango R15 has only WS and aftermath effects, so a round without
        // an aftermath resolves to nothing and the round is unchanged.
        var gear = Gear((GearSlot.Main, "Chango R15"), (GearSlot.Sub, "Utu Grip"), (GearSlot.Ammo, "Knobkierrie"),
            (GearSlot.Head, "Sakpata's Helm"), (GearSlot.Body, "Sakpata's Breastplate"),
            (GearSlot.Ear1, "Moonshade Earring"), (GearSlot.Ear2, "Thrud Earring"),
            (GearSlot.Ring1, "Niqmaddu Ring"), (GearSlot.Ring2, "Regal Ring"), (GearSlot.Waist, "Sailfi Belt +1"));
        var t = Resolve(gear);
        t.Should().BeSameAs(ItemEffectTotals.None);
        var build = CharacterBuild.Capped(Job.War, Job.Sam);
        var stats = StatCalculator.Compute(build, gear, BuffSelection.None, t);
        var loadout = MeleeLoadout.From(build, gear);
        MeleeRoundCalculator.Compute(stats, E1, loadout, BuffEffects.None, t).Should()
            .BeEquivalentTo(MeleeRoundCalculator.Compute(StatCalculator.Compute(build, gear, BuffSelection.None), E1, loadout, BuffEffects.None));
    }

    [Fact]
    public void Regression_Spec05Casters_SameAtMeleeRange()
    {
        var ws = Ws("Seraph Blade");
        foreach (var waist in new[] { "Orpheus's Sash", "Korin Obi", "Hachirin-no-Obi", "Fotia Belt" })
        {
            var gear = Gear((GearSlot.Main, "Naegling"), (GearSlot.Waist, waist), (GearSlot.Back, "Twilight Cape"), (GearSlot.Neck, "Fotia Gorget"));
            var stats = StatCalculator.Compute(CharacterBuild.Capped(Job.Rdm, Job.Nin), gear, BuffSelection.None);
            var legacy = WsCaster.From(stats, gear, ws, 119);
            var spec07 = WsCaster.From(stats, gear, ws, 119, Resolve(gear, new EffectContext(WeaponSkill: ws)));
            spec07.FtpBonus.Should().Be(legacy.FtpBonus, waist);
            spec07.ObiElements.Should().BeEquivalentTo(legacy.ObiElements, waist);
            spec07.TwilightCape.Should().Be(legacy.TwilightCape, waist);
            foreach (var e in Enum.GetValues<Element>()) spec07.Affinity(e).Should().Be(legacy.Affinity(e), $"{waist} {e}");
            Calc.Magical(ws, spec07, TargetA, 2000, new WsConditions { Day = Element.Light }).ExpectedDamage
                .Should().Be(Calc.Magical(ws, legacy, TargetA, 2000, new WsConditions { Day = Element.Light }).ExpectedDamage, waist);
        }
    }

    [Fact]
    public void WeaponSkill_SkillchainLoaded()
    {
        Ws("Savage Blade").Skillchain.Should().Equal("Fragmentation", "Scission");
    }

    private static PlayerStats DummyStats() =>
        StatCalculator.Compute(CharacterBuild.Capped(Job.Nin, Job.War), Gear((GearSlot.Main, "Nagi")), BuffSelection.None);
}
