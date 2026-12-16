using System.Text.Json;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Jobs.Models;
using FFXIGearOptimizer.Core.Jobs.Services;
using FFXIGearOptimizer.Core.Models;
using Moq;

namespace FFXIGearOptimizer.Tests.Builder;

public class GearBuilderSearchTests
{
    private static readonly string[] AllSlots =
        ["main", "sub", "ranged", "ammo", "head", "neck", "ear1", "ear2", "body", "hands", "ring1", "ring2", "back", "waist", "legs", "feet"];

    internal static GearItem Item(string name, string type, int pdt = 0, int meva = 0, int mnd = 0,
        Dictionary<string, double>? extra = null, params string[] jobs)
    {
        var data = extra?.ToDictionary(kv => kv.Key, kv => JsonSerializer.SerializeToElement(kv.Value));
        return new GearItem
        {
            Name = name, Type = type, PDT = pdt, MagicEvasion = meva, MND = mnd,
            Jobs = jobs.Length == 0 ? ["WHM"] : [.. jobs],
            AdditionalData = data
        };
    }

    internal static GearBuilderService Service(Dictionary<string, List<GearItem>> bySlot, bool cooperative = false)
    {
        var gear = new Mock<IGearService>();
        gear.Setup(g => g.GetEquipmentBySlot(It.IsAny<string>()))
            .ReturnsAsync((string slot) =>
            {
                var key = slot switch { "ear2" => "ear1", "ring2" => "ring1", _ => slot };
                return bySlot.TryGetValue(key, out var list) ? list : Enumerable.Empty<GearItem>();
            });
        var traits = new Mock<ITraitService>();
        traits.Setup(t => t.GetActiveTraitsAsync(It.IsAny<string>(), It.IsAny<int>()))
            .ReturnsAsync(Enumerable.Empty<JobTrait>());
        return new GearBuilderService(gear.Object, traits.Object) { ForceCooperative = cooperative };
    }

    internal static BuilderRequest Request(List<StatGoal> goals, Dictionary<string, GearItem?>? locked = null,
        int budgetMs = 10_000, List<string>? excluded = null) =>
        new("WHM", "SCH", 99, 0, goals, locked ?? new Dictionary<string, GearItem?>(), excluded, budgetMs);

    private static Task<BuilderResult> Run(GearBuilderService service, BuilderRequest request) =>
        service.BuildAsync(request, ct: TestContext.Current.CancellationToken);

    private static string? NameIn(BuilderResult r, string slot) => r.BestSet.GetValueOrDefault(slot)?.Name;

    [Fact]
    public async Task Build_IncludedItemNames_LimitsCandidates()
    {
        var items = new Dictionary<string, List<GearItem>>
        {
            ["head"] = [Item("H1", "Head", meva: 50), Item("H2", "Head", meva: 80)],
            ["body"] = [Item("B1", "Body", meva: 60), Item("B2", "Body", meva: 120)],
        };
        var request = Request([new("Magic Evasion", StatGoalKind.Maximize)]) with { IncludedItemNames = ["H1", "B1"] };

        var result = await Run(Service(items), request);

        NameIn(result, "head").Should().Be("H1");
        NameIn(result, "body").Should().Be("B1");
    }

    [Fact]
    public async Task Build_IncludedItemNames_WarnsEmptyUnlockedSlots_NotLocked()
    {
        var items = new Dictionary<string, List<GearItem>>
        {
            ["main"] = [Item("M1", "Weapon", meva: 5)],
            ["ammo"] = [Item("A1", "Ammo", meva: 5)],
            ["head"] = [Item("H1", "Head", meva: 50)],
        };
        var locked = new Dictionary<string, GearItem?> { ["main"] = null, ["sub"] = null };
        var request = Request([new("Magic Evasion", StatGoalKind.Maximize)], locked) with { IncludedItemNames = ["H1"] };

        var result = await Run(Service(items), request);

        result.Warnings.Should().Contain("No marked items for: Ammo");
        result.Warnings.Should().NotContain(w => w.Contains("Main") || w.Contains("Sub"));
    }

