using AwesomeAssertions;
using FFXIGearOptimizer.Engine.Enemies;

namespace FFXIGearOptimizer.Engine.Tests;

/// <summary>Spec 03 (enemy stats after debuffs): worked examples (section 6), validation (2.1, 7.3) and floors (5).</summary>
public class EnemyTests
{
    private static Enemy MakeEnemy(
        int defense = 1000, int evasion = 1000, int magicEvasion = 600, int magicDefense = 0,
        int vit = 250, int level = 135) =>
        new("Test Mob", level, defense, evasion, vit, 240, 230, 220, 210, magicEvasion, magicDefense, 0);

    private static GeomancyDebuff Geo(decimal? basePotency = null, GeomancyPlusItem item = GeomancyPlusItem.None,
        GeomancyEnhancement enhancement = GeomancyEnhancement.None) =>
        new(GeomancySource.Geocolure, basePotency, item, enhancement);

    private static GeomancyDebuff Indi(decimal? basePotency = null, GeomancyPlusItem item = GeomancyPlusItem.None,
        GeomancyEnhancement enhancement = GeomancyEnhancement.None) =>
        new(GeomancySource.Indicolure, basePotency, item, enhancement);

    // ---- Section 6 worked examples ----

    [Fact]
    public void Example1_DiaIII_LightShot()
    {
        var r = EnemyCalculator.Apply(MakeEnemy(defense: 1000),
            new DebuffSelection { Dia = DiaTier.DiaIII, LightShot = true });
        r.DefenseDownTotal.Should().Be(0.23046875m);
        r.Defense.Should().Be(769);
    }

    [Fact]
    public void Example2_DiaII_BoxStep5_ArmorBreak()
    {
        var r = EnemyCalculator.Apply(MakeEnemy(defense: 1200),
            new DebuffSelection { Dia = DiaTier.DiaII, SluggishDazeLevel = 5, DefenseDown = DefenseDownEffect.ArmorBreak });
        r.DefenseDownTotal.Should().Be(0.53234375m);
        r.Defense.Should().Be(561);
    }

    [Fact]
    public void Example3_EverythingStacked_ClampedToOne()
    {
        var r = EnemyCalculator.Apply(MakeEnemy(defense: 500), new DebuffSelection
        {
            Dia = DiaTier.DiaIII,
            LightShot = true,
            SluggishDazeLevel = 10,
            DefenseDown = DefenseDownEffect.Tourbillion,
            Frailty = Geo(14.8m, GeomancyPlusItem.Idris, GeomancyEnhancement.Bolster),
        });
        r.DefenseDownTotal.Should().Be(1.62646875m);
        r.Defense.Should().Be(1);
    }

    [Fact]
    public void Example4_FrailtyBlazeOfGlory_DiaIII()
    {
        var r = EnemyCalculator.Apply(MakeEnemy(defense: 1000), new DebuffSelection
        {
            Dia = DiaTier.DiaIII,
            Frailty = Geo(14.8m, GeomancyPlusItem.BaguaCharmPlus2, GeomancyEnhancement.BlazeOfGlory),
        });
        r.DefenseDownTotal.Should().Be(0.708125m);
        r.Defense.Should().Be(291);
    }

    [Fact]
    public void Example5_DistractIII_BolsteredTorpor()
    {
        var r = EnemyCalculator.Apply(MakeEnemy(evasion: 1200), new DebuffSelection
        {
            EvasionDown = EvasionDownEffect.DistractIII,
            Torpor = Geo(50, GeomancyPlusItem.Idris, GeomancyEnhancement.Bolster),
        });
        r.EvasionDownTotal.Should().Be(330);
        r.Evasion.Should().Be(870);
    }

    [Fact]
    public void Example6_FeintTorpor_ClampedToZero()
    {
        var r = EnemyCalculator.Apply(MakeEnemy(evasion: 300), new DebuffSelection
        {
            EvasionDown = EvasionDownEffect.Feint,
            Torpor = Indi(50, GeomancyPlusItem.Idris, GeomancyEnhancement.Bolster),
        });
        r.EvasionDownTotal.Should().Be(350);
        r.Evasion.Should().Be(0);
    }

    [Fact]
    public void Example7_FrazzleIII_LanguorBlazeOfGlory()
    {
        var r = EnemyCalculator.Apply(MakeEnemy(magicEvasion: 800), new DebuffSelection
        {
            Frazzle = FrazzleTier.FrazzleIII,
            FrazzlePotency = 130,
            Languor = Geo(50, GeomancyPlusItem.BaguaCharmPlus2, GeomancyEnhancement.BlazeOfGlory),
        });
        r.MagicEvasionDownTotal.Should().Be(257);
        r.MagicEvasion.Should().Be(543);
    }

