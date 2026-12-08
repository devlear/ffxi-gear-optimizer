using AwesomeAssertions;
using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Jobs.Services;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.Engine;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace FFXIGearOptimizer.Tests.EngineAdapter;

/// <summary>
/// The engine calculator's player, the gear stats the engine does not compute (warned), the casting-time stats the app reads,
/// and PlayerState on the engine. The items are the shipped ones, so their conditional stats are the real data.
/// </summary>
[Trait("Category", "Data")]
public class EngineCalculatorTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private async Task<GearItem> ItemAsync(string slot, string name) =>
        (await factory.Services.GetRequiredService<IGearService>().GetEquipmentBySlot(slot)).First(i => i.Name2 == name || i.Name == name);

    private static List<KeyValuePair<string, GearItem?>> Gear(params (string Slot, GearItem Item)[] items) =>
        items.Select(i => new KeyValuePair<string, GearItem?>(i.Slot, i.Item)).ToList();

    // ---- gear stats the engine does not compute ----

    [Fact]
    public async Task WeatherStats_TheEngineComputes_AreNotWarned()
    {
        // Shigure Tekko +1's water-weather Accuracy and Attack are engine item effects (ItemEffectCatalog §2.3).
        var tekko = await ItemAsync("hands", "Shigure Tekko +1");
        var gear = Gear(("hands", tekko));

        EngineMapping.GearCoverageWarnings(gear, new BuffState { Storm = true, StormElement = "Water" }).Should().BeEmpty();

        var calculator = TestEngine.Calculator;
        var wet = calculator.ComputePlayer(calculator.CreateSetup("NIN", "WAR", new BuffState { Storm = true, StormElement = "Water" }), gear);
        var dry = calculator.ComputePlayer(calculator.CreateSetup("NIN", "WAR", new BuffState { Storm = true, StormElement = "Fire" }), gear);
        (wet.Stats![Stat.Accuracy] - dry.Stats![Stat.Accuracy]).Should().Be(30);
        wet.Warnings.Should().NotContain(w => w.Message.Contains("weather stats"));
    }

    [Theory]
    [InlineData("waist", "Tempest Belt", "Wind", "Gear Haste +6")]
    [InlineData("ear1", "Colossus's Earring", "Light", "PDT -2")]
    [InlineData("main", "Pouwhenua +1", "Light", "Regen +3")]
    public async Task WeatherStats_TheEngineDoesNotCompute_AreWarned_OnlyUnderAStormOfTheirElement(string slot, string name, string element, string described)
    {
        var item = await ItemAsync(slot, name);
        var gear = Gear((slot, item));

        var matching = EngineMapping.GearCoverageWarnings(gear, new BuffState { Storm = true, StormElement = element });
        var other = EngineMapping.GearCoverageWarnings(gear, new BuffState { Storm = true, StormElement = "Fire" });

        matching.Should().ContainSingle(w => w.Subject == $"{slot}: {name}" && w.Message.Contains($"{element} weather")
                                             && w.Message.Contains(described));
        other.Should().BeEmpty();
        EngineMapping.GearCoverageWarnings(gear, null).Should().BeEmpty();
    }

    [Fact]
    public async Task WeatherStats_Mixed_WarnOnlyTheKeysTheEngineSkips()
    {
        // Diabolos's Torque: Ranged Accuracy -8 and Ranged Attack +8 in dark weather, both engine item effects.
        var torque = await ItemAsync("neck", "Diabolos's Torque");
        EngineMapping.GearCoverageWarnings(Gear(("neck", torque)), new BuffState { Storm = true, StormElement = "Dark" }).Should().BeEmpty();
    }

    [Fact]
    public async Task AbilityStats_AreWarned_ExceptTheSpellcastingTimeTheAppReads()
    {
        var vishap = await ItemAsync("feet", "Vishap Greaves +3");
        var academic = await ItemAsync("feet", "Academic's Loafers +3");

        var jumps = EngineMapping.GearCoverageWarnings(Gear(("feet", vishap)), null);
        var grimoire = EngineMapping.GearCoverageWarnings(Gear(("feet", academic)), null);

        jumps.Should().ContainSingle().Which.Message.Should().Contain("All Jumps").And.Contain("Accuracy +30");
        grimoire.Should().ContainSingle().Which.Message.Should().Contain("Magic Accuracy +20").And.NotContain("Spellcasting");
    }

    [Fact]
    public async Task Ear2Stats_AreTheEngines_AndNotWarned()
    {
        var balder = await ItemAsync("ear2", "Balder Earring +1");

        EngineMapping.GearCoverageWarnings(Gear(("ear2", balder)), null).Should().BeEmpty();
        EngineMapping.GearCoverageWarnings(Gear(("ear1", balder)), null).Should().BeEmpty();

        var calculator = TestEngine.Calculator;
        var setup = calculator.CreateSetup("WAR", "SAM", null);
        var right = calculator.ComputePlayer(setup, Gear(("ear2", balder)));
        var left = calculator.ComputePlayer(setup, Gear(("ear1", balder)));
        (right.Stats![Stat.QuadAttack] - left.Stats![Stat.QuadAttack]).Should().Be(1, "Balder Earring +1 has Quad Attack +1 in the right ear only");
    }

    [Fact]
    public async Task ComputePlayer_CarriesTheCoverageWarnings_AndTheUnknownItems()
    {
        var vishap = await ItemAsync("feet", "Vishap Greaves +3");
        var calculator = TestEngine.Calculator;
        var setup = calculator.CreateSetup("DRG", "SAM", null);

        var player = calculator.ComputePlayer(setup, Gear(("feet", vishap), ("head", new GearItem { Name = "Old Hat QA", Name2 = "Old Hat QA" })));

        player.Ok.Should().BeTrue();
        player.Warnings.Should().Contain(w => w.Subject.Contains("Old Hat QA"));
        player.Warnings.Should().Contain(w => w.Message.Contains("All Jumps"));
        player.EmptiedSlots.Should().Equal(GearSlot.Head);
    }

    // ---- setups ----

    [Fact]
    public void BadJobs_GiveAnError_NotAnException()
    {
        var setup = TestEngine.Calculator.CreateSetup("XYZ", "SAM", null);
        var player = TestEngine.Calculator.ComputePlayer(setup, []);

        setup.Ok.Should().BeFalse();
        setup.Error.Should().NotBeNullOrWhiteSpace();
        player.Ok.Should().BeFalse();
        player.Error.Should().Be(setup.Error);
    }

    [Fact]
    public void Klimaform_AndFutae_AreWarned_ForJobsThatCannotUseThem()
    {
        var buffs = new BuffState { Klimaform = true, Ebullience = true, Futae = true };

        TestEngine.Calculator.CreateSetup("WAR", "SAM", buffs).Warnings.Select(w => w.Subject)
            .Should().Contain(["Klimaform", "Ebullience", "Futae"]);
        TestEngine.Calculator.CreateSetup("BLM", "SCH", buffs).Warnings.Select(w => w.Subject)
            .Should().NotContain(["Klimaform", "Ebullience"]).And.Contain("Futae");
        TestEngine.Calculator.CreateSetup("NIN", "WAR", buffs).Warnings.Select(w => w.Subject)
            .Should().NotContain("Futae");
    }

    // ---- what the app reads ----

    [Fact]
    public async Task TimingStats_AreNamedTheWaySpellTimingReadsThem()
    {
        var cuirass = await ItemAsync("body", "Fallen's Cuirass +3");
        var academic = await ItemAsync("feet", "Academic's Loafers +3");
        var calculator = TestEngine.Calculator;
        var setup = calculator.CreateSetup("DRK", "SAM", new BuffState { Haste2 = true });
        var gear = Gear(("body", cuirass), ("feet", academic));

        var player = calculator.ComputePlayer(setup, gear);
        var timing = EngineCalculator.TimingStats(player, gear);

        timing["Fast Cast"].Should().Be(player.Stats![Stat.FastCast]).And.BeGreaterThanOrEqualTo(10);
        timing["Gear Haste"].Should().Be(player.Stats[Stat.GearHaste]);
        timing["Magic Haste"].Should().BeApproximately(player.Stats[Stat.MagicHaste] / 100, 1e-12).And.BeGreaterThan(0.2, "Haste II");
        timing["Grimoire: Spellcasting Time%"].Should().Be(-12);
    }

    [Fact]
    public async Task Attributes_ShowPdtBeyondDt_SoPdtPlusDtIsTheEnginesPhysicalDamageTaken()
    {
        var gear = Gear(("head", await ItemAsync("head", "Nyame Helm")), ("body", await ItemAsync("body", "Nyame Mail")));
        var player = TestEngine.Calculator.ComputePlayer(TestEngine.Calculator.CreateSetup("WAR", "SAM", null), gear);

        var attributes = PlayerState.ToAttributes(player.Stats!, player.Gear!);

        attributes.DT.Should().Be((int)player.Stats![Stat.DamageTaken]).And.BeLessThan(0);
        (attributes.PDT + attributes.DT).Should().Be((int)player.Stats[Stat.PhysicalDamageTaken]);
        attributes.STR.Should().Be((int)player.Stats[Stat.STR]);
        attributes.Haste.Should().Be((int)Math.Round(player.Stats[Stat.HasteTotal]));
    }

    // ---- PlayerState on the engine ----

    private static (PlayerState State, OptimizerState Options) EngineState()
    {
        var options = new OptimizerState();
        var state = new PlayerState(new Mock<ISkillService>().Object, TestEngine.Calculator, options, TestStaticData.JobData())
        {
            MainJob = "war", SubJob = "sam",
        };
        return (state, options);
    }

    [Fact]
    public void PlayerState_TakesItsStatsFromTheEngine_AndTheBuffsReachIt()
    {
        var (state, options) = EngineState();
        int hasteBefore = state.FinalStats.Haste;

        options.Buffs.Haste2 = true;
        options.NotifyChanged();

        state.EnginePlayer.Should().NotBeNull();
        state.FinalStats.STR.Should().Be((int)state.EnginePlayer!.Stats![Stat.STR]);
        state.FinalStats.Haste.Should().BeGreaterThan(hasteBefore);
        state.StatValue("Store TP").Should().Be(state.EnginePlayer.Stats[Stat.StoreTP]);
        state.StatValue("Weapon Skill Damage Not A Stat QA").Should().BeNull();
    }

    [Fact]
    public void PlayerState_UnknownItem_IsWarned_AndCountsAsEmpty()
    {
        var (state, _) = EngineState();
        int strBefore = state.FinalStats.STR;

        state.Equipment["head"].EquippedItem = new GearItem { Name = "Old Hat QA", Name2 = "Old Hat QA", STR = 50 };

        state.EngineWarnings.Should().Contain(w => w.Subject.Contains("Old Hat QA"));
        state.FinalStats.STR.Should().Be(strBefore);
    }
}
