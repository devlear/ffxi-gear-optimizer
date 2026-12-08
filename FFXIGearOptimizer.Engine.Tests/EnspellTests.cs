using AwesomeAssertions;
using FFXIGearOptimizer.Engine.Buffs;
using FFXIGearOptimizer.Engine.Enemies;
using FFXIGearOptimizer.Engine.Melee;

namespace FFXIGearOptimizer.Engine.Tests;

/// <summary>Spec 09 (enspell damage on melee hits): §6 worked examples, Example 5 unit tests, hit kinds of §3.4–§3.5.</summary>
public class EnspellTests
{
    private static GameData Game => TestData.Game;

    // ---------------------------------------------------------------- helpers

    private static void Rel(double actual, double expected, string because = "")
    {
        double tol = 1e-9 * Math.Max(1, Math.Abs(expected));
        actual.Should().BeApproximately(expected, tol, because);
    }

    /// <summary>A spec 01 stat sheet with the listed values (final and uncapped) and every other stat 0.</summary>
    private static PlayerStats Stats(params (Stat Stat, double Value)[] values)
    {
        var a = new double[2 * PlayerStats.Count];
        foreach (var (stat, v) in values)
        {
            a[(int)stat] = v;
            a[PlayerStats.Count + (int)stat] = v;
        }
        return new PlayerStats(a);
    }

    /// <summary>§6 caster: Enhancing 500, Magic Accuracy 300, Magic Accuracy Skill 255 (plus dual wield when <paramref name="dw"/>).</summary>
    private static PlayerStats RdmStats(bool dw = false) => dw
        ? Stats((Stat.EnhancingMagicSkill, 500), (Stat.MagicAccuracy, 300), (Stat.MagicAccuracySkill, 255),
            (Stat.DelayOffHand, 240), (Stat.DualWield, 15))
        : Stats((Stat.EnhancingMagicSkill, 500), (Stat.MagicAccuracy, 300), (Stat.MagicAccuracySkill, 255));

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

    private static GearSet Example1Gear() => Gear(
        (GearSlot.Main, "Crocea Mors R25C"), (GearSlot.Hands, "Ayanmo Manopolas +2"), (GearSlot.Legs, "Vitiation Tights +3"));

    private static GearSet Example2Gear() => Gear(
        (GearSlot.Main, "Crocea Mors R25C"), (GearSlot.Sub, "Demersal Degen +1 R15"),
        (GearSlot.Hands, "Ayanmo Manopolas +2"), (GearSlot.Legs, "Vitiation Tights +3"));

    private static CharacterBuild RdmBuild => CharacterBuild.Capped(Job.Rdm, Job.Nin);

    /// <summary>§6 enemy: Magic Evasion 1100, MDT 0; Evasion 1000 so Accuracy 1040 → 95% and 1030 → 90% (spec 06 §3.3).</summary>
    private static EnemyStats Foe(int mdt = 0) =>
        EnemyCalculator.Apply(new Enemy("Foe", 135, 1200, 1000, 280, 250, 0, 0, 0, 1100, 0, mdt), DebuffSelection.None);

    /// <summary>Example 1 seam: one sword, DA 10, HitRate_Main 95.</summary>
    private static MeleeInputs Example1Seam() => new()
    {
        WeaponClass = MeleeWeaponClass.OneHanded, MainDamage = 187, MainDelay = 240, MainJob = Job.Rdm,
        Str = 250, Dex = 250, Accuracy = 1040, Attack = 1200, DoubleAttack = 10,
    };

    /// <summary>Example 2 seam: dual wield, DA 12, TA 6, Sub OA2 45, HitRate_Main 95, HitRate_Off 90.</summary>
    private static MeleeInputs Example2Seam() => Example1Seam() with
    {
        DualWielding = true, SubDamage = 150, SubDelay = 240, SubOA = Oa2(45), AccuracyOffHand = 1030, AttackOffHand = 1150,
        DualWield = 15, DoubleAttack = 12, TripleAttack = 6,
    };

    private static double[] Oa2(double pct)
    {
        var oa = new double[9];
        oa[2] = pct;
        return oa;
    }

    private static MeleeRoundResult Run(MeleeInputs x, EnemyStats enemy, EnspellSetup? enspell) =>
        MeleeRoundCalculator.Compute(x, enemy, new MeleeOptions { Enspell = enspell });