    [Fact]
    public async Task Build_HitsCapsThenMaximizesMeva()
    {
        var items = new Dictionary<string, List<GearItem>>
        {
            ["head"] = [Item("H1", "Head", pdt: -20, meva: 50), Item("H2", "Head", pdt: -10, meva: 80)],
            ["body"] = [Item("B1", "Body", pdt: -20, meva: 60), Item("B2", "Body", meva: 120)],
            ["hands"] = [Item("G1", "Hands", pdt: -10, meva: 30), Item("G2", "Hands", meva: 50)],
            ["legs"] = [Item("L1", "Legs", pdt: -10, meva: 40), Item("L2", "Legs", meva: 65)],
        };
        var goals = new List<StatGoal>
        {
            new("Physical Reduction", StatGoalKind.AtLeast, 50),
            new("Magic Evasion", StatGoalKind.Maximize)
        };

        var result = await Run(Service(items),Request(goals));

        result.RequirementsMet.Should().BeTrue();
        result.ProvenOptimal.Should().BeTrue();
        result.Totals.Single(t => t.StatId == "Physical Reduction").Raw.Should().Be(50);
        result.Totals.Single(t => t.StatId == "Magic Evasion").Raw.Should().Be(210);
        new[] { NameIn(result, "head"), NameIn(result, "body"), NameIn(result, "hands"), NameIn(result, "legs") }
            .Should().Equal("H2", "B1", "G1", "L1");
    }

    [Fact]
    public async Task Build_ReturnsLeastShortfallSet_WhenRequirementsUnreachable()
    {
        var cp = (int v) => new Dictionary<string, double> { ["Cure Potency"] = v };
        var items = new Dictionary<string, List<GearItem>>
        {
            ["head"] = [Item("CureHead", "Head", extra: cp(10)), Item("MndHead", "Head", mnd: 30)],
            ["hands"] = [Item("CureHands", "Hands", extra: cp(10))],
            ["legs"] = [Item("PdtLegs", "Legs", pdt: -10)],
        };
        var goals = new List<StatGoal>
        {
            new("Cure Potency", StatGoalKind.AtLeast, 50),
            new("Physical Reduction", StatGoalKind.AtLeast, 10),
            new("MND", StatGoalKind.Maximize)
        };

        var result = await Run(Service(items),Request(goals));

        result.RequirementsMet.Should().BeFalse();
        var cure = result.Totals.Single(t => t.StatId == "Cure Potency");
        cure.Met.Should().BeFalse();
        cure.Shortfall.Should().BeGreaterThan(0);
        cure.Raw.Should().Be(20);
        result.Totals.Single(t => t.StatId == "Physical Reduction").Met.Should().BeTrue();
        result.BestSet.Values.Should().Contain(i => i != null);
        NameIn(result, "head").Should().Be("CureHead");
    }

    [Fact]
    public async Task Build_NeverEquipsHeadWithCloak()
    {
        var items = new Dictionary<string, List<GearItem>>
        {
            ["head"] = [Item("Big Hat", "Head", meva: 50)],
            ["body"] = [Item("Crepuscular Cloak", "Body", meva: 200), Item("Robe", "Body", meva: 10)],
        };
        var goals = new List<StatGoal> { new("Magic Evasion", StatGoalKind.Maximize) };

        var result = await Run(Service(items),Request(goals));

        NameIn(result, "body").Should().Be("Crepuscular Cloak");
        result.BestSet.GetValueOrDefault("head").Should().BeNull();
        result.Totals.Single().Raw.Should().Be(200);
    }

