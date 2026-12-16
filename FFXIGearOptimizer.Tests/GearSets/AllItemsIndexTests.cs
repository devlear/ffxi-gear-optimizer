using AwesomeAssertions;
using FFXIGearOptimizer.Core.GearSets;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;

namespace FFXIGearOptimizer.Tests.GearSets;

public class AllItemsIndexTests
{
    private static (string, GearItem) I(string slot, string name, int icon = 0) => (slot, new GearItem { Name = name, IconId = icon });

    private static IReadOnlyList<AllItemsRow> Rows() => AllItemsIndex.Build(
    [
        I("Head", "Nyame Helm (R30A)"), I("Head", "Nyame Helm", 25), I("Head", "Nyame Helm (R20B)"),
        I("Back", "Cichol's Mantle (WS STR)", 7), I("Back", "Cichol's Mantle (TP)"),
        I("Ear", "Moonshade Earring", 3),
    ]);

    private static readonly IReadOnlySet<string> AllSlots = new HashSet<string>();

    private static GearOwnershipStatus? None(string _) => null;

    [Fact]
    public void Build_GroupsVariantsUnderBaseName()
    {
        var nyame = Rows().Single(r => r.BaseName == "Nyame Helm");

        nyame.Variants.Should().Equal("Nyame Helm", "Nyame Helm (R20B)", "Nyame Helm (R30A)");
        nyame.IconId.Should().Be(25);
        nyame.Slot.Should().Be("Head");
    }

    [Fact]
    public void Build_VariantOnlyItem_RowNamedByBase()
    {
        var mantle = Rows().Single(r => r.BaseName == "Cichol's Mantle");

        mantle.Variants.Should().Equal("Cichol's Mantle (TP)", "Cichol's Mantle (WS STR)");
        mantle.IconId.Should().Be(7);
    }

    [Fact]
    public void Build_GroupsRankSuffixUnderExistingBase()
    {
        var rows = AllItemsIndex.Build(
        [
            I("Head", "Nyame Helm R20B"), I("Head", "Nyame Helm", 25), I("Head", "Nyame Helm R15A"),
            I("Body", "Sakpata's Breastplate R20"), I("Body", "Sakpata's Breastplate"),
            I("Ranged", "Orphan R15"),
        ]);

        rows.Select(r => r.BaseName).Should().Equal("Nyame Helm", "Orphan R15", "Sakpata's Breastplate");
        rows[0].Variants.Should().Equal("Nyame Helm", "Nyame Helm R15A", "Nyame Helm R20B");
        AllItemsIndex.VariantLabel("Nyame Helm", "Nyame Helm R20B").Should().Be("R20B");
    }

    [Fact]
    public void Build_RowsOrderedByBaseName()
    {
        Rows().Select(r => r.BaseName).Should().Equal("Cichol's Mantle", "Moonshade Earring", "Nyame Helm");
    }

    [Fact]
    public void Filter_SearchMatchesVariantName()
    {
        AllItemsIndex.Filter(Rows(), "r20b", AllSlots, StatusFilter.All, None).Select(r => r.BaseName).Should().Equal("Nyame Helm");
    }

    [Fact]
    public void Filter_SearchMatchesBaseName_CaseInsensitive()
    {
        AllItemsIndex.Filter(Rows(), "NYAME", AllSlots, StatusFilter.All, None).Should().ContainSingle();
    }

    [Fact]
    public void Filter_SlotChips()
    {
        AllItemsIndex.Filter(Rows(), null, new HashSet<string> { "Back" }, StatusFilter.All, None)
            .Select(r => r.BaseName).Should().Equal("Cichol's Mantle");
        AllItemsIndex.Filter(Rows(), null, AllSlots, StatusFilter.All, None).Should().HaveCount(3);
    }

    [Fact]
    public void Filter_StatusOwned_AnyVariantOwned()
    {
        GearOwnershipStatus? Status(string n) => n == "Nyame Helm (R20B)" ? GearOwnershipStatus.Owned : null;

        AllItemsIndex.Filter(Rows(), null, AllSlots, StatusFilter.Owned, Status).Select(r => r.BaseName).Should().Equal("Nyame Helm");
    }

    [Fact]
    public void Filter_StatusUntracked_NoVariantTracked()
    {
        GearOwnershipStatus? Status(string n) => n == "Cichol's Mantle (TP)" ? GearOwnershipStatus.Wanted : null;

        AllItemsIndex.Filter(Rows(), null, AllSlots, StatusFilter.Untracked, Status).Select(r => r.BaseName)
            .Should().Equal("Moonshade Earring", "Nyame Helm");
    }

    [Fact]
    public void VariantLabel_IsSuffix_OrFullNameForBase()
    {
        AllItemsIndex.VariantLabel("Nyame Helm", "Nyame Helm (R20B)").Should().Be("R20B");
        AllItemsIndex.VariantLabel("Nyame Helm", "Nyame Helm").Should().Be("Nyame Helm");
    }
}