    private static EnspellConditions Firesday => new() { Composure = true, Day = Element.Fire };

    // ---------------------------------------------------------------- Example 1

    [Fact]
    public void Example1_Enfire_OneWeapon_Composure_Firesday()
    {
        var setup = EnspellSetup.From(RdmStats(), Example1Gear(), RdmBuild, EnspellId.Enfire, Firesday);
        var r = Run(Example1Seam(), Foe(), setup);
        var e = r.Enspell!;

        e.Status.Should().Be(EnspellStatus.Ok);
        e.Reason.Should().BeNull();
        e.Base.Should().Be(65);
        e.MainFlat.Should().Be(110);
        e.MainMultiplierPercent.Should().Be(800);
        e.SubFlat.Should().BeNull();
        e.SubMultiplierPercent.Should().BeNull();
        e.MagicAccuracy.Should().Be(1055);
        e.MagicEvasion.Should().Be(1100);
        e.HitRate.Should().Be(0.27m);
        e.ExpectedPerHitMain.Should().Be(2033727663m / 5000000m);
        e.ExpectedPerHitMain.Should().Be(406.7455326m);
        e.ExpectedPerHitSub.Should().BeNull();

        r.Main.ExpectedSwings.Should().BeApproximately(1.1, 1e-12);
        Rel(r.Main.ExpectedHits, 1.045);
        Rel(e.ExpectedProcsPerRound, 1.045);
        Rel(e.DamagePerRound, 425.049081567);
        Rel(r.EnspellDamagePerRound, 425.049081567);
        r.EnspellDamagePerRound.Should().Be(e.DamagePerRound);
    }

    [Fact]
    public void Example1_X0_And_ScenarioDamages()
    {
        var setup = EnspellSetup.From(RdmStats(), Example1Gear(), RdmBuild, EnspellId.Enfire, Firesday);
        long x0 = 110 * 800 / 100;
        x0.Should().Be(880);
        setup.AffinityPercent.Should().Be(0);
        // Day proc (1/5): 968 / 484 / 242 / 121; no proc (4/5): 880 / 440 / 220 / 110.
        long[] dayProc = [968, 484, 242, 121], noProc = [880, 440, 220, 110];
        for (int shift = 0; shift < 4; shift++)
        {
            EnspellCalculator.ScenarioDamage(880, shift, 100, 10, 0, false, 0).Should().Be(dayProc[shift]);
            EnspellCalculator.ScenarioDamage(880, shift, 100, 0, 0, false, 0).Should().Be(noProc[shift]);
        }
    }

    [Fact]
    public void Example1_GiftsAre23_AtFullJobPoints_AndRdmMainOnly()
    {
        var gear = Gear((GearSlot.Main, "Crocea Mors R25C"));
        var s = EnspellSetup.From(RdmStats(), gear, RdmBuild, EnspellId.Enfire, EnspellConditions.None);
        s.MainFlat.Should().Be(65 + 23);
        var noJp = RdmBuild with { JobPoints = JobPointSet.None };
        EnspellSetup.From(RdmStats(), gear, noJp, EnspellId.Enfire, EnspellConditions.None).MainFlat.Should().Be(65);
        var at450 = RdmBuild with { JobPoints = JobPointSet.None.WithSpent(Job.Rdm, 450) };
        EnspellSetup.From(RdmStats(), gear, at450, EnspellId.Enfire, EnspellConditions.None).MainFlat.Should().Be(65 + 10);
        var merits = EnspellConditions.None with { EnspellMerits = 5 };
        EnspellSetup.From(RdmStats(), gear, RdmBuild, EnspellId.Enfire, merits).MainFlat.Should().Be(65 + 23 + 5);
    }

    // ---------------------------------------------------------------- Example 2

    private static EnspellSetup Example2Setup(EnspellId spell = EnspellId.Enfire, int? counter = null) =>
        EnspellSetup.From(RdmStats(dw: true), Example2Gear(), RdmBuild, spell, Firesday with { Counter = counter })
            with { MagicCritRateII = 5 };

