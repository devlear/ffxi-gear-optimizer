using AwesomeAssertions;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Tests.Gear;

public class GearAllowListTests
{
    private static GearItem Head(string name) => new() { Name = name, Type = "Head", Jobs = ["All"] };

    private static readonly GearItem[] Heads = [Head("Nyame Helm"), Head("Nyame Helm (R20B)"), Head("Sakpata's Helm")];

    [Fact]
    public void For_Included_KeepsOnlyIncludedNames()
    {
        var result = GearCandidates.For(Heads, "head", "WAR", null, null, GearCandidates.Included(["nyame helm (r20b)"]));

        result.Select(i => i.Name).Should().Equal("Nyame Helm (R20B)");
    }

    [Fact]
    public void For_IncludedNull_KeepsAll()
    {
        GearCandidates.For(Heads, "head", "WAR", null, null, GearCandidates.Included(null)).Should().HaveCount(3);
    }

    [Fact]
    public void Included_EmptyList_AllowsNothing()
    {
        GearCandidates.For(Heads, "head", "WAR", null, null, GearCandidates.Included([])).Should().BeEmpty();
    }

    [Fact]
    public void For_ExcludedWinsOverIncluded()
    {
        var result = GearCandidates.For(Heads, "head", "WAR", GearCandidates.Excluded(["Sakpata's Helm"]), null,
            GearCandidates.Included(["Sakpata's Helm"]));

        result.Should().BeEmpty();
    }

    [Fact]
    public void EmptySlots_NamesSlotsTheFilterEmptied_InOrder()
    {
        var before = new Dictionary<string, int> { ["ammo"] = 4, ["ranged"] = 2, ["head"] = 3, ["ear1"] = 5, ["ear2"] = 5, ["neck"] = 0 };
        var after = new Dictionary<string, int> { ["ammo"] = 0, ["ranged"] = 0, ["head"] = 3, ["ear1"] = 0, ["ear2"] = 0, ["neck"] = 0 };

        GearFilterWarnings.EmptySlots(before, after).Should().Be("No marked items for: Ammo, Ranged, Ear");
    }

    [Fact]
    public void EmptySlots_NoneEmptied_Null()
    {
        var counts = new Dictionary<string, int> { ["head"] = 3 };

        GearFilterWarnings.EmptySlots(counts, counts).Should().BeNull();
    }
}
