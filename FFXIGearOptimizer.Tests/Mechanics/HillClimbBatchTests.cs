using AwesomeAssertions;
using FFXIGearOptimizer.Core.Enemies.Models;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Jobs.Models;
using FFXIGearOptimizer.Core.Jobs.Services;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Mechanics.Services;
using FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.Core.Repositories;
using Moq;
using Xunit;

namespace FFXIGearOptimizer.Tests.Mechanics;

/// <summary>
/// The hill-climb's batch evaluation seam: a remote evaluator (the browser's workers) must give the same set and fitness
/// as the cooperative path, whatever order its items finish in, and the service must fall back to local evaluation when it fails.
/// </summary>
public class HillClimbBatchTests
{
    // ---- Fixtures ----

    internal sealed record Fixture(
        Dictionary<string, List<GearItem>> Gear, OptimizationRequest Request, IHillClimbStatSource Stats)
    {
        public HillClimbEvaluatorCore Core() => new(Stats);

        public OptimizationService Service(bool cooperative, IHillClimbEvaluator? remote = null,
            int minRemoteBatch = OptimizationService.DefaultMinRemoteBatch, bool disableNarrowing = false)
        {
            var gearServiceMock = new Mock<IGearService>();
            gearServiceMock.Setup(m => m.GetEquipmentBySlot(It.IsAny<string>()))
                .ReturnsAsync((string slot) => Gear.TryGetValue(slot, out var items) ? items.ToList() : new List<GearItem>());
            var traitServiceMock = new Mock<ITraitService>();
            traitServiceMock.Setup(m => m.GetActiveTraitsAsync(It.IsAny<string>(), It.IsAny<int>()))
                .ReturnsAsync(Enumerable.Empty<JobTrait>());

            return new OptimizationService(
                gearServiceMock.Object, traitServiceMock.Object,
                new OptimizerState(), new PlayerState(TestStaticData.JobData()), Stats, new Mock<IRepository<Enemy>>().Object, remote: remote)
            {
                ForceCooperative = cooperative,
                YieldAsync = () => Task.CompletedTask,
                MinRemoteBatch = minRemoteBatch,
                DisableNarrowing = disableNarrowing,
            };
        }
    }

    // Made-up gear the engine does not know: the goals are the linear model narrowing assumes (TestStatSource).
    private static Fixture RealMapperFixture(Dictionary<string, List<GearItem>> gear, OptimizationRequest request) =>
        new(gear, request, new TestStatSource());

    /// <summary>A weapon-skill fixture: the damage is a weighted sum of the set's STR, DEX, Attack and Accuracy.</summary>
    private static Fixture WsDamageFixture()
    {
        var stats = new TestStatSource((_, goal, set) => goal == "WS Damage"
            ? 1000 + set.Values.Where(i => i != null).Sum(i => i!.STR * 7 + i.DEX * 5 + i.Attack * 3 + i.Accuracy * 2)
            : null);
        var request = OptimizationExclusionTests.NarrowingRequest([new("WS Damage", OptimizationTarget.Maximize)]) with
        {
            SelectedWeaponSkill = "Savage Blade",
            SelectedTpLevel = 1500,
            SelectedEnemyId = "1",
        };
        return new(OptimizationExclusionTests.MixedStatGear(), request, stats);
    }