    [Fact]
    public void Example2_Enfire_DualWield_MultiAttacks_MagicCritII()
    {
        var setup = Example2Setup();
        var r = Run(Example2Seam(), Foe(), setup);
        var e = r.Enspell!;

        // Spec 06 distributions and expected hits.
        Rel(r.MainSwingDistribution[3], 0.06);
        Rel(r.MainSwingDistribution[2], 0.1128);
        Rel(r.MainSwingDistribution[1], 0.8272);
        Rel(r.Main.ExpectedSwings, 1.2328);
        Rel(r.OffHandSwingDistribution[3], 0.06);
        Rel(r.OffHandSwingDistribution[2], 0.48504);
        Rel(r.OffHandSwingDistribution[1], 0.45496);
        Rel(r.OffHand!.ExpectedSwings, 1.60504);
        Rel(r.Main.ExpectedHits, 1.17116);
        Rel(r.OffHand.ExpectedHits, 1.444536);

        e.MainFlat.Should().Be(110);
        e.MainMultiplierPercent.Should().Be(800);
        e.SubFlat.Should().Be(110);
        e.SubMultiplierPercent.Should().Be(350);
        e.ExpectedPerHitMain.Should().Be(20591018973m / 50000000m);
        e.ExpectedPerHitMain.Should().Be(411.82037946m);
        e.ExpectedPerHitSub.Should().Be(17986402863m / 100000000m);
        e.ExpectedPerHitSub.Should().Be(179.86402863m);

        Rel(1.17116 * (double)e.ExpectedPerHitMain, 482.3075556083736);
        Rel(1.444536 * (double)e.ExpectedPerHitSub!.Value, 259.82006446106568);
        Rel(e.DamagePerRound, 742.12762006943928);
        Rel(r.EnspellDamagePerRound, 742.12762006943928);
        Rel(e.ExpectedProcsPerRound, 1.17116 + 1.444536);
    }

    [Fact]
    public void Example2_ScenarioDamages_Unresisted_DayProc_MagicCritII()
    {
        // Main: 880 → D&W 968 → MCrit 1210. Sub: x0 385 → 423 → 528.
        (110L * 350 / 100).Should().Be(385);
        EnspellCalculator.ScenarioDamage(880, 0, 100, 10, 0, true, 0).Should().Be(1210);
        EnspellCalculator.ScenarioDamage(385, 0, 100, 10, 0, false, 0).Should().Be(423);
        EnspellCalculator.ScenarioDamage(385, 0, 100, 10, 0, true, 0).Should().Be(528);
    }

    // ---------------------------------------------------------------- Example 3

    [Theory]
    [InlineData(10, 75, 120, "449.26892919", 426.8054827305)]
    [InlineData(null, 130, 175, "655.12857372", 622.372145034)]
    [InlineData(70, 130, 175, "655.12857372", 622.372145034)]
    public void Example3_EnfireII_FirstHitOnly(int? counter, int base2, int n, string eHit, double perRound)
    {
        var setup = Example2Setup(EnspellId.EnfireII, counter);
        var r = Run(Example2Seam(), Foe(), setup);
        var e = r.Enspell!;

        e.Base.Should().Be(base2);
        e.MainFlat.Should().Be(n);
        (n * 800 / 100).Should().Be(n == 120 ? 960 : 1400);
        e.ExpectedPerHitMain.Should().Be(decimal.Parse(eHit, System.Globalization.CultureInfo.InvariantCulture));
        e.ExpectedPerHitSub.Should().BeNull();
        e.SubFlat.Should().BeNull();
        Rel(e.ExpectedProcsPerRound, 0.95);
        Rel(e.DamagePerRound, perRound);
        Rel(r.EnspellDamagePerRound, perRound);
    }

    [Fact]
    public void Example3_ExactFractions()
    {
        Example2Setup(EnspellId.EnfireII, 10).Should().NotBeNull();
        var r10 = Run(Example2Seam(), Foe(), Example2Setup(EnspellId.EnfireII, 10)).Enspell!;
        r10.ExpectedPerHitMain.Should().Be(44926892919m / 100000000m);
        var grown = Run(Example2Seam(), Foe(), Example2Setup(EnspellId.EnfireII)).Enspell!;
        grown.ExpectedPerHitMain.Should().Be(16378214343m / 25000000m);
    }

    // ---------------------------------------------------------------- Example 4

