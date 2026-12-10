using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Tests.Builder;

public class GoalEvaluatorTests
{
    [Fact]
    public void Maximize_IsCappedInScore_NotInFeasibility()
    {
        var max = new GoalEvaluator(new[] { new StatGoal("Cure Potency", StatGoalKind.Maximize) });
        var totals = max.Totals(new[] { 56.0 });
        totals[0].Scored.Should().Be(50);
        totals[0].Raw.Should().Be(56);
        totals[0].Cap.Should().Be(50);

        var atLeast = new GoalEvaluator(new[] { new StatGoal("Cure Potency", StatGoalKind.AtLeast, 50) });
        atLeast.IsFeasible(new[] { 56.0 }).Should().BeTrue();
        atLeast.Totals(new[] { 56.0 })[0].Met.Should().BeTrue();
    }

    [Fact]
    public void Totals_Gap_IsTheRawShortfallInStatUnits()
    {
        var ev = new GoalEvaluator(new[]
        {
            new StatGoal("Cure Potency", StatGoalKind.AtLeast, 50),
            new StatGoal("SIRD", StatGoalKind.AtLeast, 256),
            new StatGoal("Enmity", StatGoalKind.AtMost, -50),
            new StatGoal("MND", StatGoalKind.Maximize)
        });

        var totals = ev.Totals(new[] { 0.0, 210.0, -42.0, 10.0 });

        totals[0].Gap.Should().Be(50);   // 0 vs >= 50: short by 50, not by the normalized 1
        totals[1].Gap.Should().Be(46);   // SIRD in 256ths
        totals[2].Gap.Should().Be(8);    // -42 vs <= -50
        totals[3].Gap.Should().Be(0);    // Maximize goals have no gap
        totals[0].Shortfall.Should().Be(1); // the normalized shortfall the search uses is unchanged

        ev.Totals(new[] { 56.0, 256.0, -50.0, 10.0 }).Select(t => t.Gap).Should().Equal(0, 0, 0, 0);
    }

    [Fact]
    public void NullGoal_IsRejectedWithArgumentException()
    {
        var act = () => new GoalEvaluator(new StatGoal[] { new("MND", StatGoalKind.Maximize), null! });

        act.Should().Throw<ArgumentException>().WithMessage("*Goal 2 is null*");
    }

    [Fact]
    public void CapOverride_Infinity_DisablesCap()
    {
        var ev = new GoalEvaluator(new[]
        {
            new StatGoal("Cure Potency", StatGoalKind.Maximize, Cap: double.PositiveInfinity)
        });
        ev.EffectiveCap(0).Should().Be(double.PositiveInfinity);
        ev.Totals(new[] { 56.0 })[0].Scored.Should().Be(56);
    }

    [Fact]
    public void Priorities_AreLexicographic()
    {
        var ev = new GoalEvaluator(new[]
        {
            new StatGoal("MND", StatGoalKind.Maximize, Priority: 1),
            new StatGoal("HP", StatGoalKind.Maximize, Priority: 2)
        });
        var a = ev.Objective(new[] { 10.0, 0.0 });
        var b = ev.Objective(new[] { 9.0, 999.0 });
        a.Should().HaveCount(2);
        GoalEvaluator.Compare(a, b).Should().BePositive();
        GoalEvaluator.Compare(b, a).Should().BeNegative();
        GoalEvaluator.Compare(a, (double[])a.Clone()).Should().Be(0);
    }

    [Fact]
    public void SamePriority_IsSummed()
    {
        var ev = new GoalEvaluator(new[]
        {
            new StatGoal("MND", StatGoalKind.Maximize, Priority: 1),
            new StatGoal("HP", StatGoalKind.Maximize, Priority: 1)
        });
        var o = ev.Objective(new[] { 10.0, 5.0 });
        o.Should().Equal(15.0);
    }

    [Fact]
    public void Minimize_PrefersLower()
    {
        var ev = new GoalEvaluator(new[] { new StatGoal("Enmity", StatGoalKind.Minimize) });
        var low = ev.Objective(new[] { -20.0 });
        var high = ev.Objective(new[] { -5.0 });
        GoalEvaluator.Compare(low, high).Should().BePositive();
    }

