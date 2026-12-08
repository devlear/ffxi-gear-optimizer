using AwesomeAssertions;
using FFXIGearOptimizer.Engine.Buffs;
using FFXIGearOptimizer.Engine.Enemies;
using FFXIGearOptimizer.Engine.ItemEffects;
using FFXIGearOptimizer.Engine.Melee;
using FFXIGearOptimizer.Engine.WeaponSkills;
using Calc = FFXIGearOptimizer.Engine.WeaponSkills.WeaponSkillCalculator;

namespace FFXIGearOptimizer.Engine.Tests;

/// <summary>Spec 07 §12 errata I1–I10 (Task 13 fix round 1).</summary>
public class ItemEffectErrataTests
{
    private static GameData Game => TestData.Game;
    private static ItemEffectCatalog Catalog => Game.ItemEffects!;

    private static readonly Lazy<WeaponSkillCatalog> LazyWs =
        new(() => WeaponSkillCatalog.Load(Path.Combine(TestData.RebuiltDataDirectory, "weaponskills.json")));

    private static WeaponSkill Ws(string name) => LazyWs.Value.Find(name) ?? throw new InvalidOperationException(name);

    private static GearSet Gear(params (GearSlot Slot, string Name)[] pieces) => Gear(Game, pieces);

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

    private static ItemEffectTotals Resolve(GearSet gear, EffectContext? ctx = null) =>
        ItemEffectResolver.Resolve(Catalog, gear, ctx ?? EffectContext.Default);

    private static EffectContext WsCtx(string ws, int tp = 1000) => new(WeaponSkill: Ws(ws), TpSpent: tp);

    private static EnemyStats Foe(int evasion) =>
        EnemyCalculator.Apply(new Enemy("Foe", 135, 1000, evasion, 280, 260, 200, 200, 200, 600, 0, 0), DebuffSelection.None);

    private static EnemyStats E1 =>
        EnemyCalculator.Apply(new Enemy("E1", 135, 1200, 1000, 280, 250, 0, 0, 0, 0, 0, 0), DebuffSelection.None);

    private static void Near(double actual, double expected, string because = "") =>
        actual.Should().BeApproximately(expected, 1e-9 * Math.Max(1, Math.Abs(expected)), because);

    private static MeleeInputs H2H(int kicks = 0) => new()
    {
        WeaponClass = MeleeWeaponClass.HandToHand, Fists = 2, MainDamage = 180, MainDelay = 96, MainJob = Job.Mnk,
        MainHandSkill = 500, Str = 300, Dex = 300, Accuracy = 1300, Attack = 1300, CritRate = 20, StoreTP = 10,
        KickAttacks = kicks, KickAttacksDamage = 0,
    };

    // ================================================================ I1 — WS-phase Accuracy → spec 04 WeaponSkillAccuracy

    [Fact]
    public void I1_WsPhaseAccuracy_CountedOnceInWeaponSkillAccuracy_NotOnTheSheet()
    {
        var gear = Gear((GearSlot.Main, "Naegling"), (GearSlot.Neck, "Breeze Gorget"), (GearSlot.Waist, "Soil Belt"));
        var build = CharacterBuild.Capped(Job.War, Job.Sam);
        var t = Resolve(gear, WsCtx("Savage Blade", 2000));
        t.Stat(ItemEffectStat.Accuracy).Should().Be(20m, "Example 7's resolver output stays");

        var s = StatCalculator.Compute(build, gear, BuffSelection.None, t);
        var s0 = StatCalculator.Compute(build, gear, BuffSelection.None);
        s[Stat.Accuracy].Should().Be(s0[Stat.Accuracy]);
        s[Stat.WeaponSkillAccuracy].Should().Be(s0[Stat.WeaponSkillAccuracy]);

        var a = WsAttacker.From(s, gear, t);
        a.WeaponSkillAccuracy.Should().Be(WsAttacker.From(s0, gear).WeaponSkillAccuracy + 20);
    }

    [Fact]
    public void I1_AlwaysAccuracy_KeepsSpec02Route()
    {
        // Aftermath Accuracy (during: always) still goes through spec 02 step 3.
        var gear = Gear((GearSlot.Main, "Nagi"));
        var build = CharacterBuild.Capped(Job.Nin, Job.War);
        var t = Resolve(gear, new EffectContext(WeaponSkill: Ws("Blade: Kamu"), TpSpent: 1000, Aftermath: new ActiveAftermath(1000)));
        var s = StatCalculator.Compute(build, gear, BuffSelection.None, t);
        (s[Stat.Accuracy] - StatCalculator.Compute(build, gear, BuffSelection.None)[Stat.Accuracy]).Should().Be(30);
        WsAttacker.From(s, gear, t).WeaponSkillAccuracy.Should().Be(WsAttacker.From(s, gear).WeaponSkillAccuracy);
    }

