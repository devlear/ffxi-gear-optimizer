using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Tests.Builder;

public class EngineGoalTests
{
    [Fact]
    public void Catalog_HasWsAndSpellDamage_AsEngineGoals()
    {
        var ws = BuilderStatCatalog.Get("WS Damage");
        ws.EngineGoal.Should().BeTrue();
        ws.Category.Should().Be(BuilderStatCatalog.WeaponSkills);
        ws.SourceKeys.Should().BeEmpty();
        BuilderStatCatalog.Get("Spell Damage").Category.Should().Be(BuilderStatCatalog.MagicOffense);
        BuilderStatCatalog.All.Where(s => s.EngineGoal).Select(s => s.Id).Should().BeEquivalentTo("WS Damage", "Spell Damage", "Time to TP");
    }

    [Fact]
    public void TimeToTp_IsAnEngineGoal_InTheCatalog()
    {
        var def = BuilderStatCatalog.Get("Time to TP");
        def.EngineGoal.Should().BeTrue();
        def.EngineGoalLowerIsBetter.Should().BeTrue();
        def.Category.Should().Be(BuilderStatCatalog.Melee);
        def.SourceKeys.Should().BeEmpty();
        BuilderStatCatalog.All.Where(s => s.EngineGoalLowerIsBetter).Select(s => s.Id).Should().Equal("Time to TP");
    }

    [Theory]
    [InlineData(StatGoalKind.Minimize, null)]
    [InlineData(StatGoalKind.AtMost, 6.0)]
    public void GoalEvaluator_TimeToTp_AllowsMinimizeAndAtMost(StatGoalKind kind, double? value)
    {
        var act = () => new GoalEvaluator([new StatGoal("Time to TP", kind, value)]);
        act.Should().NotThrow();
    }

    [Theory]
    [InlineData(StatGoalKind.Maximize, null)]
    [InlineData(StatGoalKind.AtLeast, 6.0)]
    public void GoalEvaluator_TimeToTp_RejectsMaximizeAndAtLeast(StatGoalKind kind, double? value)
    {
        var act = () => new GoalEvaluator([new StatGoal("Time to TP", kind, value)]);
        act.Should().Throw<ArgumentException>().WithMessage("*Time to TP can only be minimized or capped with At most.*");
    }

    [Fact]
    public void GoalEvaluator_TwoEngineGoals_Throw()
    {
        var act = () => new GoalEvaluator([new StatGoal("Time to TP", StatGoalKind.Minimize), new StatGoal("WS Damage", StatGoalKind.Maximize, Priority: 2)]);
        act.Should().Throw<ArgumentException>().WithMessage("*Only one of WS Damage, Spell Damage and Time to TP can be a goal in one run.*");
    }

    [Fact]
    public void WsDamage_StillRejectsMinimize()
    {
        var act = () => new GoalEvaluator([new StatGoal("WS Damage", StatGoalKind.Minimize)]);
        act.Should().Throw<ArgumentException>().WithMessage("*WS Damage can only be maximized or required with At least*");
    }

    [Fact]
    public void TimeToTp_Minimize_ScoresFewerSecondsHigher()
    {
        var evaluator = new GoalEvaluator([new StatGoal("Time to TP", StatGoalKind.Minimize)]);
        var fast = evaluator.BaseVector();
        var slow = evaluator.BaseVector();
        fast[0] = 5;
        slow[0] = 6;

        GoalEvaluator.CompareSpans(evaluator.Objective(fast), evaluator.Objective(slow)).Should().BeGreaterThan(0);
    }

    [Fact]
    public void TimeToTp_AtMost6_ShortfallIsZeroAt6_AndPositiveAt7()
    {
        var evaluator = new GoalEvaluator([new StatGoal("Time to TP", StatGoalKind.AtMost, 6)]);
        var raw = evaluator.BaseVector();
        raw[0] = 6;
        evaluator.Shortfall(raw).Should().Be(0);
        evaluator.IsFeasible(raw).Should().BeTrue();
        raw[0] = 7;
        evaluator.Shortfall(raw).Should().BeGreaterThan(0);
        evaluator.IsFeasible(raw).Should().BeFalse();
    }

    [Fact]
    public void EngineGoal_TakesNothingFromItemsOrBase_AndReadsItsEntry()
    {
        var evaluator = new GoalEvaluator([new StatGoal("WS Damage", StatGoalKind.Maximize), new StatGoal("STR", StatGoalKind.Maximize, Priority: 2)],
            statBase: new Dictionary<string, double> { ["WS Damage"] = 99, ["STR"] = 100 });
        var item = new GearItem { Name = "Hat", Type = "Head", STR = 10 };

        evaluator.EngineGoals.Should().Equal(0);
        evaluator.ItemVector(item)[0].Should().Be(0);
        var raw = evaluator.BaseVector();
        raw[0].Should().Be(0);
        raw[0] = 12_345;
        evaluator.Totals(raw)[0].Raw.Should().Be(12_345);
        evaluator.Objective(raw).Should().Equal(12_345, 100);
    }

    [Theory]
    [InlineData(StatGoalKind.Minimize)]
    [InlineData(StatGoalKind.AtMost)]
    public void EngineGoal_OnlyMaximizeOrAtLeast(StatGoalKind kind)
    {
        var act = () => new GoalEvaluator([new StatGoal("WS Damage", kind, kind == StatGoalKind.AtMost ? 1000 : null)]);
        act.Should().Throw<ArgumentException>().WithMessage("*WS Damage can only be maximized or required with At least*");
    }

    [Fact]
    public void OneEngineGoalPerRun()
    {
        var act = () => new GoalEvaluator([new StatGoal("WS Damage", StatGoalKind.Maximize), new StatGoal("Spell Damage", StatGoalKind.Maximize, Priority: 2)]);
        act.Should().Throw<ArgumentException>().WithMessage("*Only one of WS Damage, Spell Damage and Time to TP*");
    }

    [Fact]
    public async Task Builder_RejectsEngineGoals()
    {
        var service = GearBuilderSearchTests.Service([]);
        var request = GearBuilderSearchTests.Request([new StatGoal("WS Damage", StatGoalKind.Maximize)]);
        var act = () => service.BuildAsync(request, ct: TestContext.Current.CancellationToken);
        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*WS Damage*Hill Climb*");
    }
}
