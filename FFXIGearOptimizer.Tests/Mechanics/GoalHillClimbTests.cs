using System.Text.Json;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Enemies.Models;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Jobs.Models;
using FFXIGearOptimizer.Core.Jobs.Services;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Mechanics.Services;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.Core.Repositories;
using Moq;

namespace FFXIGearOptimizer.Tests.Mechanics;

public class GoalHillClimbTests
{
    private const string WsDamage = "WS Damage";
    private const string TimeToTp = "Time to TP";

    private static GearItem Item(string name, string type, Dictionary<string, double>? stats = null, double damage = 0,
        string skillType = "") => new()
    {
        Name = name, Type = type, SkillType = skillType, Jobs = ["All"],
        AdditionalData = (stats ?? new()).Append(new("Dmg", damage))
            .ToDictionary(kv => kv.Key, kv => JsonSerializer.SerializeToElement(kv.Value)),
    };

    private static double Damage(IReadOnlyDictionary<string, GearItem?> set) =>
        set.Values.Sum(i => i?.AdditionalData is { } d && d.TryGetValue("Dmg", out var v) ? v.GetDouble() : 0);

    private static double Speed(IReadOnlyDictionary<string, GearItem?> set) =>
        set.Values.Sum(i => i?.AdditionalData is { } d && d.TryGetValue("Speed", out var v) ? v.GetDouble() : 0);

    private static readonly GearItem GlassBody = Item("Glass Body", "Body", damage: 20_000);
    private static readonly GearItem TankBody = Item("Tank Body", "Body", new() { ["PDT"] = -50 }, damage: 10_000);
    private static readonly GearItem TankHat = Item("Tank Hat", "Head", new() { ["PDT2"] = -10 }, damage: 100);
    private static readonly GearItem GlassHat = Item("Glass Hat", "Head", damage: 5_000);

    private static OptimizationService Service(Dictionary<string, List<GearItem>> gear, bool cooperative = false, Func<Task>? yieldAsync = null,
        Action<IReadOnlyDictionary<string, GearItem?>>? onRead = null, int batchSize = OptimizationService.DefaultCooperativeBatchSize,
        Func<IReadOnlyDictionary<string, GearItem?>, double>? timeToTp = null, bool allowStatOnlyGoals = false, bool disableNarrowing = false)
    {
        var gearService = new Mock<IGearService>();
        gearService.Setup(m => m.GetEquipmentBySlot(It.IsAny<string>()))
            .ReturnsAsync((string slot) => gear.TryGetValue(slot, out var items) ? items.ToList() : new List<GearItem>());
        var traits = new Mock<ITraitService>();
        traits.Setup(m => m.GetActiveTraitsAsync(It.IsAny<string>(), It.IsAny<int>())).ReturnsAsync(Enumerable.Empty<JobTrait>());
        return new OptimizationService(gearService.Object, traits.Object, new OptimizerState(), new PlayerState(TestStaticData.JobData()),
            new TestStatSource((_, goal, set) =>
            {
                if (goal == TimeToTp) return timeToTp?.Invoke(set) ?? 10 - Speed(set);
                if (goal != WsDamage) return null;
                onRead?.Invoke(set);
                return Damage(set);
            }), new Mock<IRepository<Enemy>>().Object)
        {
            AllowStatOnlyGoals = allowStatOnlyGoals,
            DisableNarrowing = disableNarrowing,
            ForceCooperative = cooperative,
            YieldAsync = yieldAsync ?? (() => Task.CompletedTask),
            CooperativeBatchSize = batchSize,
        };
    }

    private static OptimizationRequest Request(List<StatGoal>? goals) => new(
        [], [], "WAR", "NIN", 99, 0, 0, new Dictionary<string, GearItem?>(), Goals: goals);

    private static List<StatGoal> TankGoals(double reduction) =>
        [new("Physical Reduction", StatGoalKind.AtLeast, reduction), new(WsDamage, StatGoalKind.Maximize)];

    private static Dictionary<string, List<GearItem>> Gear() => new()
    {
        ["body"] = [GlassBody, TankBody],
        ["head"] = [GlassHat, TankHat],
    };

    [Fact]
    public async Task MeetsTheRequirement_BeforeRaisingWsDamage()
    {
        var result = await Service(new() { ["body"] = [GlassBody, TankBody] })
            .OptimizeGoalsAsync(Request(TankGoals(50)), ct: TestContext.Current.CancellationToken);

        result.BestSet["body"].Should().BeSameAs(TankBody);
        result.RequirementsMet.Should().BeTrue();
        result.Search.Should().Be(BuilderSearch.HillClimb);
        result.ProvenOptimal.Should().BeFalse();
        result.Stopped.Should().BeFalse();
        BuilderResultSummary.Outcome(result, false).Should().Be("Best found");
    }

