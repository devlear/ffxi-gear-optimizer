using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Jobs.Models;
using FFXIGearOptimizer.Core.Jobs.Services;
using FFXIGearOptimizer.Core.Models;
using Moq;
using static FFXIGearOptimizer.Tests.Builder.GearBuilderSearchTests;

namespace FFXIGearOptimizer.Tests.Builder;

public class CooperativeSearchTests
{
    private static readonly string[] AllSlots =
        ["main", "sub", "ranged", "ammo", "head", "neck", "ear1", "ear2", "body", "hands", "ring1", "ring2", "back", "waist", "legs", "feet"];

    /// <summary>The <c>Build_IsDeterministic</c> fixture: many tied optimal sets spread over many tasks.</summary>
    private static Dictionary<string, List<GearItem>> TiedItems()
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
        return items;
    }

    private static readonly List<StatGoal> TiedGoals =
    [
        new("Physical Reduction", StatGoalKind.AtLeast, 20),
        new("MND", StatGoalKind.Maximize, Priority: 1, Cap: 60),
        new("HP", StatGoalKind.Maximize, Priority: 2, Cap: 300)
    ];

    private static IReadOnlyList<Pool> Pools(Dictionary<string, List<GearItem>> items, GoalEvaluator evaluator, bool prune = true) =>
        CandidatePools.Build(items.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<GearItem>)kv.Value),
            new Dictionary<string, GearItem?>(), false, evaluator, prune);

    /// <summary>One unpruned head pool of eight hats plus the empty choice: nine tasks at depth 1.</summary>
    private static (IReadOnlyList<Pool> Pools, GoalEvaluator Evaluator) HeadOnly()
    {
        var evaluator = new GoalEvaluator([new StatGoal("Magic Evasion", StatGoalKind.Maximize)]);
        var items = new Dictionary<string, List<GearItem>>
        {
            ["head"] = Enumerable.Range(0, 8).Select(k => Item($"Hat {k}", "Head", meva: 10 * k)).ToList()
        };
        var pools = Pools(items, evaluator, prune: false).Where(p => p.Name == "head").ToList();
        return (pools, evaluator);
    }

    /// <summary><see cref="GearBuilderSearchTests.Service"/>'s mocks, on a service forced onto the cooperative path.</summary>
    private static GearBuilderService CooperativeService(Dictionary<string, List<GearItem>> bySlot)
    {
        var gear = new Mock<IGearService>();
        gear.Setup(g => g.GetEquipmentBySlot(It.IsAny<string>()))
            .ReturnsAsync((string slot) => bySlot.TryGetValue(slot, out var list) ? list : Enumerable.Empty<GearItem>());
        var traits = new Mock<ITraitService>();
        traits.Setup(t => t.GetActiveTraitsAsync(It.IsAny<string>(), It.IsAny<int>()))
            .ReturnsAsync(Enumerable.Empty<JobTrait>());
        return new GearBuilderService(gear.Object, traits.Object) { ForceCooperative = true };
    }

    private static string SetKey(BuilderResult r) => string.Join(",", AllSlots.Select(s => r.BestSet.GetValueOrDefault(s)?.Name ?? "-"));

    [Fact]
    public async Task Cooperative_MatchesParallelResult()
    {
        var evaluator = new GoalEvaluator(TiedGoals);
        var pools = Pools(TiedItems(), evaluator);

        var parallel = GearBuilderService.Search(pools, evaluator, TimeSpan.FromSeconds(30), CancellationToken.None);
        var cooperative = await GearBuilderService.SearchCooperativeAsync(pools, evaluator, TimeSpan.FromSeconds(30),
            CancellationToken.None, yieldAsync: () => Task.CompletedTask);

        parallel.ProvenOptimal.Should().BeTrue();
        cooperative.ProvenOptimal.Should().BeTrue();
        SetKey(cooperative).Should().Be(SetKey(parallel));
    }

    [Fact]
    public async Task Cooperative_YieldsBeforeEachTask()
    {
        var (pools, evaluator) = HeadOnly();
        var firstPoolChoices = pools[0].Candidates.Count;
        var yields = 0;

        var result = await GearBuilderService.SearchCooperativeAsync(pools, evaluator, TimeSpan.FromSeconds(30),
            CancellationToken.None, new SearchLimits(TaskDepth: 1, YieldSlice: TimeSpan.Zero), yieldAsync: () =>
            {
                yields++;
                return Task.CompletedTask;
            });

        result.ProvenOptimal.Should().BeTrue();
        firstPoolChoices.Should().BeGreaterThan(1);
        yields.Should().BeGreaterThanOrEqualTo(firstPoolChoices);
    }

    [Fact]
    public async Task Cooperative_YieldsOnlyWhenTheSliceHasPassed_AndStillFindsTheSameSet()
    {
        var evaluator = new GoalEvaluator(TiedGoals);
        var pools = Pools(TiedItems(), evaluator);
        var yields = 0;

        var parallel = GearBuilderService.Search(pools, evaluator, TimeSpan.FromSeconds(30), CancellationToken.None);
        // A slice longer than the whole search: one yield, before the first task of the one phase.
        var cooperative = await GearBuilderService.SearchCooperativeAsync(pools, evaluator, TimeSpan.FromSeconds(30),
            CancellationToken.None, new SearchLimits(YieldSlice: TimeSpan.FromHours(1)), yieldAsync: () =>
            {
                yields++;
                return Task.CompletedTask;
            });

        cooperative.ProvenOptimal.Should().BeTrue();
        SetKey(cooperative).Should().Be(SetKey(parallel));
        yields.Should().Be(1);
    }

    [Fact]
    public async Task Cooperative_PausingEveryCheckpoint_FindsTheSameSet()
    {
        // A zero slice pauses a task at every checkpoint (every 1024 nodes) and resumes the rest of its subtree
        // after a yield; the worker keeps its best across the pieces. The set found must not depend on where the
        // search was cut, nor on the task split it started from.
        var evaluator = new GoalEvaluator(TiedGoals);
        var pools = Pools(TiedItems(), evaluator);
        var parallel = GearBuilderService.Search(pools, evaluator, TimeSpan.FromSeconds(30), CancellationToken.None);
        var expected = SetKey(parallel);

        foreach (int? depth in new int?[] { null, 1, 2, 3 })
        {
            var yields = 0;
            var result = await GearBuilderService.SearchCooperativeAsync(pools, evaluator, TimeSpan.FromSeconds(30),
                CancellationToken.None, new SearchLimits(TaskDepth: depth, YieldSlice: TimeSpan.Zero), yieldAsync: () =>
                {
                    yields++;
                    return Task.CompletedTask;
                });

            result.ProvenOptimal.Should().BeTrue();
            SetKey(result).Should().Be(expected, $"task depth {depth?.ToString() ?? "default"}");
            // Paused at least once per 1024 nodes, so there were more yields than that.
            yields.Should().BeGreaterThan((int)(result.Stats.NodesVisited / 1024) / 2, $"task depth {depth?.ToString() ?? "default"}");
        }
    }

    [Theory]
    [InlineData("main", "main", false)]
    [InlineData("main", "sub", true)]
    [InlineData("ear1", "ear1", true)]      // ear2 is still free and takes from the same list
    [InlineData("ear1", "ear1,ear2", false)]
    [InlineData("ring1", "ring2", true)]
    [InlineData("ring1", "ring1,ring2", false)]
    public void NeedsItems_SkipsAListOnlyWhenEverySlotReadingItIsLocked(string loadSlot, string lockedSlots, bool expected)
    {
        var locked = lockedSlots.Split(',').ToDictionary(s => s, _ => (GearItem?)null);
        GearBuilderService.NeedsItems(loadSlot, locked).Should().Be(expected);
    }

    [Fact]
    public async Task Cooperative_Cancel_StopsBetweenTasks()
    {
        var (pools, evaluator) = HeadOnly();
        using var cts = new CancellationTokenSource();
        var yields = 0;

        var result = await GearBuilderService.SearchCooperativeAsync(pools, evaluator, TimeSpan.FromSeconds(30),
            cts.Token, new SearchLimits(TaskDepth: 1, YieldSlice: TimeSpan.Zero), yieldAsync: () =>
            {
                if (++yields == 2) cts.Cancel();
                return Task.CompletedTask;
            });

        result.ProvenOptimal.Should().BeFalse();
        yields.Should().Be(2);
    }

    [Fact]
    public async Task BuildAsync_ForceCooperative_MatchesDefault()
    {
        var items = TiedItems();
        var request = Request(TiedGoals);
        var ct = TestContext.Current.CancellationToken;

        var expected = await Service(items).BuildAsync(request, ct: ct);
        var cooperative = await CooperativeService(items).BuildAsync(request, ct: ct);

        expected.ProvenOptimal.Should().BeTrue();
        cooperative.ProvenOptimal.Should().BeTrue();
        SetKey(cooperative).Should().Be(SetKey(expected));
    }
}