    [Fact]
    public async Task Build_PrefersHeadPlusBody_WhenCloakIsWorse()
    {
        var items = new Dictionary<string, List<GearItem>>
        {
            ["head"] = [Item("Big Hat", "Head", meva: 50)],
            ["body"] = [Item("Crepuscular Cloak", "Body", meva: 30), Item("Robe", "Body", meva: 10)],
        };
        var goals = new List<StatGoal> { new("Magic Evasion", StatGoalKind.Maximize) };

        var result = await Run(Service(items),Request(goals));

        NameIn(result, "head").Should().Be("Big Hat");
        NameIn(result, "body").Should().Be("Robe");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Build_BehemothSuitBest_LeavesLegsEmpty_AndProvesOptimal(bool cooperative)
    {
        var items = new Dictionary<string, List<GearItem>>
        {
            ["body"] = [Item("Behemoth Suit", "Body", meva: 200), Item("Robe", "Body", meva: 10)],
            ["legs"] = [Item("Ebers Pantaloons +3", "Legs", meva: 120), Item("Slacks", "Legs", meva: 40)],
            ["feet"] = [Item("Boots", "Feet", meva: 30)],
        };
        var goals = new List<StatGoal> { new("Magic Evasion", StatGoalKind.Maximize) };
        var service = Service(items, cooperative);

        var result = await Run(service, Request(goals));

        NameIn(result, "body").Should().Be("Behemoth Suit");
        result.BestSet.GetValueOrDefault("legs").Should().BeNull();
        NameIn(result, "feet").Should().Be("Boots");
        result.ProvenOptimal.Should().BeTrue();
        result.Totals.Single().Raw.Should().Be(230);
        Core.Gear.GearCompatibility.Conflicts(result.BestSet).Should().BeFalse();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Build_NeverReturnsBehemothSuitWithLegs(bool cooperative)
    {
        var items = new Dictionary<string, List<GearItem>>
        {
            ["body"] = [Item("Behemoth Suit", "Body", meva: 100), Item("Robe", "Body", meva: 10)],
            ["legs"] = [Item("Ebers Pantaloons +3", "Legs", meva: 120)],
        };
        var goals = new List<StatGoal> { new("Magic Evasion", StatGoalKind.Maximize) };
        var service = Service(items, cooperative);

        var result = await Run(service, Request(goals));

        NameIn(result, "body").Should().Be("Robe");
        NameIn(result, "legs").Should().Be("Ebers Pantaloons +3");
        result.ProvenOptimal.Should().BeTrue();
        result.Totals.Single().Raw.Should().Be(130);
    }

    [Fact]
    public async Task Build_LegsLocked_NeverPicksBehemothSuit()
    {
        var pants = Item("Ebers Pantaloons +3", "Legs", meva: 5);
        var items = new Dictionary<string, List<GearItem>>
        {
            ["body"] = [Item("Behemoth Suit", "Body", meva: 500), Item("Robe", "Body", meva: 10)],
            ["legs"] = [pants],
        };
        var goals = new List<StatGoal> { new("Magic Evasion", StatGoalKind.Maximize) };

        var result = await Run(Service(items), Request(goals, locked: new Dictionary<string, GearItem?> { ["legs"] = pants }));

        NameIn(result, "body").Should().Be("Robe");
        NameIn(result, "legs").Should().Be("Ebers Pantaloons +3");
        result.ProvenOptimal.Should().BeTrue();
    }

    [Fact]
    public async Task Build_NeverEquipsHeadWithLugraCloak()
    {
        var items = new Dictionary<string, List<GearItem>>
        {
            ["head"] = [Item("Big Hat", "Head", meva: 50)],
            ["body"] = [Item("Lugra Cloak +1", "Body", meva: 200), Item("Robe", "Body", meva: 10)],
        };
        var goals = new List<StatGoal> { new("Magic Evasion", StatGoalKind.Maximize) };

        var result = await Run(Service(items), Request(goals));

        NameIn(result, "body").Should().Be("Lugra Cloak +1");
        result.BestSet.GetValueOrDefault("head").Should().BeNull();
        result.ProvenOptimal.Should().BeTrue();
        result.Totals.Single().Raw.Should().Be(200);
    }

    [Fact]
    public async Task Build_AllSlotsLocked_ReturnsLockedSet()
    {
        var hat = Item("Locked Hat", "Head", meva: 5);
        var robe = Item("Locked Robe", "Body", meva: 7);
        var items = new Dictionary<string, List<GearItem>>
        {
            ["head"] = [hat, Item("Better Hat", "Head", meva: 100)],
            ["body"] = [robe, Item("Better Robe", "Body", meva: 100)],
            ["legs"] = [Item("Pants", "Legs", meva: 100)],
        };
        var locked = AllSlots.ToDictionary(s => s, _ => (GearItem?)null);
        locked["head"] = hat;
        locked["body"] = robe;
        var goals = new List<StatGoal> { new("Magic Evasion", StatGoalKind.Maximize) };

        var result = await Run(Service(items),Request(goals, locked));

        result.ProvenOptimal.Should().BeTrue();
        NameIn(result, "head").Should().Be("Locked Hat");
        NameIn(result, "body").Should().Be("Locked Robe");
        result.BestSet.Where(kv => kv.Key is not ("head" or "body")).Should().OnlyContain(kv => kv.Value == null);
        result.Totals.Single().Raw.Should().Be(12);
    }

    [Fact]
    public async Task Build_NoActiveGoals_ReturnsLockedOrEmptySet()
    {
        var hat = Item("Locked Hat", "Head", meva: 5);
        var items = new Dictionary<string, List<GearItem>>
        {
            ["head"] = [hat, Item("Other Hat", "Head", meva: 100)],
            ["body"] = [Item("Robe", "Body", meva: 100)],
        };
        var locked = new Dictionary<string, GearItem?> { ["head"] = hat };

        var result = await Run(Service(items),Request([], locked));

        NameIn(result, "head").Should().Be("Locked Hat");
        result.BestSet.Where(kv => kv.Key != "head").Should().OnlyContain(kv => kv.Value == null);
        result.Totals.Should().BeEmpty();
        result.RequirementsMet.Should().BeTrue();
    }

    [Fact]
    public async Task Build_TimeBudgetZero_IsClampedToMinimum_AndStillReturnsASet()
    {
        var items = new Dictionary<string, List<GearItem>>
        {
            ["head"] = [Item("Hat", "Head", meva: 50)],
            ["body"] = [Item("Robe", "Body", meva: 10)],
        };
        var goals = new List<StatGoal> { new("Magic Evasion", StatGoalKind.Maximize) };

        var result = await Run(Service(items),Request(goals, budgetMs: 0));

        result.BestSet.Should().NotBeNull();
        result.Totals.Should().HaveCount(1);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(1, 1)]
    [InlineData(10_000, 10_000)]
    [InlineData(60_000, 60_000)]
    [InlineData(60_001, 60_000)]
    [InlineData(int.MaxValue, 60_000)]
    public void SearchBudget_IsClampedToOneMsThroughSixtySeconds(int requestedMs, int expectedMs)
    {
        GearBuilderService.SearchBudget(Request([], budgetMs: requestedMs))
            .Should().Be(TimeSpan.FromMilliseconds(expectedMs));
    }

    [Fact]
    public async Task Build_SlowSetup_DoesNotEatTheSearchBudget()
    {
        var items = new Dictionary<string, List<GearItem>>
        {
            ["head"] = [Item("Hat", "Head", pdt: -10)],
            ["body"] = [Item("Robe", "Body", pdt: -10)],
            ["legs"] = [Item("Pants", "Legs", pdt: -5)],
        };
        var gear = new Mock<IGearService>();
        gear.Setup(g => g.GetEquipmentBySlot(It.IsAny<string>()))
            .Returns(async (string slot) =>
            {
                await Task.Delay(40);
                return items.TryGetValue(slot, out var list) ? list : Enumerable.Empty<GearItem>();
            });
        var traits = new Mock<ITraitService>();
        traits.Setup(t => t.GetActiveTraitsAsync(It.IsAny<string>(), It.IsAny<int>()))
            .ReturnsAsync(Enumerable.Empty<JobTrait>());
        var service = new GearBuilderService(gear.Object, traits.Object);
        var goals = new List<StatGoal>
        {
            new("Cure Potency", StatGoalKind.Maximize, Priority: 1),
            new("Physical Reduction", StatGoalKind.AtLeast, 20)
        };

        var result = await Run(service, Request(goals, budgetMs: 100));

        result.ProvenOptimal.Should().BeTrue();
        result.RequirementsMet.Should().BeTrue();
        result.BestSet.Values.Count(i => i != null).Should().BeGreaterThanOrEqualTo(2);
    }

    [Fact]
    public void Search_StoppedInPhaseA_ReturnsLeastShortfallLeafReached()
    {
        var items = new Dictionary<string, IReadOnlyList<GearItem>>
        {
            ["head"] = [Item("MndHat", "Head", mnd: 20), Item("HpHat", "Head", extra: new() { ["HP"] = 50 })],
            ["legs"] =
            [
                Item("MndLegs", "Legs", mnd: 10),
                Item("HpLegs", "Legs", extra: new() { ["HP"] = 50 }),
                Item("MpLegs", "Legs", extra: new() { ["MP"] = 50 }),
                Item("PartLegs", "Legs", extra: new() { ["HP"] = 45, ["MP"] = 45 }),
            ],
        };
        var evaluator = new GoalEvaluator(
        [
            new StatGoal("HP", StatGoalKind.AtLeast, 50),
            new StatGoal("MP", StatGoalKind.AtLeast, 50),
            new StatGoal("MND", StatGoalKind.Maximize)
        ]);
        var pools = CandidatePools.Build(items, new Dictionary<string, GearItem?>(), false, evaluator)
            .Where(p => p.Name is "head" or "legs").ToList();

        var full = GearBuilderService.Search(pools, evaluator, TimeSpan.FromSeconds(10), CancellationToken.None);
        full.RequirementsMet.Should().BeTrue("a feasible set exists");

        var stopped = GearBuilderService.Search(pools, evaluator, TimeSpan.FromSeconds(10), CancellationToken.None,
            new SearchLimits(NodeLimit: 5, Sequential: true, TaskDepth: 2));

        stopped.ProvenOptimal.Should().BeFalse();
        stopped.RequirementsMet.Should().BeFalse();
        stopped.Totals.Sum(t => t.Shortfall).Should().BeApproximately(0.2, 1e-9);
        new[] { NameIn(stopped, "head"), NameIn(stopped, "legs") }.Should().Equal("MndHat", "PartLegs");
    }

    [Fact]
    public async Task Build_IsDeterministic()
    {
        var items = new Dictionary<string, List<GearItem>>();
        string[] slots = ["head", "neck", "body", "hands", "back", "waist", "legs", "feet", "ear1", "ring1"];
        string[] types = ["Head", "Neck", "Body", "Hands", "Back", "Waist", "Legs", "Feet", "Earring", "Ring"];
        for (var s = 0; s < slots.Length; s++)
        {
            items[slots[s]] = Enumerable.Range(0, 8)
                .Select(k => Item($"{types[s]} {k}", types[s], mnd: (k * 7 + s) % 9, pdt: -((k * 5 + s) % 4),
                    extra: new Dictionary<string, double> { ["HP"] = 10 * ((k * 3 + s) % 5) }))
                .ToList();
        }
        var goals = new List<StatGoal>
        {
            new("Physical Reduction", StatGoalKind.AtLeast, 20),
            new("MND", StatGoalKind.Maximize, Priority: 1, Cap: 60),
            new("HP", StatGoalKind.Maximize, Priority: 2, Cap: 300)
        };

        var service = Service(items);
        var runs = new List<string>();
        for (var i = 0; i < 20; i++)
        {
            var r = await Run(service, Request(goals));
            r.ProvenOptimal.Should().BeTrue();
            runs.Add(string.Join(",", AllSlots.Select(s => NameIn(r, s) ?? "-")));
        }

        runs.Distinct().Should().HaveCount(1);
    }

    [Fact]
    public async Task Build_FiltersByJobAndExcludedNames()
    {
        var items = new Dictionary<string, List<GearItem>>
        {
            ["head"] =
            [
                Item("War Hat", "Head", meva: 500, jobs: "WAR"),
                Item("Excluded Hat", "Head", meva: 400),
                Item("Any Hat", "Head", meva: 300, jobs: "All"),
                Item("Whm Hat", "Head", meva: 100, jobs: "whm"),
            ],
        };
        var goals = new List<StatGoal> { new("Magic Evasion", StatGoalKind.Maximize) };

        var result = await Run(Service(items),Request(goals, excluded: ["excluded hat"]));

        NameIn(result, "head").Should().Be("Any Hat");
    }

    [Fact]
    public async Task Build_ReportsStatsAndWarnings()
    {
        var unq = Item("Mystery Hat", "Head", meva: 10) with
        {
            AdditionalData = new Dictionary<string, JsonElement>
            {
                ["Unquantified"] = JsonSerializer.SerializeToElement(new[] { "Magic Evasion" })
            }
        };
        var items = new Dictionary<string, List<GearItem>>
        {
            ["head"] = [unq],
            ["body"] = [Item("Robe", "Body", meva: 10), Item("Worse Robe", "Body", meva: 5)],
        };
        var goals = new List<StatGoal> { new("Magic Evasion", StatGoalKind.Maximize) };

        var result = await Run(Service(items),Request(goals));

        NameIn(result, "head").Should().Be("Mystery Hat");
        result.Warnings.Should().ContainSingle(w => w.StartsWith("Magic Evasion"));
        result.Stats.NodesVisited.Should().BeGreaterThan(0);
        result.Stats.PoolSizeBefore["body"].Should().Be(3);
        result.Stats.PoolSizeAfter["body"].Should().Be(2);
    }

    [Fact]
    public async Task Build_ListsEquivalentOptions()
    {
        var items = new Dictionary<string, List<GearItem>>
        {
            ["body"] = [Item("Robe A", "Body", meva: 10), Item("Robe B", "Body", meva: 10)],
        };
        var goals = new List<StatGoal> { new("Magic Evasion", StatGoalKind.Maximize) };

        var result = await Run(Service(items),Request(goals));

        NameIn(result, "body").Should().Be("Robe A");
        result.EquivalentOptions.Should().ContainKey("body");
        result.EquivalentOptions["body"].Should().Equal("Robe B");
    }
}
