using System.Text.Json;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Gear.Model;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Tests.Mechanics;

public class GoalRunScorerTests
{
    private static List<StatGoal> Goals() =>
    [
        new("Physical Reduction", StatGoalKind.AtLeast, 50),
        new("WS Damage", StatGoalKind.Maximize, Priority: 1),
        new("STR", StatGoalKind.Maximize, Priority: 2),
    ];

    private static readonly Dictionary<string, double> Base = new() { ["STR"] = 100 };

    private static OptimizationRequest Request(List<StatGoal>? goals = null, Dictionary<string, double>? statBase = null) =>
        GoalRunScorer.PrepareRequest(new OptimizationRequest(
            [new OptimizationObjective("Accuracy", OptimizationTarget.Maximize)],
            [new OptimizationConstraint("DA", ConstraintOperator.GreaterThanOrEqual, 1)], [], "WAR", "NONE", 99, 0, 0,
            new Dictionary<string, GearItem?>(), Goals: goals ?? Goals(), StatBase: statBase ?? Base));

    private static HillClimbRunContext Context(OptimizationRequest request) =>
        new(request, new BuffState(), new DebuffState(), "WAR", "NONE", null, 1000, null, false,
            new Dictionary<string, IReadOnlyList<GearItem?>>());

    private static GearItem Item(string name, string type, Dictionary<string, double> stats) => new()
    {
        Name = name, Type = type, Jobs = ["All"],
        AdditionalData = stats.ToDictionary(kv => kv.Key, kv => JsonSerializer.SerializeToElement(kv.Value)),
    };

    private static Dictionary<string, GearItem?> Set(params (string Slot, GearItem Item)[] items) =>
        items.ToDictionary(i => i.Slot, i => (GearItem?)i.Item);

    private static HillClimbEvaluatorCore Core(Func<IReadOnlyDictionary<string, GearItem?>, double> wsDamage, ISetBonusService? sets = null) =>
        new(new TestStatSource((_, goal, set) => goal == "WS Damage" ? wsDamage(set) : null), sets);

    private sealed class FixedSets(SetBonusCatalog catalog) : ISetBonusService
    {
        public SetBonusCatalog Catalog { get; } = catalog;
    }

    [Fact]
    public void PrepareRequest_ObjectivesAreTheEngineGoals_ConstraintsEmpty()
    {
        var request = Request();

        request.Objectives.Should().Equal(new OptimizationObjective("WS Damage", OptimizationTarget.Maximize, 1.0));
        request.Constraints.Should().BeEmpty();
        request.Goals.Should().BeEquivalentTo(Goals());
    }

    [Fact]
    public void Score_ShortfallFirst_ThenPriorities()
    {
        var core = Core(set => set["body"]?.Name == "Tank Body" ? 10_000 : 20_000);
        var ctx = Context(Request());
        var a = core.Score(ctx, Set(("body", Item("Tank Body", "Body", new() { ["PDT"] = -50, ["STR"] = 5 }))));
        var b = core.Score(ctx, Set(("body", Item("Glass Body", "Body", new()))));

        a.Should().Equal(0, 10_000, 105);
        b.Should().Equal(-1, 20_000, 100);
        HillClimbScore.IsBetter(a, b).Should().BeTrue();
    }

    [Fact]
    public void Score_CountsSetBonuses()
    {
        var catalog = SetBonusCatalog.Parse("""
            [ { "Id": "Pair", "Text": "", "Jobs": ["war"], "Items": ["Pair Hat", "Pair Coat"], "Tiers": { "2": {"DT": -10} } } ]
            """);
        var core = Core(_ => 0, new FixedSets(catalog));
        var ctx = Context(Request([new("Physical Reduction", StatGoalKind.AtLeast, 50), new("WS Damage", StatGoalKind.Maximize)]));
        var hat = Item("Pair Hat", "Head", new() { ["PDT"] = -20 });
        var coat = Item("Pair Coat", "Body", new() { ["PDT"] = -20 });

        core.Score(ctx, Set(("head", hat), ("body", coat)))[0].Should().Be(0);
        core.Score(ctx, Set(("head", hat)))[0].Should().BeLessThan(0);
        core.GoalScorer(ctx).Evaluator.Totals(core.GoalScorer(ctx).Raw(Set(("head", hat), ("body", coat)), core.RunStats(ctx)))[0]
            .Raw.Should().Be(50);
    }

    [Fact]
    public void Score_ReadsSlotStats_ByTheSlotTheItemIsIn()
    {
        var core = Core(_ => 0);
        var ctx = Context(Request([new("WS Damage", StatGoalKind.Maximize), new("STR", StatGoalKind.Maximize, Priority: 2)]));
        GearItem earring = new Earring { Name = "Right Earring", Type = "Earring", Jobs = ["All"], SlotStats = new() { ["ear2"] = new() { ["STR"] = 7 } } };

        core.Score(ctx, Set(("ear2", earring)))[^1].Should().Be(107);
        core.Score(ctx, Set(("ear1", earring)))[^1].Should().Be(100);
    }

    [Fact]
    public void Score_IsTheSameOnEveryThread()
    {
        var core = Core(_ => 12_345);
        var ctx = Context(Request());
        var set = Set(("body", Item("Tank Body", "Body", new() { ["PDT"] = -50, ["STR"] = 5 })),
            ("head", Item("Hat", "Head", new() { ["STR"] = 3 })));
        var scores = new double[64][];

        Parallel.For(0, scores.Length, i => scores[i] = core.Score(ctx, set));

        scores.Should().OnlyContain(s => s.SequenceEqual(scores[0]));
        scores[0].Should().Equal(0, 12_345, 108);
    }
}