    [Fact]
    public void Example8a_MagicDefenseFloorAtMinus50()
    {
        var r = EnemyCalculator.Apply(MakeEnemy(magicDefense: 0), new DebuffSelection
        {
            Malaise = Geo(15, GeomancyPlusItem.Idris),
            MagicDefenseDown = MagicDefenseDownEffect.SwoopingFrenzy,
        });
        r.MagicDefenseDownTotal.Should().Be(70);
        r.MagicDefense.Should().Be(-50);
    }

    [Fact]
    public void Example8b_IndiMalaiseOnNm()
    {
        var r = EnemyCalculator.Apply(MakeEnemy(magicDefense: 30), new DebuffSelection { Malaise = Indi(15) });
        r.MagicDefenseDownTotal.Should().Be(15);
        r.MagicDefense.Should().Be(15);
    }

    [Fact]
    public void Example8c_EntrustIgnoresItem_PlusTearingGust()
    {
        var r = EnemyCalculator.Apply(MakeEnemy(magicDefense: 20), new DebuffSelection
        {
            Malaise = Indi(15, GeomancyPlusItem.Idris, GeomancyEnhancement.Entrust),
            MagicDefenseDown = MagicDefenseDownEffect.TearingGust,
        });
        r.MagicDefenseDownTotal.Should().Be(45);
        r.MagicDefense.Should().Be(-25);
    }

    [Fact]
    public void Example9_LightShotWithoutDia_PassThrough()
    {
        var enemy = MakeEnemy(defense: 800, vit: 250);
        var r = EnemyCalculator.Apply(enemy, new DebuffSelection { LightShot = true });
        r.DefenseDownTotal.Should().Be(0m);
        r.Defense.Should().Be(800);
        r.Vit.Should().Be(250);
        r.Name.Should().Be(enemy.Name);
        r.Level.Should().Be(enemy.Level);
        r.Agi.Should().Be(enemy.Agi);
        r.Int.Should().Be(enemy.Int);
        r.Mnd.Should().Be(enemy.Mnd);
        r.Chr.Should().Be(enemy.Chr);
        r.MagicDamageTakenPercent.Should().Be(enemy.MagicDamageTakenPercent);
        r.Base.Should().BeSameAs(enemy);
    }

    [Fact]
    public void Example10_AngonWithMerits_DiaIII()
    {
        var r = EnemyCalculator.Apply(MakeEnemy(defense: 900), new DebuffSelection
        {
            Dia = DiaTier.DiaIII,
            DefenseDown = DefenseDownEffect.Angon,
            AngonMeritBonus = 5,
        });
        r.DefenseDownTotal.Should().Be(0.453125m);
        r.Defense.Should().Be(492);
    }

    [Fact]
    public void Example11a_EvasionStepDazesStacking()
    {
        var r = EnemyCalculator.Apply(MakeEnemy(evasion: 400), new DebuffSelection
        {
            EvasionDown = EvasionDownEffect.DistractII,
            LethargicDazeLevel = 10,
            Torpor = Indi(50, enhancement: GeomancyEnhancement.Entrust),
        });
        r.EvasionDownTotal.Should().Be(144);
        r.Evasion.Should().Be(256);
    }

    [Fact]
    public void Example11b_MagicEvasionStepDazesStacking()
    {
        var r = EnemyCalculator.Apply(MakeEnemy(magicEvasion: 600), new DebuffSelection
        {
            Frazzle = FrazzleTier.FrazzleII,
            WeakenedDazeLevel = 10,
            Languor = Geo(40, GeomancyPlusItem.Dunna),
        });
        r.MagicEvasionDownTotal.Should().Be(145);
        r.MagicEvasion.Should().Be(455);
    }

    // ---- Supporting rules ----

    [Fact]
    public void NoDebuffs_ReturnsBaseValues()
    {
        var enemy = MakeEnemy(defense: 1234, evasion: 987, magicEvasion: 654, magicDefense: 12);
        var r = EnemyCalculator.Apply(enemy, DebuffSelection.None);
        r.Defense.Should().Be(1234);
        r.Evasion.Should().Be(987);
        r.MagicEvasion.Should().Be(654);
        r.MagicDefense.Should().Be(12);
        r.DefenseDownTotal.Should().Be(0m);
        r.EvasionDownTotal.Should().Be(0);
        r.MagicEvasionDownTotal.Should().Be(0);
        r.MagicDefenseDownTotal.Should().Be(0);
    }

