using AwesomeAssertions;
using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Mechanics.Services;

namespace FFXIGearOptimizer.Tests.Mechanics;

/// <summary>
/// The debuff totals the app shows (Debuffs dialog) come from the engine (spec 03). Numbers are spec 03 §6's worked
/// examples, entered the way the app's dialogs and party panels set them.
/// </summary>
public class DebuffServiceTests
{
    private readonly DebuffService _service = new();

    [Fact]
    public void Example1_DiaIII_LightShot()
    {
        _service.GetTotalDefenseReduction(new DebuffState { DiaLevel = "Dia III", LightShot = true })
            .Should().Be(0.23046875);
    }

    [Fact]
    public void Example2_DiaII_BoxStep5_ArmorBreak()
    {
        _service.GetTotalDefenseReduction(new DebuffState { DiaLevel = "Dia II", BoxStepLevel = 5, DefenseDownEffect = "Armor Break" })
            .Should().Be(0.53234375);
    }

    [Fact]
    public void Example4_GeoFrailty_BaguaCharmPlus2_BlazeOfGlory_DiaIII()
    {
        var buffs = new BuffState { Geo = "Frailty", GeoPlus = 7, BlazeOfGlory = true };

        _service.GetTotalDefenseReduction(new DebuffState { DiaLevel = "Dia III" }, buffs).Should().Be(0.708125);
    }

    [Fact]
    public void Example5_DistractIII_BolsteredTorpor_Idris()
    {
        var buffs = new BuffState { Geo = "Torpor", GeoPlus = 10, Bolster = true };

        _service.GetTotalEvasionReduction(new DebuffState { EvasionDownEffect = "Distract III" }, buffs).Should().Be(330);
    }

    [Fact]
    public void Example7_GeoLanguor_BaguaCharmPlus2_BlazeOfGlory()
    {
        var buffs = new BuffState { Geo = "Languor", GeoPlus = 7, BlazeOfGlory = true };

        _service.GetTotalMagicEvasionReduction(new DebuffState(), buffs).Should().Be(127);
    }

    [Fact]
    public void Example8a_GeoMalaise_Idris_SwoopingFrenzy()
    {
        var buffs = new BuffState { Geo = "Malaise", GeoPlus = 10 };

        _service.GetTotalMagicDefenseReduction(new DebuffState { DefenseDownEffect = "Swooping Frenzy" }, buffs).Should().Be(70);
    }

    [Fact]
    public void Example9_LightShotWithoutDia_LowersNothing_AndWarns()
    {
        var debuffs = new DebuffState { LightShot = true };

        _service.GetTotalDefenseReduction(debuffs).Should().Be(0);
        _service.GetWarnings(debuffs).Should().ContainSingle(w => w.Subject.Contains("Light Shot"));
    }

    [Fact]
    public void NoDebuffs_NoReduction_NoWarnings()
    {
        var none = new DebuffState();

        _service.GetTotalDefenseReduction(none).Should().Be(0);
        _service.GetTotalEvasionReduction(none).Should().Be(0);
        _service.GetTotalMagicDefenseReduction(none).Should().Be(0);
        _service.GetTotalMagicEvasionReduction(none).Should().Be(0);
        _service.GetWarnings(none).Should().BeEmpty();
    }
}
