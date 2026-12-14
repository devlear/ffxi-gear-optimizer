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
        [], ["main", "sub", "ranged"], "WHM", "THF", 99, 0, 0, new Dictionary<string, GearItem?>(),
        Goals: [new("HP", StatGoalKind.Maximize)]);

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
