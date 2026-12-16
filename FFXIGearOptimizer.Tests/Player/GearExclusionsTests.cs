using AwesomeAssertions;
using FFXIGearOptimizer.Core.PlayerConfig;

namespace FFXIGearOptimizer.Tests.Player;

public class GearExclusionsTests
{
    private static readonly IReadOnlySet<GearOwnershipStatus> OwnedOnly = new HashSet<GearOwnershipStatus> { GearOwnershipStatus.Owned };

    private static Character With(params (string Name, GearOwnershipStatus Status)[] items) => new()
    {
        Name = "Test",
        GearOwnership = items.Select(i => new GearPieceOwnership { ItemName = i.Name, Status = i.Status }).ToList()
    };

    private static Character OwnsR0() => With(("Clemency Kote", GearOwnershipStatus.Owned));

    [Fact]
    public void Build_FilterOff_IncludedNull_ExcludedIsIgnored()
    {
        var filter = GearExclusions.Build(OwnsR0(), useInventoryFilter: false, OwnedOnly, ["Moonshade Earring"]);

        filter.Included.Should().BeNull();
        filter.Excluded.Should().BeEquivalentTo("Moonshade Earring");
    }

    [Fact]
    public void Build_FilterOn_IncludedIsMarkedWithChosenStatus()
    {
        var character = With(("Clemency Kote", GearOwnershipStatus.Owned), ("Nyame Helm", GearOwnershipStatus.Wanted));

        var filter = GearExclusions.Build(character, useInventoryFilter: true, OwnedOnly, []);

        filter.Included.Should().BeEquivalentTo("Clemency Kote");
    }

    [Fact]
    public void Build_FilterOn_ExcludedIsOnlyIgnored()
    {
        var filter = GearExclusions.Build(OwnsR0(), useInventoryFilter: true, OwnedOnly, []);

        filter.Excluded.Should().BeNull();
    }

    [Fact]
    public void Build_FilterOn_NoCharacter_IncludedNull()
    {
        var filter = GearExclusions.Build(null, useInventoryFilter: true, OwnedOnly, ["X"]);

        filter.Included.Should().BeNull();
        filter.Excluded.Should().BeEquivalentTo("X");
    }

    [Fact]
    public void Build_FilterOn_NothingMarked_IncludedEmpty()
    {
        var filter = GearExclusions.Build(With(), useInventoryFilter: true, OwnedOnly, []);

        filter.Included.Should().NotBeNull().And.BeEmpty();
    }

    [Fact]
    public void Build_IgnoredAndOwned_StaysExcluded()
    {
        var filter = GearExclusions.Build(OwnsR0(), useInventoryFilter: true, OwnedOnly, ["Clemency Kote"]);

        filter.Excluded.Should().Contain("Clemency Kote");
        filter.Included.Should().Contain("Clemency Kote");
    }

    [Fact]
    public void IgnoredFor_UsesCharacterList_OrSessionSet()
    {
        var character = With();
        character.IgnoredItems.Add("A");
        var state = new OptimizerState();
        state.SessionIgnoredItems.Add("B");

        GearExclusions.IgnoredFor(character, state).Should().BeEquivalentTo("A");
        GearExclusions.IgnoredFor(null, state).Should().BeEquivalentTo("B");
    }
}
