using System.Reflection;
using System.Text.Json;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.UI.Shared.Services;
using AwesomeAssertions;

namespace FFXIGearOptimizer.Tests;

public class GearStatFormatterTests
{
    private readonly GearStatFormatter _formatter = new();

    // As JsonRepository reads the gear files.
    private static GearItem Parse(string json) =>
        JsonSerializer.Deserialize<GearItem>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

    [Fact]
    public void FormatDescription_ShouldFormatBaseStats()
    {
        var item = new GearItem
        {
            HP = 50,
            MP = 20,
            STR = 10,
            DEX = 10,
            VIT = 10,
            AGI = 10,
            INT = 10,
            MND = 10,
            CHR = 10
        };

        var result = _formatter.FormatDescription(item);

        result.Should().Contain("HP+50");
        result.Should().Contain("MP+20");
        result.Should().Contain("STR+10");
        result.Should().Contain("DEX+10");
        result.Should().Contain("VIT+10");
        result.Should().Contain("AGI+10");
        result.Should().Contain("INT+10");
        result.Should().Contain("MND+10");
        result.Should().Contain("CHR+10");
    }

    [Fact]
    public void FormatDescription_ShouldFormatHaste()
    {
        var item = new GearItem { Haste = 25 };

        _formatter.FormatDescription(item).Should().Be("Haste+25%");
    }

    [Fact]
    public void FormatDescription_PercentStats_HaveASinglePercentSign()
    {
        var item = new GearItem { PDT = -5, MDT = -3, DT = -10 };

        var result = _formatter.FormatDescription(item);

        result.Should().Contain("PDT-5%");
        result.Should().Contain("MDT-3%");
        result.Should().Contain("Damage taken-10%");
        result.Should().NotContain("%%");
    }

    [Fact]
    public void FormatDescription_ShouldHandleMixedStats()
    {
        var item = new GearItem { STR = 15, Accuracy = 20, StoreTP = 5, PDT = -4 };

        _formatter.FormatDescription(item).Should().Be("STR+15\nAccuracy+20\nStore TP+5\nPDT-4%");
    }

    [Fact]
    public void FormatDescription_ShowsEveryTypedStatProperty()
    {
        string[] notStats = ["Id", "IconId", "DMG", "Delay"];
        var properties = typeof(GearItem).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.PropertyType == typeof(int) && p.CanWrite && !notStats.Contains(p.Name));

        foreach (var property in properties)
        {
            var item = new GearItem();
            property.SetValue(item, 7);
            _formatter.FormatDescription(item).Should().Contain("+7", property.Name);
        }
    }

    [Fact]
    public void FormatDescription_ShowsAdditionalDataKeys_AndUnknownKeysByName()
    {
        var item = Parse("""
            {
              "Name": "Test Hat", "Jobs": ["whm"], "IconId": 1, "Aliases": [], "Rare": true,
              "Magic Accuracy": 42, "Magic Evasion": 137, "Magic Attack": 35, "Magic Damage": 32,
              "Refresh": 1, "SIRD": 10, "HP%": 10, "Resist Silence": 20, "Fire Resist": 30,
              "Absorb Magic Chance": 5, "Some Future Key": 3, "Unquantified": ["Regen Potency"],
              "WeatherStats": { "Water": { "Accuracy": 30 } }
            }
            """);

        var lines = _formatter.FormatDescription(item).Split('\n');

        lines.Should().Contain([
            "HP+10%", "Magic Accuracy+42", "Magic Attack+35", "Magic Damage+32", "Magic Evasion+137",
            "Refresh+1", "Spell interruption rate down+10%", "Resist Silence+20", "Fire Resist+30",
            "Absorb Magic Chance+5", "Some Future Key+3", "Regen Potency (amount unknown)", "Water weather: Accuracy+30",
        ]);
        lines.Should().NotContain(l => l.StartsWith("IconId") || l.StartsWith("Rare") || l.StartsWith("Name"));
    }

    [Fact]
    public void FormatDescription_ShowsSlotAndAbilityStats_UnderTheirLabels()
    {
        var item = Parse("""
            {
              "Name": "Test Earring", "Jobs": ["war"], "Accuracy": 18,
              "SlotStats": { "ear2": { "DA": 9, "Subtle Blow": 7 }, "main": { "Accuracy": 5 } },
              "AbilityStats": { "Grimoire": { "Spellcasting Time%": -12, "Magic Accuracy": 31 } }
            }
            """);

        var lines = _formatter.FormatDescription(item).Split('\n');

        lines.Should().Contain([
            "Accuracy+18", "Right ear: Double Attack+9%", "Right ear: Subtle Blow+7", "Main hand: Accuracy+5",
            "Grimoire: Spellcasting Time-12%", "Grimoire: Magic Accuracy+31",
        ]);
        lines.Should().NotContain(l => l.StartsWith("SlotStats") || l.StartsWith("AbilityStats"));
    }

    [Fact]
    public void FormatDescription_SwornCrownR30_FromTheShippedData()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "GameData", "data", "head.json");
        if (!File.Exists(path))
            path = Path.Combine(AppContext.BaseDirectory, "data", "head.json");
        var heads = JsonSerializer.Deserialize<List<GearItem>>(File.ReadAllText(path),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        var crown = heads.Single(i => i.Name == "Sworn Crown (R30)");

        var lines = _formatter.FormatDescription(crown).Split('\n');

        lines.Should().Contain([
            "HP+141", "MP+121", "STR+36", "Accuracy+72", "Attack+42", "Magic Accuracy+72", "Magic Attack+35",
            "Magic Damage+32", "Haste+5%", "Triple Attack+6%", "Fast Cast+7%", "Defense+161", "Evasion+82",
            "Magic Evasion+137", "Magic Defense+6", "Damage taken-7%", "Phalanx Received+4",
        ]);
        string.Join("\n", lines).Should().NotContain("%%");
    }
}