    [Theory]
    [InlineData(DiaTier.Dia, 104)]
    [InlineData(DiaTier.DiaII, 156)]
    [InlineData(DiaTier.DiaIII, 208)]
    public void DiaTiers_Are1024ths(DiaTier tier, int numerator)
    {
        var r = EnemyCalculator.Apply(MakeEnemy(defense: 1024), new DebuffSelection { Dia = tier });
        r.DefenseDownTotal.Should().Be(numerator / 1024m);
        r.Defense.Should().Be(1024 - numerator);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 5)]
    [InlineData(5, 13)]
    [InlineData(10, 23)]
    public void SluggishDaze_Percent(int level, int percent)
    {
        var r = EnemyCalculator.Apply(MakeEnemy(defense: 1000), new DebuffSelection { SluggishDazeLevel = level });
        r.DefenseDownTotal.Should().Be(percent / 100m);
        r.Defense.Should().Be(1000 - 10 * percent);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 8)]
    [InlineData(5, 24)]
    [InlineData(10, 44)]
    public void LethargicDaze_Points(int level, int points)
    {
        var r = EnemyCalculator.Apply(MakeEnemy(evasion: 500), new DebuffSelection { LethargicDazeLevel = level });
        r.Evasion.Should().Be(500 - points);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 3)]
    [InlineData(10, 30)]
    public void WeakenedDaze_Points(int level, int points)
    {
        var r = EnemyCalculator.Apply(MakeEnemy(magicEvasion: 500), new DebuffSelection { WeakenedDazeLevel = level });
        r.MagicEvasion.Should().Be(500 - points);
    }

    [Theory]
    [InlineData(DefenseDownEffect.ArmorBreak, "25")]
    [InlineData(DefenseDownEffect.FullBreak, "12.5")]
    [InlineData(DefenseDownEffect.MetatronTorment, "18.75")]
    [InlineData(DefenseDownEffect.Angon, "20")]
    [InlineData(DefenseDownEffect.AbrasionBolt, "20.5")]
    [InlineData(DefenseDownEffect.Tourbillion, "33")]
    [InlineData(DefenseDownEffect.Seedspray, "8")]
    [InlineData(DefenseDownEffect.CorrosiveOoze, "5")]
    [InlineData(DefenseDownEffect.CorrosiveOozeSlug, "33")]
    [InlineData(DefenseDownEffect.Gungnir, "17.5")]
    [InlineData(DefenseDownEffect.ArmorShatterer, "15")]
    public void DefenseDownEffects_Potency(DefenseDownEffect effect, string percent)
    {
        var r = EnemyCalculator.Apply(MakeEnemy(defense: 10000), new DebuffSelection { DefenseDown = effect });
        r.DefenseDownTotal.Should().Be(decimal.Parse(percent, System.Globalization.CultureInfo.InvariantCulture) / 100m);
    }

    [Fact]
    public void DefenseDownCustom_UsesSuppliedPercent()
    {
        var r = EnemyCalculator.Apply(MakeEnemy(defense: 1000),
            new DebuffSelection { DefenseDown = DefenseDownEffect.Custom, DefenseDownCustomPercent = 12.34m });
        r.DefenseDownTotal.Should().Be(0.1234m);
        r.Defense.Should().Be(876); // 1000 x 0.8766 = 876.6 -> floor
    }

    [Theory]
    [InlineData(EvasionDownEffect.Distract, 35)]
    [InlineData(EvasionDownEffect.DistractII, 50)]
    [InlineData(EvasionDownEffect.DistractIII, 130)]
    [InlineData(EvasionDownEffect.Feint, 150)]
    [InlineData(EvasionDownEffect.ShieldBreak, 40)]
    [InlineData(EvasionDownEffect.FullBreak, 20)]
    [InlineData(EvasionDownEffect.Randgrith, 32)]
    [InlineData(EvasionDownEffect.PyrrhicKleos, 10)]
    [InlineData(EvasionDownEffect.Infrasonics, 20)]
    [InlineData(EvasionDownEffect.InfrasonicsLizard, 40)]
    [InlineData(EvasionDownEffect.HiFreqFieldBeetle, 40)]
    [InlineData(EvasionDownEffect.Knockout, 50)]
    [InlineData(EvasionDownEffect.DiamondStorm, 25)]
    public void EvasionDownEffects_DefaultPotency(EvasionDownEffect effect, int points)
    {
        var r = EnemyCalculator.Apply(MakeEnemy(evasion: 1000), new DebuffSelection { EvasionDown = effect });
        r.EvasionDownTotal.Should().Be(points);
        r.Evasion.Should().Be(1000 - points);
    }

    [Fact]
    public void DistractIII_OverrideAboveListedMaximum_NotClamped()
    {
        var r = EnemyCalculator.Apply(MakeEnemy(evasion: 1000),
            new DebuffSelection { EvasionDown = EvasionDownEffect.DistractIII, EvasionDownPotency = 166 });
        r.Evasion.Should().Be(834);
    }

    [Fact]
    public void FeintOverride_UsesSuppliedPotency()
    {
        var r = EnemyCalculator.Apply(MakeEnemy(evasion: 1000),
            new DebuffSelection { EvasionDown = EvasionDownEffect.Feint, EvasionDownPotency = 50 });
        r.Evasion.Should().Be(950);
    }

    [Theory]
    [InlineData(FrazzleTier.Frazzle, 35)]
    [InlineData(FrazzleTier.FrazzleII, 50)]
    [InlineData(FrazzleTier.FrazzleIII, 130)]
    public void FrazzleTiers_DefaultPotency(FrazzleTier tier, int points)
    {
        var r = EnemyCalculator.Apply(MakeEnemy(magicEvasion: 1000), new DebuffSelection { Frazzle = tier });
        r.MagicEvasion.Should().Be(1000 - points);
    }

    [Theory]
    [InlineData(MagicDefenseDownEffect.TearingGust, 30)]
    [InlineData(MagicDefenseDownEffect.BenthicTyphoon, 10)]
    [InlineData(MagicDefenseDownEffect.AcridStream, 10)]
    [InlineData(MagicDefenseDownEffect.Enervation, 8)]
    [InlineData(MagicDefenseDownEffect.Shattersoul, 10)]
    [InlineData(MagicDefenseDownEffect.Vidohunir, 10)]
    [InlineData(MagicDefenseDownEffect.SwoopingFrenzy, 25)]
    [InlineData(MagicDefenseDownEffect.PestilentPlume, 25)]
    public void MagicDefenseDownEffects_Potency(MagicDefenseDownEffect effect, int points)
    {
        var r = EnemyCalculator.Apply(MakeEnemy(magicDefense: 0), new DebuffSelection { MagicDefenseDown = effect });
        r.MagicDefenseDownTotal.Should().Be(points);
        r.MagicDefense.Should().Be(-points);
    }

    [Theory]
    [InlineData(GeomancyPlusItem.None, 50)]
    [InlineData(GeomancyPlusItem.EminentBell, 65)]
    [InlineData(GeomancyPlusItem.Dunna, 75)]
    [InlineData(GeomancyPlusItem.NepoteBell, 75)]
    [InlineData(GeomancyPlusItem.BaguaCharm, 75)]
    [InlineData(GeomancyPlusItem.BaguaCharmPlus1, 80)]
    [InlineData(GeomancyPlusItem.BaguaCharmPlus2, 85)]
    [InlineData(GeomancyPlusItem.Idris, 100)]
    public void Torpor_ItemValues_DefaultBase(GeomancyPlusItem item, int points)
    {
        var r = EnemyCalculator.Apply(MakeEnemy(evasion: 1000), new DebuffSelection { Torpor = Geo(item: item) });
        r.Evasion.Should().Be(1000 - points);
    }

    [Theory]
    [InlineData(GeomancyPlusItem.None, 15)]
    [InlineData(GeomancyPlusItem.EminentBell, 24)]
    [InlineData(GeomancyPlusItem.Dunna, 30)]
    [InlineData(GeomancyPlusItem.BaguaCharmPlus1, 33)]
    [InlineData(GeomancyPlusItem.BaguaCharmPlus2, 36)]
    [InlineData(GeomancyPlusItem.Idris, 45)]
    public void Malaise_ItemValues_DefaultBase(GeomancyPlusItem item, int points)
    {
        var r = EnemyCalculator.Apply(MakeEnemy(magicDefense: 0), new DebuffSelection { Malaise = Geo(item: item) });
        r.MagicDefenseDownTotal.Should().Be(points);
    }

    [Theory]
    [InlineData(GeomancyPlusItem.None, "0.148")]
    [InlineData(GeomancyPlusItem.EminentBell, "0.229")]
    [InlineData(GeomancyPlusItem.Dunna, "0.283")]
    [InlineData(GeomancyPlusItem.BaguaCharmPlus1, "0.31")]
    [InlineData(GeomancyPlusItem.BaguaCharmPlus2, "0.337")]
    [InlineData(GeomancyPlusItem.Idris, "0.418")]
    public void Frailty_ItemValues_DefaultBase(GeomancyPlusItem item, string fraction)
    {
        var r = EnemyCalculator.Apply(MakeEnemy(defense: 1000), new DebuffSelection { Frailty = Geo(item: item) });
        r.DefenseDownTotal.Should().Be(decimal.Parse(fraction, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Frailty_Bolster_DoublesIncludingItem()
    {
        var r = EnemyCalculator.Apply(MakeEnemy(defense: 1000),
            new DebuffSelection { Frailty = Indi(10m, GeomancyPlusItem.EminentBell, GeomancyEnhancement.Bolster) });
        r.DefenseDownTotal.Should().Be(0.362m); // 2 x (10 + 8.1)
    }

    [Fact]
    public void Malaise_BlazeOfGlory_FlooredToWholePoints()
    {
        var r = EnemyCalculator.Apply(MakeEnemy(magicDefense: 0),
            new DebuffSelection { Malaise = Geo(15, GeomancyPlusItem.EminentBell, GeomancyEnhancement.BlazeOfGlory) });
        r.MagicDefenseDownTotal.Should().Be(36); // floor(1.5 x 24)
    }

    [Fact]
    public void Torpor_BlazeOfGlory_OddSumFloored()
    {
        var r = EnemyCalculator.Apply(MakeEnemy(evasion: 1000),
            new DebuffSelection { Torpor = Geo(49, GeomancyPlusItem.None, GeomancyEnhancement.BlazeOfGlory) });
        r.EvasionDownTotal.Should().Be(73); // floor(73.5)
    }

    // ---- Floors / clamps (section 5) ----

    [Fact]
    public void Defense_FloorsFractionalResult()
    {
        // 1001 x (1 - 104/1024) = 899.3046875 -> 899
        var r = EnemyCalculator.Apply(MakeEnemy(defense: 1001), new DebuffSelection { Dia = DiaTier.Dia });
        r.Defense.Should().Be(899);
    }

    [Fact]
    public void Defense_ExactlyOneHundredPercentDown_ClampedToOne()
    {
        var r = EnemyCalculator.Apply(MakeEnemy(defense: 700),
            new DebuffSelection { DefenseDown = DefenseDownEffect.Custom, DefenseDownCustomPercent = 100m });
        r.Defense.Should().Be(1);
    }

    [Fact]
    public void Defense_StackedBelowZero_NeverNegative()
    {
        var r = EnemyCalculator.Apply(MakeEnemy(defense: 5000), new DebuffSelection
        {
            Dia = DiaTier.DiaIII,
            LightShot = true,
            SluggishDazeLevel = 10,
            DefenseDown = DefenseDownEffect.Custom,
            DefenseDownCustomPercent = 100m,
            Frailty = Geo(item: GeomancyPlusItem.Idris, enhancement: GeomancyEnhancement.Bolster),
        });
        r.DefenseDownTotal.Should().BeGreaterThan(1m);
        r.Defense.Should().Be(1);
    }

    [Fact]
    public void Defense_SmallReductionThatFloorsToZero_ClampedToOne()
    {
        // 1 x (1 - 0.05) = 0.95 -> floor 0 -> min 1
        var r = EnemyCalculator.Apply(MakeEnemy(defense: 1), new DebuffSelection { SluggishDazeLevel = 1 });
        r.Defense.Should().Be(1);
    }

    [Fact]
    public void Defense_BaseZero_StaysZero()
    {
        var r = EnemyCalculator.Apply(MakeEnemy(defense: 0), new DebuffSelection { Dia = DiaTier.DiaIII });
        r.Defense.Should().Be(0);
    }

    [Fact]
    public void Evasion_StackedBelowZero_ClampedToZero()
    {
        var r = EnemyCalculator.Apply(MakeEnemy(evasion: 50), new DebuffSelection
        {
            EvasionDown = EvasionDownEffect.Feint,
            LethargicDazeLevel = 10,
            Torpor = Geo(item: GeomancyPlusItem.Idris, enhancement: GeomancyEnhancement.Bolster),
        });
        r.EvasionDownTotal.Should().Be(394);
        r.Evasion.Should().Be(0);
    }

    [Fact]
    public void MagicEvasion_StackedBelowZero_ClampedToZero()
    {
        var r = EnemyCalculator.Apply(MakeEnemy(magicEvasion: 100), new DebuffSelection
        {
            Frazzle = FrazzleTier.FrazzleIII,
            WeakenedDazeLevel = 10,
            Languor = Geo(item: GeomancyPlusItem.Idris, enhancement: GeomancyEnhancement.Bolster),
        });
        r.MagicEvasionDownTotal.Should().Be(360);
        r.MagicEvasion.Should().Be(0);
    }

    [Fact]
    public void MagicDefense_NegativeBaseNotLoweredBelowMinus50()
    {
        var r = EnemyCalculator.Apply(MakeEnemy(magicDefense: -40),
            new DebuffSelection { MagicDefenseDown = MagicDefenseDownEffect.Shattersoul, Malaise = Indi(3) });
        r.MagicDefenseDownTotal.Should().Be(13);
        r.MagicDefense.Should().Be(-50);
    }

    [Fact]
    public void MagicDefense_MinusFiftyBaseIsValid()
    {
        var r = EnemyCalculator.Apply(MakeEnemy(magicDefense: -50), DebuffSelection.None);
        r.MagicDefense.Should().Be(-50);
    }

    // ---- Validation: Enemy (2.1) ----

    [Fact]
    public void NullArguments_Throw()
    {
        FluentActions.Invoking(() => EnemyCalculator.Apply(null!, DebuffSelection.None))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => EnemyCalculator.Apply(MakeEnemy(), null!))
            .Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(-1, 0, 0, 0, 1)]
    [InlineData(0, -1, 0, 0, 1)]
    [InlineData(0, 0, -1, 0, 1)]
    [InlineData(0, 0, 0, -51, 1)]
    [InlineData(0, 0, 0, 0, 0)]
    public void InvalidEnemy_Throws(int defense, int evasion, int magicEvasion, int magicDefense, int level)
    {
        FluentActions.Invoking(() => EnemyCalculator.Apply(
                MakeEnemy(defense, evasion, magicEvasion, magicDefense, level: level), DebuffSelection.None))
            .Should().Throw<ArgumentOutOfRangeException>();
    }

    // ---- Validation: DebuffSelection (7.3) ----

    public static TheoryData<string, DebuffSelection> InvalidOutOfRangeSelections => new()
    {
        { "SluggishDazeLevel", new DebuffSelection { SluggishDazeLevel = -1 } },
        { "SluggishDazeLevel", new DebuffSelection { SluggishDazeLevel = 11 } },
        { "LethargicDazeLevel", new DebuffSelection { LethargicDazeLevel = 11 } },
        { "WeakenedDazeLevel", new DebuffSelection { WeakenedDazeLevel = -1 } },
        { "DefenseDownCustomPercent", new DebuffSelection { DefenseDown = DefenseDownEffect.Custom, DefenseDownCustomPercent = 100.01m } },
        { "DefenseDownCustomPercent", new DebuffSelection { DefenseDown = DefenseDownEffect.Custom, DefenseDownCustomPercent = -1m } },
        { "AngonMeritBonus", new DebuffSelection { DefenseDown = DefenseDownEffect.Angon, AngonMeritBonus = 6 } },
        { "AngonMeritBonus", new DebuffSelection { DefenseDown = DefenseDownEffect.Angon, AngonMeritBonus = -1 } },
        { "EvasionDownPotency", new DebuffSelection { EvasionDown = EvasionDownEffect.Distract, EvasionDownPotency = -1 } },
        { "EvasionDownPotency", new DebuffSelection { EvasionDown = EvasionDownEffect.Custom, EvasionDownPotency = -5 } },
        { "FrazzlePotency", new DebuffSelection { Frazzle = FrazzleTier.Frazzle, FrazzlePotency = -1 } },
        { "MagicDefenseDownCustom", new DebuffSelection { MagicDefenseDown = MagicDefenseDownEffect.Custom, MagicDefenseDownCustom = -1 } },
        { "Frailty", new DebuffSelection { Frailty = new GeomancyDebuff(GeomancySource.Geocolure, 14.9m) } },
        { "Frailty", new DebuffSelection { Frailty = new GeomancyDebuff(GeomancySource.Geocolure, 2.6m) } },
        { "Torpor", new DebuffSelection { Torpor = new GeomancyDebuff(GeomancySource.Geocolure, 51) } },
        { "Torpor", new DebuffSelection { Torpor = new GeomancyDebuff(GeomancySource.Geocolure, 0) } },
        { "Languor", new DebuffSelection { Languor = new GeomancyDebuff(GeomancySource.Indicolure, 51) } },
        { "Malaise", new DebuffSelection { Malaise = new GeomancyDebuff(GeomancySource.Indicolure, 2) } },
        { "Malaise", new DebuffSelection { Malaise = new GeomancyDebuff(GeomancySource.Indicolure, 16) } },
    };

    [Theory]
    [MemberData(nameof(InvalidOutOfRangeSelections))]
    public void InvalidSelection_ThrowsOutOfRange_NamingMember(string member, DebuffSelection selection)
    {
        FluentActions.Invoking(() => EnemyCalculator.Apply(MakeEnemy(), selection))
            .Should().Throw<ArgumentOutOfRangeException>().Which.ParamName.Should().Contain(member);
    }

    public static TheoryData<string, DebuffSelection> InvalidArgumentSelections => new()
    {
        { "DefenseDownCustomPercent", new DebuffSelection { DefenseDown = DefenseDownEffect.Custom } },
        { "DefenseDownCustomPercent", new DebuffSelection { DefenseDown = DefenseDownEffect.ArmorBreak, DefenseDownCustomPercent = 10m } },
        { "AngonMeritBonus", new DebuffSelection { DefenseDown = DefenseDownEffect.ArmorBreak, AngonMeritBonus = 1 } },
        { "AngonMeritBonus", new DebuffSelection { AngonMeritBonus = 3 } },
        { "EvasionDownPotency", new DebuffSelection { EvasionDown = EvasionDownEffect.Custom } },
        { "EvasionDownPotency", new DebuffSelection { EvasionDown = EvasionDownEffect.ShieldBreak, EvasionDownPotency = 40 } },
        { "EvasionDownPotency", new DebuffSelection { EvasionDownPotency = 10 } },
        { "FrazzlePotency", new DebuffSelection { FrazzlePotency = 10 } },
        { "MagicDefenseDownCustom", new DebuffSelection { MagicDefenseDown = MagicDefenseDownEffect.Custom } },
        { "MagicDefenseDownCustom", new DebuffSelection { MagicDefenseDown = MagicDefenseDownEffect.TearingGust, MagicDefenseDownCustom = 5 } },
        { "Torpor", new DebuffSelection { Torpor = new GeomancyDebuff(GeomancySource.Geocolure, 20.5m) } },
        { "Malaise", new DebuffSelection { Malaise = new GeomancyDebuff(GeomancySource.Geocolure, 10.5m) } },
        { "Frailty", new DebuffSelection { Frailty = new GeomancyDebuff(GeomancySource.Indicolure, null, GeomancyPlusItem.None, GeomancyEnhancement.BlazeOfGlory) } },
        { "Languor", new DebuffSelection { Languor = new GeomancyDebuff(GeomancySource.Indicolure, null, GeomancyPlusItem.None, GeomancyEnhancement.BlazeOfGlory) } },
        { "Torpor", new DebuffSelection { Torpor = new GeomancyDebuff(GeomancySource.Geocolure, null, GeomancyPlusItem.None, GeomancyEnhancement.Entrust) } },
    };

    [Theory]
    [MemberData(nameof(InvalidArgumentSelections))]
    public void InvalidSelection_ThrowsArgumentException_NamingMember(string member, DebuffSelection selection)
    {
        FluentActions.Invoking(() => EnemyCalculator.Apply(MakeEnemy(), selection))
            .Should().Throw<ArgumentException>().Which.ParamName.Should().Contain(member);
    }

    // ---- Errata N1: Entrust only with an Indicolure ----

    [Theory]
    [InlineData("Frailty")]
    [InlineData("Torpor")]
    [InlineData("Languor")]
    [InlineData("Malaise")]
    public void N1_EntrustWithGeocolure_ThrowsArgumentException(string spell)
    {
        var g = new GeomancyDebuff(GeomancySource.Geocolure, null, GeomancyPlusItem.None, GeomancyEnhancement.Entrust);
        var selection = spell switch
        {
            "Frailty" => new DebuffSelection { Frailty = g },
            "Torpor" => new DebuffSelection { Torpor = g },
            "Languor" => new DebuffSelection { Languor = g },
            _ => new DebuffSelection { Malaise = g },
        };
        FluentActions.Invoking(() => EnemyCalculator.Apply(MakeEnemy(), selection))
            .Should().ThrowExactly<ArgumentException>().Which.ParamName.Should().Contain(spell);
    }

    // ---- Errata N2: point potencies 0–9999, no overflow, never above base ----

    public static TheoryData<string, DebuffSelection> N2OverCapSelections => new()
    {
        { "EvasionDownPotency", new DebuffSelection { EvasionDown = EvasionDownEffect.Custom, EvasionDownPotency = 10000 } },
        { "EvasionDownPotency", new DebuffSelection { EvasionDown = EvasionDownEffect.DistractIII, EvasionDownPotency = int.MaxValue } },
        { "EvasionDownPotency", new DebuffSelection { EvasionDown = EvasionDownEffect.Feint, EvasionDownPotency = int.MinValue } },
        { "FrazzlePotency", new DebuffSelection { Frazzle = FrazzleTier.FrazzleIII, FrazzlePotency = 10000 } },
        { "FrazzlePotency", new DebuffSelection { Frazzle = FrazzleTier.Frazzle, FrazzlePotency = int.MaxValue } },
        { "MagicDefenseDownCustom", new DebuffSelection { MagicDefenseDown = MagicDefenseDownEffect.Custom, MagicDefenseDownCustom = 10000 } },
        { "MagicDefenseDownCustom", new DebuffSelection { MagicDefenseDown = MagicDefenseDownEffect.Custom, MagicDefenseDownCustom = int.MaxValue } },
        { "Torpor", new DebuffSelection { Torpor = new GeomancyDebuff(GeomancySource.Geocolure, 10000) } },
        { "Languor", new DebuffSelection { Languor = new GeomancyDebuff(GeomancySource.Geocolure, decimal.MaxValue) } },
        { "Malaise", new DebuffSelection { Malaise = new GeomancyDebuff(GeomancySource.Geocolure, -1) } },
    };

    [Theory]
    [MemberData(nameof(N2OverCapSelections))]
    public void N2_PointPotencyOutside0To9999_ThrowsOutOfRange(string member, DebuffSelection selection)
    {
        FluentActions.Invoking(() => EnemyCalculator.Apply(MakeEnemy(), selection))
            .Should().Throw<ArgumentOutOfRangeException>().Which.ParamName.Should().Contain(member);
    }

    [Fact]
    public void N2_MaxPotencies_StackWithoutOverflow_EvasionClampedToZero()
    {
        var r = EnemyCalculator.Apply(MakeEnemy(evasion: 100), new DebuffSelection
        {
            EvasionDown = EvasionDownEffect.Custom,
            EvasionDownPotency = 9999,
            LethargicDazeLevel = 10,
            Torpor = Geo(item: GeomancyPlusItem.Idris, enhancement: GeomancyEnhancement.Bolster),
        });
        r.EvasionDownTotal.Should().Be(9999 + 44 + 200);
        r.Evasion.Should().Be(0);
    }

    [Fact]
    public void N2_MaxPotencies_MagicEvasionClampedToZero()
    {
        var r = EnemyCalculator.Apply(MakeEnemy(magicEvasion: 100), new DebuffSelection
        {
            Frazzle = FrazzleTier.FrazzleIII,
            FrazzlePotency = 9999,
            WeakenedDazeLevel = 10,
            Languor = Geo(item: GeomancyPlusItem.Idris, enhancement: GeomancyEnhancement.Bolster),
        });
        r.MagicEvasionDownTotal.Should().Be(9999 + 30 + 200);
        r.MagicEvasion.Should().Be(0);
    }

    [Fact]
    public void N2_MaxPotencies_MagicDefenseClampedToMinus50()
    {
        var r = EnemyCalculator.Apply(MakeEnemy(magicDefense: -50), new DebuffSelection
        {
            MagicDefenseDown = MagicDefenseDownEffect.Custom,
            MagicDefenseDownCustom = 9999,
            Malaise = Geo(item: GeomancyPlusItem.Idris, enhancement: GeomancyEnhancement.Bolster),
        });
        r.MagicDefenseDownTotal.Should().Be(9999 + 90);
        r.MagicDefense.Should().Be(-50);
    }

    [Fact]
    public void N2_LargeBaseValues_NoOverflow_NeverAboveBase()
    {
        var enemy = MakeEnemy(defense: int.MaxValue, evasion: int.MaxValue, magicEvasion: int.MaxValue, magicDefense: int.MaxValue);
        var r = EnemyCalculator.Apply(enemy, new DebuffSelection
        {
            Dia = DiaTier.Dia,
            EvasionDown = EvasionDownEffect.Custom,
            EvasionDownPotency = 9999,
            Frazzle = FrazzleTier.Frazzle,
            FrazzlePotency = 9999,
            MagicDefenseDown = MagicDefenseDownEffect.Custom,
            MagicDefenseDownCustom = 9999,
        });
        // 2147483647 x 920/1024 = 1929379840 - 0.8984375 = 1929379839.1015625 -> 1929379839
        r.Defense.Should().Be(1929379839);
        r.Evasion.Should().Be(int.MaxValue - 9999);
        r.MagicEvasion.Should().Be(int.MaxValue - 9999);
        r.MagicDefense.Should().Be(int.MaxValue - 9999);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(37)]
    [InlineData(5000)]
    public void N2_ResultNeverAboveBase_WithZeroPotencies(int baseValue)
    {
        var r = EnemyCalculator.Apply(MakeEnemy(defense: baseValue, evasion: baseValue, magicEvasion: baseValue, magicDefense: baseValue),
            new DebuffSelection
            {
                DefenseDown = DefenseDownEffect.Custom, DefenseDownCustomPercent = 0m,
                EvasionDown = EvasionDownEffect.Custom, EvasionDownPotency = 0,
                Frazzle = FrazzleTier.FrazzleIII, FrazzlePotency = 0,
                MagicDefenseDown = MagicDefenseDownEffect.Custom, MagicDefenseDownCustom = 0,
            });
        r.Defense.Should().Be(baseValue);
        r.Evasion.Should().Be(baseValue);
        r.MagicEvasion.Should().Be(baseValue);
        r.MagicDefense.Should().Be(baseValue);
    }

    [Fact]
    public void DebuffSelectionNone_IsAllDefaults()
    {
        var n = DebuffSelection.None;
        n.Dia.Should().Be(DiaTier.None);
        n.LightShot.Should().BeFalse();
        n.SluggishDazeLevel.Should().Be(0);
        n.DefenseDown.Should().Be(DefenseDownEffect.None);
        n.DefenseDownCustomPercent.Should().BeNull();
        n.AngonMeritBonus.Should().Be(0);
        n.Frailty.Should().BeNull();
        n.EvasionDown.Should().Be(EvasionDownEffect.None);
        n.EvasionDownPotency.Should().BeNull();
        n.Torpor.Should().BeNull();
        n.LethargicDazeLevel.Should().Be(0);
        n.WeakenedDazeLevel.Should().Be(0);
        n.Frazzle.Should().Be(FrazzleTier.None);
        n.FrazzlePotency.Should().BeNull();
        n.Languor.Should().BeNull();
        n.MagicDefenseDown.Should().Be(MagicDefenseDownEffect.None);
        n.MagicDefenseDownCustom.Should().BeNull();
        n.Malaise.Should().BeNull();
    }
}
