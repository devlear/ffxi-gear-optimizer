using AwesomeAssertions;
using FFXIGearOptimizer.Core.Missions;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;

namespace FFXIGearOptimizer.Tests.Missions;

public class GearAvailabilityTests
{
    private static GearItem Item(string name) => new() { Name = name };

    private static GearAvailability With(Dictionary<string, string>? picks = null, int? odyssey = 30, int? nyame = 30) =>
        new(picks ?? new Dictionary<string, string>(), odyssey, nyame, SuggestRewards: false);

    [Fact]
    public void UnpickedGroup_DropsAllItems()
    {
        var availability = With();

        foreach (var name in new[] { "Rajas Ring", "Sattva Ring", "Tamas Ring", "Rajas Ring (Augmented)" })
            availability.Allows(Item(name)).Should().BeFalse(name);
        availability.Allows(Item("Moonlight Ring")).Should().BeTrue("an item in no group is not filtered");
    }

    [Fact]
    public void PickedGroup_KeepsOnlyPick_AndItsVariants()
    {
        var availability = With(new Dictionary<string, string> { ["dawn"] = "Rajas Ring" });

        availability.Allows(Item("Rajas Ring")).Should().BeTrue();
        availability.Allows(Item("rajas ring")).Should().BeTrue("names match case-insensitively");
        availability.Allows(Item("Rajas Ring (Augmented)")).Should().BeTrue("a variant shares the pick's base name");
        availability.Allows(Item("Sattva Ring")).Should().BeFalse();
        availability.Allows(Item("Tamas Ring")).Should().BeFalse();
        // A pick in one group says nothing about another group.
        availability.Allows(Item("Ethereal Earring")).Should().BeFalse();
    }

    [Fact]
    public void PickedGroup_PlusOneIsItsOwnItem()
    {
        var availability = With(new Dictionary<string, string> { ["adoulin-neck"] = "Adoulin's Refuge +1" });

        availability.Allows(Item("Adoulin's Refuge +1")).Should().BeTrue();
        availability.Allows(Item("Adoulin's Refuge")).Should().BeFalse("the +1 and the base item are separate rewards of the group");
    }

    [Fact]
    public void OdysseyCapR25_DropsR30_KeepsR25AndR0()
    {
        var availability = With(odyssey: 25);

        availability.Allows(Item("Gleti's Crown R30")).Should().BeFalse();
        availability.Allows(Item("Gleti's Crown R25")).Should().BeTrue();
        availability.Allows(Item("Gleti's Crown R15")).Should().BeTrue();
        availability.Allows(Item("Acrontica R0")).Should().BeTrue();
        availability.Allows(Item("Tsuru")).Should().BeTrue("no rank suffix is rank 0");
        availability.Allows(Item("Moonlight Ring")).Should().BeTrue();
    }

    [Fact]
    public void OdysseyNone_DropsAllOdyssey()
    {
        var availability = With(odyssey: null, nyame: null);

        foreach (var name in new[] { "Gleti's Crown R30", "Gleti's Crown R15", "Acrontica R0", "Tsuru", "Nyame Mail R15A", "Nyame Mail" })
            availability.Allows(Item(name)).Should().BeFalse(name);
        availability.Allows(Item("Moonlight Ring")).Should().BeTrue();
    }

    [Fact]
    public void NyameFollowsItsOwnCap()
    {
        var availability = With(odyssey: 30, nyame: 25);

        availability.Allows(Item("Nyame Mail R30A")).Should().BeFalse();
        availability.Allows(Item("Nyame Mail R25B")).Should().BeTrue();
        availability.Allows(Item("Gleti's Crown R30")).Should().BeTrue();

        var nyameOnly = With(odyssey: null, nyame: 30);
        nyameOnly.Allows(Item("Nyame Mail R30A")).Should().BeTrue();
        nyameOnly.Allows(Item("Gleti's Crown R15")).Should().BeFalse();
    }

    [Fact]
    public void NoCharacter_AllowsEverything()
    {
        var availability = GearAvailability.NoCharacter;

        availability.SuggestRewards.Should().BeTrue();
        availability.OdysseyRank.Should().Be(30);
        availability.NyameRank.Should().Be(30);
        availability.RewardPicks.Should().BeEmpty();
        foreach (var name in new[] { "Rajas Ring", "Sattva Ring", "Adoulin's Refuge +1", "Gleti's Crown R30", "Nyame Mail R30A", "Acrontica R0", "Moonlight Ring" })
            availability.Allows(Item(name)).Should().BeTrue(name);
    }

    [Fact]
    public void ForCharacter_UsesPicksAndCaps_WithoutSuggesting()
    {
        var character = new Character
        {
            RewardPicks = new() { ["dawn"] = "Sattva Ring" },
            OdysseyRank = 20,
            NyameRank = null,
        };

        var availability = GearAvailability.ForCharacter(character);
        character.RewardPicks["dawn"] = "Rajas Ring"; // a later edit does not change a snapshot already taken

        availability.SuggestRewards.Should().BeFalse();
        availability.OdysseyRank.Should().Be(20);
        availability.NyameRank.Should().BeNull();
        availability.Allows(Item("Sattva Ring")).Should().BeTrue();
        availability.Allows(Item("Rajas Ring")).Should().BeFalse();
        availability.Allows(Item("Gleti's Crown R25")).Should().BeFalse();
        availability.Allows(Item("Gleti's Crown R20")).Should().BeTrue();
        availability.Allows(Item("Nyame Mail R15A")).Should().BeFalse();
    }
}
