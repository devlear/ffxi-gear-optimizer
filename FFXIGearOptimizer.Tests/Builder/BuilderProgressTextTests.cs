using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;

namespace FFXIGearOptimizer.Tests.Builder;

public class BuilderProgressTextTests
{
    private static StatTotal Total(string id, double raw, double scored) =>
        new(id, raw, scored, null, new StatGoal(id, StatGoalKind.Maximize, null, 1, double.PositiveInfinity, 0), true, 0);

    [Fact]
    public void NullTotals_ShowsNoSetYet()
    {
        var text = BuilderProgressText.Format(new BuilderProgress(10, 500, null, false), id => id);
        text.Should().EndWith("best: no set yet");
    }

    [Fact]
    public void FeasibleTotals_ShowsTotalsWithoutWarning()
    {
        var text = BuilderProgressText.Format(new BuilderProgress(10, 500, [Total("acc", 5, 4)], true), id => id.ToUpper());
        text.Should().EndWith("best: ACC 4/5");
        text.Should().NotContain("requirements not met");
    }

    [Fact]
    public void InfeasibleTotals_ShowsClosestSetAndWarning()
    {
        var text = BuilderProgressText.Format(new BuilderProgress(10, 500, [Total("acc", 5, 4)], false), id => id);
        text.Should().EndWith("best: acc 4/5 (requirements not met)");
    }

    [Fact]
    public void BestSet_NullOrEmpty_ReturnsNoLines()
    {
        BuilderProgressText.BestSet(new BuilderProgress(1, 1, null, false)).Should().BeEmpty();
        BuilderProgressText.BestSet(new BuilderProgress(1, 1, null, false, new Dictionary<string, string>())).Should().BeEmpty();
    }

    [Fact]
    public void BestSet_FollowsSlotOrder()
    {
        var set = new Dictionary<string, string> { ["feet"] = "A", ["main"] = "B", ["head"] = "C" };

        BuilderProgressText.BestSet(new BuilderProgress(1, 1, null, false, set))
            .Should().Equal(("main", "B"), ("head", "C"), ("feet", "A"));
    }
}
