using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Missions;
using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Tests.Builder;

public class BuilderResultSummaryTests
{
    private static StatTotal Total(StatGoal goal, double raw, double? cap, bool met = true, double gap = 0) =>
        new(goal.StatId, raw, cap is double c ? Math.Min(raw, c) : raw, cap, goal, met, 0, gap);

    private static BuilderResult Result(List<StatTotal> totals, Dictionary<string, GearItem?>? set = null,
        bool proven = true, bool met = true, long ms = 4200) =>
        new(set ?? new Dictionary<string, GearItem?>(), totals, met, proven, [], new Dictionary<string, List<string>>(),
            new BuilderStats(1000, 10, new Dictionary<string, int>(), new Dictionary<string, int>(), ms));

    private static GearItem Gear(string name) => new() { Name = name };

    [Fact]
    public void AtLeast_Met_ShowsValueTargetAndMet()
    {
        var line = BuilderResultSummary.Goals(Result([Total(new("Cure Potency", StatGoalKind.AtLeast, 50), 50, 50)])).Single();

        line.Name.Should().Be("Cure Potency");
        line.Value.Should().Be("50");
        line.Target.Should().Be("≥ 50");
        line.Status.Should().Be("Met");
        line.State.Should().Be(GoalLineState.Met);
    }

    [Fact]
    public void AtLeast_NotMet_ShowsTheGap()
    {
        var line = BuilderResultSummary.Goals(Result([Total(new("Physical Reduction", StatGoalKind.AtLeast, 50), 46, null, met: false, gap: 4)],
            met: false)).Single();

        line.Status.Should().Be("Short by 4");
        line.State.Should().Be(GoalLineState.NotMet);
    }

    [Fact]
    public void AtLeast_OverItsCap_SaysWhatCounts()
    {
        var line = BuilderResultSummary.Goals(Result([Total(new("Cure Potency", StatGoalKind.AtLeast, 50), 54, 50)])).Single();

        line.Value.Should().Be("54");
        line.Status.Should().Be("Met · over cap, counts as 50");
    }

    [Fact]
    public void Sird_IsShownIn256ths()
    {
        var line = BuilderResultSummary.Goals(Result([Total(new("SIRD", StatGoalKind.AtLeast, 102), 77, null, met: false, gap: 25)],
            met: false)).Single();

        line.Value.Should().Be("77/256 (30.1%)");
        line.Target.Should().Be("≥ 102/256 (39.8%)");
        line.Status.Should().Be("Short by 25/256 (9.8%)");
    }

    [Fact]
    public void CastTimeAndRecast_AreShownInSeconds()
    {
        var lines = BuilderResultSummary.Goals(Result(
        [
            Total(new("Cast Time", StatGoalKind.Minimize), 1.375, null),
            Total(new("Recast", StatGoalKind.AtMost, 5), 5.6, null, met: false, gap: 0.6),
        ], met: false));

        lines[0].Value.Should().Be("1.38 s");
        lines[1].Value.Should().Be("5.6 s");
        lines[1].Target.Should().Be("≤ 5 s");
        lines[1].Status.Should().Be("Short by 0.6 s");
        BuilderResultSummary.FormatValue("MND", 12).Should().Be("12");
    }

    [Fact]
    public void TimeToTp_IsShownInSeconds() => BuilderResultSummary.FormatValue("Time to TP", 5.37).Should().Be("5.37 s");

    [Fact]
    public void WithBaseWarnings_PutsTheBaseWarningsFirst_WithoutRepeats()
    {
        var result = Result([]) with { Warnings = ["Gear: one", "Shared"] };

        BuilderResultSummary.WithBaseWarnings(result, ["Character stats: no build. Goal values count gear only.", "Shared"])
            .Warnings.Should().Equal("Character stats: no build. Goal values count gear only.", "Shared", "Gear: one");
        BuilderResultSummary.WithBaseWarnings(result, []).Should().BeSameAs(result);
    }

    [Theory]
    [InlineData(14, "16 below cap", GoalLineState.BelowCap)]
    [InlineData(30, "At cap", GoalLineState.AtCap)]
    [InlineData(33, "Over cap, counts as 30", GoalLineState.AtCap)]
    public void Maximize_WithCap_ComparesToTheCap(double raw, string status, GoalLineState state)
    {
        var line = BuilderResultSummary.Goals(Result([Total(new("Cure Potency II", StatGoalKind.Maximize), raw, 30)])).Single();

        line.Target.Should().Be("max · cap 30");
        line.Status.Should().Be(status);
        line.State.Should().Be(state);
    }

