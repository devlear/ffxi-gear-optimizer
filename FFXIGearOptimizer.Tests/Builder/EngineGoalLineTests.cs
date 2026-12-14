using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Engine;

namespace FFXIGearOptimizer.Tests.Builder;

public class EngineGoalLineTests
{
    [Fact]
    public void Describe_WsDamage() =>
        EngineGoalLine.Describe([EngineStatNames.WsDamage], "Savage Blade", 1000, null, false, "Apex Bat")
            .Should().Be("Engine goal: WS Damage (uses Weapon skill: Savage Blade, TP 1000, Target: Apex Bat)");

    [Fact]
    public void Describe_SpellDamage_Burst() =>
        EngineGoalLine.Describe([EngineStatNames.SpellDamage], null, 1000, "Fire VI", true, "Apex Bat")
            .Should().Be("Engine goal: Spell Damage (uses Spell: Fire VI, Magic Burst, Target: Apex Bat)");

    [Fact]
    public void Describe_SpellDamage_NoBurst() =>
        EngineGoalLine.Describe([EngineStatNames.SpellDamage], null, 1000, "Fire VI", false, "Apex Bat")
            .Should().Be("Engine goal: Spell Damage (uses Spell: Fire VI, Target: Apex Bat)");

    [Fact]
    public void Describe_TimeToTp() =>
        EngineGoalLine.Describe([EngineStatNames.TimeToTp], null, 2000, null, false, "Apex Bat")
            .Should().Be("Engine goal: Time to TP (uses TP 2000, Target: Apex Bat)");

    [Fact]
    public void Describe_NoTarget_SaysNone() =>
        EngineGoalLine.Describe([EngineStatNames.WsDamage], "Savage Blade", 1000, null, false, null)
            .Should().Be("Engine goal: WS Damage (uses Weapon skill: Savage Blade, TP 1000, Target: none)");

    [Fact]
    public void Describe_NoWeaponSkill_SaysNone() =>
        EngineGoalLine.Describe([EngineStatNames.WsDamage], null, 1000, null, false, "Apex Bat")
            .Should().Contain("Weapon skill: none");

    [Fact]
    public void Describe_StatGoalsOnly_ReturnsNull() =>
        EngineGoalLine.Describe(["HP", "MND"], "Savage Blade", 1000, "Fire VI", true, "Apex Bat").Should().BeNull();

    [Fact]
    public void Describe_MixedGoals_UsesTheEngineGoal() =>
        EngineGoalLine.Describe(["HP", EngineStatNames.TimeToTp], null, 2000, null, false, "Apex Bat")
            .Should().StartWith("Engine goal: Time to TP");
}
