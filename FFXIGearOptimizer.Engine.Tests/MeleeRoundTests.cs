using System.Text.Json;
using AwesomeAssertions;
using FFXIGearOptimizer.Engine.Buffs;
using FFXIGearOptimizer.Engine.Enemies;
using FFXIGearOptimizer.Engine.Melee;
using FFXIGearOptimizer.Engine.WeaponSkills;

namespace FFXIGearOptimizer.Engine.Tests;

/// <summary>Spec 06 (melee auto-attack round and TP gain): §5 worked examples, §6.5 tests, errata R1 / spec 01 E11, edges.</summary>
public class MeleeRoundTests
{
    private static GameData Game => TestData.Game;

    // ---------------------------------------------------------------- helpers

    /// <summary>Relative tolerance 1e-9 (§5).</summary>
    private static void Rel(double actual, double expected, string because = "")
    {
        double tol = 1e-9 * Math.Max(1, Math.Abs(expected));
        actual.Should().BeApproximately(expected, tol, because);
    }

    /// <summary>A "…" value: the digits the spec prints must agree with the exact value.</summary>
    private static void Printed(double actual, double printed, int decimals, string because = "") =>
        Math.Abs(actual - printed).Should().BeLessThan(Math.Pow(10, -decimals), because);

    private static EnemyStats Enemy(string name, int defense, int evasion, int vit, int agi) =>
        EnemyCalculator.Apply(new Enemy(name, 135, defense, evasion, vit, agi, 0, 0, 0, 0, 0, 0), DebuffSelection.None);

    internal static EnemyStats E1 => Enemy("E1", 1200, 1000, 280, 250);
    internal static EnemyStats E2 => Enemy("E2", 1100, 1150, 260, 300);
    internal static EnemyStats E3 => Enemy("E3", 1300, 1200, 290, 280);
    internal static EnemyStats E4 => Enemy("E4", 1250, 1300, 280, 270);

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

    // Spec 01 example (d) and (e) gear sets.
    private static GearSet WarGreatAxeSet() => Gear(
        (GearSlot.Main, "Chango R15"), (GearSlot.Sub, "Utu Grip"), (GearSlot.Ammo, "Knobkierrie"),
        (GearSlot.Head, "Sakpata's Helm"), (GearSlot.Body, "Sakpata's Breastplate"),
        (GearSlot.Ear1, "Moonshade Earring"), (GearSlot.Ear2, "Thrud Earring"),
        (GearSlot.Ring1, "Niqmaddu Ring"), (GearSlot.Ring2, "Regal Ring"), (GearSlot.Waist, "Sailfi Belt +1"));

    private static GearSet NinDualWieldSet() => Gear(
        (GearSlot.Main, "Heishi Shorinken R15"), (GearSlot.Sub, "Kunimitsu R30"),
        (GearSlot.Head, "Ryuo Somen +1 (Path A)"), (GearSlot.Body, "Hachiya Chainmail +3"), (GearSlot.Hands, "Malignance Gloves"),
        (GearSlot.Legs, "Hachiya Hakama +3"), (GearSlot.Feet, "Malignance Boots"),
        (GearSlot.Ear1, "Eabani Earring"), (GearSlot.Ear2, "Hattori Earring +1"), (GearSlot.Waist, "Reiki Yotai"));

    private static MeleeRoundResult RunPlayer(Job main, Job sub, GearSet gear, EnemyStats enemy, BuffEffects? buffs = null,
        MeleeOptions? options = null)
    {
        var build = CharacterBuild.Capped(main, sub);
        var player = StatCalculator.Compute(build, gear, BuffSelection.None);
        return MeleeRoundCalculator.Compute(player, enemy, MeleeLoadout.From(build, gear), buffs ?? BuffEffects.None, options);
    }

    private static MeleeRoundResult Run(MeleeInputs x, EnemyStats enemy, MeleeOptions? options = null) =>
        MeleeRoundCalculator.Compute(x, enemy, options ?? MeleeOptions.Default);

    private static double[] Oa(params (int K, double Pct)[] entries)
    {
        var oa = new double[9];
        foreach (var (k, pct) in entries) oa[k] = pct;
        return oa;
    }

    /// <summary>Example A seam inputs (spec 01 (d) as listed in §5 A).</summary>
    internal static MeleeInputs AInputs() => new()
    {
        WeaponClass = MeleeWeaponClass.TwoHanded, MainDamage = 352, MainDelay = 480, MainJob = Job.War,
        Str = 279, Dex = 235, Accuracy = 1039, Attack = 1581, HasteTotal = 15, StoreTP = 30,
        DoubleAttack = 46, TripleAttack = 2, QuadAttack = 3, CritRate = 20, CritDamage = 18, Pdl = 13, DamageLimitTrait = 51,
        Zanshin = 35, // erratum R2
    };

    /// <summary>Example B1 seam inputs (spec 01 (e) as listed in §5 B1).</summary>
    internal static MeleeInputs B1Inputs() => new()
    {
        WeaponClass = MeleeWeaponClass.OneHanded, DualWielding = true, MainJob = Job.Nin,
        MainDamage = 166, MainDelay = 227, SubDamage = 163, SubDelay = 227,
        Str = 318, Dex = 347, Agi = 346, Accuracy = 1378, AccuracyOffHand = 1359, Attack = 1251, AttackOffHand = 1071,
        HasteTotal = 25, DualWield = 70, StoreTP = 57, DoubleAttack = 12, CritRate = 18, CritRateOffHand = 18,
        CritDamage = 0, Pdl = 14, DamageLimitTrait = 26, Daken = 59,
    };

    /// <summary>Example B2: B1 plus Happo Shuriken +1.</summary>
    internal static MeleeInputs B2Inputs() => B1Inputs() with
    {
        HasShuriken = true, ShurikenDamage = 99, ShurikenDelay = 188,
        Accuracy = 1384, AccuracyOffHand = 1365, Attack = 1257, AttackOffHand = 1077, RangedAccuracy = 1006, RangedAttack = 907,
    };

    /// <summary>Example C seam inputs.</summary>
    internal static MeleeInputs CInputs() => new()
    {
        WeaponClass = MeleeWeaponClass.HandToHand, Fists = 2, MainDamage = 221, MainDelay = 138, MainJob = Job.Mnk,
        MartialArts = 218, KickAttacks = 59, KickAttacksDamage = 120, MainHandSkill = 759, HandToHandSkill = 490,
        Str = 300, Dex = 290, Accuracy = 1300, Attack = 1450, HasteTotal = 25 + 307.0 / 1024 * 100,
        StoreTP = 40, DoubleAttack = 10, TripleAttack = 5, QuadAttack = 2, CritRate = 15, CritDamage = 0, Pdl = 10, DamageLimitTrait = 77,
    };

    /// <summary>Example D seam inputs (D1 with Hasso; D2 without).</summary>
    internal static MeleeInputs DInputs(bool hasso) => new()
    {
        WeaponClass = MeleeWeaponClass.GreatKatana, MainDamage = 330, MainDelay = 450, MainJob = Job.Sam, HassoActive = hasso,
        Str = 290, Dex = 260, Accuracy = 1250, Attack = 1500, StoreTP = 70, DoubleAttack = 15, TripleAttack = 3, QuadAttack = 0,
        Zanshin = 81, CritRate = 15, CritDamage = 0, Pdl = 10, DamageLimitTrait = 51,
        HasteTotal = hasso ? 25 + 102.0 / 1024 * 100 : 25,
    };

