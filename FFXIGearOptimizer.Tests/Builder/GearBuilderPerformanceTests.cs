using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace FFXIGearOptimizer.Tests.Builder;

/// <summary>
/// The timed builder tests run alone, with no other test collection running beside them: under the parallel load of
/// the data tests the search's wall time could pass its limit.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class GearBuilderPerformanceCollection
{
    public const string Name = "GearBuilderPerformance";
}

[Collection(GearBuilderPerformanceCollection.Name)]
public class GearBuilderPerformanceTests(WebApplicationFactory<Program> factory, ITestOutputHelper output)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    [Trait("Category", "Performance")]
    [Trait("Category", "Data")]
    public async Task WhmCure_RealData_ProvenOptimalUnder10s()
    {
        var service = factory.Services.GetRequiredService<IGearBuilderService>();
        var request = new BuilderRequest("whm", "sch", 99, 0, [.. BuilderPresets.All["WHM Cure"]],
            new Dictionary<string, GearItem?>(), TimeBudgetMs: 10_000);

        var result = await service.BuildAsync(request, ct: TestContext.Current.CancellationToken);

        foreach (var (pool, after) in result.Stats.PoolSizeAfter)
            output.WriteLine($"pool {pool}: {result.Stats.PoolSizeBefore[pool]} -> {after}");
        output.WriteLine($"nodes visited: {result.Stats.NodesVisited}, branches cut: {result.Stats.BranchesCut}, " +
                         $"elapsed: {result.Stats.ElapsedMs} ms, proven optimal: {result.ProvenOptimal}, " +
                         $"requirements met: {result.RequirementsMet}");
        foreach (var t in result.Totals)
            output.WriteLine($"{t.StatId}: raw {t.Raw}, scored {t.Scored}, met {t.Met}, shortfall {t.Shortfall:0.###}");

        result.ProvenOptimal.Should().BeTrue();
        result.Stats.ElapsedMs.Should().BeLessThan(10_000);
    }
}
