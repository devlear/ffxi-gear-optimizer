using AwesomeAssertions;
using FFXIGearOptimizer.Core.GearSets;
using FFXIGearOptimizer.Core.PlayerConfig;

namespace FFXIGearOptimizer.Tests.Player;

public class GearFilterNoticeTests
{
    private static readonly IReadOnlySet<GearOwnershipStatus> OwnedOnly = new HashSet<GearOwnershipStatus> { GearOwnershipStatus.Owned };

    private static readonly List<GearSetDefinition> Sets =
    [
        new GearSetDefinition
        {
            SetName = "Nyame",
            Pieces = [new GearPieceDefinition { Slot = "head", Variants = ["Nyame Helm", "Nyame Helm (R20B)"] }]
        }
    ];

    private static Character Staesse(params (string Name, GearOwnershipStatus Status)[] items) => new()
    {
        Name = "Staesse",
        GearOwnership = items.Select(i => new GearPieceOwnership { ItemName = i.Name, Status = i.Status }).ToList()
    };

    [Fact]
    public void NothingMarked_NoOwnership_ReturnsCopy()
    {
        GearFilterNotice.NothingMarked(Staesse(), OwnedOnly).Should().Be(
            "No gear is marked Owned for Staesse. Mark items on the Gear tab, or turn off Limit gear to character's inventory.");
    }

    [Fact]
    public void NothingMarked_TwoStatuses_JoinsWithOr()
    {
        var statuses = new HashSet<GearOwnershipStatus> { GearOwnershipStatus.WorkingOn, GearOwnershipStatus.Owned };

        GearFilterNotice.NothingMarked(Staesse(), statuses).Should().StartWith("No gear is marked Owned or Working On for Staesse.");
    }

    [Fact]
    public void NothingMarked_WantedOnlyMarked_OwnedChosen_ReturnsCopy()
    {
        GearFilterNotice.NothingMarked(Staesse(("Nyame Helm", GearOwnershipStatus.Wanted)), OwnedOnly).Should().NotBeNull();
    }

    [Fact]
    public void NothingMarked_SomethingMarked_Null()
    {
        GearFilterNotice.NothingMarked(Staesse(("Moonshade Earring", GearOwnershipStatus.Owned)), OwnedOnly).Should().BeNull();
    }

    [Fact]
    public void OnlySetPieces_AllMarkedAreSetVariants_ReturnsCopy()
    {
        GearFilterNotice.OnlySetPieces(Staesse(("Nyame Helm (R20B)", GearOwnershipStatus.Owned)), OwnedOnly, Sets).Should().Be(
            "Only set pieces are marked for Staesse. The inventory filter now covers every slot, so mark your other gear on the Gear tab.");
    }

    [Fact]
    public void OnlySetPieces_NonSetItemMarked_Null()
    {
        var character = Staesse(("Nyame Helm", GearOwnershipStatus.Owned), ("Moonshade Earring", GearOwnershipStatus.Owned));

        GearFilterNotice.OnlySetPieces(character, OwnedOnly, Sets).Should().BeNull();
    }

    [Fact]
    public void OnlySetPieces_NothingMarked_Null()
    {
        GearFilterNotice.OnlySetPieces(Staesse(), OwnedOnly, Sets).Should().BeNull();
    }
}