    [Fact]
    public void Example4_Rank50ResistFloor_NoComposure_WeaponFlatBonus()
    {
        var gear = Gear((GearSlot.Main, "Pukulatmuj +1 R15"));
        var c = new EnspellConditions { ResistanceRankPercent = 50 };
        var setup = EnspellSetup.From(RdmStats(), gear, RdmBuild, EnspellId.Enfire, c);
        var e = Run(Example1Seam(), Foe(), setup).Enspell!;

        e.MainFlat.Should().Be(99);
        e.MainMultiplierPercent.Should().Be(250);
        (99 * 250 / 100).Should().Be(247);
        e.MagicEvasion.Should().Be(1238);
        e.HitRate.Should().Be(0.05m);
        e.ExpectedPerHitMain.Should().Be(37219m / 1600m);
        e.ExpectedPerHitMain.Should().Be(23.261875m);

        long[] damages = [123, 61, 30, 15];
        for (int k = 0; k < 4; k++)
            EnspellCalculator.ScenarioDamage(247, k + 1, 50, 0, 0, false, 0).Should().Be(damages[k]);
        Span<(int Shift, decimal P)> states = stackalloc (int, decimal)[4];
        WeaponSkills.WeaponSkillCalculator.ResistStates(50, 0.05m, states).Should().Be(4);
        states[0].P.Should().Be(1m / 20);
        states[1].P.Should().Be(19m / 400);
        states[2].P.Should().Be(361m / 8000);
        states[3].P.Should().Be(6859m / 8000);
    }

    // ---------------------------------------------------------------- Example 5

    [Theory]
    [InlineData(0, 5)]
    [InlineData(150, 21)]
    [InlineData(179, 24)]
    [InlineData(180, 25)]
    [InlineData(181, 25)]
    [InlineData(188, 26)]
    [InlineData(500, 65)]
    [InlineData(650, 83)]
    public void Example5_BaseDamage(int skill, int expected) => EnspellSetup.BaseDamage(skill).Should().Be(expected);

    [Fact]
    public void Example5_TierI_UsesCastSkill_WhenGiven()
    {
        var gear = new GearSet(Game);
        var c = new EnspellConditions { CastEnhancingSkill = 650 };
        EnspellSetup.From(RdmStats(), gear, RdmBuild, EnspellId.Enfire, c).Base.Should().Be(83);
        // Tier II ignores the cast skill and uses the current one.
        EnspellSetup.From(RdmStats(), gear, RdmBuild, EnspellId.EnfireII, c with { Counter = 0 }).Base.Should().Be(65);
    }

    public static TheoryData<string> Spec06Examples => new() { "A", "B1", "B2", "C", "D1", "D2", "E1" };

    private static (MeleeInputs, EnemyStats) Spec06(string name) => name switch
    {
        "A" => (MeleeRoundTests.AInputs(), MeleeRoundTests.E1),
        "B1" => (MeleeRoundTests.B1Inputs(), MeleeRoundTests.E2),
        "B2" => (MeleeRoundTests.B2Inputs(), MeleeRoundTests.E2),
        "C" => (MeleeRoundTests.CInputs(), MeleeRoundTests.E3),
        "D1" => (MeleeRoundTests.DInputs(true), MeleeRoundTests.E4),
        "D2" => (MeleeRoundTests.DInputs(false), MeleeRoundTests.E4),
        _ => (MeleeRoundTests.B1Inputs() with { HasteTotal = 68.75 }, MeleeRoundTests.E2),
    };

    private static void SameMelee(MeleeRoundResult a, MeleeRoundResult b, bool sameDamage)
    {
        a.SecondsPerRound.Should().Be(b.SecondsPerRound);
        a.TpPerHit.Should().Be(b.TpPerHit);
        a.Main.Should().Be(b.Main);
        a.OffHand.Should().Be(b.OffHand);
        a.Kick.Should().Be(b.Kick);
        a.Zanshin.Should().Be(b.Zanshin);
        a.Daken.Should().Be(b.Daken);
        a.MainSwingDistribution.Should().Equal(b.MainSwingDistribution);
        a.OffHandSwingDistribution.Should().Equal(b.OffHandSwingDistribution);
        a.ExpectedSwings.Should().Be(b.ExpectedSwings);
        a.ExpectedHits.Should().Be(b.ExpectedHits);
        a.TpPerRound.Should().Be(b.TpPerRound);
        a.TpPerSecond.Should().Be(b.TpPerSecond);
        a.RoundsToTarget.Should().Be(b.RoundsToTarget);
        a.RoundsToTargetWhole.Should().Be(b.RoundsToTargetWhole);
        a.SecondsToTarget.Should().Be(b.SecondsToTarget);
        if (sameDamage)
        {
            a.DamagePerRound.Should().Be(b.DamagePerRound);
            a.DamagePerSecond.Should().Be(b.DamagePerSecond);
        }
    }