    // Melee limits (§4.3), used to build the exact value of "…" entries.
    private static double Spike(double w) => Math.Min(0.333, Math.Max(0, (0.5 - Math.Abs(w - 1)) * 1.2));

    // ---------------------------------------------------------------- Example A

    private static void AssertExampleA(MeleeRoundResult r)
    {
        r.WeaponClass.Should().Be(MeleeWeaponClass.TwoHanded);
        r.DualWielding.Should().BeFalse();
        r.Fists.Should().Be(0);
        Rel(r.BaseDelay, 480);
        Rel(r.RoundDelayRaw, 408);
        Rel(r.RoundDelay, 408);
        r.AtDelayCap.Should().BeFalse();
        Rel(r.DelayReduction, 0.15);
        Rel(r.SecondsPerRound, 6.8);
        Rel(r.TpDelay, 480);
        r.TpPerHit.Should().Be(174);

        var m = r.Main;
        m.HitRate.Should().Be(94);
        Rel(m.CritRate, 0.20);
        m.WeaponRank.Should().Be(39);
        Rel(m.FStr, 1.75);
        m.BaseDamage.Should().Be(353);
        Rel(m.PdifCap, 4.4626171875);
        Rel(m.CritPdifCap, 5.5926171875);
        Rel(m.Ratio, 1.3175);
        Rel(m.PdifNonCrit, 1.2526046875);
        Rel(m.PdifCrit, 2.308349609375);
        Rel(m.DamagePerHit, 559.6905418330078125);

        r.MainSwingDistribution.Should().HaveCount(9);
        Rel(r.MainSwingDistribution[0], 0);
        Rel(r.MainSwingDistribution[4], 0.03);
        Rel(r.MainSwingDistribution[3], 0.0194);
        Rel(r.MainSwingDistribution[2], 0.437276);
        Rel(r.MainSwingDistribution[1], 0.513324);
        Rel(m.ExpectedSwings, 1.566076);
        Rel(m.ExpectedHits, 1.47211144);
        Rel(m.DamagePerRound, 823.926849492169370390625);

        // Erratum R2: Zanshin 35 (SAM sub trait tier III), no Hasso (WAR main).
        var z = r.Zanshin!;
        Rel(z.ExpectedSwings, 0.010779804);
        z.HitRate.Should().Be(95);
        Rel(z.ExpectedHits, 0.0102408138);
        Rel(z.DamagePerHit, 559.6905418330078125);
        z.TpPerHit.Should().Be(174);
        Rel(z.DamagePerRound, 5.7316866245329437017578125);
        Rel(z.TpPerRound, 1.7819016012);

        Rel(r.ExpectedSwings, 1.576855804);
        Rel(r.ExpectedHits, 1.4823522538);
        Rel(r.DamagePerRound, 829.6585361167023140923828125);
        Rel(r.TpPerRound, 257.9292921612);
        Rel(r.RoundsToTarget, 1000 / 257.9292921612);
        Printed(r.RoundsToTarget, 3.877031536902844, 14);
        r.RoundsToTargetWhole.Should().Be(4);
        Rel(r.SecondsToTarget, 1000 / 257.9292921612 * 6.8);
        Printed(r.SecondsToTarget, 26.363814450939341, 12);
        Rel(r.DamagePerSecond, 122.00860825245622266064453125);
        Rel(r.TpPerSecond, 37.930778259);

        r.OffHand.Should().BeNull();
        r.Kick.Should().BeNull();
        r.Daken.Should().BeNull();
        r.OffHandSwingDistribution.Should().BeEmpty();
    }

    [Fact]
    public void ExampleA_WarSam_GreatAxe_FromPlayerStats()
    {
        var build = CharacterBuild.Capped(Job.War, Job.Sam);
        var gear = WarGreatAxeSet();
        var player = StatCalculator.Compute(build, gear, BuffSelection.None);
        player[Stat.Zanshin].Should().Be(35); // erratum R2
        var x = MeleeInputs.From(player, MeleeLoadout.From(build, gear), BuffEffects.None);
        x.Should().BeEquivalentTo(AInputs() with { MainHandSkill = x.MainHandSkill, HandToHandSkill = x.HandToHandSkill,
            Agi = x.Agi, AccuracyOffHand = x.AccuracyOffHand, AttackOffHand = x.AttackOffHand, RangedAccuracy = x.RangedAccuracy,
            RangedAttack = x.RangedAttack, CritRateOffHand = x.CritRateOffHand });
        AssertExampleA(RunPlayer(Job.War, Job.Sam, gear, E1));
    }

    [Fact]
    public void ExampleA_WarSam_GreatAxe_FromSeam()
    {
        AssertExampleA(Run(AInputs(), E1));
    }

    [Fact]
    public void ExampleA_PlayerStatsPath_EqualsSeamPath()
    {
        var build = CharacterBuild.Capped(Job.War, Job.Sam);
        var gear = WarGreatAxeSet();
        var player = StatCalculator.Compute(build, gear, BuffSelection.None);
        var loadout = MeleeLoadout.From(build, gear);
        var viaPlayer = MeleeRoundCalculator.Compute(player, E1, loadout, BuffEffects.None);
        var viaSeam = MeleeRoundCalculator.Compute(MeleeInputs.From(player, loadout, BuffEffects.None), E1, MeleeOptions.Default);
        viaPlayer.DamagePerRound.Should().Be(viaSeam.DamagePerRound);
        viaPlayer.TpPerRound.Should().Be(viaSeam.TpPerRound);
        viaPlayer.Main.Should().BeEquivalentTo(viaSeam.Main);
    }

    // ---------------------------------------------------------------- Example B

    private static void AssertB1Melee(MeleeRoundResult r)
    {
        r.WeaponClass.Should().Be(MeleeWeaponClass.OneHanded);
        r.DualWielding.Should().BeTrue();
        Rel(r.BaseDelay, 454);
        Rel(r.ReducedDelay, 136.2);
        Rel(r.RoundDelayRaw, 102.15);
        Rel(r.RoundDelay, 102.15);
        Rel(r.SecondsPerRound, 1.7025);
        Rel(r.DelayReduction, 0.775);
        Rel(r.TpDelay, 68.1);
        r.TpPerHit.Should().Be(64);

        var m = r.Main;
        var o = r.OffHand!;
        m.HitRate.Should().Be(99);
        o.HitRate.Should().Be(95);
        Rel(m.CritRate, 0.30);
        Rel(o.CritRate, 0.30);
        Rel(m.PdifCap, 3.82078125); Rel(m.CritPdifCap, 4.96078125);
        Rel(o.PdifCap, 3.82078125); Rel(o.CritPdifCap, 4.96078125);
        m.WeaponRank.Should().Be(18); Rel(m.FStr, 15.5); m.BaseDamage.Should().Be(181);
        o.WeaponRank.Should().Be(18); Rel(o.FStr, 15.5); o.BaseDamage.Should().Be(178);
        o.TpPerHit.Should().Be(64);

        Rel(m.ExpectedSwings, 1.12);
        Rel(o.ExpectedSwings, 1.12);
        Rel(r.MainSwingDistribution[2], 0.12); Rel(r.MainSwingDistribution[1], 0.88);
        Rel(r.OffHandSwingDistribution[2], 0.12); Rel(r.OffHandSwingDistribution[1], 0.88);
        Rel(m.ExpectedHits, 1.1088);
        Rel(o.ExpectedHits, 1.064);
    }

