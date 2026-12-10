using System.Text.Json;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Enemies.Models;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Gear.Model;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Jobs.Models;
using FFXIGearOptimizer.Core.Jobs.Services;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Mechanics.Services;
using FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.Core.Repositories;
using FFXIGearOptimizer.Tests.Builder;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace FFXIGearOptimizer.Tests.Gear;

/// <summary>
/// Gear weather stats ("Rainy weather: Accuracy+30") count only under the player's own Storm / Storm II of the
/// weather's element, and the calculator, the gear builder and the hill-climb all see the same thing.
/// </summary>
public class GearWeatherTests
{
    private static readonly List<string> AllJobs = ["all"];

    private static GearItem WeatherGloves(int accuracy = 0) => new Hands
    {
        Name = "Weather Gloves", Type = "Hands", Jobs = AllJobs, Accuracy = accuracy,
        WeatherStats = new() { ["Water"] = new() { ["Accuracy"] = 30, ["Regen"] = 2 } },
    };

    private static GearItem PlainGloves() => new Hands { Name = "Plain Gloves", Type = "Hands", Jobs = AllJobs, Accuracy = 20 };

    private static BuffState Storm(string element, bool storm = true, bool storm2 = false, bool klimaform = false) =>
        new() { Storm = storm, Storm2 = storm2, Klimaform = klimaform, StormElement = element };

    [Theory]
    [InlineData(true, false, false, "Water", "Water")]
    [InlineData(false, true, false, "water", "Water")]
    [InlineData(true, false, false, "Fire", "Fire")]
    [InlineData(false, false, false, "Water", null)]   // no storm, no weather
    [InlineData(false, false, true, "Water", null)]    // Klimaform alone makes no weather
    [InlineData(true, false, false, "None", null)]
    [InlineData(true, false, false, "Lightning", null)] // not a storm element name
    public void ActiveElement_NeedsAStormAndAnElement(bool storm, bool storm2, bool klimaform, string element, string? expected)
    {
        GearWeather.ActiveElement(Storm(element, storm, storm2, klimaform)).Should().Be(expected);
        GearWeather.ActiveElement(null).Should().BeNull();
        new BuffState().StormElement.Should().Be(GearWeather.None);
    }

    [Fact]
    public void Fold_AddsTheElementsStats_KeepsTheType_AndLeavesNoWeather()
    {
        var gloves = WeatherGloves(accuracy: 5);

        var folded = GearWeather.Fold(gloves, "Water");

        folded.Should().BeOfType<Hands>();
        folded.Accuracy.Should().Be(35);
        folded.AdditionalData!["Regen"].GetDouble().Should().Be(2);
        folded.WeatherStats.Should().BeNull("folded stats must not be added twice");
        gloves.Accuracy.Should().Be(5, "the original item is unchanged");
        gloves.AdditionalData.Should().BeNull();

        GearWeather.Fold(gloves, "Fire").Should().BeSameAs(gloves);
        GearWeather.Fold(gloves, (string?)null).Should().BeSameAs(gloves);
    }

    [Fact]
    public void GearStatReader_CountsWeatherStats_ForTheGivenElementOnly()
    {
        var gloves = WeatherGloves();
        var regen = BuilderStatCatalog.Get("Regen");

        GearStatReader.Contribution(gloves, regen).Should().Be(0);
        GearStatReader.Contribution(gloves, regen, "Water").Should().Be(2);
        GearStatReader.Contribution(gloves, regen, "Fire").Should().Be(0);
        GearStatReader.Get(gloves, "Accuracy", "Water").Should().Be(30);
    }

    [Theory]
    [InlineData(null, "Plain Gloves")]
    [InlineData("Fire", "Plain Gloves")]
    [InlineData("Water", "Weather Gloves")]
    public async Task Builder_PicksTheWeatherItem_OnlyUnderTheMatchingStorm(string? stormElement, string expected)
    {
        var gear = new Dictionary<string, List<GearItem>>
        {
            ["hands"] =
            [
                new Hands { Name = "Weather Gloves", Type = "Hands", Jobs = ["WHM"], WeatherStats = new() { ["Water"] = new() { ["Regen"] = 3 } } },
                new Hands { Name = "Plain Gloves", Type = "Hands", Jobs = ["WHM"], AdditionalData = new() { ["Regen"] = JsonSerializer.SerializeToElement(1) } },
            ],
        };
        var request = GearBuilderSearchTests.Request([new StatGoal("Regen", StatGoalKind.Maximize)]) with { StormElement = stormElement };

        var result = await GearBuilderSearchTests.Service(gear).BuildAsync(request, ct: TestContext.Current.CancellationToken);

        result.BestSet["hands"]?.Name.Should().Be(expected);
        result.Totals.Single(t => t.StatId == "Regen").Raw.Should().Be(stormElement == "Water" ? 3 : 1);
    }

