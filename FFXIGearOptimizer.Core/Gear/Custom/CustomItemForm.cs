using System.Globalization;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Gear.Custom;

/// <summary>The pieces the custom item editor and list need: stat keys, the augment summary, the delete prompt and name checks.</summary>
public static class CustomItemForm
{
    private static readonly string[] ExtraKeys =
    [
        "PDL", "Enhancing Magic Skill", "Elemental Magic Skill", "Dark Magic Skill", "Divine Magic Skill", "Enfeebling Magic Skill",
    ];

    public static IReadOnlyList<string> StatKeys { get; } = AugmentParser.StatKeys
        .Concat(ExtraKeys)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .OrderBy(k => k, StringComparer.OrdinalIgnoreCase)
        .ToList();

    public static string Summary(IReadOnlyDictionary<string, double> augments) =>
        string.Join(", ", augments.Select(a => a.Key + Signed(a.Value)));

    public static string Signed(double value) =>
        (value < 0 ? "-" : "+") + Math.Abs(value).ToString(CultureInfo.InvariantCulture);

    public static string DeleteConfirm(string name, int uses) =>
        uses == 0 ? $"Delete \"{name}\"?" : $"Delete \"{name}\"? It is used in {uses} saved sets.";

    public static IReadOnlySet<string> ShippedNames(IEnumerable<GearItem> shipped)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in shipped)
        {
            if (!string.IsNullOrEmpty(item.Name)) names.Add(item.Name);
            if (!string.IsNullOrEmpty(item.Name2)) names.Add(item.Name2);
            foreach (var alias in item.Aliases ?? [])
                if (!string.IsNullOrEmpty(alias)) names.Add(alias);
        }
        return names;
    }

    public static Dictionary<string, double> ToAugments(IEnumerable<(string? Key, double? Value)> lines)
    {
        var augments = new Dictionary<string, double>();
        foreach (var (key, value) in lines)
        {
            if (string.IsNullOrWhiteSpace(key) || value is not { } v || v == 0) continue;
            augments[key] = augments.GetValueOrDefault(key) + v;
        }
        foreach (var key in augments.Where(a => a.Value == 0).Select(a => a.Key).ToList())
            augments.Remove(key);
        return augments;
    }

    public static CustomItem Copy(CustomItem item) => new()
    {
        Id = item.Id,
        Name = item.Name,
        BaseItem = item.BaseItem,
        Augments = new Dictionary<string, double>(item.Augments),
        Unread = [.. item.Unread],
        Source = item.Source,
    };
}