    private static void AssertB1Totals(MeleeRoundResult r)
    {
        var m = r.Main;
        var o = r.OffHand!;
        Rel(m.Ratio, 1251.0 / 1100);
        Rel(m.PdifNonCrit, 1.1020041015625);
        Rel(m.PdifCrit, 2.11474609375);
        Rel(m.DamagePerHit, 260.81599837255859375);
        Rel(o.Ratio, 1071.0 / 1100);
        Rel(o.PdifNonCrit, 0.9847580078125);
        Rel(o.PdifCrit, 1.93896484375);
        Rel(o.DamagePerHit, 231.8976096904296875);

        Rel(r.DamagePerRound, 535.9318357061109392);
        Rel(r.TpPerRound, 139.0592);
        Rel(r.RoundsToTarget, 1000 / 139.0592);
        Printed(r.RoundsToTarget, 7.191181885125, 12);
        r.RoundsToTargetWhole.Should().Be(8);
        Rel(r.SecondsToTarget, 1000 / 139.0592 * 1.7025);
        Printed(r.SecondsToTarget, 12.242987159425, 12);
        Rel(r.DamagePerSecond, 535.9318357061109392 / 1.7025);
        Printed(r.DamagePerSecond, 314.791092925762, 12);
        r.Daken.Should().BeNull(); // Ammo empty
        r.Zanshin.Should().BeNull();
        r.Kick.Should().BeNull();
    }

    [Fact]
    public void ExampleB1_NinWar_DualWield_FromPlayerStats()
    {
        var r = RunPlayer(Job.Nin, Job.War, NinDualWieldSet(), E2);
        AssertB1Melee(r);
        AssertB1Totals(r);
    }

    [Fact]
    public void ExampleB1_NinWar_DualWield_FromSeam()
    {
        var r = Run(B1Inputs(), E2);
        AssertB1Melee(r);
        AssertB1Totals(r);
    }

    [Fact]
    public void ExampleB2_Daken_HappoShurikenPlus1()
    {
        var r = Run(B2Inputs(), E2);
        AssertB1Melee(r);

        Rel(r.Main.Ratio, 1257.0 / 1100);
        Rel(r.Main.PdifNonCrit, 1.1059123046875);
        Rel(r.Main.PdifCrit, 2.12060546875);
        Rel(r.Main.DamagePerHit, 261.64966510595703125);
        Rel(r.OffHand!.Ratio, 1077.0 / 1100);
        Rel(r.OffHand.PdifNonCrit, 0.9886662109375);
        Rel(r.OffHand.PdifCrit, 1.94482421875);
        Rel(r.OffHand.DamagePerHit, 232.7174587431640625);

        var d = r.Daken!;
        Rel(d.ExpectedSwings, 0.59);
        d.HitRate.Should().Be(53);
        d.WeaponRank.Should().Be(11);
        Rel(d.FStr, 31);
        d.BaseDamage.Should().Be(130);
        double ratio = 907.0 / 1100;
        Rel(d.Ratio, ratio);
        double er = (ratio + ratio * 10 / 9) / 2;
        Rel(d.PdifNonCrit, er);
        Printed(d.PdifNonCrit, 0.870353535353, 12);
        Rel(d.PdifCrit, 1.25 * er);
        Rel(d.PdifCap, 3.82078125);
        Rel(d.CritPdifCap, 3.82078125 * 1.25);
        Rel(d.CritRate, 0.22);
        double dph = 130 * er * (1 + 0.25 * 0.22);
        Rel(d.DamagePerHit, dph);
        Printed(d.DamagePerHit, 119.368987373737, 12);
        d.TpPerHit.Should().Be(97);
        Rel(d.ExpectedHits, 0.3127);
        Rel(d.DamagePerRound, 0.3127 * dph);
        Printed(d.DamagePerRound, 37.326682351767, 12);
        Rel(d.TpPerRound, 30.3319);

        double dpr = 290.1171486694851216 + 247.611376102726496 + 0.3127 * dph;
        Rel(r.DamagePerRound, dpr);
        Printed(r.DamagePerRound, 575.05520712397, 11);
        Rel(r.TpPerRound, 169.3911);
        Rel(r.RoundsToTarget, 1000 / 169.3911);
        Printed(r.RoundsToTarget, 5.903497881529, 12);
        r.RoundsToTargetWhole.Should().Be(6);
        Rel(r.SecondsToTarget, 1000 / 169.3911 * 1.7025);
        Printed(r.SecondsToTarget, 10.050705143304, 12);
    }

    // ---------------------------------------------------------------- Example C

    [Fact]
    public void ExampleC_MnkWar_HandToHand_MartialArtsAndKicks()
    {
        var r = Run(CInputs(), E3);

        r.WeaponClass.Should().Be(MeleeWeaponClass.HandToHand);
        r.Fists.Should().Be(2);
        Rel(r.BaseDelay, 618);
        Rel(r.ReducedDelay, 400);
        Rel(r.RoundDelayRaw, 180.078125);
        Rel(r.RoundDelay, 180.078125);
        Rel(r.SecondsPerRound, 180.078125 / 60);
        Printed(r.SecondsPerRound, 3.001302083333, 12);
        Rel(r.DelayReduction, 1 - 180.078125 / 618);
        Printed(r.DelayReduction, 0.708611448220, 12);
        Rel(r.TpDelay, 200);
        r.TpPerHit.Should().Be(91);

        double w = 1450.0 / 1300;
        double enc = Spike(w) + (1 - Spike(w)) * ((w * 1176 / 1024 - 448.0 / 1024) + (w + 0.3)) / 2;
        double wc = w + 1;
        double ec = ((wc * 1176 / 1024 - 755.0 / 1024) + (wc + 0.375)) / 2;
        Printed(enc, 1.086321183894, 12);
        Printed(ec, 2.091233473557, 12);

        var f = r.Main;
        var f2 = r.OffHand!;
        foreach (var fist in new[] { f, f2 })
        {
            fist.HitRate.Should().Be(99);
            Rel(fist.CritRate, 0.16);
            Rel(fist.WeaponDamage, 307);
            fist.WeaponRank.Should().Be(24);
            Rel(fist.FStr, 4);
            fist.BaseDamage.Should().Be(311);
            Rel(fist.PdifCap, 4.180859375);
            Rel(fist.CritPdifCap, 5.280859375);
            Rel(fist.Ratio, w);
            Rel(fist.PdifNonCrit, enc);
            Rel(fist.PdifCrit, ec);
            Rel(fist.DamagePerHit, 311 * 1.025 * (0.84 * enc + 0.16 * ec));
            Printed(fist.DamagePerHit, 397.546581817878, 12);
            Rel(fist.ExpectedSwings, 1.2511);
            Rel(fist.ExpectedHits, 1.238589);
            fist.TpPerHit.Should().Be(91);
        }
        Rel(r.MainSwingDistribution[4], 0.02);
        Rel(r.MainSwingDistribution[3], 0.049);
        Rel(r.MainSwingDistribution[2], 0.0931);
        Rel(r.MainSwingDistribution[1], 0.8379);

        var k = r.Kick!;
        Rel(k.WeaponDamage, 206);
        k.WeaponRank.Should().Be(13);
        Rel(k.FStr, 4);
        k.BaseDamage.Should().Be(210);
        k.HitRate.Should().Be(99);
        Rel(k.CritRate, 0.16);
        Rel(k.DamagePerHit, 210 * 1.025 * (0.84 * enc + 0.16 * ec));
        Printed(k.DamagePerHit, 268.439814089242, 12);
        Rel(k.ExpectedSwings, 0.589764);
        Rel(k.ExpectedHits, 0.58386636);
        k.TpPerHit.Should().Be(91);

        double dpr = 2 * 1.238589 * f.DamagePerHit + 0.58386636 * k.DamagePerHit;
        Rel(r.DamagePerRound, dpr);
        Printed(r.DamagePerRound, 1141.526623585812, 11);
        Rel(r.TpPerRound, 278.55503676);
        Rel(r.RoundsToTarget, 1000 / 278.55503676);
        Printed(r.RoundsToTarget, 3.589954831301, 12);
        r.RoundsToTargetWhole.Should().Be(4);
        Printed(r.SecondsToTarget, 10.774538914258, 12);
        Printed(r.DamagePerSecond, 380.343794756574, 12);
        r.Zanshin.Should().BeNull();
        r.Daken.Should().BeNull();
    }