    [Fact]
    public async Task Alternatives_RankTheOtherItemsOfASlot_ByTheGoals()
    {
        var midHat = Item("Mid Hat", "Head", damage: 1_000);
        var gear = Gear();
        gear["head"].Add(midHat);
        var request = Request([new(WsDamage, StatGoalKind.Maximize)]) with { FindAlternatives = true };

        var result = await Service(gear).OptimizeGoalsAsync(request, ct: TestContext.Current.CancellationToken);

        result.BestSet["head"].Should().BeSameAs(GlassHat);
        var head = result.Alternatives!["head"];
        head.Select(a => a.ItemName).Should().Equal("Mid Hat", "Tank Hat");
        head[0].Deltas.Single().Should().Match<StatDelta>(d => d.StatId == WsDamage && d.Delta == -4_000);
        result.Alternatives["body"].Single().ItemName.Should().Be("Tank Body");
    }

    [Fact]
    public async Task Alternatives_OffByDefault()
    {
        var result = await Service(Gear()).OptimizeGoalsAsync(Request([new(WsDamage, StatGoalKind.Maximize)]),
            ct: TestContext.Current.CancellationToken);

        result.Alternatives.Should().BeNull();
    }

    [Fact]
    public async Task UnmeetableRequirement_SaysSo_AndKeepsTheClosestSet()
    {
        var result = await Service(Gear()).OptimizeGoalsAsync(Request(TankGoals(90)), ct: TestContext.Current.CancellationToken);

        result.RequirementsMet.Should().BeFalse();
        result.Warnings.Should().Contain("No set found that meets: Physical Reduction");
        result.BestSet["body"].Should().BeSameAs(TankBody);
        result.BestSet["head"].Should().BeSameAs(TankHat);
        result.Totals.Single(t => t.StatId == "Physical Reduction").Raw.Should().Be(60);
    }

    [Fact]
    public async Task Stop_ReturnsTheBestSetSoFar()
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var progress = new Recorder(p =>
        {
            if (p.BestTotals?.Single(t => t.StatId == "Physical Reduction").Raw > 0) cts.Cancel();
        });
        var service = Service(Gear(), cooperative: true);

        var result = await service.OptimizeGoalsAsync(Request(TankGoals(50)), progress, cts.Token);

