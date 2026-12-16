using AwesomeAssertions;
using FFXIGearOptimizer.Core.Inventory;

namespace FFXIGearOptimizer.Tests.Inventory;

public class InvDumpFileTests
{
    private const string Header = "container_id,container_name,slot,item_id,item_name,item_name_log,count,status,rank,augments,extdata";

    [Fact]
    public void Parse_QuotedAugmentsWithCommasAndQuotes()
    {
        var csv = string.Join("\r\n",
            Header,
            "4,locker,14,26261,Rosmerta's Cape,Rosmerta's cape,1,0,,STR+20;Accuracy+20 Attack+20;Weapon skill damage +10%,0203",
            "1,safe,7,27008,Lanun Gants,lanun gants,1,0,,\"Enhances \"\"Fold\"\" effect\",0243",
            "4,locker,9,26261,Rosmerta's Cape,Rosmerta's cape,1,0,,\"INT+20, Mag. Acc+20\",0203",
            "");

        var rows = InvDumpFile.Parse(csv);

        rows.Should().HaveCount(3);
        rows[0].ItemName.Should().Be("Rosmerta's Cape");
        rows[1].ItemName.Should().Be("Lanun Gants");
        rows[1].ItemNameLog.Should().Be("lanun gants");
        rows[1].Augments.Should().Be("Enhances \"Fold\" effect");
        rows[2].Augments.Should().Be("INT+20, Mag. Acc+20");
    }

    [Fact]
    public void Parse_Rank()
    {
        var csv = Header + "\n" +
                  "8,wardrobe,75,23771,Sakpata's Gauntlets,Sakpata's gauntlets,1,0,23,Path: A,0383\n" +
                  "0,inventory,4,4098,Wind Crystal,wind crystal,12,0,,,0000\n";

        var rows = InvDumpFile.Parse(csv);

        rows[0].Rank.Should().Be(23);
        rows[0].Augments.Should().Be("Path: A");
        rows[1].Rank.Should().BeNull();
    }

    [Fact]
    public void Parse_MissingItemNameColumn_Throws()
    {
        var act = () => InvDumpFile.Parse("job,jp_spent\nWAR,2100\n");

        act.Should().Throw<FormatException>();
    }

    [Theory]
    [InlineData("inventory_full_Staesse_20261215_230752.csv", "Staesse")]
    [InlineData("INVENTORY_FULL_Staesse_20261215_230752.CSV", "Staesse")]
    [InlineData("jobgifts_Staesse_20261215_230752.csv", null)]
    [InlineData("mystuff.csv", null)]
    public void CharacterFromFileName(string fileName, string? expected)
    {
        InvDumpFile.CharacterFromFileName(fileName).Should().Be(expected);
    }

    [Fact]
    public void IsEquipOnly_InventoryAndWardrobesOnly()
    {
        var equip = InvDumpFile.Parse(Header + "\n" +
            "0,inventory,1,1,Wind Crystal,wind crystal,1,0,,,00\n" +
            "8,wardrobe,7,2,Crocea Mors,Crocea Mors,1,0,25,Path: C,00\n" +
            "16,wardrobe8,1,3,Odnowa Earring +1,odnowa earring +1,1,0,15,Path: A,00\n");
        var full = InvDumpFile.Parse(Header + "\n" +
            "0,inventory,1,1,Wind Crystal,wind crystal,1,0,,,00\n" +
            "1,safe,7,27008,Lanun Gants,lanun gants,1,0,,,00\n");

        equip[1].Container.Should().Be("wardrobe");
        InvDumpFile.IsEquipOnly(equip).Should().BeTrue();
        InvDumpFile.IsEquipOnly(full).Should().BeFalse();
    }
}