    // ---------------------------------------------------------------- Example D

    private static void AssertDCommon(MeleeRoundResult r)
    {
        r.WeaponClass.Should().Be(MeleeWeaponClass.GreatKatana);
        r.TpPerHit.Should().Be(215);
        var m = r.Main;
        m.HitRate.Should().Be(50);
        Rel(m.CritRate, 0.15);
        m.WeaponRank.Should().Be(36);
        Rel(m.FStr, 4);
        m.BaseDamage.Should().Be(334);
        Rel(m.PdifCap, 4.069140625);
        Rel(m.CritPdifCap, 5.169140625);
        Rel(m.Ratio, 1.2);
        Rel(m.PdifNonCrit, 1.1469484375);
        Rel(m.PdifCrit, 2.18212890625);
        Rel(m.DamagePerHit, 445.816902599609375);
        Rel(r.MainSwingDistribution[3], 0.03);
        Rel(r.MainSwingDistribution[2], 0.1455);
        Rel(r.MainSwingDistribution[1], 0.8245);
        Rel(m.ExpectedSwings, 1.2055);
        Rel(m.ExpectedHits, 0.60275);
        var z = r.Zanshin!;
        z.HitRate.Should().Be(67);
        Rel(z.DamagePerHit, 445.816902599609375);
        z.TpPerHit.Should().Be(215);
    }

    [Fact]
    public void ExampleD1_SamWar_Zanshin_WithHasso()
    {
        var r = Run(DInputs(hasso: true), E4);
        AssertDCommon(r);
        Rel(r.RoundDelay, 292.67578125);
        Rel(r.SecondsPerRound, 4.8779296875);
        Rel(r.Zanshin!.ExpectedSwings, 0.495730625);
        Rel(r.Zanshin.ExpectedHits, 0.33213951875);
        Rel(r.ExpectedHits, 0.93488951875);
        double dpr = 0.93488951875 * 445.816902599609375;
        Rel(r.DamagePerRound, dpr);
        Printed(r.DamagePerRound, 416.789549521964, 12);
        Rel(r.TpPerRound, 201.00124653125);
        Rel(r.RoundsToTarget, 1000 / 201.00124653125);
        Printed(r.RoundsToTarget, 4.975093524330, 12);
        r.RoundsToTargetWhole.Should().Be(5);
        Printed(r.SecondsToTarget, 24.268156400421, 12);
    }

    [Fact]
    public void ExampleD2_SamWar_Zanshin_WithoutHasso()
    {
        var r = Run(DInputs(hasso: false), E4);
        AssertDCommon(r);
        Rel(r.RoundDelay, 337.5);
        Rel(r.SecondsPerRound, 5.625);
        Rel(r.Zanshin!.ExpectedSwings, 0.3339225);
        Rel(r.Zanshin.ExpectedHits, 0.223728075);
        double dpr = (0.60275 + 0.223728075) * 445.816902599609375;
        Rel(r.DamagePerRound, dpr);
        Printed(r.DamagePerRound, 368.457895462987, 12);
        Rel(r.TpPerRound, 177.692786125);
        Rel(r.RoundsToTarget, 1000 / 177.692786125);
        Printed(r.RoundsToTarget, 5.627690475270, 12);
        r.RoundsToTargetWhole.Should().Be(6);
        Printed(r.SecondsToTarget, 31.655758923398, 12);
    }

    // ---------------------------------------------------------------- Example E (80% delay limit)

    [Fact]
    public void ExampleE1_DelayLimit_CappedMagicHaste()
    {
        var r = Run(B1Inputs() with { HasteTotal = 68.75 }, E2);
        Rel(r.RoundDelayRaw, 42.5625);
        Rel(r.RoundDelay, 90.8);
        r.AtDelayCap.Should().BeTrue();
        Rel(r.SecondsPerRound, 90.8 / 60);
        Rel(r.DelayReduction, 0.80);
        Rel(r.DelayReductionUncapped, 0.90625);
        r.TpPerHit.Should().Be(64);
        Rel(r.DamagePerRound, 535.9318357061109392);
        Rel(r.TpPerRound, 139.0592);
        Rel(r.RoundsToTarget, 1000 / 139.0592);
        Rel(r.SecondsToTarget, 1000 / 139.0592 * 90.8 / 60);
        Printed(r.SecondsToTarget, 10.882655252822, 12);
        Rel(r.DamagePerSecond, 535.9318357061109392 / (90.8 / 60));
        Printed(r.DamagePerSecond, 354.139979541482, 12);
    }

    [Fact]
    public void ExampleE2_DelayLimit_WithBlitzer_OnlyLowersTpPerHit()
    {
        var r = Run(B1Inputs() with { HasteTotal = 68.75, BlitzerPct = 12 }, E2);
        Rel(r.RoundDelayRaw, 37.455);
        Rel(r.RoundDelay, 90.8);
        r.AtDelayCap.Should().BeTrue();
        Rel(r.TpDelay, 59.928);
        r.TpPerHit.Should().Be(61);
        r.OffHand!.TpPerHit.Should().Be(61);
        Rel(r.TpPerRound, 132.5408);
        Rel(r.RoundsToTarget, 1000 / 132.5408);
        Printed(r.RoundsToTarget, 7.544846568000, 12);
        Rel(r.SecondsToTarget, 1000 / 132.5408 * 90.8 / 60);
        Printed(r.SecondsToTarget, 11.417867806240, 12);
    }

