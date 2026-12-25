using AwesomeAssertions;
using FFXIGearOptimizer.Core.GearSwap.Models;
using FFXIGearOptimizer.Core.GearSwap.Services;

namespace FFXIGearOptimizer.Tests.GearSwap;

public class GearSwapMirdainFormatTests
{
    private static GearSwapFile Parse(string lua) => new GearSwapParser().ParseContent(lua, "Test_WAR");

    private static GearSwapSet Set(GearSwapFile file, string name) => file.Sets.Should().ContainSingle(s => s.Name == name).Which;

    [Fact]
    public void SetName_WithAnApostrophe_IsRead()
    {
        var file = Parse("""
            sets.WS["Ukko's Fury"] = { head="Boii Mask +3" }
            sets.WS["King's Justice"] = set_combine(sets.WS["Ukko's Fury"], { body="Nyame Mail" })
            """);

        var justice = Set(file, "sets.WS[\"King's Justice\"]");
        justice.IsPartial.Should().BeFalse();
        justice.Slots["head"]!.ItemName.Should().Be("Boii Mask +3");
        justice.Slots["body"]!.ItemName.Should().Be("Nyame Mail");
    }

    [Theory]
    [InlineData("set_combine (sets.Idle, { body=\"Nyame Mail\" })")]
    [InlineData("set_combine( sets.Idle, { body=\"Nyame Mail\" } )")]
    [InlineData("\n    set_combine(sets.Idle,\n    { body=\"Nyame Mail\" })")]
    public void SetCombine_AllowsSpacesAndLineBreaks(string call)
    {
        var file = Parse($"sets.Idle = {{ head=\"Null Masque\" }}\nsets.Idle.DT = {call}");

        var set = Set(file, "sets.Idle.DT");
        set.IsPartial.Should().BeFalse();
        set.Slots["head"]!.ItemName.Should().Be("Null Masque");
        set.Slots["body"]!.ItemName.Should().Be("Nyame Mail");
    }

    [Fact]
    public void SetCombine_MergesEveryArgument_LaterOnesWin()
    {
        var file = Parse("""
            sets.WS = { head="Nyame Helm", body="Nyame Mail", hands="Nyame Gauntlets" }
            sets.WS.RA = { body="Ikenga's Vest", hands="Ikenga's Gloves" }
            sets.WS["Hot Shot"] = set_combine(sets.WS, sets.WS.RA, { hands="Chasseur's Gants +3" })
            sets.WS["Slug Shot"] = set_combine(sets.WS, sets.WS.RA)
            """);

        var hot = Set(file, "sets.WS[\"Hot Shot\"]");
        hot.IsPartial.Should().BeFalse();
        hot.Slots["head"]!.ItemName.Should().Be("Nyame Helm");
        hot.Slots["body"]!.ItemName.Should().Be("Ikenga's Vest");
        hot.Slots["hands"]!.ItemName.Should().Be("Chasseur's Gants +3");
        Set(file, "sets.WS[\"Slug Shot\"]").Slots["hands"]!.ItemName.Should().Be("Ikenga's Gloves");
    }

    [Fact]
    public void SetCombine_WithASetChosenWhilePlaying_IsPartialAndKeepsTheRest()
    {
        var file = Parse("""
            sets.OffenseMode = { head="Mpaca's Cap" }
            sets.OffenseMode.SB = set_combine(sets.OffenseMode[state.OffenseMode.value], { waist="Moonbow Belt +1" })
            """);

        var set = Set(file, "sets.OffenseMode.SB");
        set.IsPartial.Should().BeTrue();
        set.Slots.Should().ContainSingle().Which.Value!.ItemName.Should().Be("Moonbow Belt +1");
    }

    [Fact]
    public void SamePath_InDotsOrEitherQuote_IsTheSameSet()
    {
        var file = Parse("""
            sets.Weapons['Melee'] = { main="Naegling" }
            sets.Copy = sets.Weapons["Melee"]
            sets.Copy2 = sets.Weapons.Melee
            sets.Weapons['Rudra\'s Storm'] = { main="Aeneas" }
            sets.Copy3 = sets.Weapons["Rudra's Storm"]
            """);

        Set(file, "sets.Copy").Slots["main"]!.ItemName.Should().Be("Naegling");
        Set(file, "sets.Copy2").Slots["main"]!.ItemName.Should().Be("Naegling");
        Set(file, "sets.Copy3").Slots["main"]!.ItemName.Should().Be("Aeneas");
    }

    [Fact]
    public void CommentedOutGearAndSets_AreIgnored()
    {
        var file = Parse("""
            --sets.Old = { head="Old Cap" }
            --[[ sets.Older = { head="Older Cap" }
            ]]
            sets.WS = { -- don't touch }
                --left_ring="Niqmaddu Ring",
                left_ring="Regal Ring", -- isn't head="Wrong Cap"
                --waist="Siegel Sash",
            }
            """);

        var set = file.Sets.Should().ContainSingle().Which;
        set.Slots.Should().ContainSingle();
        set.Slots["ring1"]!.ItemName.Should().Be("Regal Ring");
    }

    [Fact]
    public void DashesInsideAName_AreNotAComment()
    {
        Set(Parse("sets.A = { head=\"Odd--Name\", body=\"Nyame Mail\" }"), "sets.A")
            .Slots["head"]!.ItemName.Should().Be("Odd--Name");
    }

    [Fact]
    public void DottedVariables_FillTheirSlots()
    {
        var file = Parse("""
            Ammo.Bullet.RA = "Chrono Bullet"
            Instrument.TP = { name="Linos", augments={'Accuracy+20','"Store TP"+4',} }
            sets.Midcast.RA = { ammo = Ammo.Bullet.RA, range=Instrument.TP }
            """);

        var set = Set(file, "sets.Midcast.RA");
        set.Slots["ammo"]!.ItemName.Should().Be("Chrono Bullet");
        set.Slots["ranged"]!.ItemName.Should().Be("Linos");
        set.Slots["ranged"]!.Augments.Should().Equal("Accuracy+20", "\"Store TP\"+4");
    }

    [Fact]
    public void SlotNames_IgnoreCase()
    {
        var set = Set(Parse("sets.TreasureHunter = { Legs=\"Volte Hose\", Head=\"Wh. Rarab Cap +1\" }"), "sets.TreasureHunter");

        set.Slots["legs"]!.ItemName.Should().Be("Volte Hose");
        set.Slots["head"]!.ItemName.Should().Be("Wh. Rarab Cap +1");
    }

    [Theory]
    [InlineData("")]
    [InlineData("empty")]
    public void BlankItemName_LeavesTheSlotEmpty(string name)
    {
        Set(Parse($"sets.Weapons['Karambit'] = {{ main=\"Karambit\", sub=\"{name}\" }}"), "sets.Weapons['Karambit']")
            .Slots["sub"].Should().BeNull();
    }

    [Fact]
    public void SetsTheMirdainIncludeDefines_AreEmptyBases()
    {
        const string body = """
            sets.Movement = set_combine(sets.Movement, { feet="Hermes' Sandals" })
            sets.Midcast.Divine = set_combine(sets.Midcast.Enhancing, { head="Null Masque" })
            """;

        Parse("include('Mirdain-Include')\n" + body).Sets.Should().HaveCount(2).And.OnlyContain(s => !s.IsPartial);
        Parse(body).Sets.Should().HaveCount(2).And.OnlyContain(s => s.IsPartial);
    }
}
