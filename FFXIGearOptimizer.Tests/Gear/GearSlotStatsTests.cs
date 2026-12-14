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
/// Slot stats ("Right ear: "Double Attack"+7%") count only where the item sits in that slot (ear1 = left ear,
/// ear2 = right ear, main = main hand); ability stats ("Grimoire: Magic Accuracy+31") are never base stats.
/// </summary>
public class GearSlotStatsTests
{
    private static readonly List<string> AllJobs = ["all"];

    // Boii Earring as the enricher writes it: no base stats, "Right ear: "Double Attack"+7% / "Subtle Blow"+5".
    private static GearItem BoiiEarring() => new Earring
    {
        Name = "Boii Earring", Type = "Earring", Jobs = AllJobs,
        SlotStats = new() { ["ear2"] = new() { ["DA"] = 7, ["Subtle Blow"] = 5 } },
    };

    private static GearItem PlainEarring(string name, int da = 0) =>
        new Earring { Name = name, Type = "Earring", Jobs = AllJobs, DoubleAttack = da };

    [Fact]
    public void Fold_AddsTheSlotsStats_KeepsTheType_AndLeavesNoSlotStats()
    {
        var boii = BoiiEarring();

        var folded = GearSlotStats.Fold(boii, "ear2");

        folded.Should().BeOfType<Earring>();
        folded.DoubleAttack.Should().Be(7);
        folded.SubtleBlow.Should().Be(5);
        folded.SlotStats.Should().BeNull("folded stats must not be added twice");
        boii.DoubleAttack.Should().Be(0, "the original item is unchanged");

        GearSlotStats.Fold(boii, "ear1").Should().BeSameAs(boii);
        GearSlotStats.Fold(boii, null).Should().BeSameAs(boii);
        GearSlotStats.Has(boii).Should().BeTrue();
        GearSlotStats.Has(PlainEarring("Plain")).Should().BeFalse();
    }

    [Fact]
    public void GearStatReader_CountsSlotStats_ForTheGivenSlotOnly()
    {
        var ebers = new Earring
        {
            Name = "Ebers Earring", Type = "Earring", Jobs = AllJobs,
            SlotStats = new() { ["ear2"] = new() { ["Healing Magic Skill"] = 10 } },
        };
        var skill = BuilderStatCatalog.Get("Healing Magic Skill");

        GearStatReader.Contribution(ebers, skill).Should().Be(0);
        GearStatReader.Contribution(ebers, skill, null, "ear1").Should().Be(0);
        GearStatReader.Contribution(ebers, skill, null, "ear2").Should().Be(10);
    }

    [Fact]
    public async Task Builder_PutsTheRightEarEarring_InEar2()
    {
        var gear = new Dictionary<string, List<GearItem>>
        {
            ["ear1"] =
            [
                new Earring
                {
                    Name = "Ebers Earring", Type = "Earring", Jobs = ["WHM"],
                    SlotStats = new() { ["ear2"] = new() { ["Healing Magic Skill"] = 10 } },
                },
                new Earring { Name = "Plain A", Type = "Earring", Jobs = ["WHM"], AdditionalData = new() { ["Healing Magic Skill"] = JsonSerializer.SerializeToElement(3) } },
                new Earring { Name = "Plain B", Type = "Earring", Jobs = ["WHM"], AdditionalData = new() { ["Healing Magic Skill"] = JsonSerializer.SerializeToElement(3) } },
            ],
        };
        var request = GearBuilderSearchTests.Request([new StatGoal("Healing Magic Skill", StatGoalKind.Maximize)]);

        var result = await GearBuilderSearchTests.Service(gear).BuildAsync(request, ct: TestContext.Current.CancellationToken);

        result.BestSet["ear2"]?.Name.Should().Be("Ebers Earring");
        result.Totals.Single(t => t.StatId == "Healing Magic Skill").Raw.Should().Be(13);
    }

    [Fact]
    public async Task Builder_WithEar1Locked_StillPutsTheRightEarEarringInEar2()
    {
        var ebers = new Earring
        {
            Name = "Ebers Earring", Type = "Earring", Jobs = ["WHM"],
            SlotStats = new() { ["ear2"] = new() { ["Healing Magic Skill"] = 10 } },
        };
        var plain = new Earring { Name = "Plain A", Type = "Earring", Jobs = ["WHM"], AdditionalData = new() { ["Healing Magic Skill"] = JsonSerializer.SerializeToElement(3) } };
        var gear = new Dictionary<string, List<GearItem>> { ["ear1"] = [ebers, plain] };
        var request = GearBuilderSearchTests.Request([new StatGoal("Healing Magic Skill", StatGoalKind.Maximize)],
            locked: new Dictionary<string, GearItem?> { ["ear1"] = plain });

        var result = await GearBuilderSearchTests.Service(gear).BuildAsync(request, ct: TestContext.Current.CancellationToken);

        result.BestSet["ear2"]?.Name.Should().Be("Ebers Earring");
        result.Totals.Single(t => t.StatId == "Healing Magic Skill").Raw.Should().Be(13);
    }

    [Fact]
    public void Wire_RoundTrips_SlotAndAbilityStats()
    {
        var boii = BoiiEarring() with { AbilityStats = new() { ["Jump"] = new() { ["DA"] = 3 } } };

        var json = JsonSerializer.Serialize(boii, HillClimbWire.Options);
        var back = JsonSerializer.Deserialize<GearItem>(json, HillClimbWire.Options)!;

        back.SlotStats.Should().BeEquivalentTo(boii.SlotStats);
        back.AbilityStats.Should().BeEquivalentTo(boii.AbilityStats);
    }
}

/// <summary>The hill climb on the engine: Boii Earring's right-ear Double Attack counts in ear2 only.</summary>
public class GearSlotStatsDataTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Theory]
    [Trait("Category", "Data")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HillClimb_PutsBoiiEarringInEar2_AndNarrowingKeepsIt(bool cooperative)
    {
        // Boii Earring has no base DA: narrowing on base stats alone would drop it for any DA earring.
        var all = await factory.Services.GetRequiredService<IGearService>().GetEquipmentBySlot("ear1");
        var earrings = new[] { "Boii Earring", "Brutal Earring", "Cessance Earring", "Telos Earring" }
            .Select(n => all.First(i => i.Name == n)).ToList();
        var gear = new Dictionary<string, List<GearItem>> { ["ear1"] = earrings, ["ear2"] = earrings };
        var gearService = new Mock<IGearService>();
        gearService.Setup(m => m.GetEquipmentBySlot(It.IsAny<string>()))
            .ReturnsAsync((string slot) => gear.TryGetValue(slot, out var items) ? items.ToList() : new List<GearItem>());
        var service = new OptimizationService(gearService.Object, factory.Services.GetRequiredService<ITraitService>(), new OptimizerState(),
            factory.Services.GetRequiredService<PlayerState>(), factory.Services.GetRequiredService<IHillClimbStatSource>(),
            new Mock<IRepository<Enemy>>().Object)
        {
            ForceCooperative = cooperative,
            AllowStatOnlyGoals = true,
            YieldAsync = () => Task.CompletedTask,
        };
        var request = new OptimizationRequest(
            [], [], ["main", "sub", "ranged"],
            "WAR", "NONE", 99, 0, 0, new Dictionary<string, GearItem?>(), Goals: [new("DA", StatGoalKind.Maximize)]);

        var result = await service.OptimizeGoalsAsync(request, ct: TestContext.Current.CancellationToken);

        result.BestSet["ear2"]?.Name.Should().Be("Boii Earring");
        result.BestSet["ear1"]?.Name.Should().Be("Brutal Earring");
    }
}
