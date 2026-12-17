using System.Text.RegularExpressions;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Gear.Custom;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;

namespace FFXIGearOptimizer.Core.Inventory;

public sealed record InvDumpOwn(string Name, GearOwnershipStatus? Current);

public sealed record InvDumpNewCustom(CustomItem Item);

public sealed record InvDumpUncounted(string ItemName, string Augments);

public sealed record InvDumpImportPlan(
    IReadOnlyList<InvDumpOwn> ToOwn,
    IReadOnlyList<string> Missing,
    IReadOnlyList<InvDumpNewCustom> NewCustom,
    IReadOnlyList<InvDumpUncounted> Uncounted)
{
    public bool IsEmpty => ToOwn.Count == 0 && Missing.Count == 0 && NewCustom.Count == 0;
}

public static partial class InvDumpImport
{
    public static InvDumpImportPlan Plan(Character character, IEnumerable<string> matchedNames, IReadOnlySet<string> knownItemNames)
    {
        var (toOwn, missing) = OwnAndMissing(character, matchedNames, knownItemNames);
        return new InvDumpImportPlan(toOwn, missing, [], []);
    }

    public static InvDumpImportPlan Plan(Character character, IEnumerable<(InvDumpRow Row, string Matched)> matched,
                                         IReadOnlyList<GearItem> shipped, IReadOnlySet<string> knownItemNames)
    {
        var names = new List<string>();
        var newCustom = new List<InvDumpNewCustom>();
        var uncounted = new List<InvDumpUncounted>();
        var taken = character.CustomItems.Select(i => i.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var (row, name) in matched)
        {
            var augments = row.Augments.Trim();
            if (augments.Length == 0)
            {
                names.Add(name);
                continue;
            }

            if (!CustomizableFamilies.Contains(name))
            {
                names.Add(name);
                if (!IsIgnoredAugment(augments) && !uncounted.Any(u => u.ItemName == row.ItemName && u.Augments == row.Augments))
                    uncounted.Add(new InvDumpUncounted(row.ItemName, row.Augments));
                continue;
            }

            var (stats, unread) = AugmentParser.Parse(row.Augments);
            if (newCustom.Any(n => SameBase(n.Item, name)
                                   && (string.Equals(n.Item.Source, row.Augments, StringComparison.Ordinal) || SameLines(n.Item, stats, unread))))
                continue;

            var existing = character.CustomItems.FirstOrDefault(c => SameBase(c, name) && string.Equals(c.Source, row.Augments, StringComparison.Ordinal))
                           ?? character.CustomItems.FirstOrDefault(c => SameBase(c, name) && SameLines(c, stats, unread));
            if (existing != null)
            {
                names.Add(existing.Name);
                continue;
            }

            var candidate = new CustomItem { BaseItem = name, Augments = stats, Unread = unread, Source = row.Augments };
            if (unread.Count == 0 && MatchingPreset(shipped, name, candidate) is { } preset)
            {
                names.Add(preset);
                continue;
            }

            candidate.Name = CustomItems.NextName(taken, name);
            taken.Add(candidate.Name);
            newCustom.Add(new InvDumpNewCustom(candidate));
        }

        var known = new HashSet<string>(knownItemNames, StringComparer.OrdinalIgnoreCase);
        known.UnionWith(character.CustomItems.Select(c => c.Name));
        var (toOwn, missing) = OwnAndMissing(character, names, known);
        return new InvDumpImportPlan(toOwn, missing, newCustom, uncounted);
    }

    private static (List<InvDumpOwn> ToOwn, List<string> Missing) OwnAndMissing(
        Character character, IEnumerable<string> matchedNames, IReadOnlySet<string> knownItemNames)
    {
        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var toOwn = new List<InvDumpOwn>();
        foreach (var name in matchedNames)
        {
            if (!found.Add(name)) continue;
            var entry = character.GearOwnership.FirstOrDefault(
                o => string.Equals(o.ItemName, name, StringComparison.OrdinalIgnoreCase));
            if (entry?.Status == GearOwnershipStatus.Owned) continue;
            toOwn.Add(new InvDumpOwn(entry?.ItemName ?? name, entry?.Status));
        }

        var missing = character.GearOwnership
            .Where(o => o.Status == GearOwnershipStatus.Owned
                        && !found.Contains(o.ItemName)
                        && knownItemNames.Contains(o.ItemName))
            .Select(o => o.ItemName)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return (toOwn, missing);
    }

    private static bool SameBase(CustomItem item, string baseName) =>
        string.Equals(item.BaseItem, baseName, StringComparison.OrdinalIgnoreCase);

    private static bool SameLines(CustomItem item, IReadOnlyDictionary<string, double> stats, IReadOnlyList<string> unread) =>
        CustomItems.StatsEqual(item.Augments, stats) && item.Unread.SequenceEqual(unread, StringComparer.Ordinal);

    private static string? MatchingPreset(IReadOnlyList<GearItem> shipped, string baseName, CustomItem candidate)
    {
        if (CustomItems.FindBase(shipped, baseName) is not { } plain) return null;
        var stats = CustomItems.StatsOf(CustomItems.ToGearItem(candidate, plain));
        var prefix = plain.Name + " (";
        return shipped
            .Where(i => i.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .FirstOrDefault(i => CustomItems.StatsEqual(CustomItems.StatsOf(i), stats))?.Name;
    }

    private static bool IsIgnoredAugment(string augments) =>
        PathAugment().IsMatch(augments)
        || EnhancesAugment().IsMatch(augments)
        || augments.StartsWith("System:", StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex(@"^Path: [A-D]$")]
    private static partial Regex PathAugment();

    [GeneratedRegex("""^Enhances ".*" effect$""")]
    private static partial Regex EnhancesAugment();
}