    [Fact]
    public void AtMostNegative_IsFeasibleOnlyAtOrBelow()
    {
        var ev = new GoalEvaluator(new[] { new StatGoal("Enmity", StatGoalKind.AtMost, -10) });
        ev.IsFeasible(new[] { -12.0 }).Should().BeTrue();
        ev.IsFeasible(new[] { -10.0 }).Should().BeTrue();
        ev.IsFeasible(new[] { -8.0 }).Should().BeFalse();
    }

    [Fact]
    public void Shortfall_UsesMaxAbsValueOrOne_AsDenominator()
    {
        new GoalEvaluator(new[] { new StatGoal("MND", StatGoalKind.AtLeast, 0) })
            .Shortfall(new[] { -2.0 }).Should().BeApproximately(2, 1e-9);
        new GoalEvaluator(new[] { new StatGoal("MND", StatGoalKind.AtLeast, 50) })
            .Shortfall(new[] { 40.0 }).Should().BeApproximately(0.2, 1e-9);
        new GoalEvaluator(new[] { new StatGoal("Enmity", StatGoalKind.AtMost, -10) })
            .Shortfall(new[] { -8.0 }).Should().BeApproximately(0.2, 1e-9);
        new GoalEvaluator(new[] { new StatGoal("MND", StatGoalKind.AtLeast, 50) })
            .Shortfall(new[] { 60.0 }).Should().Be(0);
    }

    [Fact]
    public void BaseVector_HoldsBaseAdjustments()
    {
        var ev = new GoalEvaluator(new[]
        {
            new StatGoal("SIRD", StatGoalKind.AtLeast, 256, BaseAdjustment: 25),
            new StatGoal("MND", StatGoalKind.Maximize)
        });
        ev.BaseVector().Should().Equal(25.0, 0.0);
        ev.ActiveGoals.Should().HaveCount(2);
    }

    [Fact]
    public void BaseVector_AddsTheRunsStatBase_ToPlainGoals_OnTopOfBaseAdjustment()
    {
        var statBase = new Dictionary<string, double> { ["STR"] = 120, ["MND"] = 95, ["Fast Cast"] = 10 };
        var ev = new GoalEvaluator(new[]
        {
            new StatGoal("STR", StatGoalKind.Maximize, BaseAdjustment: 5),
            new StatGoal("MND", StatGoalKind.AtLeast, 100),
            new StatGoal("Enmity", StatGoalKind.Minimize),
        }, statBase: statBase);

        ev.BaseVector().Should().Equal(125.0, 95.0, 0.0);
        ev.Totals(ev.BaseVector())[1].Met.Should().BeFalse();
    }

    [Fact]
    public void Constructor_Validates()
    {
        var noValue = () => new GoalEvaluator(new[] { new StatGoal("MND", StatGoalKind.AtLeast) });
        noValue.Should().Throw<ArgumentException>();
        var noValueAtMost = () => new GoalEvaluator(new[] { new StatGoal("MND", StatGoalKind.AtMost) });
        noValueAtMost.Should().Throw<ArgumentException>();
        var unknown = () => new GoalEvaluator(new[] { new StatGoal("Bogus", StatGoalKind.Maximize) });
        unknown.Should().Throw<ArgumentException>();
    }

    private static double SirdSum(params int[] printed)
    {
        var stat = BuilderStatCatalog.Get("SIRD");
        return printed.Sum(p => GearStatReader.Contribution(new GearItem { SIRD = p }, stat));
    }

    [Fact]
    public void Sird_UsersRealSetIsCapped()
    {
        var ev = new GoalEvaluator(new[] { new StatGoal("SIRD", StatGoalKind.AtLeast, 256, BaseAdjustment: 25) });

        var sum = SirdSum(29, 20, 11, 11, 10, 6, 6);
        sum.Should().Be(236);
        var raw = ev.BaseVector();
        raw[0] += sum;
        raw[0].Should().Be(261);
        ev.IsFeasible(raw).Should().BeTrue();
        var total = ev.Totals(raw)[0];
        total.Met.Should().BeTrue();
        total.Scored.Should().Be(256);

        var without = ev.BaseVector();
        without[0] += SirdSum(29, 11, 11, 10, 6, 6);
        without[0].Should().Be(210);
        ev.IsFeasible(without).Should().BeFalse();
        ev.Totals(without)[0].Met.Should().BeFalse();
        ev.Shortfall(without).Should().BeApproximately((256.0 - 210.0) / 256.0, 1e-9);
    }
}