    [Fact]
    public void Objectives_WithoutCap_AreMaximizedOrMinimized()
    {
        var lines = BuilderResultSummary.Goals(Result(
        [
            Total(new("MND", StatGoalKind.Maximize, Priority: 3), 210, null),
            Total(new("Enmity", StatGoalKind.Minimize, Priority: 4), -30, null),
        ]));

        lines.Select(l => (l.Target, l.Status, l.State)).Should().Equal(
            ("max", "Maximized", GoalLineState.Objective),
            ("min", "Minimized", GoalLineState.Objective));
        lines[1].Value.Should().Be("-30");
    }

    [Fact]
    public void ChangedSlots_ListsDifferentItemsInSlotOrder_AndSkipsKeptSlots()
    {
        var before = new Dictionary<string, GearItem?>
        {
            ["main"] = Gear("Yagrush"), ["head"] = Gear("Old Hat"), ["body"] = Gear("Same Robe"), ["feet"] = Gear("Old Boots")
        };
        var result = Result([], new Dictionary<string, GearItem?>
        {
            ["main"] = null, ["head"] = Gear("New Hat"), ["body"] = Gear("Same Robe"), ["feet"] = null, ["ring1"] = Gear("New Ring")
        });

        var changes = BuilderResultSummary.ChangedSlots(before, result, ["main"]);

        changes.Should().Equal(
            new BuilderSlotChange("head", "Old Hat", "New Hat"),
            new BuilderSlotChange("ring1", null, "New Ring"),
            new BuilderSlotChange("feet", "Old Boots", null));
    }

    [Fact]
    public void UnchangedSlots_ListsItemsTheRunKept_InSlotOrder_AndSkipsLockedAndEmptySlots()
    {
        var before = new Dictionary<string, GearItem?>
        {
            ["main"] = Gear("Yagrush"), ["head"] = Gear("Old Hat"), ["body"] = Gear("Same Robe"),
            ["ring2"] = Gear("Same Ring"), ["feet"] = null
        };
        var result = Result([], new Dictionary<string, GearItem?>
        {
            ["main"] = Gear("Yagrush"), ["head"] = Gear("New Hat"), ["body"] = Gear("Same Robe"),
            ["ring2"] = Gear("Same Ring"), ["feet"] = null
        });

        var unchanged = BuilderResultSummary.UnchangedSlots(before, result, ["main"]);

        unchanged.Should().Equal(
            new BuilderSlotChange("body", "Same Robe", "Same Robe"),
            new BuilderSlotChange("ring2", "Same Ring", "Same Ring"));
    }

    [Theory]
    [InlineData(true, false, false, "Proven best")]
    [InlineData(false, true, false, "Best found (stopped)")]
    [InlineData(false, false, true, "Best found (stopped)")]
    [InlineData(false, false, false, "Best found")]
    public void Outcome_SaysWhetherTheSetIsProvenBest(bool proven, bool stoppedByUser, bool resultStopped, string expected) =>
        BuilderResultSummary.Outcome(Result([], proven: proven) with { Stopped = resultStopped }, stoppedByUser).Should().Be(expected);

    [Theory]
    [InlineData(false, "Best found")]
    [InlineData(true, "Best found (stopped)")]
    public void Outcome_HillClimb(bool stopped, string expected) =>
        BuilderResultSummary.Outcome(Result([], proven: false) with { Search = BuilderSearch.HillClimb, Stopped = stopped }, false)
            .Should().Be(expected);

    [Theory]
    [InlineData(850, "850 ms")]
    [InlineData(4230, "4.2 s")]
    public void Elapsed_IsMsUnderASecond_ElseSeconds(long ms, string expected) =>
        BuilderResultSummary.Elapsed(ms).Should().Be(expected);

    [Fact]
    public void SuggestedRewardLabel_OnlyInNoCharacterMode()
    {
        var rajas = Gear("Rajas Ring");
        var character = new Character { RewardPicks = { ["dawn"] = "Rajas Ring" }, OdysseyRank = 30, NyameRank = 30 };

        BuilderResultSummary.SuggestedRewardLabel(rajas, GearAvailability.NoCharacter).Should().Be("Suggested reward");
        BuilderResultSummary.SuggestedRewardLabel(rajas, GearAvailability.ForCharacter(character)).Should().BeNull();
    }

    [Fact]
    public void SuggestedRewardLabel_NullForItemsOutsideRewardGroups_NoItemOrNoAvailability()
    {
        BuilderResultSummary.SuggestedRewardLabel(Gear("Ilabrat Ring"), GearAvailability.NoCharacter).Should().BeNull();
        BuilderResultSummary.SuggestedRewardLabel(null, GearAvailability.NoCharacter).Should().BeNull();
        BuilderResultSummary.SuggestedRewardLabel(Gear("Rajas Ring"), null).Should().BeNull();
    }
}