    // ---------------------------------------------------------------- Example F

    [Theory]
    [InlineData("158.9", 0, 57)]
    [InlineData("198", 0, 65)]
    [InlineData("280", 0, 85)]
    [InlineData("450", 0, 127)]
    [InlineData("180", 0, 61)]
    [InlineData("540", 0, 149)]
    [InlineData("630", 0, 154)]
    [InlineData("720", 0, 161)]
    [InlineData("900", 0, 173)]
    [InlineData("1000", 0, 180)]
    [InlineData("96", 0, 46)]
    [InlineData("600", 0, 152)]
    [InlineData("700", 0, 159)]
    [InlineData("800", 0, 166)]
    [InlineData("480", 30, 174)]
    [InlineData("1000", 30, 234)]
    [InlineData("450", -12, 111)]
    public void ExampleF1_TpPerHit(string delay, double storeTp, int expected)
    {
        MeleeRoundCalculator.TpPerHit(decimal.Parse(delay, System.Globalization.CultureInfo.InvariantCulture), storeTp)
            .Should().Be(expected);
    }

    [Fact]
    public void ExampleF2_MultiAttack_OccasionalAttacks_AndTheEightAttackLimit()
    {
        var x = B1Inputs() with
        {
            DoubleAttack = 10, TripleAttack = 0, QuadAttack = 0,
            MainOA = Oa((2, 15), (3, 25), (4, 25), (5, 15), (6, 10), (7, 3), (8, 2)),
            SubOA = Oa((2, 45)),
        };
        var r = Run(x, E2);
        double[] main = [0, 0.045, 0.235, 0.225, 0.225, 0.135, 0.09, 0.027, 0.018];
        for (int k = 0; k <= 8; k++) Rel(r.MainSwingDistribution[k], main[k], $"P_main({k})");
        Rel(r.OffHandSwingDistribution[1], 0.495);
        Rel(r.OffHandSwingDistribution[2], 0.505);
        Rel(r.Main.ExpectedSwings, 3.638);
        Rel(r.OffHand!.ExpectedSwings, 1.505 - 0.040725);
        Rel(r.OffHand.ExpectedSwings, 1.464275);
    }

    [Fact]
    public void ExampleF2_CatalogItems_HaveTheExampleOaTables()
    {
        var kraken = Game.Items.Find("Kraken Club", GearSlot.Main)!;
        var degen = Game.Items.Find("Demersal Degen +1", GearSlot.Sub)!;
        kraken.GetStat("OA2").Should().Be(15); kraken.GetStat("OA8").Should().Be(2);
        degen.GetStat("OA2").Should().Be(45);
    }

    [Theory]
    [InlineData(58, 18, 15.5, 0, 8)]
    [InlineData(10, 18, 4, 0, 4)]
    [InlineData(-1, 18, 1.75, 0, 1.75)]
    [InlineData(-30, 18, -4.25, 0, -1)]
    [InlineData(200, 18, 26, 0, 8)]
    [InlineData(-200, 18, -18, 0, -1)]
    public void ExampleF3_FStrClamps(int deltaStr, int rank, double atRank, int rank0, double atRank0)
    {
        ((double)WeaponSkillCalculator.FStr(deltaStr, rank)).Should().Be(atRank);
        ((double)WeaponSkillCalculator.FStr(deltaStr, rank0)).Should().Be(atRank0);
    }

    [Fact]
    public void ExampleF4_EClamp_AtTheCap()
    {
        double expected = ((3.25 * 3.25 - 3.125 * 3.125) / 2 + 3.25 * (3.875 - 3.25)) / 0.75;
        Rel(MeleeRoundCalculator.EClamp(3.125, 3.875, 3.25), expected);
        Printed(expected, 3.2395833333, 10);
        Rel(MeleeRoundCalculator.ExpectedPdif(3.5, 3.25), expected); // s(3.5) = 0
    }

    [Fact]
    public void ExampleF5_MightyStrikes_AllHitsCritical()
    {
        var r = Run(AInputs() with { AllMeleeHitsCritical = true }, E1);
        Rel(r.Main.CritRate, 1);
        Rel(r.Main.DamagePerHit, 985.5579449462890625);

        var viaBuffs = RunPlayer(Job.War, Job.Sam, WarGreatAxeSet(), E1, BuffEffects.None with { AllMeleeHitsCritical = true });
        Rel(viaBuffs.Main.DamagePerHit, 985.5579449462890625);
    }

    // ---------------------------------------------------------------- §6.5 other tests

    [Fact]
    public void Zanshin_IsNull_ForDualWield_AndHandToHand()
    {
        Run(B1Inputs() with { Zanshin = 50 }, E2).Zanshin.Should().BeNull();
        Run(CInputs() with { Zanshin = 50 }, E3).Zanshin.Should().BeNull();
        Run(CInputs() with { Zanshin = 50, MainDamage = 0, MainDelay = 0 }, E3).Zanshin.Should().BeNull(); // unarmed [M11b]
    }

    [Fact]
    public void Kick_IsNull_UnlessHandToHand()
    {
        Run(AInputs() with { KickAttacks = 50 }, E1).Kick.Should().BeNull();
        Run(B1Inputs() with { KickAttacks = 50 }, E2).Kick.Should().BeNull();
        Run(CInputs(), E3).Kick.Should().NotBeNull();
    }

    [Fact]
    public void Daken_IsNull_WithoutAShuriken()
    {
        RunPlayer(Job.Nin, Job.War, NinDualWieldSet(), E2).Daken.Should().BeNull();
        Run(B1Inputs(), E2).Daken.Should().BeNull();
    }

    [Fact]
    public void StartTpAtOrAboveTarget_NeedsNoRounds()
    {
        foreach (var start in new[] { 1000.0, 1500.0 })
        {
            var r = Run(AInputs(), E1, new MeleeOptions { StartTP = start });
            r.RoundsToTarget.Should().Be(0);
            r.RoundsToTargetWhole.Should().Be(0);
            r.SecondsToTarget.Should().Be(0);
        }
    }

    [Fact]
    public void NoTpGained_RoundsToTargetIsInfinite()
    {
        // Store TP −100 makes every hit worth 0 TP.
        var r = Run(AInputs() with { StoreTP = -100 }, E1);
        r.TpPerHit.Should().Be(0);
        r.RoundsToTarget.Should().Be(double.PositiveInfinity);
        r.RoundsToTargetWhole.Should().Be(int.MaxValue);
        r.SecondsToTarget.Should().Be(double.PositiveInfinity);
    }

