using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Data.StaticData;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Jobs.Services;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Mechanics.Services;
using FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.Core.Repositories;
using FFXIGearOptimizer.Core.Enemies.Models;
using FFXIGearOptimizer.Data;
using FFXIGearOptimizer.Engine;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace FFXIGearOptimizer.Tests.EngineAdapter;

[Trait("Category", "Data")]
public class EngineHillClimbStatsTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly string[] AllSlots =
    [
        "main", "sub", "ranged", "ammo", "head", "neck", "ear1", "ear2",
        "body", "hands", "ring1", "ring2", "back", "waist", "legs", "feet",
    ];

    private async Task<GearItem> ItemAsync(string slot, string name) =>
        (await factory.Services.GetRequiredService<IGearService>().GetEquipmentBySlot(slot)).First(i => i.Name == name);

    private HillClimbEvaluatorCore Core() => new(factory.Services.GetRequiredService<IHillClimbStatSource>());

    private static OptimizationRequest Request(params string[] goals) => new(
        [.. goals.Select(g => new OptimizationObjective(g, OptimizationTarget.Maximize))], ["main", "sub", "ranged"],
        "WAR", "SAM", 99, 0, 0, new Dictionary<string, GearItem?>(),
        Goals: [.. goals.Select((g, i) => new StatGoal(g, StatGoalKind.Maximize, Priority: i + 1))]);

    private static HillClimbRunContext Context(OptimizationRequest request, BuffState buffs, IReadOnlyDictionary<string, IReadOnlyList<GearItem?>>? candidates = null) =>
        new(request, buffs, new DebuffState(), request.MainJob, request.SubJob, null, 1000, null, false,
            candidates ?? new Dictionary<string, IReadOnlyList<GearItem?>>());

    private async Task<HillClimbRunContext> WsContext(BuffState buffs, IReadOnlyDictionary<string, IReadOnlyList<GearItem?>> candidates)
    {
        var naegling = await ItemAsync("main", "Naegling");
        var toad = (await factory.Services.GetRequiredService<IRepository<Enemy>>().GetAllAsync()).First(e => e.Name == "Apex Knight Lugcrawler");
        var request = GoalRunScorer.PrepareRequest(new OptimizationRequest([], ["main", "sub", "ranged"], "WAR", "SAM", 99, 0, 0,
            new Dictionary<string, GearItem?> { ["main"] = naegling },
            SelectedWeaponSkill: "Savage Blade", SelectedTpLevel: 1500, SelectedEnemyId: toad.Id.ToString(),
            Goals: [new("WS Damage", StatGoalKind.Maximize)]));
        return new(request, buffs, new DebuffState(), "WAR", "SAM", "Savage Blade", 1500, new EnemyDto(toad), false, candidates);
    }

    private static double[] Read(IHillClimbRunStats run, IReadOnlyDictionary<string, GearItem?> set)
    {
        var values = new double[run.GoalCount];
        run.Read(set, values);
        return values;
    }

    private static BuffState HasteAndMinuet() => new() { Haste2 = true, Song1 = "Valor Minuet V" };

    [Fact]
    public void AGoalTheEngineDoesNotRead_IsSkippedWithAWarning()
    {
        var run = Core().RunStats(Context(Request("HP"), new BuffState()));

        run.IsSkipped(0).Should().BeTrue();
        run.Warnings.Should().Contain(w => w.Subject == "Goal \"HP\"" && w.Message.Contains("WS Damage, Spell Damage and Time to TP"));
    }

    [Fact]
    public async Task GearWarning_ListsOnlyTheUnknownItemsOfTheSet_NotOfTheCandidates()
    {
        var unknownHat = new GearItem { Name = "Old Hat QA", Name2 = "Old Hat QA", Type = "Head", Jobs = ["All"] };
        var unknownRing = new GearItem { Name = "Old Ring QA", Name2 = "Old Ring QA", Type = "Ring", Jobs = ["All"] };
        var candidates = new Dictionary<string, IReadOnlyList<GearItem?>>
        {
            ["head"] = [null, unknownHat, await ItemAsync("head", "Nyame Helm")],
            ["ring1"] = [null, unknownRing],
        };
        var source = factory.Services.GetRequiredService<IHillClimbStatSource>();

        var noSet = source.ForRun(Context(Request("HP"), new BuffState(), candidates));
        noSet.Warnings.Should().NotContain(w => w.Subject == "Gear", "a candidate the user never wore is not news");

        var worn = Request("HP") with { CurrentGear = new Dictionary<string, GearItem?> { ["head"] = unknownHat } };
        var withSet = source.ForRun(Context(worn, new BuffState(), candidates));
        withSet.Warnings.Should().ContainSingle(w => w.Subject == "Gear").Which.Message.Should().Contain("Old Hat QA").And.NotContain("Old Ring QA");
    }

    [Fact]
    public async Task Buffs_ReachTheHillClimb_LocallyAndInAWorker()
    {
        var head = await ItemAsync("head", "Nyame Helm");
        var set = AllSlots.ToDictionary(s => s, _ => (GearItem?)null);
        set["head"] = head;
        var core = Core();

        var wsPlain = await WsContext(new BuffState(), new Dictionary<string, IReadOnlyList<GearItem?>> { ["head"] = [null, head] });
        var wsBuffed = wsPlain with { Buffs = HasteAndMinuet() };
        var wsSet = new Dictionary<string, GearItem?>(set) { ["main"] = wsPlain.Request.CurrentGear["main"] };
        var host = new HillClimbWorkerHost(Core());
        var workerScores = new List<double[]>();
        foreach (var ctx in new[] { wsPlain, wsBuffed })
        {
            var runId = Guid.NewGuid();
            host.Start(HillClimbWire.SerializeStart(runId, ctx));
            host.Context!.Buffs.Haste2.Should().Be(ctx.Buffs.Haste2);
            host.Context.Buffs.Song1.Should().Be(ctx.Buffs.Song1);
            var (_, scores) = HillClimbWire.DeserializeResult(await host.EvaluateCandidatesAsync(
                HillClimbWire.SerializeCandidates(runId, HillClimbItemIndex.For(ctx), wsSet, "head", [head])));
            scores[0]!.Should().Equal((await core.EvaluateCandidateAsync(ctx, wsSet, "head", head))!);
            workerScores.Add(scores[0]!);
        }
        HillClimbScore.IsBetter(workerScores[1], workerScores[0]).Should().BeTrue("Valor Minuet V adds Attack, so the buffed WS Damage is higher in the worker");
    }

    [Fact]
    public async Task OptimizeGoals_ScoresWithThePagesBuffs()
    {
        var head = await ItemAsync("head", "Nyame Helm");
        var naegling = await ItemAsync("main", "Naegling");
        var toad = (await factory.Services.GetRequiredService<IRepository<Enemy>>().GetAllAsync()).First(e => e.Name == "Apex Knight Lugcrawler");
        var gear = new Mock<IGearService>();
        gear.Setup(m => m.GetEquipmentBySlot(It.IsAny<string>()))
            .ReturnsAsync((string slot) => slot == "head" ? [head] : new List<GearItem>());
        OptimizationService Service(bool buffed)
        {
            var state = new OptimizerState();
            if (buffed)
            {
                state.Buffs.Haste2 = true;
                state.Buffs.Song1 = "Valor Minuet V";
            }
            return new OptimizationService(gear.Object, factory.Services.GetRequiredService<ITraitService>(), state,
                factory.Services.GetRequiredService<PlayerState>(), factory.Services.GetRequiredService<IHillClimbStatSource>(),
                factory.Services.GetRequiredService<IRepository<Enemy>>()) { YieldAsync = () => Task.CompletedTask };
        }
        var request = new OptimizationRequest([], ["main", "sub", "ranged"], "WAR", "SAM", 99, 0, 0,
            new Dictionary<string, GearItem?> { ["main"] = naegling },
            SelectedWeaponSkill: "Savage Blade", SelectedTpLevel: 1500, SelectedEnemyId: toad.Id.ToString(),
            Goals: [new("WS Damage", StatGoalKind.Maximize)]);
        var ct = TestContext.Current.CancellationToken;

        var plain = await Service(false).OptimizeGoalsAsync(request, ct: ct);
        var buffed = await Service(true).OptimizeGoalsAsync(request, ct: ct);

        plain.BestSet["head"]!.Name.Should().Be("Nyame Helm");
        buffed.Totals.Single().Raw.Should().BeGreaterThan(plain.Totals.Single().Raw);
    }

    [Fact]
    public async Task RequestBuild_ReachesTheEngine_AndTheWorker()
    {
        var ctx = await WsContext(new BuffState(), new Dictionary<string, IReadOnlyList<GearItem?>>());
        var build = BuildInputs.From(ctx.Request) with { MasterLevel = 50, JobPoints = 2100 };
        var built = ctx with { Request = ctx.Request with { Build = build } };
        var set = new Dictionary<string, GearItem?> { ["main"] = ctx.Request.CurrentGear["main"], ["head"] = await ItemAsync("head", "Nyame Helm") };
        var core = Core();

        var capped = Read(core.RunStats(ctx), set);
        var master = Read(core.RunStats(built), set);
        master.Should().NotEqual(capped, "master levels and job points change the character");

        var host = new HillClimbWorkerHost(core);
        host.Start(HillClimbWire.SerializeStart(Guid.NewGuid(), built));
        host.Context!.Request.Build.Should().Be(build);
        host.Start(HillClimbWire.SerializeStart(Guid.NewGuid(), ctx));
        host.Context!.Request.Build.Should().BeNull();
    }

    [Fact]
    public async Task Worker_BuildsGameDataOnce_ForAllRunsAndBatches()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddLogging();
        services.AddStaticDataStore();
        services.AddSingleton<IStaticDataSource>(new FileStaticDataSource(Path.Combine(AppContext.BaseDirectory, "GameData")));
        services.AddCoreDataServices();
        await using var sp = services.BuildServiceProvider();
        var engineHost = sp.GetRequiredService<EngineHost>();
        engineHost.BuildCount.Should().Be(0);

        var host = await HillClimbWorkerHost.CreateAsync(sp, TestContext.Current.CancellationToken);
        engineHost.BuildCount.Should().Be(1, "init builds the worker's GameData");

        var heads = (await factory.Services.GetRequiredService<IGearService>().GetEquipmentBySlot("head")).Take(30).ToList();
        var page = Core();
        var set = AllSlots.ToDictionary(s => s, _ => (GearItem?)null);
        set["main"] = await ItemAsync("main", "Naegling");
        foreach (var buffs in new[] { new BuffState(), HasteAndMinuet() })
        {
            var ctx = await WsContext(buffs, new Dictionary<string, IReadOnlyList<GearItem?>> { ["head"] = [null, .. heads] });
            var runId = Guid.NewGuid();
            host.Start(HillClimbWire.SerializeStart(runId, ctx));
            foreach (var batch in heads.Chunk(10))
            {
                var (_, scores) = HillClimbWire.DeserializeResult(await host.EvaluateCandidatesAsync(
                    HillClimbWire.SerializeCandidates(runId, HillClimbItemIndex.For(ctx), set, "head", [.. batch])));
                var expected = new List<double[]?>();
                foreach (var item in batch) expected.Add(await page.EvaluateCandidateAsync(ctx, set, "head", item));
                scores.Should().HaveCount(expected.Count);
                for (var i = 0; i < expected.Count; i++) scores[i].Should().Equal(expected[i]);
            }
        }

        engineHost.BuildCount.Should().Be(1, "no run or batch rebuilds GameData");
    }
}