    [Fact]
    public void Wire_RoundTrips_WeatherStats_AndTheStormElement()
    {
        var gloves = WeatherGloves();
        var buffs = Storm("Water", storm: false, storm2: true);
        var request = new OptimizationRequest(
            [new OptimizationObjective("Accuracy", OptimizationTarget.Maximize, 1)], [], [], "WAR", "NONE", 99, 0, 0,
            new Dictionary<string, GearItem?>());
        var ctx = new HillClimbRunContext(request, buffs, new DebuffState(), "WAR", "NONE", null, 1000, null, false,
            new Dictionary<string, IReadOnlyList<GearItem?>> { ["hands"] = [null, gloves] });

        var host = new HillClimbWorkerHost(new HillClimbEvaluatorCore(new FFXIGearOptimizer.Tests.Mechanics.TestStatSource()));
        host.Start(HillClimbWire.SerializeStart(Guid.NewGuid(), ctx));

        host.Context!.Buffs.StormElement.Should().Be("Water");
        host.Context.Buffs.Storm2.Should().BeTrue();
        var received = host.Context.Candidates["hands"][1]!;
        received.WeatherStats.Should().BeEquivalentTo(gloves.WeatherStats);

        // A single item sent as JSON (not in the run's list) keeps them too.
        var json = JsonSerializer.Serialize(gloves, HillClimbWire.Options);
        JsonSerializer.Deserialize<GearItem>(json, HillClimbWire.Options)!.WeatherStats.Should().BeEquivalentTo(gloves.WeatherStats);

        // The buff snapshot a run takes keeps the element.
        buffs.Clone().StormElement.Should().Be("Water");
    }
}

/// <summary>The shipped data: Shigure Tekko +1's "Rainy weather: Accuracy+30 Attack+30" under the player's storm.</summary>
public class GearWeatherDataTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{

    /// <summary>
    /// The hill climb reads Shigure Tekko +1 from the engine, whose item effects carry its weather stats: Accuracy +30 under the
    /// player's water storm only, the same in a worker as locally, and narrowing always keeps it.
    /// </summary>
    [Fact]
    [Trait("Category", "Data")]
    public async Task HillClimb_Worker_SeesTheSameWeatherFitness_AsTheCore()
    {
        var tekko = (await factory.Services.GetRequiredService<IGearService>().GetEquipmentBySlot("hands"))
            .Single(i => i.Name == "Shigure Tekko +1");
        var core = new HillClimbEvaluatorCore(factory.Services.GetRequiredService<IHillClimbStatSource>());
        var request = new OptimizationRequest(
            [new OptimizationObjective("Accuracy", OptimizationTarget.Maximize, 1)], [], [], "NIN", "WAR", 99, 0, 0,
            new Dictionary<string, GearItem?>());
        var empty = new[] { "main", "sub", "ranged", "ammo", "head", "neck", "ear1", "ear2", "body", "hands", "ring1", "ring2", "back", "waist", "legs", "feet" }
            .ToDictionary(s => s, _ => (GearItem?)null);

        async Task<(double? Core, double? Worker, bool Kept)> Fitness(BuffState buffs)
        {
            var ctx = new HillClimbRunContext(request, buffs, new DebuffState(), "NIN", "WAR", null, 1000, null, false,
                new Dictionary<string, IReadOnlyList<GearItem?>> { ["hands"] = [null, tekko] });
            var runId = Guid.NewGuid();
            var host = new HillClimbWorkerHost(core);
            host.Start(HillClimbWire.SerializeStart(runId, ctx));
            var batch = HillClimbWire.SerializeCandidates(runId, HillClimbItemIndex.For(ctx), empty, "hands", [tekko]);
            var (_, fitness) = HillClimbWire.DeserializeResult(await host.EvaluateCandidatesAsync(batch));
            return ((await core.EvaluateCandidateAsync(ctx, empty, "hands", tekko))?[0], fitness[0]?[0], core.RunStats(ctx).AlwaysKeep(tekko, "hands"));
        }

        var water = await Fitness(new BuffState { Storm = true, StormElement = "Water" });
        var fire = await Fitness(new BuffState { Storm = true, StormElement = "Fire" });

        water.Worker.Should().Be(water.Core);
        fire.Worker.Should().Be(fire.Core);
        (water.Core - fire.Core).Should().Be(30);
        water.Kept.Should().BeTrue();
    }
}
