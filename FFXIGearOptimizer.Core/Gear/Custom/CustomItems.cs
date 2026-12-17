using System.Text.Json;
using System.Text.Json.Nodes;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;

namespace FFXIGearOptimizer.Core.Gear.Custom;

public static class CustomItems
{
    public static GearItem ToGearItem(CustomItem custom, GearItem baseItem)
    {
        var node = JsonSerializer.SerializeToNode(baseItem)!.AsObject();
        foreach (var (key, value) in custom.Augments)
        {
            var current = node[key] is JsonValue v && v.TryGetValue<double>(out var d) ? d : 0;
            node[key] = current + Math.Round(value, MidpointRounding.AwayFromZero);
        }
        node["Name"] = custom.Name;
        node["Name2"] = custom.Name;
        node["Aliases"] = new JsonArray();
        return node.Deserialize<GearItem>()!;
    }

    public static GearItem? FindBase(IEnumerable<GearItem> shipped, string baseItem) =>
        shipped.FirstOrDefault(i => string.Equals(
            string.IsNullOrEmpty(i.Name2) ? i.Name : i.Name2, baseItem, StringComparison.OrdinalIgnoreCase));

    public static string NextName(Character c, string baseName) =>
        NextName(c.CustomItems.Select(i => i.Name).ToHashSet(StringComparer.OrdinalIgnoreCase), baseName);

    public static string NextName(IReadOnlySet<string> taken, string baseName)
    {
        for (var n = 1; ; n++)
        {
            var name = $"{baseName} (custom {n})";
            if (!taken.Contains(name)) return name;
        }
    }

    public static bool StatsEqual(IReadOnlyDictionary<string, double> a, IReadOnlyDictionary<string, double> b) =>
        a.Keys.Concat(b.Keys).Distinct().All(k => a.GetValueOrDefault(k) == b.GetValueOrDefault(k));

    public static IReadOnlyDictionary<string, double> StatsOf(GearItem item)
    {
        var stats = new Dictionary<string, double>();
        foreach (var (key, value) in JsonSerializer.SerializeToNode(item)!.AsObject())
            if (key is not (nameof(GearItem.Id) or nameof(GearItem.IconId)) && value is JsonValue v && v.TryGetValue<double>(out var d))
                stats[key] = d;
        return stats;
    }
}
