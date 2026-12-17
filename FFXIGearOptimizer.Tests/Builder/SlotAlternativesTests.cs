using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Models;
using static FFXIGearOptimizer.Tests.Builder.GearBuilderSearchTests;

namespace FFXIGearOptimizer.Tests.Builder;

public class SlotAlternativesTests
{
    private static Task<BuilderResult> Run(Dictionary<string, List<GearItem>> items, BuilderRequest request) =>
        Service(items).BuildAsync(request, ct: TestContext.Current.CancellationToken);

    private static Dictionary<string, List<GearItem>> Heads() => new()
    {
        ["head"] =
        [
            Item("H30", "Head", meva: 30), Item("H80", "Head", meva: 80), Item("H50", "Head", meva: 50),
            Item("H60", "Head", meva: 60), Item("H40", "Head", meva: 40),
        ],
    };

    [Fact]
    public async Task Off_ByDefault()
    {
        var result = await Run(Heads(), Request([new("Magic Evasion", StatGoalKind.Maximize)]));

        result.Alternatives.Should().BeNull();
    }

    [Fact]
    public async Task ListsTheNextThreeBest_WithTheirStatDifferences()
    {
        var request = Request([new("Magic Evasion", StatGoalKind.Maximize)]) with { FindAlternatives = true };

        var result = await Run(Heads(), request);

        result.BestSet["head"]!.Name.Should().Be("H80");
        var head = result.Alternatives!["head"];
        head.Select(a => a.ItemName).Should().Equal("H60", "H50", "H40");
        head[0].Deltas.Should().ContainSingle().Which.Should().Be(new StatDelta("Magic Evasion", "Magic Evasion", -20, "-20", Better: false));
        head[2].Deltas.Single().Delta.Should().Be(-40);
        head.Should().AllSatisfy(a => a.Misses.Should().BeEmpty());
    }

    [Fact]
    public async Task NamesTheRequirementAnAlternativeBreaks()
    {
        var items = new Dictionary<string, List<GearItem>>
        {
            ["head"] = [Item("Safe Hat", "Head", meva: 100), Item("Smart Hat", "Head", meva: 50, mnd: 30)],
        };
        var request = Request([new("Magic Evasion", StatGoalKind.AtLeast, 100), new("MND", StatGoalKind.Maximize, Priority: 2)])
            with { FindAlternatives = true };

        var result = await Run(items, request);

        result.BestSet["head"]!.Name.Should().Be("Safe Hat");
        var smart = result.Alternatives!["head"].Single();
        smart.ItemName.Should().Be("Smart Hat");
        smart.Misses.Should().Equal("Magic Evasion");
        smart.Deltas.Select(d => (d.StatId, d.Delta)).Should().Equal(("Magic Evasion", -50.0), ("MND", 30.0));
        smart.Deltas.Select(d => d.Text).Should().Equal("-50", "+30");
        smart.Deltas.Select(d => d.Better).Should().Equal(false, true);
    }

    [Fact]
    public async Task RanksAlternativesThatKeepTheRequirements_First()
    {
        var items = new Dictionary<string, List<GearItem>>
        {
            ["head"] =
            [
                Item("Best Hat", "Head", meva: 100, mnd: 10), Item("Breaks", "Head", meva: 20, mnd: 50),
                Item("Keeps", "Head", meva: 100, mnd: 1),
            ],
        };
        var request = Request([new("Magic Evasion", StatGoalKind.AtLeast, 100), new("MND", StatGoalKind.Maximize, Priority: 2)])
            with { FindAlternatives = true };

        var result = await Run(items, request);

        result.Alternatives!["head"].Select(a => a.ItemName).Should().Equal("Keeps", "Breaks");
    }

    [Fact]
    public async Task SkipsLockedSlots()
    {
        var locked = new Dictionary<string, GearItem?> { ["head"] = Item("Locked Hat", "Head", meva: 10) };
        var items = Heads();
        items["body"] = [Item("B1", "Body", meva: 10), Item("B2", "Body", meva: 20)];
        var request = Request([new("Magic Evasion", StatGoalKind.Maximize)], locked) with { FindAlternatives = true };

        var result = await Run(items, request);

        result.Alternatives!.Should().NotContainKey("head");
        result.Alternatives["body"].Single().ItemName.Should().Be("B1");
    }

    [Fact]
    public async Task SecondEarSlot_DrawsFromTheEarringList_WithoutTheOneWornInTheFirst()
    {
        var items = new Dictionary<string, List<GearItem>>
        {
            ["ear1"] = [Item("E1", "Earring", meva: 10), Item("E2", "Earring", meva: 8), Item("E3", "Earring", meva: 5)],
        };
        var request = Request([new("Magic Evasion", StatGoalKind.Maximize)]) with { FindAlternatives = true };

        var result = await Run(items, request);

        var worn = new[] { result.BestSet["ear1"]!.Name, result.BestSet["ear2"]!.Name };
        worn.Should().BeEquivalentTo("E1", "E2");
        result.Alternatives!["ear1"].Select(a => a.ItemName).Should().NotContain(worn);
        result.Alternatives["ear2"].Select(a => a.ItemName).Should().Equal("E3");
    }
}
