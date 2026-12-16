using AwesomeAssertions;
using FFXIGearOptimizer.Core.GearSets;
using FFXIGearOptimizer.Core.PlayerConfig;

namespace FFXIGearOptimizer.Tests.Player;

public class GearExclusionsTests
{
    private static readonly List<GearSetDefinition> Defs = new()
    {
        new GearSetDefinition
        {
            SetName = "Clemency",
            OneRankOwned = true,
            Pieces = new()
            {
                new GearPieceDefinition { Slot = "hands", Variants = new() { "Clemency Kote", "Clemency Kote (R30)" } }
            }
        }
    };

    private static readonly IReadOnlySet<GearOwnershipStatus> OwnedOnly = new HashSet<GearOwnershipStatus> { GearOwnershipStatus.Owned };

    private static Character OwnsR0() => new()
    {
        Name = "Test",
        GearOwnership = new() { new() { ItemName = "Clemency Kote", Status = GearOwnershipStatus.Owned } }
    };

    [Fact]
    public void Build_IncludesIgnored_WithFilterOff()
    {
        var excluded = GearExclusions.Build(OwnsR0(), useInventoryFilter: false, OwnedOnly, Defs, ["Moonshade Earring"]);

        excluded.Should().BeEquivalentTo("Moonshade Earring");
    }

    [Fact]
    public void Build_IncludesIgnored_WithFilterOn()
    {
        var excluded = GearExclusions.Build(OwnsR0(), useInventoryFilter: true, OwnedOnly, Defs, ["Moonshade Earring"]);

        excluded.Should().BeEquivalentTo("Moonshade Earring", "Clemency Kote (R30)");
    }

    [Fact]
    public void Build_FilterOn_ExcludesTrackedUnowned()
    {
        var excluded = GearExclusions.Build(OwnsR0(), useInventoryFilter: true, OwnedOnly, Defs, []);

        excluded.Should().BeEquivalentTo("Clemency Kote (R30)");
    }

    [Fact]
    public void Build_FilterOn_NoCharacter_OnlyIgnored()
    {
        var excluded = GearExclusions.Build(null, useInventoryFilter: true, OwnedOnly, Defs, ["Moonshade Earring"]);

        excluded.Should().BeEquivalentTo("Moonshade Earring");
    }

    [Fact]
    public void Build_ReturnsNull_WhenNothingExcluded()
    {
        GearExclusions.Build(OwnsR0(), useInventoryFilter: false, OwnedOnly, Defs, []).Should().BeNull();
    }

    [Fact]
    public void IgnoredFor_NoCharacter_UsesSessionSet()
    {
        var state = new OptimizerState();

        GearExclusions.IgnoredFor(null, state).Add("Moonshade Earring");

        state.SessionIgnoredItems.Should().Contain("moonshade earring");
    }

    [Fact]
    public void IgnoredFor_Character_UsesCharacterList_NotSession()
    {
        var state = new OptimizerState();
        state.SessionIgnoredItems.Add("Session Item");
        var a = new Character { Name = "A" };
        var b = new Character { Name = "B" };

        GearExclusions.IgnoredFor(a, state).Add("Clemency Kote (R30)");

        GearExclusions.IgnoredFor(a, state).Should().Equal("Clemency Kote (R30)");
        GearExclusions.IgnoredFor(b, state).Should().BeEmpty();
        state.SessionIgnoredItems.Should().Equal("Session Item");
    }
}
