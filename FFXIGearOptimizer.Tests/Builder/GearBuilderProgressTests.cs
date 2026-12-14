using System.Diagnostics;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Jobs.Models;
using FFXIGearOptimizer.Core.Jobs.Services;
using FFXIGearOptimizer.Core.Models;
using Moq;
using static FFXIGearOptimizer.Tests.Builder.GearBuilderSearchTests;

namespace FFXIGearOptimizer.Tests.Builder;

/// <summary>Unlimited budget, cancellation and live progress of the builder (in-memory gear only).</summary>
public class GearBuilderProgressTests
{
    /// <summary>
    /// A synchronous <see cref="IProgress{T}"/> (unlike <see cref="Progress{T}"/>, which posts to the thread
    /// pool), so each report is recorded at the moment the engine calls Report.
    /// </summary>
    private sealed class Recorder(Action<BuilderProgress>? onReport = null) : IProgress<BuilderProgress>
    {
        private readonly List<(BuilderProgress Report, long Timestamp)> _reports = [];

        public void Report(BuilderProgress value)
        {
            lock (_reports) _reports.Add((value, Stopwatch.GetTimestamp()));
            onReport?.Invoke(value);
        }

        public List<(BuilderProgress Report, long Timestamp)> Snapshot()
        {
            lock (_reports) return [.. _reports];
        }
    }

    private static readonly List<StatGoal> SmallGoals =
    [
        new("Physical Reduction", StatGoalKind.AtLeast, 30),
        new("Magic Evasion", StatGoalKind.Maximize)
    ];

    private static Dictionary<string, List<GearItem>> SmallFixture() => new()
    {
        ["head"] = [Item("H1", "Head", pdt: -20, meva: 50), Item("H2", "Head", pdt: -10, meva: 80)],
        ["body"] = [Item("B1", "Body", pdt: -20, meva: 60), Item("B2", "Body", meva: 120)],
        ["hands"] = [Item("G1", "Hands", pdt: -10, meva: 30), Item("G2", "Hands", meva: 50)],
        ["legs"] = [Item("L1", "Legs", pdt: -10, meva: 40), Item("L2", "Legs", meva: 65)],
    };

    /// <summary>
    /// 10 pools (8 single slots, ear and ring pairs) of 12 items each whose two stats trade off against
    /// each other, so nothing is dominated and the bound prunes poorly: the full search runs for seconds.
    /// </summary>
    private static Dictionary<string, List<GearItem>> SlowFixture()
    {
        string[] slots = ["head", "neck", "body", "hands", "back", "waist", "legs", "feet", "ear1", "ring1"];
        string[] types = ["Head", "Neck", "Body", "Hands", "Back", "Waist", "Legs", "Feet", "Earring", "Ring"];
        var random = new Random(12345);
        var items = new Dictionary<string, List<GearItem>>();
        for (var s = 0; s < slots.Length; s++)
            items[slots[s]] = Enumerable.Range(0, 12)
                .Select(k =>
                {
                    var mnd = random.Next(0, 40);
                    return Item($"{types[s]} {k}", types[s], mnd: mnd,
                        extra: new Dictionary<string, double> { ["HP"] = 40 - mnd + random.Next(0, 3) });
                })
                .ToList();
        return items;
    }

    private static readonly List<StatGoal> SlowGoals =
    [
        new("MND", StatGoalKind.Maximize, Priority: 1, Cap: double.PositiveInfinity),
        new("HP", StatGoalKind.Maximize, Priority: 1, Cap: double.PositiveInfinity)
    ];

