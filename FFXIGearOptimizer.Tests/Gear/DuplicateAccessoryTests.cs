using AwesomeAssertions;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;
using Xunit;

namespace FFXIGearOptimizer.Tests.Gear;

[Collection("PlayerState")]
public class DuplicateAccessoryTests
{
    private static GearItem Ring(string name2, bool rare = false) =>
        new() { Name = "Chirich Ring +1", Name2 = name2, Type = "Ring", Rare = rare };

    [Fact]
    public void TwoCopiesOfANonRareRing_CanBeWornTogether()
    {
        GearCompatibility.AreExclusive(Ring("Chirich Ring +1 A"), Ring("Chirich Ring +1 B")).Should().BeFalse();
    }

    [Fact]
    public void TheSameCopy_CannotBeWornTwice()
    {
        GearCompatibility.AreExclusive(Ring("Chirich Ring +1 A"), Ring("Chirich Ring +1 A")).Should().BeTrue();
    }

    [Fact]
    public void ARareRing_CannotBeWornTwice_EvenAsTwoEntries()
    {
        GearCompatibility.AreExclusive(Ring("Chirich Ring +1 A", rare: true), Ring("Chirich Ring +1 B")).Should().BeTrue();
    }

    [Fact]
    public void TwoCopiesOfANonRareEarring_CanBeWornTogether()
    {
        var a = new GearItem { Name = "Odnowa Earring +1", Name2 = "Odnowa Earring +1 A", Type = "Earring" };
        var b = a with { Name2 = "Odnowa Earring +1 B" };
        GearCompatibility.AreExclusive(a, b).Should().BeFalse();
    }

    [Fact]
    public void TwoCopiesOfANonRareRing_AreNotARareConflict()
    {
        var state = new PlayerState(TestStaticData.JobData());
        state.Equipment["ring1"].EquippedItem = Ring("Chirich Ring +1 A");
        state.Equipment["ring2"].EquippedItem = Ring("Chirich Ring +1 B");
        state.ValidationErrors.Should().NotContain(e => e.Contains("Rare item conflict"));
    }

    [Fact]
    public void TheSameRareRingInBothSlots_IsARareConflict()
    {
        var state = new PlayerState(TestStaticData.JobData());
        state.Equipment["ring1"].EquippedItem = Ring("Chirich Ring +1 A", rare: true);
        state.Equipment["ring2"].EquippedItem = Ring("Chirich Ring +1 B", rare: true);
        state.ValidationErrors.Should().Contain(e => e.Contains("Rare item conflict"));
    }
}