    [Fact]
    public void I1_RangedWs_ElementalGorgetAccuracyReachesEveryShot()
    {
        var gear = Gear((GearSlot.Ranged, "Fail-not R15"), (GearSlot.Ammo, "Chrono Arrow"), (GearSlot.Neck, "Light Gorget"));
        var build = CharacterBuild.Capped(Job.Rng, Job.War);
        var ws = Ws("Empyreal Arrow");
        ws.Skillchain.Should().Contain("Transfixion");
        var t = Resolve(gear, new EffectContext(WeaponSkill: ws, TpSpent: 1000));
        t.Stat(ItemEffectStat.Accuracy).Should().Be(10m);
        t.FtpBonus.Should().Be(0.09765625m);

        var s = StatCalculator.Compute(build, gear, BuffSelection.None, t);
        var a = WsAttacker.From(s, gear, t);
        var legacy = WsAttacker.From(StatCalculator.Compute(build, gear, BuffSelection.None), gear);
        a.RangedAccuracy.Should().Be(legacy.RangedAccuracy);
        a.WeaponSkillAccuracy.Should().Be(legacy.WeaponSkillAccuracy + 10);

        var foe = Foe(legacy.RangedAccuracy + legacy.WeaponSkillAccuracy + 20); // keep both hit rates off the caps
        var r = Calc.Physical(a, foe, ws, 1000);
        var r0 = Calc.Physical(legacy, foe, ws, 1000);
        r.Status.Should().Be(WsStatus.Ok, r.Message);
        r.HitGroups.Should().Contain(g => g.Kind == WsHitGroupKind.RangedFirst);
        foreach (var g in r.HitGroups)
            g.HitRate.Should().Be(r0.HitGroups.Single(h => h.Kind == g.Kind).HitRate + 5, $"{g.Kind}: +10 accuracy = +5% hit");
    }

    // ================================================================ I3 — one aftermath, by slot

    [Fact]
    public void I3_OnlyTheAftermathOfTheGivenSlotApplies()
    {
        var gear = Gear((GearSlot.Main, "Nagi"), (GearSlot.Ranged, "Death Penalty"));
        var main = Resolve(gear, new EffectContext(Aftermath: new ActiveAftermath(1500)));
        main.Stat(ItemEffectStat.Accuracy).Should().Be(40m);
        main.Stat(ItemEffectStat.RangedAccuracy).Should().Be(0m);

        var ranged = Resolve(gear, new EffectContext(Aftermath: new ActiveAftermath(1500, GearSlot.Ranged)));
        ranged.Stat(ItemEffectStat.RangedAccuracy).Should().Be(40m);
        ranged.Stat(ItemEffectStat.Accuracy).Should().Be(0m);

        new ActiveAftermath(1500).Slot.Should().Be(GearSlot.Main);
    }

    [Theory]
    [InlineData(GearSlot.Sub)]
    [InlineData(GearSlot.Head)]
    [InlineData(GearSlot.Ammo)]
    public void I3_SlotOtherThanMainOrRanged_Throws(GearSlot slot)
    {
        ((Action)(() => _ = new ActiveAftermath(1500, slot))).Should().Throw<ArgumentException>();
        ((Action)(() => _ = new ActiveAftermath(999, GearSlot.Ranged))).Should().Throw<ArgumentOutOfRangeException>();
    }

    // ================================================================ I4 — MagicBurstBonus outside the MBD I cap

    [Fact]
    public void I4_AeonicMagicBurstBonus_OutsideGearCap()
    {
        var gear = Gear((GearSlot.Main, "Chango R15"), (GearSlot.Hands, "Archmage's Gloves +4"), (GearSlot.Legs, "Wicce Chausses +3"),
            (GearSlot.Feet, "Hashishin Basmak +3"), (GearSlot.Neck, "Mizukage-no-Kubikazari"));
        var build = CharacterBuild.Capped(Job.War, Job.Sam);
        var s0 = StatCalculator.Compute(build, gear, BuffSelection.None);
        (s0.Uncapped(Stat.MagicBurstDamage) - s0[Stat.MagicBurstDamage]).Should().Be(20, "gear MBD I 60 capped at 40");

        var s = StatCalculator.Compute(build, gear, BuffSelection.None, Resolve(gear, new EffectContext(Aftermath: new ActiveAftermath(3000))));
        (s[Stat.MagicBurstDamage] - s0[Stat.MagicBurstDamage]).Should().Be(10, "MBD II part, not under the 40 cap");
        (s.Uncapped(Stat.MagicBurstDamage) - s0.Uncapped(Stat.MagicBurstDamage)).Should().Be(10);
    }

