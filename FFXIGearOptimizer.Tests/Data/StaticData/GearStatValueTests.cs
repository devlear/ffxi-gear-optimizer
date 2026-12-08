using System.Text.Json;
using AwesomeAssertions;

namespace FFXIGearOptimizer.Tests.Data.StaticData;

/// <summary>
/// Every gear stat in the shipped data must be a JSON number. A stat stored as text (Fotia Gorget's fTP was
/// <c>"25./256."</c>, Amalric Doublet +1's Magic Accuracy was <c>"33+20"</c>, both copied from Python
/// expressions) silently reads as 0, so the calculator and the optimizer undervalue the item.
/// </summary>
public class GearStatValueTests
{
    private static readonly string[] GearFiles =
    [
        "data/weapons.json", "data/shields.json", "data/grip.json", "data/ammo.json", "data/ranged.json",
        "data/head.json", "data/neck.json", "data/earrings.json", "data/body.json", "data/hands.json",
        "data/rings.json", "data/back.json", "data/waist.json", "data/legs.json", "data/feet.json",
    ];

    // Identity fields that are text by design.
    private static readonly HashSet<string> TextKeys =
        new(["Name", "Name2", "Type", "Skill Type"], StringComparer.OrdinalIgnoreCase);

    [Fact]
    [Trait("Category", "Data")]
    public void EveryGearStat_IsANumber()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "GameData");
        var files = GearFiles.ToList();

        var textStats = new List<string>();
        foreach (var file in files)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, file.Replace('/', Path.DirectorySeparatorChar))));
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                var name = item.TryGetProperty("Name", out var n) ? n.GetString() : "?";
                foreach (var prop in item.EnumerateObject())
                {
                    if (prop.Value.ValueKind == JsonValueKind.String && !TextKeys.Contains(prop.Name))
                        textStats.Add($"{file}: {name} \"{prop.Name}\" = \"{prop.Value.GetString()}\"");
                }
            }
        }

        textStats.Should().BeEmpty("a stat stored as text reads as 0");
    }
}
