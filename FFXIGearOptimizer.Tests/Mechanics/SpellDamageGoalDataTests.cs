using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Enemies.Models;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Jobs.Services;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Mechanics.Services;
using FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.Core.Repositories;
using FFXIGearOptimizer.Core.Spells.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace FFXIGearOptimizer.Tests.Mechanics;

/// <summary>
/// The hill-climb's spell damage goal (and a magical weapon skill through "WS Damage") on real gear, spells and enemies:
/// the reported damage is the engine's, the worker gives the local fitness, and narrowing loses nothing.
/// </summary>
public class SpellDamageGoalDataTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly string[] AllSlots =
    [
        "main", "sub", "ranged", "ammo", "head", "neck", "ear1", "ear2",
        "body", "hands", "ring1", "ring2", "back", "waist", "legs", "feet",
    ];

    private IServiceProvider Sp => factory.Services;

    private async Task<Enemy> Enemy(string name) =>
        (await Sp.GetRequiredService<IRepository<Enemy>>().GetAllAsync()).First(e => e.Name == name);

    private async Task<Spell> SpellNamed(string name) =>
        (await Sp.GetRequiredService<IRepository<Spell>>().GetAllAsync()).First(s => s.Name == name);

    /// <summary>
    /// A hill climb over the real gear (or <paramref name="gear"/>, a subset of it), the real mapper and calculator, and
    /// <paramref name="state"/>'s buffs.
    /// </summary>
    private OptimizationService Service(OptimizerState state, bool disableNarrowing = false, Dictionary<string, List<GearItem>>? gear = null)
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
            state, Sp.GetRequiredService<PlayerState>(), Sp.GetRequiredService<IHillClimbStatSource>(), Sp.GetRequiredService<IRepository<Enemy>>(),
            spellRepository: Sp.GetRequiredService<IRepository<Spell>>())
        {
            DisableNarrowing = disableNarrowing,
        };
    }

    private static OptimizerState SandstormState()
    {
        var state = new OptimizerState();
        state.Buffs.Storm2 = true;
        state.Buffs.StormElement = "Earth";
        return state;
    }

    private async Task<OptimizationRequest> StoneViBurst(List<StatGoal> goals, List<string>? locked = null) => new(
        [], [], locked ?? ["main", "sub", "ranged"], "BLM", "RDM", 99, 0, 0, new Dictionary<string, GearItem?>(), Goals: goals,
        SelectedEnemyId: (await Enemy("Apex Knight Lugcrawler")).Id.ToString(), SelectedSpell: "Stone VI", MagicBurst: true);

    /// <summary>The spell's damage on <paramref name="set"/>, cast by the engine calculator with the request's build.</summary>
    private async Task<double> DirectCast(Dictionary<string, GearItem?> set, BuffState buffs, OptimizationRequest request)
    {
        var engine = Sp.GetRequiredService<EngineCalculator>();
        var result = engine.ComputeSpell(engine.CreateSetup("BLM", "RDM", buffs, BuildInputs.From(request)),
            EngineCalculator.CreateEnemy(new EnemyDto(await Enemy("Apex Knight Lugcrawler")), new DebuffState(), buffs),
            await SpellNamed(request.SelectedSpell!), request.MagicBurst, set);
        result.Status.Should().Be(CalculationStatus.Ok, result.Reason);
        return result.Damage;
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task StoneVi_BurstOnApexToad_ReportedDamageIsCastSpellOnTheChosenSet()
    {
        var state = SandstormState();
        var request = await StoneViBurst([new(EngineStatNames.SpellDamage, StatGoalKind.Maximize)]);

        var result = await Service(state).OptimizeGoalsAsync(request, ct: TestContext.Current.CancellationToken);

        double direct = await DirectCast(result.BestSet, state.Buffs, request);
        result.Totals.Single().Raw.Should().Be(direct);
        direct.Should().BeGreaterThan(await DirectCast(AllSlots.ToDictionary(s => s, _ => (GearItem?)null), state.Buffs, request),
            "the chosen set out-damages no gear at all");
        result.BestSet.Values.Count(i => i != null).Should().BeGreaterThan(8);
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task RegisteredOptimizationService_ResolvesTheRequestsSpell()
    {
        var head = (await Sp.GetRequiredService<IGearService>().GetEquipmentBySlot("head"))
            .Where(i => i.Jobs.Contains("blm", StringComparer.OrdinalIgnoreCase)).OrderByDescending(i => i.INT + i.MagicAttack).First();
        var request = (await StoneViBurst([new(EngineStatNames.SpellDamage, StatGoalKind.Maximize)],
            AllSlots.Where(s => s != "head").ToList())) with { CurrentGear = new Dictionary<string, GearItem?> { ["head"] = head } };

        using var scope = Sp.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<IOptimizationService>().OptimizeGoalsAsync(request, ct: TestContext.Current.CancellationToken);

        result.Totals.Single().Raw.Should().BeGreaterThan(0, "the DI-built service finds Stone VI in the spell repository");
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task NukeRun_NarrowedEqualsUnnarrowed()
    {
        // A slice of the real BLM gear, so the unnarrowed run stays quick: every 4th item per slot, plus the items with the
        // most INT + Magic Attack + Magic Damage, so the slice holds real nuking gear for narrowing to compare.
        var all = Sp.GetRequiredService<IGearService>();
        var gear = new Dictionary<string, List<GearItem>>();
        foreach (var slot in AllSlots)
        {
            var items = (await all.GetEquipmentBySlot(slot)).Where(i => i.Jobs.Contains("blm", StringComparer.OrdinalIgnoreCase)
                || i.Jobs.Contains("All", StringComparer.OrdinalIgnoreCase)).ToList();
            var best = items.OrderByDescending(i => i.INT + i.MagicAttack + i.MagicDamage).ThenBy(i => i.Name, StringComparer.Ordinal).Take(10);
            gear[slot] = [.. items.Where((_, n) => n % 4 == 0).Concat(best).Distinct()];
        }

        var state = SandstormState();
        var request = await StoneViBurst(
            [new(EngineStatNames.SpellDamage, StatGoalKind.Maximize), new("HP", StatGoalKind.Maximize, Priority: 2)],
            ["main", "sub", "ranged", "ammo"]);

        var unnarrowed = await Service(state, disableNarrowing: true, gear: gear).OptimizeGoalsAsync(request, ct: TestContext.Current.CancellationToken);
        var narrowedService = Service(state, gear: gear);
        var narrowed = await narrowedService.OptimizeGoalsAsync(request, ct: TestContext.Current.CancellationToken);

        narrowedService.LastDiagnostics!.Narrowed.Should().BeTrue();
        narrowedService.LastDiagnostics.CandidatesAfter.Values.Sum().Should().BeLessThan(narrowedService.LastDiagnostics.CandidatesBefore.Values.Sum());
        narrowed.ShouldMatch(unnarrowed);
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task NukeRun_WorkerFitness_MatchesLocalFitness()
    {
        var core = new HillClimbEvaluatorCore(Sp.GetRequiredService<IHillClimbStatSource>());
        var gear = Sp.GetRequiredService<IGearService>();
        var state = SandstormState();
        var request = GoalRunScorer.PrepareRequest(await StoneViBurst(
            [new(EngineStatNames.SpellDamage, StatGoalKind.Maximize), new("HP", StatGoalKind.Maximize, Priority: 2)]));

        var candidates = new Dictionary<string, IReadOnlyList<GearItem?>>();
        foreach (var slot in new[] { "head", "body", "waist", "neck" })
            candidates[slot] = [null, .. (await gear.GetEquipmentBySlot(slot)).Where(i => i.Jobs.Contains("blm", StringComparer.OrdinalIgnoreCase)).Take(40)];
        candidates["waist"] = [.. candidates["waist"], (await gear.GetEquipmentBySlot("waist")).First(i => i.Name == "Hachirin-no-Obi")];
        var ctx = new HillClimbRunContext(request, state.Buffs, state.Debuffs, "BLM", "RDM", null, 1000,
            new EnemyDto(await Enemy("Apex Knight Lugcrawler")), HasDualWield: false, candidates, await SpellNamed("Stone VI"), MagicBurst: true);

        var bestSet = AllSlots.ToDictionary(s => s, _ => (GearItem?)null);
        foreach (var (slot, list) in candidates) bestSet[slot] = list[1];

        var runId = Guid.NewGuid();
        var host = new HillClimbWorkerHost(core);
        host.Start(HillClimbWire.SerializeStart(runId, ctx));
        host.Context!.Spell!.Name.Should().Be("Stone VI");
        host.Context.MagicBurst.Should().BeTrue();
        var index = HillClimbItemIndex.For(ctx);

        foreach (var (slot, items) in candidates)
        {
            var (_, fitness) = HillClimbWire.DeserializeResult(await host.EvaluateCandidatesAsync(
                HillClimbWire.SerializeCandidates(runId, index, bestSet, slot, items)));
            var expected = new List<double[]?>();
            foreach (var item in items) expected.Add(await core.EvaluateCandidateAsync(ctx, bestSet, slot, item));

            GoalRunAsserts.Scores(fitness).Should().Equal(GoalRunAsserts.Scores(expected), $"slot {slot}");
            GoalRunAsserts.Scores(fitness.Where(f => f != null)).Distinct().Should().HaveCountGreaterThan(1, $"slot {slot} compares real, differing spell damage");
        }
    }

    [Fact]
    public void WireFormat_RoundTrip_SpellAndBurst()
    {
        var spell = new Spell { Id = 3, Name = "Doton: San", Type = SpellType.Ninjutsu, Element = "Earth", Tier = "San", MpCost = 0, Jobs = ["nin"] };
        var request = new OptimizationRequest([new(HillClimbEvaluatorCore.SpellDamage, OptimizationTarget.Maximize)], [], [], "NIN", "WAR", 99, 0, 0,
            new Dictionary<string, GearItem?>(), SelectedEnemyId: "4", SelectedSpell: "Doton: San", MagicBurst: true);
        var ctx = new HillClimbRunContext(request, new BuffState(), new DebuffState(), "NIN", "WAR", null, 1000, new EnemyDto { Name = "E" },
            false, new Dictionary<string, IReadOnlyList<GearItem?>>(), spell, MagicBurst: true);

        var host = new HillClimbWorkerHost(new HillClimbEvaluatorCore(new TestStatSource()));
        host.Start(HillClimbWire.SerializeStart(Guid.NewGuid(), ctx));

        var received = host.Context!;
        received.MagicBurst.Should().BeTrue();
        received.Spell.Should().BeEquivalentTo(spell);
        received.Request.SelectedSpell.Should().Be("Doton: San");
        received.Request.MagicBurst.Should().BeTrue();

        var off = ctx with { Spell = null, MagicBurst = false };
        host.Start(HillClimbWire.SerializeStart(Guid.NewGuid(), off));
        host.Context!.Spell.Should().BeNull();
        host.Context.MagicBurst.Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task SanguineBlade_RdmDrk_OptimizesThroughWsDamage()
    {
        var sp = Sp;
        var naegling = (await sp.GetRequiredService<IGearService>().GetEquipmentBySlot("main")).First(i => i.Name == "Naegling");
        var toad = await Enemy("Apex Knight Lugcrawler");
        var state = new OptimizerState();
        var request = new OptimizationRequest(
            [], [], ["main", "sub", "ranged"], "RDM", "DRK", 99, 0, 0,
            new Dictionary<string, GearItem?> { ["main"] = naegling },
            SelectedWeaponSkill: "Sanguine Blade", SelectedTpLevel: 2000, SelectedEnemyId: toad.Id.ToString(),
            Goals: [new("WS Damage", StatGoalKind.Maximize)]);

        var result = await Service(state).OptimizeGoalsAsync(request, ct: TestContext.Current.CancellationToken);

        var ws = await sp.GetRequiredService<ICalculatorService>().CalculateWsAsync(new WsCalculationRequest(
            "RDM", "DRK", result.BestSet.Where(kv => kv.Value != null).ToDictionary(kv => kv.Key, kv => kv.Value!), new EnemyDto(toad),
            "Sanguine Blade", 2000, state.Buffs, state.Debuffs, BuildInputs.From(request)));
        // The hill climb and the calculator are the same engine figure.
        ws.Status.Should().Be(CalculationStatus.Ok, ws.Reason);
        result.Totals.Single().Raw.Should().Be(ws.Damage);

        var bare = await sp.GetRequiredService<ICalculatorService>().CalculateWsAsync(new WsCalculationRequest(
            "RDM", "DRK", new Dictionary<string, GearItem> { ["main"] = naegling }, new EnemyDto(toad), "Sanguine Blade", 2000, state.Buffs, state.Debuffs,
            BuildInputs.From(request)));
        ws.Damage.Should().BeGreaterThan(bare.Damage, "the optimizer found gear that raises the magical weapon skill's damage");
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task CalculateSpellAsync_IsTheEnginesCast_WithTheStorm()
    {
        var head = (await Sp.GetRequiredService<IGearService>().GetEquipmentBySlot("head"))
            .Where(i => i.Jobs.Contains("blm", StringComparer.OrdinalIgnoreCase)).OrderByDescending(i => i.INT + i.MagicAttack).First();
        var set = new Dictionary<string, GearItem?> { ["head"] = head };
        var state = SandstormState();
        var toad = new EnemyDto(await Enemy("Apex Knight Lugcrawler"));
        var spell = await SpellNamed("Stone VI");

        var calculator = Sp.GetRequiredService<ICalculatorService>();
        var result = await calculator.CalculateSpellAsync(new SpellCalculationRequest(
            "BLM", "RDM", new Dictionary<string, GearItem> { ["head"] = head }, toad, spell, MagicBurst: true, state.Buffs, state.Debuffs));
        var calm = await calculator.CalculateSpellAsync(new SpellCalculationRequest(
            "BLM", "RDM", new Dictionary<string, GearItem> { ["head"] = head }, toad, spell, MagicBurst: true));

        var engine = Sp.GetRequiredService<FFXIGearOptimizer.Core.Engine.EngineCalculator>();
        var direct = engine.ComputeSpell(engine.CreateSetup("BLM", "RDM", state.Buffs), FFXIGearOptimizer.Core.Engine.EngineCalculator.CreateEnemy(toad, state.Debuffs, state.Buffs),
            spell, true, set);
        result.Status.Should().Be(CalculationStatus.Ok, result.Reason);
        result.Damage.Should().Be(direct.Damage).And.BeGreaterThan(calm.Damage, "Sandstorm II is weather of the spell's element");
    }

    // --- Cast Time and Recast goals (SpellTiming), which never cast the spell ---

    /// <summary>A casting-time run: the goals over the gear and the character's own timing stats (the Builder's stat base, as the page gives it).</summary>
    private OptimizationRequest CastingRequest(string job, string sub, string spell, List<StatGoal> goals, BuffState buffs, List<string>? locked = null)
    {
        var request = new OptimizationRequest([], [], locked ?? ["main", "sub", "ranged"], job, sub, 99, 0, 0,
            new Dictionary<string, GearItem?>(), SelectedSpell: spell, Goals: goals);
        var engine = Sp.GetRequiredService<EngineCalculator>();
        return request with
        {
            StatBase = BuilderStatBase.Compute(engine, engine.CreateSetup(job, sub, buffs, BuildInputs.From(request))).Base,
        };
    }

    /// <summary>The seconds the calculator shows for <paramref name="set"/> (the engine's stats plus the gear's timing keys).</summary>
    private double TimingOf(Dictionary<string, GearItem?> set, string job, string sub, Spell spell, BuffState buffs, string goal,
        OptimizationRequest request)
    {
        var engine = Sp.GetRequiredService<EngineCalculator>();
        var player = engine.ComputePlayer(engine.CreateSetup(job, sub, buffs, BuildInputs.From(request)), set);
        var stats = EngineCalculator.TimingStats(player, set);
        return goal == Core.Spells.SpellTiming.CastTimeGoal
            ? Core.Spells.SpellTiming.CastTime(stats, spell, buffs)
            : Core.Spells.SpellTiming.Recast(stats, spell);
    }

    [Theory]
    [Trait("Category", "Data")]
    [InlineData("WHM", "SCH", "Cure IV", "Cast Time")]
    [InlineData("NIN", "WAR", "Utsusemi: Ni", "Cast Time")]
    [InlineData("BRD", "WHM", "Mage's Ballad III", "Recast")]
    public async Task CastingRun_ReportsTheChosenSetsSeconds_AndBeatsNoGear(string job, string sub, string spellName, string goal)
    {
        var state = new OptimizerState();
        var spell = await SpellNamed(spellName);
        var request = CastingRequest(job, sub, spellName, [new(goal, StatGoalKind.Minimize)], state.Buffs);
        var service = Service(state);
        service.AllowStatOnlyGoals = true;

        var result = await service.OptimizeGoalsAsync(request, ct: TestContext.Current.CancellationToken);

        double seconds = TimingOf(result.BestSet, job, sub, spell, state.Buffs, goal, request);
        double bare = TimingOf(new Dictionary<string, GearItem?>(), job, sub, spell, state.Buffs, goal, request);
        result.Totals.Single().Raw.Should().BeApproximately(seconds, 1e-9);
        seconds.Should().BeLessThan(bare, "the run finds casting gear");
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task CureCastTime_NarrowedEqualsUnnarrowed()
    {
        // A slice of the real WHM gear (every 4th item plus the 10 with the most Fast Cast and Cure casting time per slot).
        var all = Sp.GetRequiredService<IGearService>();
        var gear = new Dictionary<string, List<GearItem>>();
        static double Casting(GearItem i) =>
            (i.AdditionalData?.TryGetValue("Fast Cast", out var fc) == true && fc.TryGetDouble(out var f) ? f : 0)
            - (i.AdditionalData?.TryGetValue("Cure Spellcasting Time%", out var ct) == true && ct.TryGetDouble(out var c) ? c : 0);
        foreach (var slot in AllSlots)
        {
            var items = (await all.GetEquipmentBySlot(slot)).Where(i => i.Jobs.Contains("whm", StringComparer.OrdinalIgnoreCase)
                || i.Jobs.Contains("All", StringComparer.OrdinalIgnoreCase)).ToList();
            var best = items.OrderByDescending(Casting).ThenBy(i => i.Name, StringComparer.Ordinal).Take(10);
            gear[slot] = [.. items.Where((_, n) => n % 4 == 0).Concat(best).Distinct()];
        }

        var state = new OptimizerState();
        var request = CastingRequest("WHM", "SCH", "Cure IV",
            [new("Cast Time", StatGoalKind.Minimize), new("HP", StatGoalKind.Maximize, Priority: 2),
                new("WS Damage", StatGoalKind.Maximize, Priority: 3)], state.Buffs, ["main", "sub", "ranged", "ammo"]);

        var unnarrowed = await Service(state, disableNarrowing: true, gear: gear).OptimizeGoalsAsync(request, ct: TestContext.Current.CancellationToken);
        var narrowedService = Service(state, gear: gear);
        var narrowed = await narrowedService.OptimizeGoalsAsync(request, ct: TestContext.Current.CancellationToken);

        narrowedService.LastDiagnostics!.Narrowed.Should().BeTrue();
        // An augmented item and its base item tie on every goal, so the run may end on either: the goals' totals are compared.
        GoalRunAsserts.Raws(narrowed).Should().Equal(GoalRunAsserts.Raws(unnarrowed));
    }
}
