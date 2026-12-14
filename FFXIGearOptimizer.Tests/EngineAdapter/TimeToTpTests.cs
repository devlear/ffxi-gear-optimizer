using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Enemies.Models;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Engine.Melee;

namespace FFXIGearOptimizer.Tests.EngineAdapter;

/// <summary>Time to TP: the melee round's seconds to the run's TP against the selected target, publicly and in the hill climb.</summary>
[Trait("Category", "Data")]
public class TimeToTpTests
{
    private static EngineCalculator Calculator => TestEngine.Calculator;

    private static EnemyDto ApexBat() => new()
    {
        Name = "Apex Bat", Level = 135, Defense = 1338, Evasion = 1224, VIT = 289, AGI = 340, MND = 267, INT = 267, CHR = 282,
        MagicEvasion = 0, MagicDefense = 0, MagicDt = 0,
    };

    private static GearItem Item(string name) => new() { Name = name, Name2 = name };

    private static Dictionary<string, GearItem?> Set(params (string Slot, string Name)[] items)
    {
        var set = items.ToDictionary(i => i.Slot, i => (GearItem?)Item(i.Name));
        Calculator.Mapping.MapGear(set).Warnings.Should().BeEmpty("the test's gear is in the engine catalog");
        return set;
    }

    private static Dictionary<string, GearItem?> NaeglingSet() => Set(
        ("main", "Naegling"), ("sub", "Blurred Shield +1"), ("head", "Nyame Helm"), ("body", "Nyame Mail"),
        ("hands", "Nyame Gauntlets"), ("legs", "Nyame Flanchard"), ("feet", "Nyame Sollerets"));

    private static Dictionary<string, GearItem?> TwoHandedSet() => Set(
        ("main", "Hachimonji"), ("head", "Nyame Helm"), ("body", "Nyame Mail"), ("legs", "Nyame Flanchard"));

    private static Dictionary<string, GearItem?> DualWieldSet() => Set(
        ("main", "Heishi Shorinken"), ("sub", "Kunimitsu"), ("head", "Nyame Helm"), ("body", "Nyame Mail"),
        ("hands", "Nyame Gauntlets"), ("legs", "Nyame Flanchard"), ("feet", "Nyame Sollerets"));

    private static OptimizationRequest Request(string main, string sub, params string[] goals) => new(
        [.. goals.Select(g => new OptimizationObjective(g, OptimizationTarget.Minimize))], [], ["main", "sub", "ranged"],
        main, sub, 99, 0, 0, new Dictionary<string, GearItem?>());

    private static HillClimbRunContext Context(OptimizationRequest request, int tp, EnemyDto? enemy) =>
        new(request, new BuffState(), new DebuffState(), request.MainJob, request.SubJob, null, tp, enemy, false,
            new Dictionary<string, IReadOnlyList<GearItem?>>());

    private static EnginePlayerSetup Setup(OptimizationRequest request) =>
        Calculator.CreateSetup(request.MainJob, request.SubJob, new BuffState(), BuildInputs.From(request));

    private static EngineEnemySetup Enemy() => EngineCalculator.CreateEnemy(ApexBat(), new DebuffState(), new BuffState());

    private static IHillClimbRunStats Run(OptimizationRequest request, int tp = 1000, EnemyDto? enemy = null) =>
        new EngineHillClimbStats(Calculator).ForRun(Context(request, tp, enemy));

    private static double Read(IHillClimbRunStats run, IReadOnlyDictionary<string, GearItem?> set)
    {
        var values = new double[run.GoalCount];
        run.Read(set, values);
        return values[0];
    }

    [Fact]
    public void ComputeTimeToTp_MatchesTheMeleeRoundsSecondsToTarget()
    {
        var setup = Setup(Request("WAR", "SAM"));
        var enemy = Enemy();
        var set = NaeglingSet();

        var result = Calculator.ComputeTimeToTp(setup, enemy, 1000, set);

        var player = Calculator.ComputePlayer(setup, set);
        var expected = MeleeRoundCalculator.Compute(player.Stats!, enemy.Stats!, MeleeLoadout.From(setup.Build!, player.Gear!),
            setup.Effects, player.ItemEffects, new MeleeOptions { TargetTP = 1000 }).SecondsToTarget;
        result.Status.Should().Be(CalculationStatus.Ok);
        result.Seconds.Should().Be(expected);
        result.Seconds.Should().BeGreaterThan(0);
    }

