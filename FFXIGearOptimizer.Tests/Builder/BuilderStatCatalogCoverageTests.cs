using System.Text.Json;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Tests.Data.StaticData;

namespace FFXIGearOptimizer.Tests.Builder;

public class BuilderStatCatalogCoverageTests
{
    private static readonly string[] GearFiles =
    [
        "ammo", "back", "body", "earrings", "feet", "grip", "hands", "head", "legs", "neck", "ranged", "rings",
        "shields", "waist", "weapons",
    ];

    private static IEnumerable<(string File, string Item, string Key)> NumericProperties()
    {
        var root = CsprojItemExpander.FindRepoRoot();
        root.Should().NotBeNull();
        foreach (var file in GearFiles)
        {
            var path = Path.Combine(root!, "FFXIGearOptimizer.Data", "data", $"{file}.json");
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                var name = item.TryGetProperty("Name", out var n) ? n.GetString() ?? "" : "";
                foreach (var property in item.EnumerateObject())
                    if (property.Value.ValueKind == JsonValueKind.Number)
                        yield return (file, name, property.Name);
            }
        }
    }

    [Fact]
    public void EveryGearStatKey_HasACatalogEntry()
    {
        var keys = NumericProperties().Select(p => p.Key).Distinct().ToList();
        var covered = BuilderStatCatalog.All.SelectMany(s => s.SourceKeys).ToHashSet(StringComparer.OrdinalIgnoreCase);

        keys.Where(k => !covered.Contains(k) && !BuilderStatCatalog.ExcludedKeys.Contains(k)).Should().BeEmpty();
    }

    [Fact]
    public void PetKeys_BothSpellings_OneEntry_NoDoubleCount()
    {
        BuilderStatCatalog.Get("Pet Accuracy").SourceKeys.Should().Equal("Pet Accuracy", "Pet:Accuracy");

        var all = NumericProperties().ToList();
        var doubled = all
            .Where(p => p.Key.StartsWith("Pet:", StringComparison.OrdinalIgnoreCase))
            .Select(p => (p.File, p.Item, Stat: p.Key["Pet:".Length..]))
            .Distinct()
            .Where(x => all.Any(o => o.File == x.File && o.Item == x.Item
                && o.Key.Equals($"Pet {x.Stat}", StringComparison.OrdinalIgnoreCase)))
            .Select(x => $"{x.File}: {x.Item} has Pet {x.Stat} and Pet:{x.Stat}")
            .ToList();

        doubled.Should().BeEmpty("the two spellings are one stat, so an item with both would be counted twice");
    }
}
