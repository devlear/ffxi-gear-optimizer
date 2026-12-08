using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Mechanics.Services;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Tests.Builder;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace FFXIGearOptimizer.Tests.Gear;

/// <summary>Gear set bonuses (data/set_bonuses.json): counted per set, applied to the player, the hill-climb and the builder.</summary>
public class SetBonusTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly string[] Kaykaus =
        ["Kaykaus Mitra +1", "Kaykaus Bliaut +1", "Kaykaus Cuffs +1", "Kaykaus Tights +1", "Kaykaus Boots +1"];

    private static readonly (string Slot, string Type)[] KaykausSlots =
        [("head", "Head"), ("body", "Body"), ("hands", "Hands"), ("legs", "Legs"), ("feet", "Feet")];

    private const string KaykausJson = """
        [ { "Id": "S45", "Text": "Enhances \"Cure\" potency II effect", "Jobs": ["whm", "rdm", "brd", "sch"],
            "Items": ["Kaykaus Mitra +1", "Kaykaus Bliaut +1", "Kaykaus Cuffs +1", "Kaykaus Tights +1", "Kaykaus Boots +1"],
            "Tiers": { "2": {"Cure Potency II": 4}, "3": {"Cure Potency II": 6}, "4": {"Cure Potency II": 8}, "5": {"Cure Potency II": 10} } },
          { "Id": "S01-war", "Text": "No tiers yet", "Jobs": ["war"], "Items": ["Pummeler's Mask +2", "Pummeler's Lorica +2"], "Tiers": {} } ]
        """;

    private static SetBonusCatalog Catalog() => SetBonusCatalog.Parse(KaykausJson);

    private sealed class FixedSets(SetBonusCatalog catalog) : ISetBonusService
    {
        public SetBonusCatalog Catalog { get; } = catalog;
    }

    [Theory]
    [InlineData(1, null)]
    [InlineData(2, 4.0)]
    [InlineData(3, 6.0)]
    [InlineData(5, 10.0)]
    public void Catalog_GivesTheHighestTierReached(int pieces, double? expected)
    {
        var bonus = Catalog().BonusFor(Kaykaus.Take(pieces));

        if (expected == null) bonus.Should().BeNull();
        else bonus!["Cure Potency II"].Should().Be(expected.Value);
    }

    [Fact]
    public void Catalog_CountsAPathVariantAsItsPiece_AndEachPieceOnce()
    {
        var catalog = Catalog();

        catalog.BonusFor(["Kaykaus Mitra +1 (Path A)", "Kaykaus Boots +1 (Path D)"])!["Cure Potency II"].Should().Be(4);
        catalog.BonusFor(["Kaykaus Mitra +1", "Kaykaus Mitra +1 (Path B)"]).Should().BeNull(); // one piece, twice
        catalog.IsSetPiece("Kaykaus Cuffs +1 (Path C)").Should().BeTrue();
    }

    [Fact]
    public void Catalog_SetsWithoutTiers_GiveNothing()
    {
        var catalog = Catalog();

        catalog.BonusFor(["Pummeler's Mask +2", "Pummeler's Lorica +2"]).Should().BeNull();
        catalog.IsSetPiece("Pummeler's Mask +2").Should().BeFalse();
        SetBonusCatalog.Parse("""[ { "Id": "X", "Text": "", "Jobs": [], "Items": ["A", "B"], "Tiers": {} } ]""").IsEmpty.Should().BeTrue();
    }

    [Fact]
    public void Narrowing_NeverDropsASetPiece()
    {
        var piece = new GearItem { Name = "Kaykaus Mitra +1", Type = "Head", HP = 10 };
        var better = new GearItem { Name = "Big Hat", Type = "Head", HP = 50 };
        NarrowingInput[] hp = [new("HP", InputDirection.Higher)];
        IReadOnlyDictionary<string, double> Stats(GearItem i) => new Dictionary<string, double> { ["HP"] = i.HP };

        CandidateNarrower.Narrow("head", [better, piece], hp, Stats, null).Select(i => i.Name).Should().Equal("Big Hat");
        CandidateNarrower.Narrow("head", [better, piece], hp, Stats, null, i => Catalog().IsSetPiece(i.Name)).Select(i => i.Name)
            .Should().Equal("Big Hat", "Kaykaus Mitra +1");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Builder_PicksTheFullKaykausSet_WhenItsBonusMakesItBest(bool cooperative)
    {
        // Each rival piece has 1 more Cure Potency II than the Kaykaus piece of its slot: 5 rivals give 5 more than
        // 5 Kaykaus pieces, but the 5-piece bonus (10) wins. 4 Kaykaus + 1 rival gives 8 + 1 = 9 < 10.
        var items = new Dictionary<string, List<GearItem>>();
        for (var k = 0; k < 5; k++)
        {
            var (slot, type) = KaykausSlots[k];
            items[slot] =
            [
                GearBuilderSearchTests.Item(Kaykaus[k], type, extra: new() { ["Cure Potency II"] = 2 }),
                GearBuilderSearchTests.Item($"Rival {type}", type, extra: new() { ["Cure Potency II"] = 3 }),
            ];
        }
        var goals = new List<StatGoal> { new("Cure Potency II", StatGoalKind.Maximize, Cap: double.PositiveInfinity) };
        var service = WithSets(GearBuilderSearchTests.Service(items, cooperative));

        var result = await service.BuildAsync(GearBuilderSearchTests.Request(goals), ct: TestContext.Current.CancellationToken);

        result.ProvenOptimal.Should().BeTrue();
        result.Totals.Single().Raw.Should().Be(5 * 2 + 10);
        KaykausSlots.Select(s => result.BestSet[s.Slot]?.Name).Should().Equal(Kaykaus);
    }

    [Fact]
    public async Task Builder_WithoutASetBonus_PicksTheRivals()
    {
        var items = new Dictionary<string, List<GearItem>>();
        for (var k = 0; k < 5; k++)
        {
            var (slot, type) = KaykausSlots[k];
            items[slot] =
            [
                GearBuilderSearchTests.Item(Kaykaus[k], type, extra: new() { ["Cure Potency II"] = 2 }),
                GearBuilderSearchTests.Item($"Rival {type}", type, extra: new() { ["Cure Potency II"] = 3 }),
            ];
        }
        var goals = new List<StatGoal> { new("Cure Potency II", StatGoalKind.Maximize, Cap: double.PositiveInfinity) };

        var result = await GearBuilderSearchTests.Service(items)
            .BuildAsync(GearBuilderSearchTests.Request(goals), ct: TestContext.Current.CancellationToken);

        result.Totals.Single().Raw.Should().Be(15);
    }

    [Fact]
    public void Search_WithSetBonuses_MatchesBruteForce_OnSmallPools()
    {
        // Every combination of Kaykaus / rival / empty in five slots, plus two non-set necks (a pool the search orders
        // after the set pools), with a capped goal and a requirement, so the set bound, the tie-break and feasibility
        // all matter. The search must match the best set by enumeration.
        var catalog = Catalog();
        var rng = new Random(7);
        for (var trial = 0; trial < 20; trial++)
        {
            var bySlot = new Dictionary<string, IReadOnlyList<GearItem>>();
            for (var k = 0; k < 5; k++)
            {
                var (slot, type) = KaykausSlots[k];
                bySlot[slot] =
                [
                    GearBuilderSearchTests.Item(Kaykaus[k], type, mnd: rng.Next(0, 10), extra: new() { ["Cure Potency II"] = rng.Next(0, 4) }),
                    GearBuilderSearchTests.Item($"Rival {type}", type, mnd: rng.Next(0, 10), extra: new() { ["Cure Potency II"] = rng.Next(0, 5) }),
                ];
            }
            bySlot["neck"] =
            [
                GearBuilderSearchTests.Item("Neck A", "Neck", mnd: rng.Next(0, 10), extra: new() { ["Cure Potency II"] = rng.Next(0, 6) }),
                GearBuilderSearchTests.Item("Neck B", "Neck", mnd: rng.Next(0, 10), extra: new() { ["Cure Potency II"] = rng.Next(0, 6) }),
            ];
            string[] slots = [.. KaykausSlots.Select(k => k.Slot), "neck"];
            var goals = new List<StatGoal>
            {
                new("Cure Potency II", StatGoalKind.Maximize, Priority: 1, Cap: rng.Next(2) == 0 ? 20 : double.PositiveInfinity),
                new("MND", StatGoalKind.AtLeast, rng.Next(0, 30)),
                new("MND", StatGoalKind.Maximize, Priority: 2),
            };
            var evaluator = new GoalEvaluator(goals, catalog);
            var pools = CandidatePools.Build(bySlot, new Dictionary<string, GearItem?>(), false, evaluator);

            var result = GearBuilderService.Search(pools, evaluator, TimeSpan.FromSeconds(30), CancellationToken.None);

            // Brute force over the six slots (each: empty, or one of its two items).
            double bestShortfall = double.MaxValue;
            double[]? bestObjective = null;
            foreach (var pick in Enumerable.Range(0, 729))
            {
                var set = new List<GearItem?>();
                var code = pick;
                for (var k = 0; k < slots.Length; k++, code /= 3)
                    set.Add(code % 3 == 0 ? null : bySlot[slots[k]][code % 3 - 1]);
                var raw = evaluator.BaseVector();
                var stats = goals.Select(g => BuilderStatCatalog.Get(g.StatId)).ToArray();
                foreach (var item in set)
                    for (var i = 0; i < raw.Length; i++) raw[i] += GearStatReader.Contribution(item, stats[i]);
                var bonus = catalog.BonusFor(set.Select(i => i?.Name));
                if (bonus != null)
                    for (var i = 0; i < raw.Length; i++) raw[i] += stats[i].Id == "Cure Potency II" ? bonus["Cure Potency II"] : 0;
                var shortfall = evaluator.Shortfall(raw);
                var objective = evaluator.Objective(raw);
                if (bestObjective == null || shortfall < bestShortfall - 1e-9
                    || Math.Abs(shortfall - bestShortfall) <= 1e-9 && GoalEvaluator.Compare(objective, bestObjective) > 0)
                {
                    bestShortfall = shortfall;
                    bestObjective = objective;
                }
            }

            var got = result.Totals.Select(t => t.Raw).ToArray();
            result.ProvenOptimal.Should().BeTrue();
            evaluator.Shortfall(got).Should().BeApproximately(bestShortfall, 1e-9, "trial {0}", trial);
            GoalEvaluator.Compare(evaluator.Objective(got), bestObjective!).Should().Be(0, "trial {0}", trial);
        }
    }

    private static GearBuilderService WithSets(GearBuilderService plain) => plain.WithSetBonuses(new FixedSets(Catalog()));
}