    [Theory]
    [MemberData(nameof(Spec06Examples))]
    public void Example5_NoEnspell_Spec06ExamplesUnchanged(string example)
    {
        var (x, enemy) = Spec06(example);
        var baseline = MeleeRoundCalculator.Compute(x, enemy, MeleeOptions.Default);
        var none = Run(x, enemy, null);
        SameMelee(none, baseline, sameDamage: true);
        none.EnspellDamagePerRound.Should().Be(0);
        none.Enspell.Should().BeNull();
        baseline.Enspell.Should().BeNull();
        baseline.EnspellDamagePerRound.Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(Spec06Examples))]
    public void WithEnspell_MeleeAndTpUnchanged_DamageAddsTheEnspell(string example)
    {
        var (x, enemy) = Spec06(example);
        var baseline = MeleeRoundCalculator.Compute(x, enemy, MeleeOptions.Default);
        var stats = Stats((Stat.EnhancingMagicSkill, 300), (Stat.MagicAccuracy, 200));
        var build = CharacterBuild.Capped(x.MainJob, x.MainJob == Job.Rdm ? Job.Nin : Job.Rdm);
        var setup = EnspellSetup.From(stats, new GearSet(Game), build, EnspellId.Enthunder, EnspellConditions.None);
        var r = Run(x, enemy, setup);
        SameMelee(r, baseline, sameDamage: false);
        r.EnspellDamagePerRound.Should().BeGreaterThan(0);
        r.DamagePerRound.Should().Be(baseline.DamagePerRound + r.EnspellDamagePerRound);
        r.DamagePerSecond.Should().Be(r.DamagePerRound / r.SecondsPerRound);
    }

    [Theory]
    [InlineData(EnspellId.Endark)]
    [InlineData(EnspellId.EndarkII)]
    [InlineData(EnspellId.Enlight)]
    [InlineData(EnspellId.EnlightII)]
    public void Example5_DecayingEnspells_AreUnsupported(EnspellId spell)
    {
        var setup = EnspellSetup.From(RdmStats(), Example1Gear(), RdmBuild, spell, Firesday);
        var baseline = MeleeRoundCalculator.Compute(Example1Seam(), Foe(), MeleeOptions.Default);
        var r = Run(Example1Seam(), Foe(), setup);
        r.Enspell!.Status.Should().Be(EnspellStatus.Unsupported);
        r.Enspell.Reason.Should().Be("DecayingEnspell");
        r.Enspell.DamagePerRound.Should().Be(0);
        r.EnspellDamagePerRound.Should().Be(0);
        SameMelee(r, baseline, sameDamage: true);
    }

    [Fact]
    public void Example5_ComposureWithWarMain_Throws()
    {
        var build = CharacterBuild.Capped(Job.War, Job.Rdm);
        var act = () => EnspellSetup.From(RdmStats(), new GearSet(Game), build, EnspellId.Enfire, new EnspellConditions { Composure = true });
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Example5_NinRdm_DakenCarriesNoEnspell_NoEnhancingTermInMagicAccuracy()
    {
        var stats = Stats((Stat.EnhancingMagicSkill, 300), (Stat.MagicAccuracy, 100), (Stat.MagicAccuracySkill, 200),
            (Stat.DelayOffHand, 227), (Stat.DualWield, 70));
        var build = CharacterBuild.Capped(Job.Nin, Job.Rdm);
        var setup = EnspellSetup.From(stats, new GearSet(Game), build, EnspellId.Enfire, EnspellConditions.None);
        var r = Run(MeleeRoundTests.B2Inputs(), MeleeRoundTests.E2, setup);
        var e = r.Enspell!;

        r.Daken.Should().NotBeNull();
        r.Daken!.ExpectedHits.Should().BeGreaterThan(0);
        e.MagicAccuracy.Should().Be(300);             // 100 + 200, no Enhancing skill (not RDM main)
        e.Base.Should().Be(40);                       // fl((300 − 180) / 8) + 25
        e.MainFlat.Should().Be(40);                   // no gifts (not RDM main)
        e.ExpectedPerHitSub.Should().Be(e.ExpectedPerHitMain);
        Rel(e.ExpectedProcsPerRound, r.Main.ExpectedHits + r.OffHand!.ExpectedHits);
        Rel(e.DamagePerRound, (r.Main.ExpectedHits + r.OffHand.ExpectedHits) * (double)e.ExpectedPerHitMain);
    }

    // ---------------------------------------------------------------- §3.4 hit kinds

    [Fact]
    public void TierI_KicksAndSecondFist_UseTheMainValues()
    {
        var stats = Stats((Stat.EnhancingMagicSkill, 400), (Stat.MagicAccuracy, 400));
        var setup = EnspellSetup.From(stats, new GearSet(Game), CharacterBuild.Capped(Job.Mnk, Job.Rdm), EnspellId.Enaero, EnspellConditions.None);
        var r = Run(MeleeRoundTests.CInputs(), MeleeRoundTests.E3, setup);
        var e = r.Enspell!;
        r.Kick.Should().NotBeNull();
        e.ExpectedPerHitSub.Should().BeNull();
        double hits = r.Main.ExpectedHits + r.OffHand!.ExpectedHits + r.Kick!.ExpectedHits;
        Rel(e.ExpectedProcsPerRound, hits);
        Rel(e.DamagePerRound, hits * (double)e.ExpectedPerHitMain);
    }

    [Fact]
    public void TierI_Zanshin_CarriesTheEnspell()
    {
        var stats = Stats((Stat.EnhancingMagicSkill, 400), (Stat.MagicAccuracy, 400));
        var setup = EnspellSetup.From(stats, new GearSet(Game), CharacterBuild.Capped(Job.Sam, Job.Rdm), EnspellId.Enstone, EnspellConditions.None);
        var r = Run(MeleeRoundTests.DInputs(true), MeleeRoundTests.E4, setup);
        var e = r.Enspell!;
        double hits = r.Main.ExpectedHits + r.Zanshin!.ExpectedHits;
        Rel(e.ExpectedProcsPerRound, hits);
        Rel(e.DamagePerRound, hits * (double)e.ExpectedPerHitMain);
    }

    [Fact]
    public void TierII_HandToHand_FirstMainSwingOnly()
    {
        var stats = Stats((Stat.EnhancingMagicSkill, 400), (Stat.MagicAccuracy, 400));
        var setup = EnspellSetup.From(stats, new GearSet(Game), CharacterBuild.Capped(Job.Mnk, Job.Rdm), EnspellId.EnaeroII, EnspellConditions.None);
        var r = Run(MeleeRoundTests.CInputs(), MeleeRoundTests.E3, setup);
        var e = r.Enspell!;
        Rel(e.ExpectedProcsPerRound, r.Main.HitRate / 100.0);
        Rel(e.DamagePerRound, r.Main.HitRate / 100.0 * (double)e.ExpectedPerHitMain);
    }

    [Fact]
    public void FromPlayerStats_PublicPath_AddsTheEnspell()
    {
        var gear = Example2Gear();
        var build = RdmBuild;
        var player = StatCalculator.Compute(build, gear, BuffSelection.None);
        var setup = EnspellSetup.From(player, gear, build, EnspellId.Enfire, Firesday);
        var enemy = Foe();
        var loadout = MeleeLoadout.From(build, gear);
        var baseline = MeleeRoundCalculator.Compute(player, enemy, loadout, BuffEffects.None);
        var r = MeleeRoundCalculator.Compute(player, enemy, loadout, BuffEffects.None, new MeleeOptions { Enspell = setup });
        r.Enspell!.Status.Should().Be(EnspellStatus.Ok);
        r.EnspellDamagePerRound.Should().BeGreaterThan(0);
        r.DamagePerRound.Should().Be(baseline.DamagePerRound + r.EnspellDamagePerRound);
        r.TpPerRound.Should().Be(baseline.TpPerRound);
    }

    [Fact]
    public void InvalidConditions_Throw()
    {
        var gear = new GearSet(Game);
        foreach (var c in new[]
                 {
                     new EnspellConditions { EnspellMerits = -1 }, new EnspellConditions { Counter = -1 },
                     new EnspellConditions { ResistanceRankPercent = 99 }, new EnspellConditions { ExtraPotencyPercent = 1001 },
                 })
        {
            var act = () => EnspellSetup.From(RdmStats(), gear, RdmBuild, EnspellId.Enfire, c);
            act.Should().Throw<ArgumentOutOfRangeException>();
        }
    }
}