    internal static Fixture CaseFixture(string name) => name switch
    {
        "HpMax" => RealMapperFixture(OptimizationExclusionTests.MixedStatGear(),
            OptimizationExclusionTests.NarrowingRequest([new("HP", OptimizationTarget.Maximize)])),
        "DtMaxWithFloor" => RealMapperFixture(OptimizationExclusionTests.MixedStatGear(), OptimizationExclusionTests.NarrowingRequest(
            [new("HP", OptimizationTarget.Maximize, 5), new("DT", OptimizationTarget.Maximize, 10)],
            [new("DT", ConstraintOperator.GreaterThanOrEqual, 20)])),
        "StrAttackMix" => RealMapperFixture(OptimizationExclusionTests.MixedStatGear(), OptimizationExclusionTests.NarrowingRequest(
            [new("STR", OptimizationTarget.Maximize, 10), new("Attack", OptimizationTarget.Maximize, 5), new("Accuracy", OptimizationTarget.Maximize, 5)])),
        "VrRingStr" => RealMapperFixture(OptimizationExclusionTests.VrRingGear(),
            OptimizationExclusionTests.NarrowingRequest([new("STR", OptimizationTarget.Maximize)])),
        "WsDamage" => WsDamageFixture(),
        "WeaponFollowUps" => WeaponFollowUpsFixture(),
        "OncaSuitSeededLegs" => OncaSuitFixture(),
        "CloakAndHoseSeeded" => CloakAndHoseFixture(),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    public static TheoryData<string> Cases() => new("HpMax", "DtMaxWithFloor", "StrAttackMix", "VrRingStr", "WsDamage", "WeaponFollowUps",
        "OncaSuitSeededLegs", "CloakAndHoseSeeded");

    /// <summary>
    /// Maximizing HP with Onca Suit (blocks legs) the best body by far, starting from a set with legs equipped. A single
    /// body move can't put Onca Suit on while legs hold an item, so only the (body, legs) swap reaches the expected set:
    /// Onca Suit with empty legs (<see cref="ExpectCaseResult"/>).
    /// </summary>
    private static Fixture OncaSuitFixture()
    {
        var gear = OptimizationExclusionTests.MixedStatGear();
        gear["body"] = [.. gear["body"], new GearItem { Name = "Onca Suit", Jobs = ["All"], Type = "Equipment", HP = 1000 }];
        var request = OptimizationExclusionTests.NarrowingRequest([new("HP", OptimizationTarget.Maximize)]) with
        {
            CurrentGear = new Dictionary<string, GearItem?> { ["body"] = gear["body"][0], ["legs"] = gear["legs"][0] },
        };
        return RealMapperFixture(gear, request);
    }

    /// <summary>
    /// Maximizing HP with Lugra Cloak +1 (blocks head) the best body and Esthete's Hose (blocks feet) the best legs, starting
    /// from a set with head and feet equipped: the (body, head) and (legs, feet) swaps reach the expected set.
    /// </summary>
    private static Fixture CloakAndHoseFixture()
    {
        var gear = OptimizationExclusionTests.MixedStatGear();
        gear["body"] = [.. gear["body"], new GearItem { Name = "Lugra Cloak +1", Jobs = ["All"], Type = "Equipment", HP = 1000 }];
        gear["legs"] = [.. gear["legs"], new GearItem { Name = "Esthete's Hose", Jobs = ["All"], Type = "Equipment", HP = 500 }];
        var request = OptimizationExclusionTests.NarrowingRequest([new("HP", OptimizationTarget.Maximize)]) with
        {
            CurrentGear = new Dictionary<string, GearItem?> { ["head"] = gear["head"][0], ["feet"] = gear["feet"][0] },
        };
        return RealMapperFixture(gear, request);
    }

    /// <summary>
    /// main, sub, ranged and ammo unlocked (WAR, no Dual Wield), maximizing STR, so the candidate evaluation's sub and ammo
    /// follow-ups (which read the run context's "sub" and "ammo" lists) decide the result.
    /// Pass 1 takes the great axe with a grip and the gun with a bullet: the sword and the bow lose while sub and ammo are empty.
    /// Pass 2 can only improve through the follow-ups: the sword with the grip is invalid, so its follow-up picks the best
    /// shield (sword 10 + shield 30 > axe 25 + grip 4); the bow with the bullet is invalid, so its follow-up picks the best
    /// arrow (bow 5 + arrow 20 > gun 8 + bullet 6). The shield can't sit beside the axe and the arrow can't go with the gun,
    /// so the expected set (<see cref="ExpectCaseResult"/>) is reachable only through those follow-ups.
    /// </summary>
    private static Fixture WeaponFollowUpsFixture()
    {
        var all = new List<string> { "All" };
        var gear = OptimizationExclusionTests.MixedStatGear();
        gear["main"] =
        [
            new GearItem { Name = "Test Sword", Jobs = all, Type = "Weapon", SkillType = "Sword", DMG = 150, Delay = 240, STR = 10 },
            new GearItem { Name = "Test Great Axe", Jobs = all, Type = "Weapon", SkillType = "Great Axe", DMG = 300, Delay = 480, STR = 25 },
        ];
        gear["sub"] =
        [
            new GearItem { Name = "Test Shield", Jobs = all, Type = "Shield", SkillType = "Shield", STR = 30 },
            new GearItem { Name = "Test Small Shield", Jobs = all, Type = "Shield", SkillType = "Shield", STR = 12 },
            new GearItem { Name = "Test Grip", Jobs = all, Type = "Grip", STR = 4 },
        ];
        gear["ranged"] =
        [
            new GearItem { Name = "Test Bow", Jobs = all, Type = "Equipment", SkillType = "Bow", DMG = 100, Delay = 300, STR = 5 },
            new GearItem { Name = "Test Gun", Jobs = all, Type = "Equipment", SkillType = "Gun", DMG = 100, Delay = 300, STR = 8 },
        ];
        gear["ammo"] =
        [
            new GearItem { Name = "Test Arrow", Jobs = all, Type = "Arrow", STR = 20 },
            new GearItem { Name = "Test Light Arrow", Jobs = all, Type = "Arrow", STR = 12 },
            new GearItem { Name = "Test Bullet", Jobs = all, Type = "Bullet", STR = 6 },
            new GearItem { Name = "Test Sachet", Jobs = all, Type = "Equipment", STR = 2 },
        ];
        var request = OptimizationExclusionTests.NarrowingRequest([new("STR", OptimizationTarget.Maximize)]) with { LockedSlots = [] };
        return RealMapperFixture(gear, request);
    }

    /// <summary>
    /// Every result is a valid set (no item in a slot another blocks). For the weapon case, the result must hold the weapons
    /// that only the sub and ammo follow-ups can bring in; for the slot-blocker cases, the blockers with their slots empty.
    /// </summary>
    internal static void ExpectCaseResult(string caseName, OptimizationResult result)
    {
        GearCompatibility.Conflicts(result.BestSet).Should().BeFalse("the hill-climb never returns a blocked slot with an item in it");
        var names = Names(result);
        if (caseName == "OncaSuitSeededLegs")
        {
            names["body"].Should().Be("Onca Suit");
            names["legs"].Should().BeNull();
            return;
        }
        if (caseName == "CloakAndHoseSeeded")
        {
            names["body"].Should().Be("Lugra Cloak +1");
            names["head"].Should().BeNull();
            names["legs"].Should().Be("Esthete's Hose");
            names["feet"].Should().BeNull();
            return;
        }
        if (caseName != "WeaponFollowUps") return;
        names["main"].Should().Be("Test Sword", "the sword wins only with the shield its sub follow-up picks");
        names["sub"].Should().Be("Test Shield");
        names["ranged"].Should().Be("Test Bow", "the bow wins only with the arrow its ammo follow-up picks");
        names["ammo"].Should().Be("Test Arrow");
    }

    internal static Dictionary<string, string?> Names(OptimizationResult result) =>
        result.BestSet.ToDictionary(kv => kv.Key, kv => kv.Value?.Name);

    // ---- Test evaluators ----

    /// <summary>
    /// Evaluates through a real <see cref="HillClimbEvaluatorCore"/>, each item after a seeded random delay so items finish
    /// out of order, and returns the results in index order. Optionally throws on its Nth batch of one kind.
    /// </summary>
    private sealed class ScrambledEvaluator(HillClimbEvaluatorCore core, int seed = 7) : IHillClimbEvaluator
    {
        private readonly Random _random = new(seed);
        private HillClimbRunContext? _context;
        public int StartCalls;
        public int CandidateCalls;
        public int PairCalls;
        public int CallsAfterThrow;
        public int ThrowOnCandidateCall;
        public int ThrowOnPairCall;
        private bool _thrown;

        public bool IsReady => true;

        public Task StartRunAsync(Guid runId, HillClimbRunContext context, CancellationToken ct)
        {
            if (_thrown) CallsAfterThrow++;
            StartCalls++;
            _context = context;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<double[]?>> EvaluateCandidatesAsync(Guid runId, IReadOnlyDictionary<string, GearItem?> bestSet,
            string slot, IReadOnlyList<GearItem?> items, CancellationToken ct)
        {
            if (_thrown) CallsAfterThrow++;
            if (++CandidateCalls == ThrowOnCandidateCall) { _thrown = true; throw new InvalidOperationException("worker failed"); }
            return Scrambled(items, item => core.EvaluateCandidateAsync(_context!, bestSet, slot, item), ct);
        }

        public Task<IReadOnlyList<double[]?>> EvaluatePairsAsync(Guid runId, IReadOnlyDictionary<string, GearItem?> bestSet,
            string slot1, string slot2, IReadOnlyList<(GearItem? A, GearItem? B)> pairs, CancellationToken ct)
        {
            if (_thrown) CallsAfterThrow++;
            if (++PairCalls == ThrowOnPairCall) { _thrown = true; throw new InvalidOperationException("worker failed"); }
            return Scrambled(pairs, pair => core.EvaluatePairAsync(_context!, bestSet, slot1, slot2, pair.A, pair.B), ct);
        }

        private async Task<IReadOnlyList<double[]?>> Scrambled<T>(IReadOnlyList<T> items, Func<T, Task<double[]?>> evaluate, CancellationToken ct)
        {
            var delays = items.Select(_ => _random.Next(0, 4)).ToArray();
            var tasks = items.Select(async (item, i) =>
            {
                for (int y = 0; y < delays[i]; y++) await Task.Delay(1, ct);
                return await evaluate(item);
            }).ToArray();
            return await Task.WhenAll(tasks);
        }
    }

    /// <summary>Returns every item as skipped.</summary>
    private sealed class AllSkippedEvaluator : IHillClimbEvaluator
    {
        public int Calls;
        public bool IsReady => true;
        public Task StartRunAsync(Guid runId, HillClimbRunContext context, CancellationToken ct) => Task.CompletedTask;

        public Task<IReadOnlyList<double[]?>> EvaluateCandidatesAsync(Guid runId, IReadOnlyDictionary<string, GearItem?> bestSet,
            string slot, IReadOnlyList<GearItem?> items, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult<IReadOnlyList<double[]?>>(new double[]?[items.Count]);
        }

        public Task<IReadOnlyList<double[]?>> EvaluatePairsAsync(Guid runId, IReadOnlyDictionary<string, GearItem?> bestSet,
            string slot1, string slot2, IReadOnlyList<(GearItem? A, GearItem? B)> pairs, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult<IReadOnlyList<double[]?>>(new double[]?[pairs.Count]);
        }
    }

    /// <summary>Counts every call; never completes a batch until its token is cancelled.</summary>
    private sealed class HangingEvaluator : IHillClimbEvaluator
    {
        public int Calls;
        public bool IsReady => true;

        public Task StartRunAsync(Guid runId, HillClimbRunContext context, CancellationToken ct)
        {
            Interlocked.Increment(ref Calls);
            return Task.CompletedTask;
        }

        public async Task<IReadOnlyList<double[]?>> EvaluateCandidatesAsync(Guid runId, IReadOnlyDictionary<string, GearItem?> bestSet,
            string slot, IReadOnlyList<GearItem?> items, CancellationToken ct)
        {
            Interlocked.Increment(ref Calls);
            await Task.Delay(Timeout.Infinite, ct);
            throw new InvalidOperationException("unreachable");
        }

        public async Task<IReadOnlyList<double[]?>> EvaluatePairsAsync(Guid runId, IReadOnlyDictionary<string, GearItem?> bestSet,
            string slot1, string slot2, IReadOnlyList<(GearItem? A, GearItem? B)> pairs, CancellationToken ct)
        {
            Interlocked.Increment(ref Calls);
            await Task.Delay(Timeout.Infinite, ct);
            throw new InvalidOperationException("unreachable");
        }
    }

    // ---- Tests ----

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task Batch_RemoteScrambled_MatchesCooperative(string caseName)
    {
        var ct = TestContext.Current.CancellationToken;
        var fixture = CaseFixture(caseName);
        var cooperative = await fixture.Service(cooperative: true).OptimizeAsync(fixture.Request, ct);

        var remote = new ScrambledEvaluator(fixture.Core());
        var remoteResult = await fixture.Service(cooperative: true, remote, minRemoteBatch: 1).OptimizeAsync(fixture.Request, ct);
        var parallelResult = await fixture.Service(cooperative: false).OptimizeAsync(fixture.Request, ct);

        remote.StartCalls.Should().Be(1);
        remote.CandidateCalls.Should().BeGreaterThan(0);
        remoteResult.FitnessScore.Should().Be(cooperative.FitnessScore);
        Names(remoteResult).Should().BeEquivalentTo(Names(cooperative));
        remoteResult.Status.Should().Be(cooperative.Status);
        parallelResult.FitnessScore.Should().Be(cooperative.FitnessScore);
        Names(parallelResult).Should().BeEquivalentTo(Names(cooperative));
        ExpectCaseResult(caseName, cooperative);
    }

    [Theory]
    [InlineData("cooperative")]
    [InlineData("parallel")]
    [InlineData("remote")]
    public async Task Batch_Ties_LowestIndexWins(string path)
    {
        // Twenty heads with equal STR: the first in list order must win on every path.
        var heads = Enumerable.Range(0, 20)
            .Select(i => new GearItem { Name = $"Tied Head {i}", Jobs = ["All"], Type = "Equipment", STR = 10 })
            .ToList();
        var fixture = RealMapperFixture(new() { ["head"] = heads },
            OptimizationExclusionTests.NarrowingRequest([new("STR", OptimizationTarget.Maximize)]));
        var remote = path == "remote" ? new ScrambledEvaluator(fixture.Core(), seed: 11) : null;
        var service = fixture.Service(cooperative: path != "parallel", remote, minRemoteBatch: 1, disableNarrowing: true);

        var result = await service.OptimizeAsync(fixture.Request, TestContext.Current.CancellationToken);

        result.BestSet["head"]!.Name.Should().Be("Tied Head 0");
        if (remote != null) remote.CandidateCalls.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task Batch_AllSkipped_SlotUnchanged()
    {
        var fixture = CaseFixture("HpMax");
        var ct = TestContext.Current.CancellationToken;
        var seedOnly = await fixture.Service(cooperative: true).OptimizeAsync(fixture.Request with
        {
            LockedSlots = ["main", "sub", "ranged", "ammo", "head", "neck", "ear1", "ear2", "body", "hands", "ring1", "ring2", "back", "waist", "legs", "feet"],
        }, ct);
        var remote = new AllSkippedEvaluator();

        var result = await fixture.Service(cooperative: true, remote, minRemoteBatch: 1).OptimizeAsync(fixture.Request, ct);

        remote.Calls.Should().BeGreaterThan(0);
        result.BestSet.Values.Should().AllSatisfy(item => item.Should().BeNull());
        result.FitnessScore.Should().Be(seedOnly.FitnessScore);
        result.Status.Should().Be("No further improvement found");
    }

    [Theory]
    [InlineData("HpMax", 3)]
    [InlineData("WsDamage", 5)]
    public async Task Remote_ThrowsInCandidateBatch_FallsBackWithSameResult(string caseName, int throwOnCall)
    {
        var ct = TestContext.Current.CancellationToken;
        var fixture = CaseFixture(caseName);
        var cooperative = await fixture.Service(cooperative: true).OptimizeAsync(fixture.Request, ct);
        var remote = new ScrambledEvaluator(fixture.Core()) { ThrowOnCandidateCall = throwOnCall };

        var result = await fixture.Service(cooperative: true, remote, minRemoteBatch: 1).OptimizeAsync(fixture.Request, ct);

        remote.CandidateCalls.Should().Be(throwOnCall);
        remote.CallsAfterThrow.Should().Be(0);
        result.FitnessScore.Should().Be(cooperative.FitnessScore);
        Names(result).Should().BeEquivalentTo(Names(cooperative));
    }

    [Theory]
    [InlineData("HpMax")]
    [InlineData("VrRingStr")]
    public async Task Remote_ThrowsInPairBatch_FallsBackWithSameResult(string caseName)
    {
        var ct = TestContext.Current.CancellationToken;
        var fixture = CaseFixture(caseName);
        var cooperative = await fixture.Service(cooperative: true).OptimizeAsync(fixture.Request, ct);
        var remote = new ScrambledEvaluator(fixture.Core()) { ThrowOnPairCall = 1 };

        var result = await fixture.Service(cooperative: true, remote, minRemoteBatch: 1).OptimizeAsync(fixture.Request, ct);

        remote.PairCalls.Should().Be(1);
        remote.CallsAfterThrow.Should().Be(0);
        result.FitnessScore.Should().Be(cooperative.FitnessScore);
        Names(result).Should().BeEquivalentTo(Names(cooperative));
    }

    [Fact]
    public async Task Remote_BelowMinBatch_StaysLocal()
    {
        var fixture = CaseFixture("HpMax");
        var remote = new HangingEvaluator();

        var result = await fixture.Service(cooperative: true, remote, minRemoteBatch: 1000)
            .OptimizeAsync(fixture.Request, TestContext.Current.CancellationToken);

        remote.Calls.Should().Be(0);
        result.FitnessScore.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task Remote_Cancel_ReturnsPromptly()
    {
        var fixture = CaseFixture("HpMax");
        var remote = new HangingEvaluator();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var service = fixture.Service(cooperative: true, remote, minRemoteBatch: 1);

        var run = service.OptimizeAsync(fixture.Request, cts.Token);
        cts.CancelAfter(TimeSpan.FromMilliseconds(200));
        var started = System.Diagnostics.Stopwatch.StartNew();
        Func<Task> wait = () => run;

        await wait.Should().ThrowAsync<OperationCanceledException>();
        started.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(2));
        remote.Calls.Should().BeGreaterThan(0);
    }
}
