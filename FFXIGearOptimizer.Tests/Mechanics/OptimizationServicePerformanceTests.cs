using System.Diagnostics;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Enemies.Models;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Jobs.Services;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Mechanics.Services;
using FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.Core.Repositories;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace FFXIGearOptimizer.Tests.Mechanics;

public class OptimizationServicePerformanceTests(WebApplicationFactory<Program> factory, ITestOutputHelper output)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private static OptimizationRequest TankyWhmThf() => new(
        [], [], ["main", "sub", "ranged"], "WHM", "THF", 99, 0, 0, new Dictionary<string, GearItem?>(),
        Goals: [new("HP", StatGoalKind.Maximize)]);

    private async Task<(string Name, OptimizationRequest Request)[]> PresetRequests()
    {
        var sp = factory.Services;
        var maxentius = (await sp.GetRequiredService<IGearService>().GetEquipmentBySlot("main")).First(i => i.Name == "Maxentius");
        var toad = (await sp.GetRequiredService<IRepository<Enemy>>().GetAllAsync()).First(e => e.Name == "Apex Knight Lugcrawler");
        List<string> locked = ["main", "sub", "ranged"];

        OptimizationRequest WsDamage(params OptimizationConstraint[] constraints) => new(
            [new("STR", OptimizationTarget.Maximize, 5), new("WS Damage", OptimizationTarget.Maximize, 10), new("Weapon Skill Damage", OptimizationTarget.Maximize, 5)],
            [.. constraints], locked, "WHM", "THF", 99, 0, 0, new Dictionary<string, GearItem?> { ["main"] = maxentius },
            SelectedWeaponSkill: "Black Halo", SelectedTpLevel: 1000, SelectedEnemyId: toad.Id.ToString());

        return
        [
            ("TANKY", new(
                [new("HP", OptimizationTarget.Maximize, 5), new("DT", OptimizationTarget.Maximize, 10)],
                [new("DT", ConstraintOperator.GreaterThanOrEqual, 30)],
                locked, "WHM", "THF", 99, 0, 0, new Dictionary<string, GearItem?>())),
            ("DAMAGE", new(
                [new("STR", OptimizationTarget.Maximize, 10), new("Attack", OptimizationTarget.Maximize, 5), new("Accuracy", OptimizationTarget.Maximize, 5)],
                [], locked, "WHM", "THF", 99, 0, 0, new Dictionary<string, GearItem?>())),
            ("WS DAMAGE", WsDamage()),
            ("WS DAMAGE + DA", WsDamage(new OptimizationConstraint("DA", ConstraintOperator.GreaterThanOrEqual, 10))),
            ("WS DAMAGE + Subtle Blow", WsDamage(new OptimizationConstraint("Subtle Blow", ConstraintOperator.GreaterThanOrEqual, 10))),
        ];
    }

    [Fact(Explicit = true)]
    [Trait("Category", "Performance")]
    [Trait("Category", "Data")]
    public async Task Presets_RealData_NarrowedFitnessAtLeastUnnarrowed_AndReportsCost()
    {
        var ct = TestContext.Current.CancellationToken;
        var presets = await PresetRequests();
        await Create(cooperative: false).Service.OptimizeAsync(presets[0].Request, ct);

        var failures = new List<string>();
        foreach (var (name, request) in presets)
        {
            var (unnarrowedService, _) = Create(cooperative: false, disableNarrowing: true);
            var clock = Stopwatch.StartNew();
            var unnarrowed = await unnarrowedService.OptimizeAsync(request, ct);
            var unnarrowedMs = clock.ElapsedMilliseconds;

            var (narrowedService, _) = Create(cooperative: false);
            clock.Restart();
            var narrowed = await narrowedService.OptimizeAsync(request, ct);
            var narrowedMs = clock.ElapsedMilliseconds;

            var before = unnarrowedService.LastDiagnostics!;
            var after = narrowedService.LastDiagnostics!;
            output.WriteLine($"== {name} (narrowed: {after.Narrowed})");
            output.WriteLine("  candidates per slot (before -> after): " + string.Join(", ",
                after.CandidatesBefore.Select(kv => $"{kv.Key} {kv.Value}->{after.CandidatesAfter[kv.Key]}")));
            output.WriteLine($"  candidates total: {after.CandidatesBefore.Values.Sum()} -> {after.CandidatesAfter.Values.Sum()}");
            output.WriteLine($"  unnarrowed: {unnarrowedMs} ms, {before.Evaluations} evaluations, fitness {unnarrowed.FitnessScore}");
            output.WriteLine($"  narrowed:   {narrowedMs} ms, {after.Evaluations} evaluations, fitness {narrowed.FitnessScore}");
            foreach (var w in narrowed.Warnings) output.WriteLine($"  warning: {w.Subject}: {w.Message}");

            if (narrowed.FitnessScore < unnarrowed.FitnessScore - 1e-9)
                failures.Add($"{name}: narrowed {narrowed.FitnessScore} < unnarrowed {unnarrowed.FitnessScore}");
        }

        failures.Should().BeEmpty();
    }

    private (OptimizationService Service, CountingStats Mapper) Create(bool cooperative, Func<Task>? yieldAsync = null, bool disableNarrowing = false)
    {
        var sp = factory.Services;
        var stats = new CountingStats(sp.GetRequiredService<IHillClimbStatSource>());
        var service = new OptimizationService(
            sp.GetRequiredService<IGearService>(),
            sp.GetRequiredService<ITraitService>(), new OptimizerState(), sp.GetRequiredService<PlayerState>(),
            stats, sp.GetRequiredService<IRepository<Enemy>>())
        {
            ForceCooperative = cooperative,
            AllowStatOnlyGoals = true,
            YieldAsync = yieldAsync ?? (() => Task.CompletedTask),
            DisableNarrowing = disableNarrowing,
        };
        return (service, stats);
    }

    [Fact(Explicit = true)]
    [Trait("Category", "Performance")]
    [Trait("Category", "Data")]
    public async Task TankyWhmThf_RealData_CooperativeMatchesParallel_AndReportsCost()
    {
        var ct = TestContext.Current.CancellationToken;
        await Create(cooperative: false, disableNarrowing: true).Service.OptimizeGoalsAsync(TankyWhmThf(), ct: ct);

        var (parallel, _) = Create(cooperative: false, disableNarrowing: true);
        var clock = Stopwatch.StartNew();
        var parallelResult = await parallel.OptimizeGoalsAsync(TankyWhmThf(), ct: ct);
        var parallelMs = clock.ElapsedMilliseconds;

        int yields = 0;
        var (sequential, _) = Create(cooperative: true, () => { yields++; return Task.CompletedTask; }, disableNarrowing: true);
        clock.Restart();
        var sequentialResult = await sequential.OptimizeGoalsAsync(TankyWhmThf(), ct: ct);
        var sequentialMs = clock.ElapsedMilliseconds;

        var parallelEvaluations = parallel.LastDiagnostics!.Evaluations;
        var sequentialEvaluations = sequential.LastDiagnostics!.Evaluations;
        output.WriteLine($"parallel:   {parallelMs} ms, {parallelEvaluations} evaluations, HP {parallelResult.Totals.Single().Raw}");
        output.WriteLine($"sequential: {sequentialMs} ms, {sequentialEvaluations} evaluations, HP {sequentialResult.Totals.Single().Raw}");
        output.WriteLine($"cooperative yields: {yields}");
        output.WriteLine($"sequential per evaluation: {(double)sequentialMs / sequentialEvaluations:0.###} ms");

        sequentialResult.ShouldMatch(parallelResult);
    }

    private sealed class CountingStats(IHillClimbStatSource inner) : IHillClimbStatSource
    {
        private int _count;
        public int Count => Volatile.Read(ref _count);

        public IHillClimbRunStats ForRun(HillClimbRunContext context) => new Run(this, inner.ForRun(context));

        private sealed class Run(CountingStats owner, IHillClimbRunStats inner) : IHillClimbRunStats
        {
            public int GoalCount => inner.GoalCount;
            public bool IsSkipped(int goal) => inner.IsSkipped(goal);
            public IReadOnlyList<EngineWarning> Warnings => inner.Warnings;
            public IReadOnlyList<EngineWarning> Explain(IReadOnlyDictionary<string, GearItem?> set) => inner.Explain(set);
            public IReadOnlyDictionary<string, double>? NarrowingStats(GearItem item, string slot) => inner.NarrowingStats(item, slot);
            public bool AlwaysKeep(GearItem item, string slot) => inner.AlwaysKeep(item, slot);
            public string? SkillOf(GearItem item, string slot) => inner.SkillOf(item, slot);

            public void Read(IReadOnlyDictionary<string, GearItem?> set, Span<double> values)
            {
                Interlocked.Increment(ref owner._count);
                inner.Read(set, values);
            }
        }
    }
}