    private static string Names(BuilderResult r) =>
        string.Join(",", r.BestSet.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => $"{kv.Key}={kv.Value?.Name}"));

    [Fact]
    public void SearchBudget_Null_IsUnlimited()
    {
        var request = Request(SmallGoals);

        GearBuilderService.SearchBudget(request with { TimeBudgetMs = null }).Should().Be(TimeSpan.MaxValue);
        GearBuilderService.SearchBudget(request with { TimeBudgetMs = 5 }).Should().Be(TimeSpan.FromMilliseconds(5));
        GearBuilderService.SearchBudget(request with { TimeBudgetMs = 0 }).Should().Be(TimeSpan.FromMilliseconds(1));
        GearBuilderService.SearchBudget(request with { TimeBudgetMs = 90_000 }).Should().Be(TimeSpan.FromMilliseconds(60_000));
    }

    [Fact]
    public void BuilderRequest_DefaultBudget_IsUnlimited()
    {
        new BuilderRequest("WHM", "SCH", 99, 0, SmallGoals, new Dictionary<string, GearItem?>())
            .TimeBudgetMs.Should().BeNull();
    }

    [Fact]
    public async Task BuildAsync_UnlimitedBudget_ProvesOptimal()
    {
        var service = Service(SmallFixture());
        var ct = TestContext.Current.CancellationToken;

        var unlimited = await service.BuildAsync(Request(SmallGoals) with { TimeBudgetMs = null }, ct: ct);
        var bounded = await service.BuildAsync(Request(SmallGoals) with { TimeBudgetMs = 60_000 }, ct: ct);

        unlimited.ProvenOptimal.Should().BeTrue();
        bounded.ProvenOptimal.Should().BeTrue();
        Names(unlimited).Should().Be(Names(bounded));
    }

    [Fact]
    public async Task BuildAsync_CancelledMidSearch_ReturnsBestSoFar()
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var progress = new Recorder(p =>
        {
            if (p.BestTotals != null) cts.Cancel();
        });
        var request = Request(SlowGoals) with { TimeBudgetMs = null };

        var clock = Stopwatch.StartNew();
        var result = await Service(SlowFixture()).BuildAsync(request, progress, cts.Token);
        clock.Stop();

        cts.IsCancellationRequested.Should().BeTrue("a report with a best set arrived and cancelled the run");
        clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(2));
        result.ProvenOptimal.Should().BeFalse();
        result.BestSet.Values.Count(i => i != null).Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task BuildAsync_CancelledBeforeSearch_ReturnsPromptly()
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var gear = new Mock<IGearService>();
        gear.Setup(g => g.GetEquipmentBySlot(It.IsAny<string>()))
            .Returns(async (string _) =>
            {
                await Task.Delay(TimeSpan.FromSeconds(5), cts.Token);
                return Enumerable.Empty<GearItem>();
            });
        var traits = new Mock<ITraitService>();
        traits.Setup(t => t.GetActiveTraitsAsync(It.IsAny<string>(), It.IsAny<int>()))
            .ReturnsAsync(Enumerable.Empty<JobTrait>());
        var service = new GearBuilderService(gear.Object, traits.Object);
        var progress = new Recorder();

        cts.CancelAfter(TimeSpan.FromMilliseconds(100));
        var clock = Stopwatch.StartNew();
        var result = await service.BuildAsync(Request(SmallGoals) with { TimeBudgetMs = null }, progress, cts.Token);
        clock.Stop();

        clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(1));
        result.ProvenOptimal.Should().BeFalse();
        result.BestSet.Values.Should().AllSatisfy(i => i.Should().BeNull());
        progress.Snapshot().Should().ContainSingle("only the final report is sent when no search ran");
    }

    [Fact]
    public async Task BuildAsync_CancelledDuringSetup_WithGearServiceIgnoringToken_StillReturnsPromptly()
    {
        // A gear service that ignores cancellation (e.g. an HTTP call without the token) must not hold the run.
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var gear = new Mock<IGearService>();
        gear.Setup(g => g.GetEquipmentBySlot(It.IsAny<string>()))
            .Returns(async (string _) =>
            {
                await Task.Delay(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
                return Enumerable.Empty<GearItem>();
            });
        var traits = new Mock<ITraitService>();
        traits.Setup(t => t.GetActiveTraitsAsync(It.IsAny<string>(), It.IsAny<int>()))
            .ReturnsAsync(Enumerable.Empty<JobTrait>());
        var service = new GearBuilderService(gear.Object, traits.Object);

        cts.CancelAfter(TimeSpan.FromMilliseconds(100));
        var clock = Stopwatch.StartNew();
        var result = await service.BuildAsync(Request(SmallGoals) with { TimeBudgetMs = null }, ct: cts.Token);
        clock.Stop();

        clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(1));
        result.ProvenOptimal.Should().BeFalse();
    }

    [Fact]
    public async Task BuildAsync_AlreadyCancelled_ReturnsLockedSet()
    {
        var locked = new Dictionary<string, GearItem?> { ["head"] = Item("Locked Hat", "Head", meva: 1) };
        var progress = new Recorder();

        var result = await Service(SmallFixture())
            .BuildAsync(Request(SmallGoals, locked) with { TimeBudgetMs = null }, progress, new CancellationToken(true));

        result.ProvenOptimal.Should().BeFalse();
        result.BestSet["head"]!.Name.Should().Be("Locked Hat");
        progress.Snapshot().Should().ContainSingle();
    }

    [Fact]
    public async Task Progress_FinalReportMatchesResult_AndNoneAfterReturn()
    {
        var progress = new Recorder();
        var ct = TestContext.Current.CancellationToken;

        var result = await Service(SmallFixture()).BuildAsync(Request(SmallGoals) with { TimeBudgetMs = null }, progress, ct);
        var countAtReturn = progress.Snapshot().Count;
        await Task.Delay(300, ct);
        var reports = progress.Snapshot();

        reports.Should().HaveCount(countAtReturn, "nothing may be reported after BuildAsync returns");
        reports.Should().NotBeEmpty();
        var last = reports[^1].Report;
        last.NodesVisited.Should().Be(result.Stats.NodesVisited);
        last.HasFeasible.Should().Be(result.RequirementsMet);
        last.BestTotals!.Select(t => (t.StatId, t.Raw)).Should().Equal(result.Totals.Select(t => (t.StatId, t.Raw)));
    }

    private static Dictionary<string, string> Named(BuilderResult r) =>
        r.BestSet.Where(kv => kv.Value != null).ToDictionary(kv => kv.Key, kv => kv.Value!.Name);

    [Fact]
    public async Task ExactSearch_Progress_CarriesBestSet()
    {
        var progress = new Recorder();

        var result = await Service(SmallFixture())
            .BuildAsync(Request(SmallGoals) with { TimeBudgetMs = null }, progress, TestContext.Current.CancellationToken);

        var reports = progress.Snapshot();
        reports.Should().NotBeEmpty();
        reports[^1].Report.BestSet.Should().NotBeNullOrEmpty().And.BeEquivalentTo(Named(result));
    }

    [Fact]
    public async Task ExactSearch_LiveProgress_CarriesBestSet()
    {
        var progress = new Recorder();

        await Service(SlowFixture()).BuildAsync(Request(SlowGoals) with { TimeBudgetMs = 1_500 }, progress,
            TestContext.Current.CancellationToken);

        var reports = progress.Snapshot().Select(r => r.Report).ToList();
        reports.Should().HaveCountGreaterThan(1);
        reports.SkipLast(1).Should().Contain(r => r.BestSet != null, "live reports before the last carry the best set so far");
        reports.Where(r => r.BestTotals != null).Should().OnlyContain(r => r.BestSet != null);
        reports.SelectMany(r => r.BestSet?.Keys ?? []).Should().OnlyContain(k => BuilderResultSummary.SlotOrder.Contains(k));
    }

    [Fact]
    public async Task GearBuilderService_Progress_CarriesBestSet()
    {
        var locked = new Dictionary<string, GearItem?> { ["head"] = Item("Locked Hat", "Head", meva: 1) };
        var progress = new Recorder();

        var result = await Service(SmallFixture())
            .BuildAsync(Request(SmallGoals, locked) with { TimeBudgetMs = null }, progress, new CancellationToken(true));

        progress.Snapshot()[^1].Report.BestSet.Should().NotBeNullOrEmpty().And.BeEquivalentTo(Named(result));
    }

    [Fact]
    public async Task Progress_IsThrottled()
    {
        var ct = TestContext.Current.CancellationToken;
        var progress = new Recorder();
        // A 1.5 s budget keeps the run longer than 1 s without depending on how long the full search takes.
        var request = Request(SlowGoals) with { TimeBudgetMs = 1_500 };

        var result = await Service(SlowFixture()).BuildAsync(request, progress, ct);
        var reports = progress.Snapshot();

        result.Stats.ElapsedMs.Should().BeGreaterThan(1_000, "the run must be long enough to sample progress");
        reports.Count.Should().BeGreaterThanOrEqualTo(3, "a run over 1 s reports about four times a second");
        var gaps = reports.SkipLast(1).Zip(reports.Skip(1).SkipLast(1))
            .Select(pair => Stopwatch.GetElapsedTime(pair.First.Timestamp, pair.Second.Timestamp))
            .ToList();
        gaps.Should().AllSatisfy(gap => gap.Should().BeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(200)));
        reports.Select(r => r.Report.NodesVisited).Should().BeInAscendingOrder();
    }
}
