using AwesomeAssertions;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.WeaponSkills.Services;
using FFXIGearOptimizer.Tests.EngineAdapter;
using FFXIGearOptimizer.UI.Shared.Services;

namespace FFXIGearOptimizer.Tests.UI;

[Trait("Category", "Data")]
public class RunPicksLogicTests
{
    private static readonly WeaponSkillAccess Access = new(TestEngine.Host);

    private static GearItem Weapon(string name, string skill) => new() { Name = name, Name2 = name, SkillType = skill };

    [Fact]
    public void AvailableWeaponSkills_EmptyMainOnMnk_AddsHandToHand()
    {
        var list = RunPicksLogic.AvailableWeaponSkills(Access, null, null, "mnk");

        list.Should().Contain("Victory Smite");
    }

    [Fact]
    public void AvailableWeaponSkills_EmptyMainOnWar_AddsNone()
    {
        var list = RunPicksLogic.AvailableWeaponSkills(Access, null, null, "war");

        list.Should().BeEmpty();
    }

    [Fact]
    public void AvailableWeaponSkills_MainAndRanged_AreMergedDistinct()
    {
        var list = RunPicksLogic.AvailableWeaponSkills(Access, Weapon("Naegling", "Sword"), Weapon("Fomalhaut", "Marksmanship"), "war");

        list.Should().Contain(["Savage Blade", "Last Stand"]);
        list.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void KeepIfAvailable_Present_KeepsIt()
    {
        RunPicksLogic.KeepIfAvailable("savage blade", ["Savage Blade"]).Should().Be("savage blade");
    }

    [Fact]
    public void KeepIfAvailable_Missing_ReturnsNull()
    {
        RunPicksLogic.KeepIfAvailable("Savage Blade", ["Requiescat"]).Should().BeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void KeepIfAvailable_Blank_ReturnsNull(string? picked)
    {
        RunPicksLogic.KeepIfAvailable(picked, ["Savage Blade"]).Should().BeNull();
    }
}