    [Fact]
    public void ComputeTimeToTp_IsShorterWithMoreStoreTp()
    {
        var setup = Setup(Request("WAR", "SAM"));
        var plain = NaeglingSet();
        var withStp = new Dictionary<string, GearItem?>(plain) { ["ear1"] = Item("Telos Earring") };
        Calculator.Mapping.MapGear(withStp).Warnings.Should().BeEmpty();

        Calculator.ComputeTimeToTp(setup, Enemy(), 1000, withStp).Seconds
            .Should().BeLessThan(Calculator.ComputeTimeToTp(setup, Enemy(), 1000, plain).Seconds);
    }

    [Fact]
    public void ComputeTimeToTp_ToAHigherTp_TakesLonger()
    {
        var setup = Setup(Request("WAR", "SAM"));
        var set = NaeglingSet();

        Calculator.ComputeTimeToTp(setup, Enemy(), 2000, set).Seconds
            .Should().BeGreaterThan(Calculator.ComputeTimeToTp(setup, Enemy(), 1000, set).Seconds);
    }

    [Theory]
    [InlineData("SAM", "WAR", false)]
    [InlineData("NIN", "WAR", true)]
    public void RunReader_TimeToTp_EqualsComputeTimeToTp(string main, string sub, bool dualWield)
    {
        var request = Request(main, sub, EngineStatNames.TimeToTp);
        var set = dualWield ? DualWieldSet() : TwoHandedSet();
        var run = Run(request, 1500, ApexBat());

        var expected = Calculator.ComputeTimeToTp(Setup(request), Enemy(), 1500, set);

        run.IsSkipped(0).Should().BeFalse();
        expected.Status.Should().Be(CalculationStatus.Ok);
        Read(run, set).Should().BeApproximately(expected.Seconds, 1e-9);
    }

    [Fact]
    public void RunReader_TimeToTp_WithNoEnemy_IsSkippedWithAWarning()
    {
        var run = Run(Request("WAR", "SAM", EngineStatNames.TimeToTp));

        run.IsSkipped(0).Should().BeTrue();
        run.Warnings.Should().Contain(w => w.Subject == "Goal \"Time to TP\"" && w.Message.Contains("No enemy is selected."));
    }

    [Fact]
    public void RunReader_TimeToTp_WithTpOutsideRange_IsSkipped()
    {
        var run = Run(Request("WAR", "SAM", EngineStatNames.TimeToTp), 500, ApexBat());

        run.IsSkipped(0).Should().BeTrue();
        run.Warnings.Should().Contain(w => w.Subject == "Goal \"Time to TP\"" && w.Message.Contains("outside 1000–3000"));
    }

    [Fact]
    public void RunReader_TimeToTp_WithEmptyMain_ScoresNoTimeToTp()
    {
        var run = Run(Request("WAR", "SAM", EngineStatNames.TimeToTp), 1000, ApexBat());
        var set = Set(("head", "Nyame Helm"));

        Read(run, set).Should().Be(EngineHillClimbStats.NoTimeToTp);
        EngineHillClimbStats.NoTimeToTp.Should().Be(86400);
        run.Explain(set).Should().Contain(w => w.Subject == "Goal \"Time to TP\"" && w.Message.StartsWith("has no time for this set: "));
    }

    [Theory]
    [InlineData("WAR", "None")]
    [InlineData("WAR", "WAR")]
    public void RunReader_TimeToTp_WithAFailedSetup_ScoresNoTimeToTpThroughTheScorer(string main, string sub)
    {
        var request = Request(main, sub, EngineStatNames.TimeToTp) with { Goals = [new("Time to TP", StatGoalKind.AtMost, 6)] };
        var run = Run(request, 1000, ApexBat());
        var scorer = new GoalRunScorer(Context(request, 1000, ApexBat()), null);

        var raw = scorer.Raw(NaeglingSet(), run);

        run.IsSkipped(0).Should().BeTrue();
        scorer.Evaluator.Totals(raw).Single().Raw.Should().Be(86400);
        scorer.Evaluator.IsFeasible(raw).Should().BeFalse();
    }
}
