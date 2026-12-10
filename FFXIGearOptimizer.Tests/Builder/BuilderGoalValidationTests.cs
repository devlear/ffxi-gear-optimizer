using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Spells;

namespace FFXIGearOptimizer.Tests.Builder;

public class BuilderGoalValidationTests
{
    [Fact]
    public void NoGoals_AsksForAGoal()
    {
        BuilderGoalValidation.Check([], hasSpell: false)
            .Should().Be("Turn on at least one stat goal (or apply a preset) before building.");
    }

    [Fact]
    public void SpellGoal_WithoutSpell_BlocksTheRun_EvenWithOtherGoals()
    {
        BuilderGoalValidation.Check(["MND", SpellTiming.RecastGoal], hasSpell: false)
            .Should().Be("Recast needs a spell selected in the Command Center.");
    }

    [Fact]
    public void BothSpellGoals_WithoutSpell_AreNamedTogether()
    {
        BuilderGoalValidation.Check([SpellTiming.CastTimeGoal, "Fast Cast", SpellTiming.RecastGoal], hasSpell: false)
            .Should().Be("Cast Time and Recast need a spell selected in the Command Center.");
    }

    [Fact]
    public void SpellGoals_WithASpell_AndPlainGoals_Pass()
    {
        BuilderGoalValidation.Check([SpellTiming.CastTimeGoal, SpellTiming.RecastGoal, "MND"], hasSpell: true).Should().BeNull();
        BuilderGoalValidation.Check(["MND", "Physical Reduction"], hasSpell: false).Should().BeNull();
    }
}
