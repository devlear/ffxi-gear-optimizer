using AwesomeAssertions;
using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.UI.Shared.Services;

namespace FFXIGearOptimizer.Tests.UI;

public class MeritLimitsTests
{
    private static readonly MeritDef A = new("a", "A", 5);
    private static readonly MeritDef B = new("b", "B", 5);
    private static readonly MeritDef C = new("c", "C", 5);
    private static readonly IReadOnlyList<MeritDef> Group = [A, B, C];

    [Theory]
    [InlineData("Other", 10)]
    [InlineData("Weapon Skills", 25)]
    [InlineData("HP/MP", null)]
    [InlineData("Attributes", null)]
    public void GeneralCap_OtherAndWeaponSkills(string category, int? expected) =>
        MeritLimits.GeneralCap(category).Should().Be(expected);

    [Theory]
    [InlineData("HP/MP", true)]
    [InlineData("Attributes", true)]
    [InlineData("Combat Skills", true)]
    [InlineData("Magic Skills", true)]
    [InlineData("Other", false)]
    [InlineData("Weapon Skills", false)]
    public void HasMaxAll_FourGroups(string category, bool expected) =>
        MeritLimits.HasMaxAll(category).Should().Be(expected);

    [Fact]
    public void Set_RaiseStopsAtTheGroupCap()
    {
        var stored = new Dictionary<string, int> { ["a"] = 5, ["b"] = 3 };

        MeritLimits.Set(stored, Group, C, 10, 5).Should().BeTrue();

        stored["c"].Should().Be(2);
        MeritLimits.Used(stored, Group).Should().Be(10);
        MeritLimits.Limit(stored, Group, C, 10).Should().Be(2);
    }

    [Fact]
    public void Set_FullGroupRefusesRaise()
    {
        var stored = new Dictionary<string, int> { ["a"] = 5, ["b"] = 5 };

        MeritLimits.Set(stored, Group, C, 10, 1).Should().BeFalse();

        stored.Should().NotContainKey("c");
    }

    [Fact]
    public void Set_NoCapUsesTheMeritsOwnMax()
    {
        var stored = new Dictionary<string, int>();

        MeritLimits.Set(stored, Group, A, null, 99);

        stored["a"].Should().Be(5);
    }

    [Fact]
    public void Set_OverCapDataCanStillBeLowered()
    {
        var stored = new Dictionary<string, int> { ["a"] = 5, ["b"] = 5, ["c"] = 5 };

        MeritLimits.Set(stored, Group, C, 10, 4).Should().BeTrue();
        stored["c"].Should().Be(4);
        MeritLimits.Set(stored, Group, C, 10, 5).Should().BeFalse();
        stored["c"].Should().Be(4);
    }

    [Fact]
    public void Set_ZeroRemovesTheEntry()
    {
        var stored = new Dictionary<string, int> { ["a"] = 3 };

        MeritLimits.Set(stored, Group, A, 10, 0);

        stored.Should().NotContainKey("a");
    }

    [Fact]
    public void MaxAll_FillsEveryMeritWithoutCap()
    {
        var stored = new Dictionary<string, int> { ["b"] = 2 };

        MeritLimits.MaxAll(stored, Group, null).Should().BeTrue();

        stored.Should().BeEquivalentTo(new Dictionary<string, int> { ["a"] = 5, ["b"] = 5, ["c"] = 5 });
    }

    [Fact]
    public void JobCategory_SplitsWarriorIntoCategoryOneAndTwo()
    {
        var war = MeritCatalog.ForJob("WAR");

        MeritLimits.JobCategory(war, 1).Select(m => m.Name).Should().Contain("Berserk Recast").And.HaveCount(5);
        MeritLimits.JobCategory(war, 2).Select(m => m.Name).Should().Contain("Tomahawk").And.HaveCount(4);
    }
}
