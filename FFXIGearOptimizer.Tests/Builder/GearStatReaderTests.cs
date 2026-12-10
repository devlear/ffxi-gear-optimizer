using System.Text.Json;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Tests.Builder;

public class GearStatReaderTests
{
    // Same options as FFXIGearOptimizer.Data/JsonRepository.cs so AdditionalData behaves as in production.
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    private static GearItem Item(string json) => JsonSerializer.Deserialize<GearItem>(json, Options)!;

    [Fact]
    public void Reader_ReadsAdditionalDataAndTypedProperties()
    {
        var item = Item("""
            {"Name":"X","Magic Evasion":130,"HP":50,"Cure Potency II":4,"DT":-5,"PDT":-3,"Unquantified":["Resist Silence"]}
            """);

        GearStatReader.Get(item, "Magic Evasion").Should().Be(130);
        GearStatReader.Get(item, "HP").Should().Be(50);
        GearStatReader.Get(item, "Cure Potency II").Should().Be(4);
        GearStatReader.Get(item, "magic evasion").Should().Be(130);
        GearStatReader.Get(item, "Missing").Should().Be(0);
        GearStatReader.Get(null, "HP").Should().Be(0);

        GearStatReader.Contribution(item, BuilderStatCatalog.Get("Physical Reduction")).Should().Be(8);
        GearStatReader.Contribution(item, BuilderStatCatalog.Get("Magic Reduction")).Should().Be(5);
        GearStatReader.HasUnquantified(item, BuilderStatCatalog.Get("Resist Silence")).Should().BeTrue();
        GearStatReader.HasUnquantified(item, BuilderStatCatalog.Get("Resist Sleep")).Should().BeFalse();
        GearStatReader.IsUnquantified(item, "Resist Silence").Should().BeTrue();
        GearStatReader.IsUnquantified(null, "Resist Silence").Should().BeFalse();
    }

    [Fact]
    public void Reader_ReadsEveryCatalogKey_ThatGearItemBindsToATypedProperty()
    {
        var keys = BuilderStatCatalog.All.SelectMany(s => s.SourceKeys).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var typed = typeof(GearItem).GetProperties()
            .Where(p => p.PropertyType == typeof(int))
            .Select(p => p.GetCustomAttributes(typeof(System.Text.Json.Serialization.JsonPropertyNameAttribute), false)
                .Cast<System.Text.Json.Serialization.JsonPropertyNameAttribute>().FirstOrDefault()?.Name ?? p.Name)
            .Where(keys.Contains)
            .ToList();

        typed.Should().Contain(["Gear Haste", "DA", "Store TP", "Magic Damage"]);
        var unread = typed.Where(key => GearStatReader.Get(Item($$"""{"Name":"T","{{key}}":7}"""), key) != 7).ToList();
        unread.Should().BeEmpty(string.Join(", ", unread));
    }

    [Fact]
    public void Reader_ResistAddsResistAllStatAndElementKeys()
    {
        var item = Item("""{"Name":"Y","Resist Silence":10,"Resist All Status":5,"Fire Resist":20,"Magic Defense":7}""");

        GearStatReader.Contribution(item, BuilderStatCatalog.Get("Resist Silence")).Should().Be(15);
        GearStatReader.Contribution(item, BuilderStatCatalog.Get("Resist Sleep")).Should().Be(5);
        GearStatReader.Contribution(item, BuilderStatCatalog.Get("Fire Resist")).Should().Be(20);
        GearStatReader.Contribution(item, BuilderStatCatalog.Get("Magic Defense Bonus")).Should().Be(7);
        GearStatReader.Contribution(null, BuilderStatCatalog.Get("Fire Resist")).Should().Be(0);
    }

    [Theory]
    [InlineData(29, 74)]
    [InlineData(20, 51)]
    [InlineData(11, 28)]
    [InlineData(10, 25)]
    [InlineData(6, 15)]
    public void Sird_UsesFloorOf256ths(int printed, int expected)
    {
        var item = new GearItem { Name = "S", SIRD = printed };
        GearStatReader.Contribution(item, BuilderStatCatalog.Get("SIRD")).Should().Be(expected);
    }

    [Fact]
    public void Sird_256thsKeyWins()
    {
        var item = Item("""{"Name":"S","SIRD":10,"SIRD/256":26}""");
        GearStatReader.Contribution(item, BuilderStatCatalog.Get("SIRD")).Should().Be(26);
    }

    [Fact]
    public void HpGoal_CountsHpPercent_AsFlatHpAtTheCatalogRate()
    {
        var belt = Item("""{"Name":"Platinum Moogle Belt","HP":0,"HP%":10,"DT":-3}""");
        var hat = Item("""{"Name":"Hat","HP":70}""");

        GearStatReader.Contribution(belt, BuilderStatCatalog.Get("HP"))
            .Should().Be(10 * BuilderStatCatalog.HpPerHpPercent);
        GearStatReader.Contribution(hat, BuilderStatCatalog.Get("HP")).Should().Be(70);
    }

    [Fact]
    public void ProcChance_ContributionIsTheItemsChance_NeverNegative()
    {
        var ring = Item("""{"Name":"Shadow Ring","Annul Magic Chance":12}""");
        var odd = Item("""{"Name":"Odd","Absorb Magic Chance":-4}""");

        GearStatReader.Contribution(ring, BuilderStatCatalog.Get("Annul Magic Chance")).Should().Be(12);
        GearStatReader.Contribution(ring, BuilderStatCatalog.Get("Absorb Magic Chance")).Should().Be(0);
        GearStatReader.Contribution(odd, BuilderStatCatalog.Get("Absorb Magic Chance")).Should().Be(0);
    }
}