    [Fact]
    public void Invalid_DefenseZero()
    {
        var zero = new EnemyStats(E1.Base, 0, 1000, 0, 0, 0m, 0, 0, 0);
        var act = () => Run(AInputs(), zero);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(0, 0, 60)]
    [InlineData(3001, 0, 60)]
    [InlineData(1000, -1, 60)]
    [InlineData(1000, 0, 0)]
    public void Invalid_Options(double target, double start, double delayPerSecond)
    {
        var options = new MeleeOptions { TargetTP = target, StartTP = start, DelayPerSecond = delayPerSecond };
        var act = () => Run(AInputs(), E1, options);
        act.Should().Throw<ArgumentOutOfRangeException>();
        var actPublic = () => RunPlayer(Job.War, Job.Sam, WarGreatAxeSet(), E1, options: options);
        actPublic.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Valid_TargetTpAtTheLimit()
    {
        var r = Run(AInputs(), E1, new MeleeOptions { TargetTP = 3000 });
        Rel(r.RoundsToTarget, 3000 / 257.9292921612);
    }

    private static Item MakeItem(ItemFamily family, string json)
    {
        using var doc = JsonDocument.Parse(json);
        var raw = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var p in doc.RootElement.EnumerateObject()) raw[p.Name] = p.Value.Clone();
        return new Item("test.json", 0, family, raw);
    }