        result.Stopped.Should().BeTrue();
        result.BestSet["head"].Should().BeSameAs(TankHat);
        result.BestSet["body"].Should().BeNull("the search stopped before it reached the body slot");
        result.Totals.Single(t => t.StatId == "Physical Reduction").Raw.Should().Be(10);
        progress.Reports.Should().HaveCount(5, "main, sub, ranged and ammo, then the head slot that improved");
        BuilderResultSummary.Outcome(result, false).Should().Be("Best found (stopped)");
    }

    [Fact]
    public async Task Narrowing_KeepsAnItemNoSingleItemBeatsOnBothTheEngineInputsAndTheGoals()
    {
        var hybrid = Item("Hybrid Body", "Body", new() { ["PDT"] = -30 }, damage: 12_000);
        var glass = Item("Glass Body", "Body", damage: 20_000);
        var tank = Item("Tank Body", "Body", new() { ["PDT"] = -40 }, damage: 10_000);
        var guardHat = Item("Guard Hat", "Head", new() { ["PDT"] = -20 }, damage: 100);
        var gear = new Dictionary<string, List<GearItem>>
        {
            ["body"] = [hybrid, glass, tank],
            ["head"] = [GlassHat, guardHat],
        };

        var result = await Service(gear).OptimizeGoalsAsync(Request(TankGoals(50)), ct: TestContext.Current.CancellationToken);

        result.Stats.PoolSizeAfter["body"].Should().Be(4, "no body is beaten on the engine's inputs and the goals by one item");
        result.BestSet["body"].Should().BeSameAs(hybrid);
        result.BestSet["head"].Should().BeSameAs(guardHat);
        result.RequirementsMet.Should().BeTrue();
        result.Totals.Single(t => t.StatId == WsDamage).Raw.Should().Be(12_100);
    }

    [Fact]
    public async Task CooperativeStop_DuringTheSubFollowUp_ReturnsTheLastAcceptedSet()
    {
        var greatSword = Item("Great Sword", "Weapon", damage: 1_000, skillType: "Great Sword");
        var grip = Item("Grip", "Grip");
        var sword = Item("Sword", "Weapon", damage: 5_000, skillType: "Sword");
        var shieldA = Item("Shield A", "Shield", damage: 10);
        var shieldB = Item("Shield B", "Shield", new() { ["VIT"] = 3 }, damage: 5);
        var gear = new Dictionary<string, List<GearItem>>
        {
            ["main"] = [greatSword, sword],
            ["sub"] = [grip, shieldA, shieldB],
        };
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var swordWithShield = 0;
        var service = Service(gear, cooperative: true, batchSize: 1, onRead: set =>
        {
            if (ReferenceEquals(set.GetValueOrDefault("main"), sword) && set.GetValueOrDefault("sub")?.Type == "Shield"
                && ++swordWithShield == 4)
                cts.Cancel();
        });
        var request = Request([new(WsDamage, StatGoalKind.Maximize)]) with
        {
            CurrentGear = new Dictionary<string, GearItem?> { ["main"] = greatSword, ["sub"] = grip },
        };

        var result = await service.OptimizeGoalsAsync(request, ct: cts.Token);

        swordWithShield.Should().Be(4, "the stop came while the search picked a shield for the new main");
        result.Stopped.Should().BeTrue();
        result.BestSet["main"].Should().BeSameAs(greatSword);
        result.BestSet["sub"].Should().BeSameAs(grip);
        result.Totals.Single(t => t.StatId == WsDamage).Raw.Should().Be(1_000);
    }

    [Fact]
    public async Task TimeToTp_Minimize_PicksTheFasterItem()
    {
        var fast = Item("Fast Hat", "Head", new() { ["Speed"] = 3 });
        var slow = Item("Slow Hat", "Head", new() { ["Speed"] = 1 });

        var result = await Service(new() { ["head"] = [slow, fast] })
            .OptimizeGoalsAsync(Request([new(TimeToTp, StatGoalKind.Minimize)]), ct: TestContext.Current.CancellationToken);

        result.BestSet["head"].Should().BeSameAs(fast);
        result.Search.Should().Be(BuilderSearch.HillClimb);
        result.Totals.Single(t => t.StatId == TimeToTp).Raw.Should().Be(7);
    }

    [Fact]
    public async Task TimeToTp_AtMostRequirement_ComesBeforeThePriorityGoal()
    {
        var quick = Item("Quick Body", "Body", new() { ["Speed"] = 5 });
        var tank = Item("Tank Body", "Body", new() { ["PDT"] = -50, ["Speed"] = 3 });
        List<StatGoal> goals = [new(TimeToTp, StatGoalKind.AtMost, 6), new("Physical Reduction", StatGoalKind.Maximize)];

        var result = await Service(new() { ["body"] = [tank, quick] })
            .OptimizeGoalsAsync(Request(goals), ct: TestContext.Current.CancellationToken);

        result.BestSet["body"].Should().BeSameAs(quick, "it reaches 5 s; the tankier body takes 7 s");
        result.RequirementsMet.Should().BeTrue();
        result.Totals.Single(t => t.StatId == "Physical Reduction").Raw.Should().Be(0);
    }

    [Fact]
    public async Task TimeToTp_NoTimeSet_NeverMeetsAnAtMostRequirement()
    {
        var result = await Service(Gear(), timeToTp: _ => EngineHillClimbStats.NoTimeToTp)
            .OptimizeGoalsAsync(Request([new(TimeToTp, StatGoalKind.AtMost, 6)]), ct: TestContext.Current.CancellationToken);

        result.RequirementsMet.Should().BeFalse();
        result.Warnings.Should().Contain($"No set found that meets: {TimeToTp}");
        result.Totals.Single(t => t.StatId == TimeToTp).Raw.Should().Be(EngineHillClimbStats.NoTimeToTp);
    }

    [Fact]
    public async Task WithoutAnEngineGoal_Throws()
    {
        var run = () => Service(Gear()).OptimizeGoalsAsync(Request([new("STR", StatGoalKind.Maximize)]),
            ct: TestContext.Current.CancellationToken);

        await run.Should().ThrowAsync<ArgumentException>().WithMessage("*use the Builder*");
    }

    [Fact]
    public async Task StatOnlyGoals_RunWhenTheSeamAllowsThem()
    {
        var defending = Item("Defending Ring", "Ring", new() { ["DT"] = -10 });
        var gear = OptimizationExclusionTests.VrRingGear();
        gear["ring1"] = [.. gear["ring1"], defending];
        gear["ring2"] = [.. gear["ring2"], defending];
        var service = Service(gear, allowStatOnlyGoals: true);

        var result = await service.OptimizeGoalsAsync(Request([new("DT", StatGoalKind.Maximize)]), ct: TestContext.Current.CancellationToken);

        result.Search.Should().Be(BuilderSearch.HillClimb);
        result.Stopped.Should().BeFalse();
        new[] { result.BestSet["ring1"]?.Name, result.BestSet["ring2"]?.Name }.Should().Contain("Defending Ring");
        result.Totals.Single().Raw.Should().Be(10, "one defending ring: the same item cannot be worn twice");
    }

    [Fact]
    public async Task WithoutGoals_Throws()
    {
        var run = () => Service(Gear()).OptimizeGoalsAsync(Request(null), ct: TestContext.Current.CancellationToken);

        await run.Should().ThrowAsync<ArgumentException>().WithMessage("*use the Builder*");
    }

    [Fact]
    public async Task GoalsTheEvaluatorRejects_Throw()
    {
        var run = () => Service(Gear()).OptimizeGoalsAsync(Request([new(WsDamage, StatGoalKind.Minimize)]),
            ct: TestContext.Current.CancellationToken);

        await run.Should().ThrowAsync<ArgumentException>().WithMessage("*maximized*");
    }

    [Fact]
    public async Task ReportsProgress()
    {
        var progress = new Recorder();
        var goals = TankGoals(50);

        await Service(Gear()).OptimizeGoalsAsync(Request(goals), progress, TestContext.Current.CancellationToken);

        progress.Reports.Should().NotBeEmpty();
        progress.Reports.Should().Contain(p => p.BestTotals != null && p.BestTotals.Select(t => t.StatId).SequenceEqual(goals.Select(g => g.StatId)));
        progress.Reports[^1].HasFeasible.Should().BeTrue();
    }

    [Fact]
    public async Task OptimizeGoalsAsync_Progress_CarriesBestSet()
    {
        var progress = new Recorder();

        var result = await Service(Gear()).OptimizeGoalsAsync(Request(TankGoals(50)), progress, TestContext.Current.CancellationToken);

        var named = result.BestSet.Where(kv => kv.Value != null).ToDictionary(kv => kv.Key, kv => kv.Value!.Name);
        progress.Reports[^1].BestSet.Should().NotBeNullOrEmpty().And.BeEquivalentTo(named);
        progress.Reports.SelectMany(p => p.BestSet?.Keys ?? []).Should().OnlyContain(k => BuilderResultSummary.SlotOrder.Contains(k));
    }

    [Fact]
    public async Task TwoSlotSwap_TreatsASameNameDifferentInstanceAsTheSeedItem()
    {
        var seedTwin = Item("Twin Ring", "Ring", damage: 100);
        var copyTwin = Item("Twin Ring", "Ring", damage: 100);
        var third = Item("Third Ring", "Ring", damage: 10);
        var anchor = Item("Anchor Ring", "Ring", damage: 100);
        var other = Item("Other Ring", "Ring", damage: 10);
        var gear = new Dictionary<string, List<GearItem>> { ["ring1"] = [seedTwin, copyTwin, third], ["ring2"] = [anchor, other] };
        var pairedWithOther = new List<GearItem?>();
        var service = Service(gear, disableNarrowing: true, onRead: set =>
        {
            if (set.GetValueOrDefault("ring2") == other) lock (pairedWithOther) pairedWithOther.Add(set.GetValueOrDefault("ring1"));
        });
        var request = Request([new(WsDamage, StatGoalKind.Maximize)]) with
        {
            CurrentGear = new Dictionary<string, GearItem?> { ["ring1"] = seedTwin, ["ring2"] = anchor },
        };

        var result = await service.OptimizeGoalsAsync(request, ct: TestContext.Current.CancellationToken);

        result.Stopped.Should().BeFalse();
        result.BestSet["ring1"].Should().BeSameAs(seedTwin);
        result.BestSet["ring2"].Should().BeSameAs(anchor);
        pairedWithOther.Should().Contain(third, "the pair search ran and tried the other ring1 candidate");
        pairedWithOther.Should().NotContain(copyTwin, "a same-name item is the seed item, not a change");
    }

    private sealed class Recorder(Action<BuilderProgress>? onReport = null) : IProgress<BuilderProgress>
    {
        private readonly List<BuilderProgress> _reports = [];

        public List<BuilderProgress> Reports { get { lock (_reports) return [.. _reports]; } }

        public void Report(BuilderProgress value)
        {
            lock (_reports) _reports.Add(value);
            onReport?.Invoke(value);
        }
    }
}
