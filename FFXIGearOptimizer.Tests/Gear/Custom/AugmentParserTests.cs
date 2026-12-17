using AwesomeAssertions;
using FFXIGearOptimizer.Core.Gear.Custom;

namespace FFXIGearOptimizer.Tests.Gear.Custom;

public class AugmentParserTests
{
    public static TheoryData<string, Dictionary<string, double>> Cases => new()
    {
        { "STR+20;Accuracy+20 Attack+20;Weapon skill damage +10%",
            new() { ["STR"] = 20, ["Accuracy"] = 20, ["Attack"] = 20, ["Weapon Skill Damage"] = 10 } },
        { "INT+20;Mag. Acc+20 /Mag. Dmg.+20;INT+10;\"Mag.Atk.Bns.\"+10",
            new() { ["INT"] = 30, ["Magic Accuracy"] = 20, ["Magic Damage"] = 20, ["Magic Attack"] = 10 } },
        { "DEX+20;Accuracy+20 Attack+20;\"Dbl.Atk.\"+10;Damage taken-5%",
            new() { ["DEX"] = 20, ["Accuracy"] = 20, ["Attack"] = 20, ["DA"] = 10, ["DT"] = -5 } },
        { "Attack+2;Weapon skill damage +4%;\"Treasure Hunter\"+1;Accuracy+19 Attack+19;Mag. Acc.+7 \"Mag.Atk.Bns.\"+7",
            new() { ["Attack"] = 21, ["Weapon Skill Damage"] = 4, ["Treasure Hunter"] = 1, ["Accuracy"] = 19, ["Magic Accuracy"] = 7, ["Magic Attack"] = 7 } },
        { "\"Fast Cast\"+6;MND+2;\"Mag.Atk.Bns.\"+15",
            new() { ["Fast Cast"] = 6, ["MND"] = 2, ["Magic Attack"] = 15 } },
        { "Attack+21;Spell interruption rate down -11%;MND+8",
            new() { ["Attack"] = 21, ["SIRD"] = -11, ["MND"] = 8 } },
        { "Enh. Mag. eff. dur. +10", new() { ["Enhancing Magic Duration"] = 10 } },
        { "STR+8;DEX+9;\"Dbl.Atk.\"+3;\"Triple Atk.\"+2",
            new() { ["STR"] = 8, ["DEX"] = 9, ["DA"] = 3, ["TA"] = 2 } },
        { "Phys. dmg. taken-10%", new() { ["PDT"] = -10 } },
        { "Magic dmg. taken-4%", new() { ["MDT"] = -4 } },
        { "AGI+20;Rng.Acc.+20 Rng.Atk.+20;Rng.Acc.+10;\"Store TP\"+10;Phys. dmg. taken-10%",
            new() { ["AGI"] = 20, ["Ranged Accuracy"] = 30, ["Ranged Attack"] = 20, ["Store TP"] = 10, ["PDT"] = -10 } },
        { "Rng. Acc.+15 Rng. Atk.+10", new() { ["Ranged Accuracy"] = 15, ["Ranged Attack"] = 10 } },
        { "HP+60;Eva.+20 /Mag. Eva.+20;Enmity-10;Phys. dmg. taken-10%",
            new() { ["HP"] = 60, ["Evasion"] = 20, ["Magic Evasion"] = 20, ["Enmity"] = -10, ["PDT"] = -10 } },
        { "Enmity+7", new() { ["Enmity"] = 7 } },
        { "\"Snapshot\"+5", new() { ["Snapshot"] = 5 } },
        { "\"Rapid Shot\"+4", new() { ["Rapid Shot"] = 4 } },
        { "\"Regen\"+3", new() { ["Regen"] = 3 } },
        { "Mag. Evasion+15", new() { ["Magic Evasion"] = 15 } },
        { "MND+20;Eva.+20 /Mag. Eva.+20;MND+10;\"Cure\" potency +10%;Phys. dmg. taken-10%",
            new() { ["MND"] = 30, ["Evasion"] = 20, ["Magic Evasion"] = 20, ["Cure Potency"] = 10, ["PDT"] = -10 } },
    };

