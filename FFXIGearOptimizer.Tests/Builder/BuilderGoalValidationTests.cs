using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Spells;
using FFXIGearOptimizer.Core.Spells.Models;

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

    [Fact]
    public void WsDamage_NeedsWeaponSkillAndTarget() =>
        BuilderGoalValidation.Check(["WS Damage"], hasSpell: true, hasWeaponSkill: false, hasTarget: true)
            .Should().Be("WS Damage needs a weapon skill and a target selected in the Command Center.");

    [Fact]
    public void SpellDamage_NeedsTarget() =>
        BuilderGoalValidation.Check(["Spell Damage"], hasSpell: true, hasWeaponSkill: true, hasTarget: false)
            .Should().Be("Spell Damage needs a spell and a target selected in the Command Center.");

    [Fact]
    public void TwoEngineGoals_AreRejected() =>
        BuilderGoalValidation.Check(["WS Damage", "Spell Damage"], true, true, true)
            .Should().Be("Only one of WS Damage, Spell Damage and Time to TP can be a goal in one run.");

    [Fact]
    public void TwoEngineGoals_TimeToTpAndSpellDamage_IsRejected() =>
        BuilderGoalValidation.Check(["Time to TP", "Spell Damage"], true, true, true)
            .Should().Be("Only one of WS Damage, Spell Damage and Time to TP can be a goal in one run.");

    [Fact]
    public void TimeToTp_WithoutATarget_IsRejected() =>
        BuilderGoalValidation.Check(["Time to TP"], hasSpell: true, hasWeaponSkill: true, hasTarget: false)
            .Should().Be("Time to TP needs a target selected in the Command Center.");

    [Fact]
    public void TimeToTp_WithATarget_NeedsNoWeaponSkillOrSpell() =>
        BuilderGoalValidation.Check(["Time to TP"], hasSpell: false, hasWeaponSkill: false, hasTarget: true).Should().BeNull();

    [Fact]
    public void EngineGoal_WithItsInputs_Passes() =>
        BuilderGoalValidation.Check(["WS Damage"], hasSpell: false, hasWeaponSkill: true, hasTarget: true).Should().BeNull();

    [Fact]
    public void SpellDamage_WithASpellThatDealsNoDamage_IsRejectedAsNoSpell() =>
        BuilderGoalValidation.Check(["Spell Damage"], hasSpell: true, hasWeaponSkill: true, hasTarget: true, spellDealsDamage: false)
            .Should().Be("Spell Damage needs a spell and a target selected in the Command Center.");

    [Fact]
    public void SpellGoals_WithASpellThatDealsNoDamage_StillPass() =>
        BuilderGoalValidation.Check([SpellTiming.CastTimeGoal], hasSpell: true, spellDealsDamage: false).Should().BeNull();

    [Fact]
    public void DealsDamage_OnlyForSpellsTheEngineCasts()
    {
        BuilderGoalValidation.DealsDamage(new Spell { Name = "Fire", Type = SpellType.ElementalMagic }).Should().BeTrue();
        BuilderGoalValidation.DealsDamage(new Spell { Name = "Cure", Type = SpellType.Other }).Should().BeFalse();
        BuilderGoalValidation.DealsDamage(null).Should().BeFalse();
    }
}
