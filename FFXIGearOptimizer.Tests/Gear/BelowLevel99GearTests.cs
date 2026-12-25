using System.Text.Json;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Tests.Gear;

/// <summary>Gear below level 99 that GearSwap files still use, from the game's item exports and BG Wiki.</summary>
[Trait("Category", "Data")]
public class BelowLevel99GearTests
{
    private static List<JsonElement> Items(string file) =>
        JsonDocument.Parse(TestStaticData.Real().GetText($"data/{file}.json")).RootElement.EnumerateArray().ToList();

    private static JsonElement ByName2(string file, string name2) =>
        Items(file).Should().ContainSingle(i => i.GetProperty("Name2").GetString() == name2).Which;

    [Theory]
    [InlineData("head", "White Rarab Cap +1", "Wh. Rarab Cap +1", 25679)]
    [InlineData("head", "Bison Warbonnet", null, 15157)]
    [InlineData("feet", "Hermes' Sandals", null, 11379)]
    [InlineData("feet", "Herald's Gaiters", null, 15322)]
    [InlineData("feet", "Danzo Sune-Ate", null, 12997)]
    [InlineData("feet", "Fajin Boots", null, 11460)]
    [InlineData("rings", "Naji's Loop", null, 26219)]
    [InlineData("ranged", "Anarchy +2", null, 19611)]
    [InlineData("weapons", "Fusetto +2", null, 19555)]
    [InlineData("weapons", "Machaera +2", null, 19559)]
    [InlineData("weapons", "Warp Cudgel", null, 17040)]
    [InlineData("weapons", "Beneficus", null, 17077)]
    [InlineData("weapons", "Soboro Sukehiro", null, 17813)]
    [InlineData("weapons", "Chatoyant Staff", null, 18633)]
    [InlineData("ammo", "Impatiens", null, 19761)]
    [InlineData("ammo", "Stone Arrow", null, 17330)]
    [InlineData("ammo", "Throwing Tomahawk", "Thr. Tomahawk", 18258)]
    [InlineData("ammo", "Angon", null, 18259)]
    [InlineData("ammo", "Pet Food Theta Biscuit", "Pet Food Theta", 17023)]
    [InlineData("ammo", "Jug Of Curdled Plasma Broth", "C. Plasma Broth", 17879)]
    [InlineData("ammo", "Can Of Automaton Oil +3", "Automat. Oil +3", 19185)]
    public void Item_IsInTheData_UnderItsGameNameAndIcon(string file, string name, string? shortName, int iconId)
    {
        var item = ByName2(file, name);

        item.GetProperty("IconId").GetInt32().Should().Be(iconId);
        if (shortName != null)
            item.GetProperty("Aliases").EnumerateArray().Select(a => a.GetString()).Should().Contain(shortName);
    }

    [Theory]
    [InlineData("head", "White Rarab Cap +1", "Treasure Hunter", 1)]
    [InlineData("feet", "Hermes' Sandals", "Enmity", 3)]
    [InlineData("rings", "Naji's Loop", "Cure Potency II", 1)]
    [InlineData("ammo", "Impatiens", "Quick Cast%", 2)]
    [InlineData("weapons", "Beneficus", "Enhancing Magic Skill", 15)]
    [InlineData("weapons", "Chatoyant Staff", "DMG", 45)]
    [InlineData("weapons", "Fusetto +2 TP Bonus", "TP Bonus", 1000)]
    [InlineData("weapons", "Machaera +2 TP Bonus", "TP Bonus", 1000)]
    [InlineData("ranged", "Anarchy +2 TP Bonus", "TP Bonus", 1000)]
    [InlineData("ranged", "Anarchy +2 TP Bonus", "Delay", 660)]
    public void Item_HasItsStat(string file, string name2, string stat, int value) =>
        ByName2(file, name2).GetProperty(stat).GetInt32().Should().Be(value);

    [Theory]
    [InlineData("Pet Food Theta Biscuit")]
    [InlineData("Jug Of Curdled Plasma Broth")]
    [InlineData("Can Of Automaton Oil +3")]
    public void PetItems_HaveNoDamage(string name) => ByName2("ammo", name).TryGetProperty("DMG", out _).Should().BeFalse();

    [Theory]
    [InlineData("ranged", "Anarchy +2", "Gun")]
    [InlineData("ranged", "Anarchy +2 TP Bonus", "Gun")]
    [InlineData("ammo", "Stone Arrow", "Arrow")]
    public void RangedGear_KnowsItsKind(string file, string name2, string type) =>
        ByName2(file, name2).GetProperty("Type").GetString().Should().Be(type);

    [Theory]
    [InlineData("RDM", "main", "weapons", "Machaera +2 TP Bonus")]
    [InlineData("SAM", "main", "weapons", "Soboro Sukehiro")]
    [InlineData("WAR", "ammo", "ammo", "Throwing Tomahawk")]
    [InlineData("WAR", "head", "head", "White Rarab Cap +1")]
    public void Engine_CanEquipIt(string job, string slot, string file, string name2)
    {
        var calculator = new EngineCalculator(new EngineMapping(new EngineHost(TestStaticData.Real())));
        var item = ByName2(file, name2).Deserialize<GearItem>(new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

        var result = calculator.ComputePlayer(calculator.CreateSetup(job, "NIN", null), [new(slot, item)]);

        result.EmptiedSlots.Should().BeEmpty();
        result.Stats.Should().NotBeNull();
    }
}
