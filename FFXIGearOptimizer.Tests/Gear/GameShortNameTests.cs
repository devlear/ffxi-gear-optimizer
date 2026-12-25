using System.Text.Json;
using System.Xml.Linq;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Tests.Gear;

[Trait("Category", "Data")]
public class GameShortNameTests
{
    private static readonly string[] GearFiles =
    [
        "ammo", "back", "body", "earrings", "feet", "grip", "hands", "head", "legs", "neck", "ranged", "rings",
        "shields", "waist", "weapons"
    ];

    private static readonly Lazy<Dictionary<string, string>> Names = new(() =>
    {
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        foreach (var file in GearFiles)
            foreach (var item in JsonSerializer.Deserialize<List<GearItem>>(TestStaticData.Real().GetText($"data/{file}.json"), options)!)
                foreach (var name in new[] { item.Name, item.Name2 }.Concat(item.Aliases ?? []))
                    if (!string.IsNullOrEmpty(name))
                        names.TryAdd(name, item.Name);
        return names;
    });

    [Theory]
    [InlineData("Mnk. Nodowa +2", "Monk's Nodowa +2")]
    [InlineData("War. Beads +2", "Warrior's Bead Necklace +2")]
    [InlineData("Lehko's Ring", "Lehko Habhoka's ring")]
    [InlineData("Metamor. Ring +1", "Metamorph Ring +1")]
    [InlineData("Chas. Earring +1", "Chasseur's Earring +1")]
    [InlineData("Crep. Earring", "Crepuscular Earring")]
    [InlineData("Rep. Plat. Medal", "Republican Platinum Medal")]
    public void ShortName_FindsTheItem(string shortName, string name) =>
        Names.Value.Should().ContainKey(shortName).WhoseValue.Should().Be(name);

    [Fact]
    public void EveryItemInTheGameExports_AnswersToItsShortName()
    {
        var missing = new[] { "ArmorDatExport.xml", "Armor2DatExport.xml", "NewArmorExport.xml", "WeaponDatExport.xml", "NewWeaponExport.xml" }
            .SelectMany(f => XDocument.Load(Path.Combine(DataFolder(), f)).Descendants("thing"))
            .Select(t => (Short: Field(t, "name"), Long: Field(t, "log-name-singular")))
            .Where(n => n.Short.Length > 0 && Names.Value.ContainsKey(n.Long) && !Names.Value.ContainsKey(n.Short))
            .Select(n => $"{n.Short} ({n.Long})");

        missing.Should().BeEmpty();
    }

    private static string Field(XElement thing, string name) =>
        thing.Elements("field").FirstOrDefault(f => (string?)f.Attribute("name") == name)?.Value ?? "";

    private static string DataFolder()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var data = Path.Combine(dir.FullName, "FFXIGearOptimizer.Data", "data");
            if (Directory.Exists(data)) return data;
        }
        throw new DirectoryNotFoundException("FFXIGearOptimizer.Data/data");
    }
}