    [Fact]
    public void Invalid_OccasionalAttacksOver100()
    {
        var club = MakeItem(ItemFamily.Weapon,
            """{ "Name": "Test Club", "Skill Type": "Club", "DMG": 100, "Delay": 264, "OA2": 60, "OA3": 50 }""");
        var gear = new GearSet(Game) { [GearSlot.Main] = club };
        var act = () => RunPlayer(Job.War, Job.Sam, gear, E1);
        act.Should().Throw<ArgumentException>();
        var seam = () => Run(AInputs() with { MainOA = Oa((2, 60), (3, 50)) }, E1);
        seam.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Invalid_MainWithArcherySkillType()
    {
        var bow = MakeItem(ItemFamily.Weapon, """{ "Name": "Test Bow", "Skill Type": "Archery", "DMG": 100, "Delay": 300 }""");
        var player = StatCalculator.Compute(CharacterBuild.Capped(Job.War, Job.Sam), new GearSet(Game), BuffSelection.None);
        var act = () => MeleeRoundCalculator.Compute(player, E1, new MeleeLoadout(Job.War, bow, null, null), BuffEffects.None);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Invalid_NullArguments()
    {
        var build = CharacterBuild.Capped(Job.War, Job.Sam);
        var gear = WarGreatAxeSet();
        var player = StatCalculator.Compute(build, gear, BuffSelection.None);
        var loadout = MeleeLoadout.From(build, gear);
        ((Action)(() => MeleeRoundCalculator.Compute(null!, E1, loadout, BuffEffects.None))).Should().Throw<ArgumentNullException>();
        ((Action)(() => MeleeRoundCalculator.Compute(player, null!, loadout, BuffEffects.None))).Should().Throw<ArgumentNullException>();
        ((Action)(() => MeleeRoundCalculator.Compute(player, E1, null!, BuffEffects.None))).Should().Throw<ArgumentNullException>();
        ((Action)(() => MeleeRoundCalculator.Compute(player, E1, loadout, null!))).Should().Throw<ArgumentNullException>();
        ((Action)(() => MeleeLoadout.From(null!, gear))).Should().Throw<ArgumentNullException>();
        ((Action)(() => MeleeLoadout.From(build, null!))).Should().Throw<ArgumentNullException>();
        // null options → Default
        MeleeRoundCalculator.Compute(player, E1, loadout, BuffEffects.None, null)
            .Should().BeEquivalentTo(MeleeRoundCalculator.Compute(player, E1, loadout, BuffEffects.None, MeleeOptions.Default));
    }

    // ---------------------------------------------------------------- R1 / E11: untyped shurikens

    [Fact]
    public void E11_SekiShuriken_IsThrowing_InStatCalculator()
    {
        var seki = Compute(Job.Nin, Job.War, NinDualWieldSet().With(GearSlot.Ammo, Game.Items.Find("Seki Shuriken", GearSlot.Ammo)));
        var happo = Compute(Job.Nin, Job.War, NinDualWieldSet().With(GearSlot.Ammo, Game.Items.Find("Happo Shuriken +1", GearSlot.Ammo)));
        seki[Stat.RangedSkill].Should().Be(seki[Stat.ThrowingSkill]);
        seki[Stat.RangedSkill].Should().Be(happo[Stat.RangedSkill]);
        seki[Stat.RangedSkill].Should().BeGreaterThan(0);
        seki[Stat.RangedAccuracy].Should().BeGreaterThan(0);
        seki[Stat.DelayRanged].Should().Be(192);
    }

    [Theory]
    [InlineData("Togakushi Shuriken")]
    [InlineData("Seki Shuriken")]
    [InlineData("Sasuke Shuriken")]
    [InlineData("Sasuke Shuriken +1")]
    [InlineData("Date Shuriken")]
    public void E11_EveryUntypedShuriken_GivesThrowingSkill(string name)
    {
        var s = Compute(Job.Nin, Job.War, Gear((GearSlot.Main, "Heishi Shorinken R15"), (GearSlot.Ammo, name)));
        s[Stat.RangedSkill].Should().Be(s[Stat.ThrowingSkill]);
    }

    [Fact]
    public void E11_OtherUntypedAmmo_StillGivesNoRangedSkill()
    {
        var s = Compute(Job.War, Job.Sam, Gear((GearSlot.Main, "Chango R15"), (GearSlot.Ammo, "Knobkierrie")));
        s[Stat.RangedSkill].Should().Be(0);
    }

    [Fact]
    public void R1_DakenWithSeki_SameHitRateAsATypedShurikenOfEqualStats()
    {
        var seki = Game.Items.Find("Seki Shuriken", GearSlot.Ammo)!;
        seki.SkillType.Should().BeNull("the data entry has no Skill Type");
        var typedJson = """
            { "Name": "Seki Shuriken", "Skill Type": "Throwing", "DMG": 101, "Delay": 192, "Attack": 13, "Store TP": 2, "HP": 25,
              "Jobs": ["nin"], "Name2": "Seki Shuriken" }
            """;
        var typed = MakeItem(ItemFamily.Ammo, typedJson);

        var a = RunPlayer(Job.Nin, Job.War, NinDualWieldSet().With(GearSlot.Ammo, seki), E2);
        var b = RunPlayer(Job.Nin, Job.War, NinDualWieldSet().With(GearSlot.Ammo, typed), E2);
        a.Daken.Should().NotBeNull();
        a.Daken!.HitRate.Should().Be(b.Daken!.HitRate);
        a.Daken.HitRate.Should().BeGreaterThan(20, "the real RangedAccuracy is used, not the 20% floor");
        a.Daken.Should().BeEquivalentTo(b.Daken);
    }

    // ---------------------------------------------------------------- spec 06 §2.4 new stats

    [Fact]
    public void NewStats_MartialArts_HandToHandOnly()
    {
        var unarmed = Compute(Job.Mnk, Job.War, new GearSet(Game));
        unarmed[Stat.MartialArts].Should().Be(210); // Martial Arts IX: 480 − 270
        var godhands = Compute(Job.Mnk, Job.War, Gear((GearSlot.Main, "Godhands R15")));
        godhands[Stat.MartialArts].Should().Be(210);
        // MartialArts equals spec 01's own H2H delay term: (480 + D − MA) × (1 − haste) = DelayMain uncapped.
        godhands.Uncapped(Stat.DelayMain).Should().BeApproximately(
            (480 + 138 - godhands[Stat.MartialArts]) * (1 - godhands[Stat.HasteTotal] / 100), 1e-9);
        var sword = Compute(Job.Mnk, Job.War, Gear((GearSlot.Main, "Naegling")));
        sword[Stat.MartialArts].Should().Be(0);
    }

    [Fact]
    public void NewStats_KickAttacksDamage_FromGear()
    {
        var s = Compute(Job.Mnk, Job.War, Gear((GearSlot.Main, "Godhands R15"), (GearSlot.Feet, "Anchorite's Gaiters +3")));
        s[Stat.KickAttacksDamage].Should().Be(120);
        Compute(Job.Mnk, Job.War, new GearSet(Game))[Stat.KickAttacksDamage].Should().Be(0);
    }

    private static PlayerStats Compute(Job main, Job sub, GearSet gear) =>
        StatCalculator.Compute(CharacterBuild.Capped(main, sub), gear, BuffSelection.None);

    // ---------------------------------------------------------------- edges

    [Fact]
    public void Edge_a_AccuracyFarAbove_HitRatesAtTheirCaps()
    {
        var r = Run(B2Inputs() with { Accuracy = 9000, AccuracyOffHand = 9000, RangedAccuracy = 9000 }, E2);
        r.Main.HitRate.Should().Be(99);
        r.OffHand!.HitRate.Should().Be(95);
        r.Daken!.HitRate.Should().Be(95);

        var h2h = Run(CInputs() with { Accuracy = 9000 }, E3);
        h2h.Main.HitRate.Should().Be(99);
        h2h.OffHand!.HitRate.Should().Be(99);
        h2h.Kick!.HitRate.Should().Be(99);

        var twoHanded = Run(DInputs(false) with { Accuracy = 9000 }, E4);
        twoHanded.Main.HitRate.Should().Be(95);
        twoHanded.Zanshin!.HitRate.Should().Be(95);
    }

    [Fact]
    public void Edge_a_AccuracyFarBelow_HitRatesAtTheFloor()
    {
        var r = Run(B2Inputs() with { Accuracy = 0, AccuracyOffHand = 0, RangedAccuracy = 0 }, E2);
        r.Main.HitRate.Should().Be(20);
        r.OffHand!.HitRate.Should().Be(20);
        r.Daken!.HitRate.Should().Be(20);
        Rel(r.Main.ExpectedHits, 1.12 * 0.20);
        Rel(r.Daken.ExpectedHits, 0.59 * 0.20);

        var z = Run(DInputs(false) with { Accuracy = 0 }, E4);
        z.Main.HitRate.Should().Be(20);
        z.Zanshin!.HitRate.Should().Be(20);
    }

    [Fact]
    public void Edge_b_DualWield_VeryHighHaste_DelayFloorsAt80Percent_TpUsesHalfTheReducedCombinedDelay()
    {
        // Main 227, sub 190: combined 417. DW 70, haste 93.75.
        var x = B1Inputs() with { SubDelay = 190, HasteTotal = 93.75 };
        var r = Run(x, E2);
        Rel(r.BaseDelay, 417);
        Rel(r.ReducedDelay, 417 * 0.3);
        Rel(r.RoundDelayRaw, 417 * 0.3 * 0.0625);
        Rel(r.RoundDelay, 0.2 * 417);
        r.AtDelayCap.Should().BeTrue();
        Rel(r.DelayReduction, 0.8);
        Rel(r.DelayReductionUncapped, 1 - 0.3 * 0.0625);
        Rel(r.SecondsPerRound, 0.2 * 417 / 60);
        // TP per hit ignores haste and the 80% limit: (417 × 0.3) / 2 = 62.55 → floor(61 + (62.55 − 180) × 63/360) = 40.
        Rel(r.TpDelay, 62.55);
        r.TpPerHit.Should().Be((int)Math.Floor(40 * 157 / 100.0)); // 62
        r.Main.TpPerHit.Should().Be(62);
        r.OffHand!.TpPerHit.Should().Be(62);
        // The same TP per hit as with no haste.
        Run(x with { HasteTotal = 0 }, E2).TpPerHit.Should().Be(62);
    }

    [Fact]
    public void Edge_c_MultiAttackOverEightAttacks_DropsOffHandSwingsFirst()
    {
        // Main always 8 (OA8 100%): no off-hand swing is kept.
        var r = Run(B1Inputs() with { DoubleAttack = 0, MainOA = Oa((8, 100)), SubOA = Oa((5, 100)) }, E2);
        Rel(r.Main.ExpectedSwings, 8);
        Rel(r.OffHand!.ExpectedSwings, 0);
        Rel(r.OffHandSwingDistribution[5], 1); // the distribution is before the limit

        // Main always 6, off hand always 5: 2 off-hand swings kept.
        var r2 = Run(B1Inputs() with { DoubleAttack = 0, MainOA = Oa((6, 100)), SubOA = Oa((5, 100)) }, E2);
        Rel(r2.Main.ExpectedSwings, 6);
        Rel(r2.OffHand!.ExpectedSwings, 2);
        Rel(r2.ExpectedSwings, 8);
    }

    [Fact]
    public void Edge_c_HandToHand_TwoQuadAttackFists_KickDropped()
    {
        var r = Run(CInputs() with { QuadAttack = 100, KickAttacks = 100 }, E3);
        Rel(r.Main.ExpectedSwings, 4);
        Rel(r.OffHand!.ExpectedSwings, 4);
        Rel(r.Kick!.ExpectedSwings, 0);
    }

    [Fact]
    public void Edge_c_ZanshinAndDaken_AreOutsideTheLimit()
    {
        // Daken is counted even when the hands use all 8 attacks.
        var r = Run(B2Inputs() with { DoubleAttack = 0, MainOA = Oa((8, 100)) }, E2);
        Rel(r.Main.ExpectedSwings, 8);
        Rel(r.OffHand!.ExpectedSwings, 0);
        Rel(r.Daken!.ExpectedSwings, 0.59);
    }

    [Fact]
    public void HandToHand_OneFist_WithoutHandToHandSkill()
    {
        var r = Run(CInputs() with { Fists = 1, HandToHandSkill = 0 }, E3);
        r.Fists.Should().Be(1);
        r.OffHand.Should().BeNull();
        r.OffHandSwingDistribution.Should().BeEmpty();
    }

    [Fact]
    public void MeleeInputsFrom_HandToHandFists_FollowHandToHandSkill()
    {
        var gear = Gear((GearSlot.Main, "Godhands R15"));
        var build = CharacterBuild.Capped(Job.Mnk, Job.War);
        var player = StatCalculator.Compute(build, gear, BuffSelection.None);
        var x = MeleeInputs.From(player, MeleeLoadout.From(build, gear), BuffEffects.None);
        x.WeaponClass.Should().Be(MeleeWeaponClass.HandToHand);
        x.Fists.Should().Be(2);
        x.MartialArts.Should().Be(210);
    }

    // ---------------------------------------------------------------- fix round 1 (errata R3, R5 and review finding 4)

    /// <summary>R3 reproduction: Sword, Delay 260 → TpBase 80; StoreTP 25 → 100 TP/hit; DA 30; hit rate 70 vs E1.</summary>
    private static MeleeInputs R3Inputs() => new()
    {
        WeaponClass = MeleeWeaponClass.OneHanded, MainDamage = 150, MainDelay = 260, MainJob = Job.War,
        Str = 280, Dex = 250, Accuracy = 990, Attack = 1200, StoreTP = 25, DoubleAttack = 30, CritRate = 5,
    };

    [Fact]
    public void R3_WholeRounds_ExactIntegerQuotient_IsNotRoundedUp()
    {
        // hits = 1.3 × 0.7 = 0.91, TP per round 91, need 2000 − 180 = 1820 → exactly 20 rounds.
        var r = Run(R3Inputs(), E1, new MeleeOptions { TargetTP = 2000, StartTP = 180 });
        r.TpPerHit.Should().Be(100);
        r.Main.HitRate.Should().Be(70);
        Rel(r.TpPerRound, 91);
        Rel(r.RoundsToTarget, 20);
        r.RoundsToTargetWhole.Should().Be(20);
    }

    [Fact]
    public void R3_WholeRounds_JustAboveAnInteger_StillRoundsUp()
    {
        // 1821 TP at 91 per round = 20.011 rounds → 21.
        Run(R3Inputs(), E1, new MeleeOptions { TargetTP = 2001, StartTP = 180 }).RoundsToTargetWhole.Should().Be(21);
    }

    [Fact]
    public void R5_HandToHand_WithBlitzer()
    {
        var r = Run(CInputs() with { BlitzerPct = 12 }, E3);
        Rel(r.TpDelay, 176);             // 400 × 0.88 / 2
        r.TpPerHit.Should().Be(84);      // floor(61 + (176 − 180) × 63/360) = 60; floor(60 × 140/100)
        r.Main.TpPerHit.Should().Be(84);
        r.OffHand!.TpPerHit.Should().Be(84);
        r.Kick!.TpPerHit.Should().Be(84);
        Rel(r.RoundDelayRaw, 158.46875); // 400 × 0.88 × 0.4501953125
        Rel(r.RoundDelay, 158.46875);
    }

    [Fact]
    public void R5_Kick_IsNull_WhenKickAttacksIsZero()
    {
        var r = Run(CInputs() with { KickAttacks = 0 }, E3);
        r.Kick.Should().BeNull();
        Rel(r.OffHand!.ExpectedSwings, 1.2511);
    }

    [Fact]
    public void R5_DualWieldOffHand_UsesMainsOneHandedCaps()
    {
        var r = Run(B1Inputs() with { Pdl = 0, DamageLimitTrait = 0 }, E2);
        Rel(r.Main.PdifCap, 3.25);
        Rel(r.OffHand!.PdifCap, 3.25);
        Rel(r.OffHand.CritPdifCap, 4.25);
    }

    [Theory]
    [InlineData("OneHanded", 3.25, 99)]
    [InlineData("HandToHand", 3.5, 99)]
    [InlineData("GreatKatana", 3.5, 95)]
    [InlineData("TwoHanded", 3.75, 95)]
    [InlineData("Scythe", 4.0, 95)]
    public void EveryClass_CapsAndHitCap(string cls, double cap, int hitCap)
    {
        var c = Enum.Parse<MeleeWeaponClass>(cls);
        var x = DInputs(false) with
        {
            WeaponClass = c, Fists = c == MeleeWeaponClass.HandToHand ? 1 : 0, Pdl = 0, DamageLimitTrait = 0, Accuracy = 9000,
        };
        var r = Run(x, E4);
        r.WeaponClass.Should().Be(c);
        Rel(r.Main.PdifCap, cap);
        Rel(r.Main.CritPdifCap, cap + 1);
        r.Main.HitRate.Should().Be(hitCap);
    }

    [Theory]
    [InlineData("Hand-to-Hand", "HandToHand")]
    [InlineData("Dagger", "OneHanded")]
    [InlineData("Sword", "OneHanded")]
    [InlineData("Axe", "OneHanded")]
    [InlineData("Club", "OneHanded")]
    [InlineData("Katana", "OneHanded")]
    [InlineData("Great Katana", "GreatKatana")]
    [InlineData("Great Sword", "TwoHanded")]
    [InlineData("Great Axe", "TwoHanded")]
    [InlineData("Polearm", "TwoHanded")]
    [InlineData("Staff", "TwoHanded")]
    [InlineData("Scythe", "Scythe")]
    public void ClassOf_SkillTypeTable(string skillType, string expected)
    {
        var item = MakeItem(ItemFamily.Weapon, "{ \"Name\": \"Test\", \"Skill Type\": \"" + skillType + "\", \"DMG\": 100, \"Delay\": 300 }");
        MeleeInputs.ClassOf(item).Should().Be(Enum.Parse<MeleeWeaponClass>(expected));
        MeleeInputs.ClassOf(null).Should().Be(MeleeWeaponClass.HandToHand);
    }

    [Theory]
    [InlineData("Marksmanship")]
    [InlineData("Throwing")]
    public void ClassOf_RangedSkillType_IsArgumentException(string skillType)
    {
        var item = MakeItem(ItemFamily.Weapon, "{ \"Name\": \"Test\", \"Skill Type\": \"" + skillType + "\", \"DMG\": 100, \"Delay\": 300 }");
        var act = () => MeleeInputs.ClassOf(item);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void HassoZanshin_NeedsSamMainJob()
    {
        // Hasso selected but WAR main: the plain miss trigger, as D2.
        var r = Run(DInputs(hasso: true) with { MainJob = Job.War }, E4);
        Rel(r.Zanshin!.ExpectedSwings, 0.3339225);
    }

    [Fact]
    public void HassoZanshin_NeedsATwoHandedClass()
    {
        // SAM main, Hasso selected, single-wield one-handed weapon: miss trigger only (hit rate still 50).
        var r = Run(DInputs(hasso: true) with { WeaponClass = MeleeWeaponClass.OneHanded }, E4);
        r.Main.HitRate.Should().Be(50);
        Rel(r.Zanshin!.ExpectedSwings, 0.3339225);
    }

    [Theory]
    [InlineData("TwoHanded")]
    [InlineData("Scythe")]
    public void HassoZanshin_AppliesToTheOtherTwoHandedClasses(string cls)
    {
        var r = Run(DInputs(hasso: true) with { WeaponClass = Enum.Parse<MeleeWeaponClass>(cls) }, E4);
        Rel(r.Zanshin!.ExpectedSwings, 0.495730625);
    }

    [Fact]
    public void Edge_a_AccuracyFarBelow_SecondFistAndKickAtTheFloor()
    {
        var r = Run(CInputs() with { Accuracy = 0 }, E3);
        r.Main.HitRate.Should().Be(20);
        r.OffHand!.HitRate.Should().Be(20);
        r.Kick!.HitRate.Should().Be(20);
        Rel(r.OffHand.ExpectedHits, 1.2511 * 0.20);
        Rel(r.Kick.ExpectedHits, 0.589764 * 0.20);
    }
}
