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
        BuilderStatCatalog.All.Where(s => s.EngineGoal).Select(s => s.Id).Should().BeEquivalentTo("WS Damage", "Spell Damage");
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
        act.Should().Throw<ArgumentException>().WithMessage("*Only one of WS Damage and Spell Damage*");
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