    // ================================================================ I5 — criticalHitsOnly

    [Fact]
    public void I5_Karambit_CriticalHitStoreTp_KicksIncluded_NeverOnWs()
    {
        var gear = Gear((GearSlot.Main, "Karambit"));
        var round = Resolve(gear);
        round.StoreTpOnCriticalHits.Should().Be(50m);
        Resolve(gear, WsCtx("Asuran Fists")).StoreTpOnCriticalHits.Should().Be(0m);

        var x = H2H(kicks: 30);
        var plain = MeleeRoundCalculator.Compute(x, E1, MeleeOptions.Default);
        var r = MeleeRoundCalculator.Compute(x.WithItemEffects(round), E1, MeleeOptions.Default);
        int tpCrit = MeleeRoundCalculator.TpPerHit((decimal)plain.TpDelay, 60);
        plain.Kick.Should().NotBeNull();
        foreach (var (p, n) in new[] { (plain.Main, r.Main), (plain.OffHand!, r.OffHand!), (plain.Kick!, r.Kick!) })
            Near(n.TpPerRound, p.ExpectedHits * ((1 - p.CritRate) * p.TpPerHit + p.CritRate * tpCrit));
    }

    // ================================================================ I6 — totals without a catalog in GameData

    private static readonly Lazy<GameData> NoEffectsGame = new(() =>
    {
        string dir = Path.Combine(Path.GetTempPath(), "ffxigo-noeffects-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        foreach (var f in Directory.GetFiles(TestData.RebuiltDataDirectory, "*.json"))
            if (!string.Equals(Path.GetFileName(f), "item_effects.json", StringComparison.OrdinalIgnoreCase))
                File.Copy(f, Path.Combine(dir, Path.GetFileName(f)));
        return GameData.Load(TestData.GearDataDirectory, dir);
    });

    [Fact]
    public void I6_TotalsWithoutCatalog_Throw()
    {
        var data = NoEffectsGame.Value;
        data.ItemEffects.Should().BeNull();
        var gear = Gear(data, (GearSlot.Main, "Naegling"), (GearSlot.Neck, "Fotia Gorget"));
        var t = ItemEffectResolver.Resolve(Catalog, Gear((GearSlot.Main, "Naegling"), (GearSlot.Neck, "Fotia Gorget")), WsCtx("Savage Blade"));
        t.Should().NotBeSameAs(ItemEffectTotals.None);
        var stats = StatCalculator.Compute(CharacterBuild.Capped(Job.War, Job.Sam), gear, BuffSelection.None);

        ((Action)(() => WsAttacker.From(stats, gear, t))).Should().Throw<InvalidOperationException>();
        ((Action)(() => WsCaster.From(stats, gear, Ws("Red Lotus Blade"), 119, t))).Should().Throw<InvalidOperationException>();
        WsAttacker.From(stats, gear, ItemEffectTotals.None).FtpBonus.Should().Be(0.09765625m, "None: raw key, as before");
        WsCaster.From(stats, gear, Ws("Red Lotus Blade"), 119, ItemEffectTotals.None).FtpBonus.Should().Be(0.09765625m);
    }

    // ================================================================ I7 — hand: self only for CritRate

    private static string WriteEffects(string effectJson)
    {
        string path = Path.Combine(Path.GetTempPath(), "ffxigo-effects-" + Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(path,
            "{\"items\":[{\"name\":\"Naegling\",\"file\":\"weapons\",\"replacesRawKeys\":[],\"effects\":[" + effectJson + "]}]}");
        return path;
    }

    [Fact]
    public void I7_HandSelf_OnlyForCritRate()
    {
        string bad = WriteEffects("{\"kind\":\"stat\",\"slots\":[\"Main\"],\"stat\":\"Accuracy\",\"value\":5,\"during\":\"always\",\"hand\":\"self\"}");
        ((Action)(() => ItemEffectCatalog.Load(bad, Game.Items))).Should().Throw<InvalidDataException>().WithMessage("*self*");

        string inner = WriteEffects("{\"kind\":\"aftermath\",\"slots\":[\"Main\"],\"family\":\"relic\",\"ws\":\"Savage Blade\",\"levels\":[{\"level\":1,\"minTp\":1000,\"maxTp\":3000,"
            + "\"effects\":[{\"kind\":\"stat\",\"stat\":\"Attack\",\"value\":5,\"during\":\"always\",\"hand\":\"self\"}]}]}");
        ((Action)(() => ItemEffectCatalog.Load(inner, Game.Items))).Should().Throw<InvalidDataException>();

        string ok = WriteEffects("{\"kind\":\"stat\",\"slots\":[\"Main\"],\"stat\":\"CritRate\",\"value\":5,\"during\":\"autoAttack\",\"hand\":\"self\"}");
        var c = ItemEffectCatalog.Load(ok, Game.Items);
        c.For(Game.Items.Find("Naegling", GearSlot.Main)!).Should().ContainSingle();
    }

    // ================================================================ I8 — §7.2 routes through StatCalculator

    private static GearSet RoutingGear() =>
        Gear((GearSlot.Main, "Naegling"), (GearSlot.Ranged, "Fail-not R15"), (GearSlot.Ammo, "Chrono Arrow"));

    private static PlayerStats WithStat(ItemEffectStat stat, decimal value) =>
        StatCalculator.Compute(CharacterBuild.Capped(Job.Rng, Job.War), RoutingGear(), BuffSelection.None,
            new ItemEffectTotals { Stats = new Dictionary<ItemEffectStat, decimal> { [stat] = value } });

    [Theory]
    [InlineData(ItemEffectStat.Accuracy, Stat.Accuracy)]
    [InlineData(ItemEffectStat.RangedAccuracy, Stat.RangedAccuracy)]
    [InlineData(ItemEffectStat.Attack, Stat.Attack)]
    [InlineData(ItemEffectStat.RangedAttack, Stat.RangedAttack)]
    [InlineData(ItemEffectStat.MagicAccuracy, Stat.MagicAccuracy)]
    [InlineData(ItemEffectStat.MagicAttackBonus, Stat.MagicAttackBonus)]
    [InlineData(ItemEffectStat.MagicDamage, Stat.MagicDamage)]
    [InlineData(ItemEffectStat.CritRate, Stat.CritRate)]
    [InlineData(ItemEffectStat.CritDamage, Stat.CritDamage)]
    [InlineData(ItemEffectStat.DoubleAttack, Stat.DoubleAttack)]
    [InlineData(ItemEffectStat.TripleAttack, Stat.TripleAttack)]
    [InlineData(ItemEffectStat.QuadAttack, Stat.QuadAttack)]
    [InlineData(ItemEffectStat.StoreTP, Stat.StoreTP)]
    [InlineData(ItemEffectStat.SubtleBlow, Stat.SubtleBlow)]
    [InlineData(ItemEffectStat.Zanshin, Stat.Zanshin)]
    [InlineData(ItemEffectStat.KickAttacks, Stat.KickAttacks)]
    [InlineData(ItemEffectStat.Snapshot, Stat.Snapshot)]
    [InlineData(ItemEffectStat.PDL, Stat.PDL)]
    [InlineData(ItemEffectStat.SkillchainBonus, Stat.SkillchainBonus)]
    [InlineData(ItemEffectStat.MagicBurstBonus, Stat.MagicBurstDamage)]
    [InlineData(ItemEffectStat.WeaponSkillDamage, Stat.WeaponSkillDamage)]
    [InlineData(ItemEffectStat.TPBonus, Stat.TPBonus)]
    public void I8_FlatAndRateRoutes_AddTenToTheStatSheet(ItemEffectStat stat, Stat target)
    {
        var s0 = WithStat(stat, 0);
        var s = WithStat(stat, 10);
        Near(s.Uncapped(target) - s0.Uncapped(target), 10, $"{stat} → {target}");
        s0.Uncapped(target).Should().Be(StatCalculator.Compute(CharacterBuild.Capped(Job.Rng, Job.War), RoutingGear(), BuffSelection.None).Uncapped(target));
    }

    [Theory]
    [InlineData(ItemEffectStat.AttackPct, Stat.Attack)]
    [InlineData(ItemEffectStat.RangedAttackPct, Stat.RangedAttack)]
    public void I8_PercentRoutes_AreFractionsOfSpec02StepThreeValue(ItemEffectStat stat, Stat target)
    {
        var s0 = WithStat(stat, 0);
        double b = s0[target];
        b.Should().BeGreaterThan(0);
        WithStat(stat, 10)[target].Should().Be(Math.Floor(b * 1.10), "+10 → ΣPct 0.10");
    }

    [Fact]
    public void I8_JobAbilityHaste_In1024ths()
    {
        Near(WithStat(ItemEffectStat.JobAbilityHaste, 10).Uncapped(Stat.JobAbilityHaste), 102 * 100.0 / 1024);
    }

    [Fact]
    public void I8_Example1_Attack2111_EndToEnd_NaeglingAndBerserk()
    {
        var gear = Gear((GearSlot.Main, "Naegling"));
        var build = CharacterBuild.Capped(Job.War, Job.Sam);
        var t = Resolve(gear, new EffectContext(WeaponSkill: Ws("Savage Blade"), TpSpent: 2000, BuffCount: 6));
        var berserk = Game.Resolver!.Resolve(new BuffSelection { JobAbilities = [new JobAbilityBuff(JobAbility.Berserk, JobPointLevels: 0)] });
        berserk.PercentOf(BuffStat.AttackPct).Should().Be(89m / 256m);

        // Spec 02 step 3 value B = 1500: a flat AttackFlat that tops the gear set's own attack up to 1500.
        var none = StatCalculator.Compute(build, gear, BuffSelection.None);
        decimal topUp = 1500 - (decimal)none[Stat.Attack] - berserk.FlatOf(BuffStat.AttackFlat);
        var flat = new Dictionary<BuffStat, decimal>(berserk.Flat) { [BuffStat.AttackFlat] = berserk.FlatOf(BuffStat.AttackFlat) + topUp };
        var effects = berserk with { Flat = flat };

        StatCalculator.Compute(build, gear, effects)[Stat.Attack].Should().Be(Math.Floor(1500 * (1 + 89.0 / 256)), "Berserk only: 2021");
        StatCalculator.Compute(build, gear, effects, t)[Stat.Attack].Should().Be(2111);
    }

    [Fact]
    public void I8_XoanonAndUltioGrip_Retribution_Add()
    {
        var t = Resolve(Gear((GearSlot.Main, "Xoanon"), (GearSlot.Sub, "Ultio Grip")), WsCtx("Retribution"));
        t.WsPotencyBonus.Should().Be(0.30m);
        t.AugmentedWsPotencyBonus.Should().Be(0m);
    }

    [Fact]
    public void I8_SpharaiFirstSwing_HandToHand_MainFistOnly()
    {
        var t = Resolve(Gear((GearSlot.Main, "Spharai")));
        t.OccasionalDamage.Should().ContainSingle(o => o.Hits == OccasionalDamageHits.FirstMainHandSwing);
        var plain = MeleeRoundCalculator.Compute(H2H(), E1, MeleeOptions.Default);
        var r = MeleeRoundCalculator.Compute(H2H().WithItemEffects(t), E1, MeleeOptions.Default);
        Near(r.Main.DamagePerRound, plain.Main.DamagePerRound + plain.Main.HitRate / 100.0 * plain.Main.DamagePerHit * 0.13 * 2);
        Near(r.OffHand!.DamagePerRound, plain.OffHand!.DamagePerRound, "second fist is not the first main-hand swing");
    }

    [Fact]
    public void I8_EmpyreanAllHits_HandToHandSecondFist()
    {
        var t = new ItemEffectTotals
        {
            OccasionalDamage = [new OccasionalDamage(new Dictionary<decimal, decimal> { [3m] = 40m }, OccasionalDamageHits.AllHitsOfWeapon, GearSlot.Main)],
        };
        var plain = MeleeRoundCalculator.Compute(H2H(kicks: 30), E1, MeleeOptions.Default);
        var r = MeleeRoundCalculator.Compute(H2H(kicks: 30).WithItemEffects(t), E1, MeleeOptions.Default);
        Near(r.Main.DamagePerRound, plain.Main.DamagePerRound * 1.8);
        Near(r.OffHand!.DamagePerRound, plain.OffHand!.DamagePerRound * 1.8, "the second fist is the same weapon");
        Near(r.Kick!.DamagePerRound, plain.Kick!.DamagePerRound, "kicks are not weapon hits");
    }

    [Fact]
    public void I8_Verethragna_FirstMainHandHitOnly()
    {
        var t = Resolve(Gear((GearSlot.Main, "Verethragna")), new EffectContext(Aftermath: new ActiveAftermath(2400)));
        t.OccasionalDamage.Should().ContainSingle(o => o.Hits == OccasionalDamageHits.FirstHitOfWeaponMainHand && o.Multipliers[3m] == 40m);
        var plain = MeleeRoundCalculator.Compute(H2H(), E1, MeleeOptions.Default);
        var r = MeleeRoundCalculator.Compute(H2H().WithItemEffects(t), E1, MeleeOptions.Default);
        Near(r.Main.DamagePerRound, plain.Main.DamagePerRound + plain.Main.HitRate / 100.0 * plain.Main.DamagePerHit * 0.4 * 2);
        Near(r.OffHand!.DamagePerRound, plain.OffHand!.DamagePerRound);
    }
}