    [Theory]
    [InlineData("Pet: Phys. dmg. taken-10%")]
    [InlineData("Pet: Rng.Acc.+20 Rng.Atk.+20")]
    [InlineData("Pet: \"Regen\"+3")]
    public void Parse_PetLinesWithNewLabels_StayUnread(string line)
    {
        var (stats, unread) = AugmentParser.Parse(line);
        stats.Should().BeEmpty();
        unread.Should().Equal(line);
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Parse_RealStrings(string augments, Dictionary<string, double> expected)
    {
        var (stats, unread) = AugmentParser.Parse(augments);
        stats.Should().BeEquivalentTo(expected);
        unread.Should().BeEmpty();
    }

    [Fact]
    public void Parse_PetLines_AreUnread()
    {
        var (stats, unread) = AugmentParser.Parse("Pet: Accuracy+21 Pet: Rng. Acc.+21;Pet: \"Dbl. Atk.\"+4;Pet: Damage taken -3%");
        stats.Should().BeEmpty();
        unread.Should().Equal("Pet: Accuracy+21 Pet: Rng. Acc.+21", "Pet: \"Dbl. Atk.\"+4", "Pet: Damage taken -3%");
    }

    [Fact]
    public void Parse_Empty_IsEmpty()
    {
        var (stats, unread) = AugmentParser.Parse("");
        stats.Should().BeEmpty();
        unread.Should().BeEmpty();
    }

    [Fact]
    public void Parse_UnknownLabel_IsUnread()
    {
        var (stats, unread) = AugmentParser.Parse("Foo Bar+3");
        stats.Should().BeEmpty();
        unread.Should().Equal("Foo Bar+3");
    }

    [Theory]
    [InlineData("Accuracy+5 Pet: Attack+5")]
    [InlineData("Accuracy+5 Latent effect")]
    [InlineData("Accuracy+5 Latent effect+3")]
    public void Parse_PartlyUnreadLine_GoesWholeToUnread(string line)
    {
        var (stats, unread) = AugmentParser.Parse(line);
        stats.Should().BeEmpty();
        unread.Should().Equal(line);
    }

    public static TheoryData<string> StatKeys
    {
        get
        {
            var d = new TheoryData<string>();
            foreach (var k in AugmentParser.StatKeys) d.Add(k);
            return d;
        }
    }

    [Theory]
    [MemberData(nameof(StatKeys))]
    public void EveryParsedKey_IsReadBackByGearStatReader(string key)
    {
        var custom = new CustomItem { Name = "x", Augments = new() { [key] = 7 } };
        var item = CustomItems.ToGearItem(custom, new FFXIGearOptimizer.Core.Models.GearItem { Name = "b", Name2 = "b" });
        FFXIGearOptimizer.Core.Builder.GearStatReader.Get(item, key).Should().Be(7, key);
    }

    [Fact]
    public void Parse_Keys_AreReadByGearStatReader()
    {
        var (stats, _) = AugmentParser.Parse("Fast Cast+6;Treasure Hunter+1;Mag. Acc.+7;\"Mag.Atk.Bns.\"+7;Damage taken-5%");
        var item = new FFXIGearOptimizer.Core.Models.GearItem
        {
            AdditionalData = stats.Where(kv => kv.Key is "Fast Cast" or "Treasure Hunter" or "Magic Accuracy" or "Magic Attack")
                .ToDictionary(kv => kv.Key, kv => System.Text.Json.JsonSerializer.SerializeToElement(kv.Value)),
            DT = -5,
        };
        foreach (var key in stats.Keys)
            FFXIGearOptimizer.Core.Builder.GearStatReader.Get(item, key).Should().Be(stats[key], key);
    }
}
