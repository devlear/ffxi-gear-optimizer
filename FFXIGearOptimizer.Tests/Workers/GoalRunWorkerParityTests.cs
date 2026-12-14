using System.Text.Json;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Tests.Mechanics;

namespace FFXIGearOptimizer.Tests.Workers;

/// <summary>A worker scores a goal run's batch exactly as the page's core does.</summary>
public class GoalRunWorkerParityTests
{
    private static readonly string[] AllSlots =
    [
        "main", "sub", "ranged", "ammo", "head", "neck", "ear1", "ear2",
        "body", "hands", "ring1", "ring2", "back", "waist", "legs", "feet",
    ];

    private sealed class FixedSets(SetBonusCatalog catalog) : ISetBonusService
    {
        public SetBonusCatalog Catalog { get; } = catalog;
    }

    private static GearItem Item(string name, string type, Dictionary<string, double> stats) => new()
    {
        Name = name, Type = type, Jobs = ["All"],
        AdditionalData = stats.ToDictionary(kv => kv.Key, kv => JsonSerializer.SerializeToElement(kv.Value)),
    };

    private static double Damage(IReadOnlyDictionary<string, GearItem?> set) =>
        10_000 + set.Values.Sum(i => i?.AdditionalData is { } d && d.TryGetValue("Dmg", out var v) ? v.GetDouble() : 0);

    [Fact]
    public async Task WorkerScores_EqualTheCore_ForAGoalRun()
    {
        var catalog = SetBonusCatalog.Parse("""
            [ { "Id": "Pair", "Text": "", "Jobs": ["war"], "Items": ["Pair Hat", "Pair Coat"], "Tiers": { "2": {"DT": -10} } } ]
            """);
        var stats = new TestStatSource((_, goal, set) => goal == "WS Damage" ? Damage(set) : null);
        var core = new HillClimbEvaluatorCore(stats, new FixedSets(catalog));
        var heads = new List<GearItem?>
        {
            null,
            Item("Pair Hat", "Head", new() { ["PDT"] = -20, ["STR"] = 5, ["Dmg"] = 50 }),
            Item("Tank Hat", "Head", new() { ["PDT"] = -30 }),
            Item("Glass Hat", "Head", new() { ["STR"] = 30, ["Dmg"] = 300 }),
        };
        var coat = Item("Pair Coat", "Body", new() { ["PDT"] = -20 });
        var request = GoalRunScorer.PrepareRequest(new OptimizationRequest([], [], [], "WAR", "NIN", 99, 0, 0,
            new Dictionary<string, GearItem?>(),
            Goals:
            [
                new("Physical Reduction", StatGoalKind.AtLeast, 50, Cap: double.PositiveInfinity),
                new("WS Damage", StatGoalKind.Maximize),
                new("STR", StatGoalKind.Maximize, Priority: 2, Cap: double.PositiveInfinity),
            ],
            StatBase: new Dictionary<string, double> { ["STR"] = 120 }));
        var ctx = new HillClimbRunContext(request, new BuffState(), new DebuffState(), "WAR", "NIN", null, 1000, null, false,
            new Dictionary<string, IReadOnlyList<GearItem?>> { ["head"] = heads, ["body"] = [null, coat] });
        var bestSet = AllSlots.ToDictionary(s => s, _ => (GearItem?)null);
        bestSet["body"] = coat;

        var runId = Guid.NewGuid();
        var host = new HillClimbWorkerHost(new HillClimbEvaluatorCore(stats, new FixedSets(catalog)));
        host.Start(HillClimbWire.SerializeStart(runId, ctx));
        var batch = HillClimbWire.SerializeCandidates(runId, HillClimbItemIndex.For(ctx), bestSet, "head", heads);
        var (resultRunId, scores) = HillClimbWire.DeserializeResult(await host.EvaluateCandidatesAsync(batch));

        resultRunId.Should().Be(runId);
        scores.Should().HaveCount(heads.Count);
        for (var i = 0; i < heads.Count; i++)
        {
            var expected = await core.EvaluateCandidateAsync(ctx, bestSet, "head", heads[i]);
            expected.Should().NotBeNull();
            expected!.Should().HaveCount(3);
            scores[i].Should().Equal(expected, $"head {heads[i]?.Name ?? "empty"}");
        }
        scores.Select(s => s![0]).Distinct().Should().HaveCountGreaterThan(1);
    }
}
