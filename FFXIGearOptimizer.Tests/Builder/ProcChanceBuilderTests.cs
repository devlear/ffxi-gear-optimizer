using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Jobs.Services;
using FFXIGearOptimizer.Core.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace FFXIGearOptimizer.Tests.Builder;

/// <summary>
/// Proc chances (absorb / annul damage) are builder goals that take the best single item's chance: only one
/// item's chance applies, so two items never add up.
/// </summary>
public class ProcChanceBuilderTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly Dictionary<string, GearItem?> NoLocks = new();

    private static GearItem Item(string name, string type, string key, double value) =>
        GearBuilderSearchTests.Item(name, type, extra: new() { [key] = value });

    [Fact]
    public void Catalog_HasSeparateAbsorbAndAnnulStats_AsMaxStats()
    {
        string[] ids =
        [
            "Absorb Magic Chance", "Annul Magic Chance", "Annul Physical Chance",
            "Fire Absorb Chance", "Ice Absorb Chance", "Wind Absorb Chance", "Earth Absorb Chance",
            "Lightning Absorb Chance", "Water Absorb Chance", "Light Absorb Chance", "Dark Absorb Chance",
        ];
        foreach (var id in ids)
        {
            var def = BuilderStatCatalog.Get(id);
            def.Aggregation.Should().Be(StatAggregation.Max, id);
            def.Category.Should().Be(BuilderStatCatalog.ProcDefense, id);
            def.SourceKeys.Should().NotContain(["DT", "PDT", "MDT"], id);
        }
        BuilderStatCatalog.Get("Fire Absorb Chance").SourceKeys.Should().Equal("Absorb Fire Chance");
        BuilderStatCatalog.All.Where(s => !ids.Contains(s.Id))
            .Should().OnlyContain(s => s.Aggregation == StatAggregation.Sum);
        // Proc chances stay out of the damage-taken stats.
        BuilderStatCatalog.Get("Magic Reduction").SourceKeys.Should().Equal("DT", "MDT");
        BuilderStatCatalog.Get("Physical Reduction").SourceKeys.Should().Equal("DT", "PDT");
    }

    [Fact]
    public async Task TwoAbsorbMagicItems_GiveTheBestOne_NotTheSum()
    {
        var items = new Dictionary<string, List<GearItem>>
        {
            ["neck"] = [Item("Warder's Charm +1", "Neck", "Absorb Magic Chance", 5)],
            ["back"] = [Item("Engulfer Cape", "Back", "Absorb Magic Chance", 5)],
        };
        var goals = new List<StatGoal> { new("Absorb Magic Chance", StatGoalKind.Maximize) };

        var result = await GearBuilderSearchTests.Service(items)
            .BuildAsync(GearBuilderSearchTests.Request(goals), ct: TestContext.Current.CancellationToken);

        result.ProvenOptimal.Should().BeTrue();
        result.Totals.Single().Raw.Should().Be(5);
        // One item already gives the 5%; the tie-break keeps the other slot empty.
        result.BestSet.Values.Count(i => i != null).Should().Be(1);
    }

    [Fact]
    public async Task TwoAbsorbMagicItems_CannotReachTen()
    {
        var items = new Dictionary<string, List<GearItem>>
        {
            ["neck"] = [Item("Warder's Charm +1", "Neck", "Absorb Magic Chance", 5)],
            ["back"] = [Item("Engulfer Cape", "Back", "Absorb Magic Chance", 5)],
        };
        var goals = new List<StatGoal> { new("Absorb Magic Chance", StatGoalKind.AtLeast, 10) };

        var result = await GearBuilderSearchTests.Service(items)
            .BuildAsync(GearBuilderSearchTests.Request(goals), ct: TestContext.Current.CancellationToken);

        result.ProvenOptimal.Should().BeTrue();
        result.RequirementsMet.Should().BeFalse();
        result.Totals.Single().Raw.Should().Be(5);
    }

    [Fact]
    public async Task MaxStat_PicksTheBestSingleItem_AlongsideASummedGoal()
    {
        // Annul is the top priority, then MEVA: the 12% ring wins over two 8% rings, and MEVA still adds up.
        var items = new Dictionary<string, List<GearItem>>
        {
            ["ring1"] =
            [
                Item("Annul 8 A", "Ring", "Annul Magic Chance", 8), Item("Annul 8 B", "Ring", "Annul Magic Chance", 8),
                Item("Annul 12", "Ring", "Annul Magic Chance", 12),
                GearBuilderSearchTests.Item("Meva Ring", "Ring", meva: 10),
            ],
            ["head"] = [GearBuilderSearchTests.Item("Meva Hat", "Head", meva: 30)],
        };
        var goals = new List<StatGoal>
        {
            new("Annul Magic Chance", StatGoalKind.Maximize, Priority: 1),
            new("Magic Evasion", StatGoalKind.Maximize, Priority: 2),
        };

        var result = await GearBuilderSearchTests.Service(items)
            .BuildAsync(GearBuilderSearchTests.Request(goals), ct: TestContext.Current.CancellationToken);

        result.ProvenOptimal.Should().BeTrue();
        result.Totals.Single(t => t.StatId == "Annul Magic Chance").Raw.Should().Be(12);
        result.Totals.Single(t => t.StatId == "Magic Evasion").Raw.Should().Be(40);
        new[] { result.BestSet["ring1"]?.Name, result.BestSet["ring2"]?.Name }
            .Should().BeEquivalentTo(["Annul 12", "Meva Ring"]);
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task AnnulMagicChanceGoal_PicksShadowRing_FromTheRealData()
    {
        var service = new GearBuilderService(factory.Services.GetRequiredService<IGearService>(),
            factory.Services.GetRequiredService<ITraitService>());
        var goals = new List<StatGoal> { new("Annul Magic Chance", StatGoalKind.Maximize) };
        var request = new BuilderRequest("WHM", "SCH", 99, 0, goals, NoLocks, null, 30_000);

        var result = await service.BuildAsync(request, ct: TestContext.Current.CancellationToken);

        result.ProvenOptimal.Should().BeTrue();
        result.Totals.Single().Raw.Should().Be(12);
        new[] { result.BestSet["ring1"]?.Name, result.BestSet["ring2"]?.Name }.Should().Contain("Shadow Ring");
    }
}
