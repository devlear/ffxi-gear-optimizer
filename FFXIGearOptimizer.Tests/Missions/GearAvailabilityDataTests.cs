using System.Collections.Concurrent;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Enemies.Models;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Jobs.Services;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Mechanics.Services;
using FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;
using FFXIGearOptimizer.Core.Missions;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.Core.Repositories;
using FFXIGearOptimizer.Core.Spells.Models;
using FFXIGearOptimizer.Tests.Mechanics;
using FFXIGearOptimizer.UI.Shared.Services.Workers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace FFXIGearOptimizer.Tests.Missions;

/// <summary>
/// <see cref="GearAvailability"/> on both optimizers over the real gear (WHM/SCH): the hill climb (desktop, cooperative and
/// worker paths) and the gear builder (desktop and cooperative) never return an item the character cannot have, the
/// candidates the workers receive are already filtered, and narrowing loses nothing under a filter.
/// </summary>
public class GearAvailabilityDataTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly string[] AllSlots =
    [
        "main", "sub", "ranged", "ammo", "head", "neck", "ear1", "ear2",
        "body", "hands", "ring1", "ring2", "back", "waist", "legs", "feet",
    ];

    /// <summary>No reward picks and no Odyssey or Nyame rank: every group item and every Odyssey item is filtered.</summary>
    private static readonly GearAvailability Restricted = new(new Dictionary<string, string>(), OdysseyRank: null, NyameRank: null,
        SuggestRewards: false);

    private IServiceProvider Sp => factory.Services;

    private static IEnumerable<string> Disallowed(IReadOnlyDictionary<string, GearItem?> set, GearAvailability availability) =>
        set.Values.Where(i => i != null && !availability.Allows(i)).Select(i => i!.Name);

    private OptimizationService HillClimb(bool cooperative, IHillClimbEvaluator? remote = null, bool disableNarrowing = false,
        Dictionary<string, List<GearItem>>? gear = null)
    {
        IGearService gearService = Sp.GetRequiredService<IGearService>();
        if (gear != null)
        {
            var mock = new Mock<IGearService>();
            mock.Setup(m => m.GetEquipmentBySlot(It.IsAny<string>()))
                .ReturnsAsync((string slot) => gear.TryGetValue(slot, out var items) ? items.ToList() : new List<GearItem>());
            gearService = mock.Object;
        }
        return new OptimizationService(gearService, Sp.GetRequiredService<ITraitService>(),
            new OptimizerState(), Sp.GetRequiredService<PlayerState>(), Sp.GetRequiredService<IHillClimbStatSource>(),
            Sp.GetRequiredService<IRepository<Enemy>>(), remote: remote, spellRepository: Sp.GetRequiredService<IRepository<Spell>>())
        {
            ForceCooperative = cooperative,
            YieldAsync = () => Task.CompletedTask,
            MinRemoteBatch = remote != null ? 1 : OptimizationService.DefaultMinRemoteBatch,
            DisableNarrowing = disableNarrowing,
        };
    }

    /// <summary>
    /// WHM/SCH, weapons locked: as much of <paramref name="goal"/> as possible, HP as a tiebreaker. Unfiltered, "MND" picks Nyame
    /// gear and "Magic Accuracy" picks a Voracious Beast reward ring. WS Damage ranks last (no weapon skill is picked, so it adds
    /// nothing); an engine goal turns candidate narrowing on in a goal run.
    /// </summary>
    private static OptimizationRequest Whm(string goal, GearAvailability? availability) => new(
        [], [], ["main", "sub", "ranged"],
        "WHM", "SCH", 99, 0, 0, new Dictionary<string, GearItem?>(), SelectedSpell: "Cure IV", Availability: availability,
        Goals: [new(goal, StatGoalKind.Maximize), new("HP", StatGoalKind.Maximize, Priority: 2), new("WS Damage", StatGoalKind.Maximize, Priority: 3)]);

    [Theory]
    [Trait("Category", "Data")]
    [InlineData(false, "MND")]
    [InlineData(true, "MND")]
    [InlineData(false, "Magic Accuracy")]
    [InlineData(true, "Magic Accuracy")]
    public async Task HillClimb_NeverReturnsAFilteredItem(bool cooperative, string goal)
    {
        var ct = TestContext.Current.CancellationToken;

        var unfiltered = await HillClimb(cooperative).OptimizeGoalsAsync(Whm(goal, null), ct: ct);
        Disallowed(unfiltered.BestSet, Restricted).Should().NotBeEmpty("without the filter the run picks gear the filter drops");

        var filtered = await HillClimb(cooperative).OptimizeGoalsAsync(Whm(goal, Restricted), ct: ct);

        Disallowed(filtered.BestSet, Restricted).Should().BeEmpty();
        filtered.BestSet.Values.Count(i => i != null).Should().BeGreaterThan(8);
        GoalRunAsserts.CompareRank(filtered, unfiltered).Should().BeNegative("the filter drops the best gear");
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task HillClimb_Worker_NeverReturnsAFilteredItem_AndOnlyReceivesFilteredCandidates()
    {
        var ct = TestContext.Current.CancellationToken;
        var request = Whm("MND", Restricted);
        var local = await HillClimb(cooperative: true).OptimizeGoalsAsync(request, ct: ct);

        var core = new HillClimbEvaluatorCore(Sp.GetRequiredService<IHillClimbStatSource>());
        var transport = new HostTransport(() => new HillClimbWorkerHost(core));
        var pool = new WorkerPoolHillClimbEvaluator(transport) { MinRemoteBatch = 1 };
        pool.EnsureStarted();
        await pool.Started;

        var result = await HillClimb(cooperative: true, pool).OptimizeGoalsAsync(request, ct: ct);

        transport.Sends.Should().BeGreaterThan(0);
        transport.Warnings.Should().BeEmpty();
        pool.IsReady.Should().BeTrue();
        // What the workers search is exactly the page's filtered lists: every candidate a start message carried is allowed,
        // and the availability itself reached the workers on the request.
        transport.Starts.Should().NotBeEmpty();
        foreach (var json in transport.Starts)
        {
            var context = HillClimbWire.ContextOf(HillClimbWire.DeserializeStart(json));
            context.Request.Availability.Should().BeEquivalentTo(Restricted);
            context.Candidates.Values.Sum(l => l.Count).Should().BeGreaterThan(100);
            context.Candidates.Values.SelectMany(l => l).Where(i => i != null && !Restricted.Allows(i)).Select(i => i!.Name)
                .Should().BeEmpty();
        }
        Disallowed(result.BestSet, Restricted).Should().BeEmpty();
        result.ShouldMatch(local);
    }

    [Theory]
    [Trait("Category", "Data")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HillClimb_SeededFilteredItem_DroppedUnlessLocked(bool cooperative)
    {
        var ct = TestContext.Current.CancellationToken;
        // Unfiltered, MND picks these gauntlets, so a run that kept the seed would return them.
        var nyame = (await Sp.GetRequiredService<IGearService>().GetEquipmentBySlot("hands")).First(i => i.Name == "Nyame Gauntlets R30C");
        var nyame25 = new GearAvailability(new Dictionary<string, string>(), OdysseyRank: 30, NyameRank: 25, SuggestRewards: true);
        nyame25.Allows(nyame).Should().BeFalse();
        var seeded = Whm("MND", nyame25) with { CurrentGear = new Dictionary<string, GearItem?> { ["hands"] = nyame } };

        var unlocked = await HillClimb(cooperative).OptimizeGoalsAsync(seeded, ct: ct);
        var locked = await HillClimb(cooperative).OptimizeGoalsAsync(seeded with { LockedSlots = ["main", "sub", "ranged", "hands"] }, ct: ct);

        unlocked.BestSet.Values.Should().NotContain(nyame, "an unlocked seed item the character cannot have is dropped");
        Disallowed(unlocked.BestSet, nyame25).Should().BeEmpty();
        locked.BestSet["hands"].Should().BeSameAs(nyame, "a locked slot is the user's explicit choice");
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task Narrowed_EqualsUnnarrowed_WithAvailability()
    {
        // A slice of the real WHM gear (every 4th item plus the 10 with the most MND per slot, which holds Odyssey and reward
        // gear the filter drops), so the unnarrowed run stays quick.
        var all = Sp.GetRequiredService<IGearService>();
        var gear = new Dictionary<string, List<GearItem>>();
        foreach (var slot in AllSlots)
        {
            var items = (await all.GetEquipmentBySlot(slot)).Where(i => i.Jobs.Contains("whm", StringComparer.OrdinalIgnoreCase)
                || i.Jobs.Contains("All", StringComparer.OrdinalIgnoreCase)).ToList();
            var best = items.OrderByDescending(i => i.MND).ThenBy(i => i.Name, StringComparer.Ordinal).Take(10);
            gear[slot] = [.. items.Where((_, n) => n % 4 == 0).Concat(best).Distinct()];
        }
        gear.Values.SelectMany(l => l).Should().Contain(i => !Restricted.Allows(i), "the slice holds gear the filter drops");

        var request = Whm("MND", Restricted) with { LockedSlots = ["main", "sub", "ranged", "ammo"] };
        var ct = TestContext.Current.CancellationToken;

        var unnarrowed = await HillClimb(cooperative: false, disableNarrowing: true, gear: gear).OptimizeGoalsAsync(request, ct: ct);
        var narrowedService = HillClimb(cooperative: false, gear: gear);
        var narrowed = await narrowedService.OptimizeGoalsAsync(request, ct: ct);

        narrowedService.LastDiagnostics!.Narrowed.Should().BeTrue();
        Disallowed(unnarrowed.BestSet, Restricted).Should().BeEmpty();
        Disallowed(narrowed.BestSet, Restricted).Should().BeEmpty();
        narrowed.ShouldMatch(unnarrowed);
    }

    [Theory]
    [Trait("Category", "Data")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Builder_NeverReturnsAFilteredItem(bool cooperative)
    {
        var ct = TestContext.Current.CancellationToken;
        var service = new GearBuilderService(Sp.GetRequiredService<IGearService>(), Sp.GetRequiredService<ITraitService>(),
            Sp.GetRequiredService<ISetBonusService>()) { ForceCooperative = cooperative };
        BuilderRequest Request(GearAvailability? availability) => new("whm", "sch", 99, 0, [.. BuilderPresets.All["WHM Cure"]],
            new Dictionary<string, GearItem?>(), TimeBudgetMs: 10_000, Availability: availability);

        var unfiltered = await service.BuildAsync(Request(null), ct: ct);
        Disallowed(unfiltered.BestSet, Restricted).Should().NotBeEmpty("without the filter the builder picks gear the filter drops");

        var filtered = await service.BuildAsync(Request(Restricted), ct: ct);

        Disallowed(filtered.BestSet, Restricted).Should().BeEmpty();
        filtered.EquivalentOptions.Values.SelectMany(names => names).Where(n => !Restricted.Allows(new GearItem { Name = n }))
            .Should().BeEmpty("an equivalent option is a pick the builder offers too");
        filtered.BestSet.Values.Count(i => i != null).Should().BeGreaterThan(8);
    }

    /// <summary>Real <see cref="HillClimbWorkerHost"/>s fed through the wire format, recording each start message.</summary>
    private sealed class HostTransport(Func<HillClimbWorkerHost> newHost, int workers = 3) : IWorkerPoolTransport
    {
        private readonly HillClimbWorkerHost[] _hosts = Enumerable.Range(0, workers).Select(_ => newHost()).ToArray();
        public int Sends;
        public readonly ConcurrentQueue<string> Starts = new();
        public readonly ConcurrentQueue<string> Warnings = new();

        public Task<int> StartAsync(string baseUrl) => Task.FromResult(workers);

        public Task BroadcastStartAsync(byte[] utf8Json)
        {
            var json = System.Text.Encoding.UTF8.GetString(utf8Json);
            Starts.Enqueue(json);
            foreach (var host in _hosts) host.Start(json);
            return Task.CompletedTask;
        }

        public async Task<string> SendAsync(int worker, string kind, string json, CancellationToken ct)
        {
            Interlocked.Increment(ref Sends);
            await Task.Yield();
            return kind switch
            {
                "candidates" => await _hosts[worker].EvaluateCandidatesAsync(json),
                "pairs" => await _hosts[worker].EvaluatePairsAsync(json),
                _ => throw new ArgumentOutOfRangeException(nameof(kind)),
            };
        }

        public Task WarnAsync(string message)
        {
            Warnings.Enqueue(message);
            return Task.CompletedTask;
        }
    }
}
