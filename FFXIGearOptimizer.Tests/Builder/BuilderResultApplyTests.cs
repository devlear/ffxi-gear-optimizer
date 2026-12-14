using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Tests.Builder;

/// <summary>The Builder panel replaces the user's equipped gear only with a proven-optimal or finished Hill Climb, non-empty set.</summary>
public class BuilderResultApplyTests
{
    private static readonly GearItem Hat = new() { Name = "Hat", Type = "Head" };
    private static readonly GearItem Club = new() { Name = "Club", SkillType = "Club" };

    private static BuilderResult Result(bool provenOptimal, Dictionary<string, GearItem?> set) =>
        new(set, [], true, provenOptimal, [], new Dictionary<string, List<string>>(),
            new BuilderStats(0, 0, new Dictionary<string, int>(), new Dictionary<string, int>(), 0));

    private static readonly Dictionary<string, GearItem?> NoLocks = new();

    [Fact]
    public void ProvenOptimalNonEmptySet_IsAutoApplied()
    {
        BuilderResultApply.ShouldAutoApply(Result(true, new() { ["head"] = Hat, ["body"] = null }), NoLocks)
            .Should().BeTrue();
    }

    [Fact]
    public void NotProvenOptimal_IsNotAutoApplied()
    {
        BuilderResultApply.ShouldAutoApply(Result(false, new() { ["head"] = Hat }), NoLocks).Should().BeFalse();
    }

    [Fact]
    public void FinishedHillClimb_IsAutoApplied()
    {
        var result = Result(false, new() { ["head"] = Hat }) with { Search = BuilderSearch.HillClimb };

        BuilderResultApply.ShouldAutoApply(result, NoLocks).Should().BeTrue();
    }

    [Fact]
    public void StoppedHillClimb_IsNotAutoApplied()
    {
        var result = Result(false, new() { ["head"] = Hat }) with { Search = BuilderSearch.HillClimb, Stopped = true };

        BuilderResultApply.ShouldAutoApply(result, NoLocks).Should().BeFalse();
    }

    [Fact]
    public void HillClimbWhoseOnlyItemsAreLocked_IsNotAutoApplied()
    {
        var locked = new Dictionary<string, GearItem?> { ["main"] = Club };
        var result = Result(false, new() { ["main"] = Club, ["head"] = null }) with { Search = BuilderSearch.HillClimb };

        BuilderResultApply.ShouldAutoApply(result, locked).Should().BeFalse();
    }

    [Fact]
    public void AllEmptySet_IsNotAutoApplied()
    {
        BuilderResultApply.ShouldAutoApply(Result(true, new() { ["head"] = null, ["body"] = null }), NoLocks)
            .Should().BeFalse();
    }

    [Fact]
    public void SetWhoseOnlyItemsAreLocked_CountsAsEmpty()
    {
        // "Ignore Main/Sub" sends the equipped weapon as locked; the rest of the set is empty.
        var locked = new Dictionary<string, GearItem?> { ["main"] = Club, ["sub"] = null };
        BuilderResultApply.ShouldAutoApply(Result(true, new() { ["main"] = Club, ["sub"] = null, ["head"] = null }), locked)
            .Should().BeFalse();
    }
}
