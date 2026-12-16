using System.Text.Json;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.GearSets;

namespace FFXIGearOptimizer.Tests.Data.StaticData;

public class GearSetDataTests
{
    private static readonly string[] GearFiles =
    [
        "weapons.json", "shields.json", "grip.json", "ammo.json", "ranged.json",
        "head.json", "neck.json", "earrings.json", "body.json", "hands.json",
        "rings.json", "back.json", "waist.json", "legs.json", "feet.json",
    ];

    private static readonly string Root = Path.Combine(AppContext.BaseDirectory, "GameData");

    private static List<GearSetDefinition> LoadSets() =>
        JsonSerializer.Deserialize<List<GearSetDefinition>>(
            File.ReadAllText(Path.Combine(Root, "static", "gear-sets.json")),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

    private static HashSet<string> GearNames()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in GearFiles)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "data", file)));
            foreach (var item in doc.RootElement.EnumerateArray())
                if (item.TryGetProperty("Name", out var n) && n.GetString() is { } name)
                    names.Add(name);
        }
        using var overrides = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "data", "gear_overrides.json")));
        foreach (var o in overrides.RootElement.EnumerateArray())
            if (o.TryGetProperty("Add", out var add) && add.ValueKind == JsonValueKind.True
                && o.TryGetProperty("Name", out var n) && n.GetString() is { } name)
                names.Add(name);
        return names;
    }

    [Fact]
    [Trait("Category", "Data")]
    public void EveryVariant_ExistsInGearData()
    {
        var names = GearNames();

        var missing = LoadSets()
            .SelectMany(s => s.Pieces.SelectMany(p => p.Variants))
            .Where(v => !names.Contains(v))
            .ToList();

        missing.Should().BeEmpty();
    }

    [Theory]
    [Trait("Category", "Data")]
    [InlineData("Clemency")]
    [InlineData("Duty")]
    [InlineData("Indomitable")]
    [InlineData("Revelation")]
    [InlineData("Sworn")]
    public void LimbusSets_AreOneRankOwned(string setName)
    {
        var set = LoadSets().Single(s => s.SetName == setName);

        set.OneRankOwned.Should().BeTrue();
        set.Pieces.Should().HaveCount(5);
        set.Pieces.Should().OnlyContain(p => p.Variants.Count == 2 && p.Variants[1] == p.Variants[0] + " (R30)");
    }

    [Fact]
    [Trait("Category", "Data")]
    public void OtherSets_AreNotOneRankOwned()
    {
        LoadSets().Single(s => s.SetName == "Nyame").OneRankOwned.Should().BeFalse();
    }
}
