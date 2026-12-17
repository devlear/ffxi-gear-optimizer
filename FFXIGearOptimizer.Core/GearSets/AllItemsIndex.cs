using System.Text.RegularExpressions;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;

namespace FFXIGearOptimizer.Core.GearSets;

public sealed record AllItemsRow(string BaseName, string Slot, int IconId, IReadOnlyList<string> Variants);

public enum StatusFilter { All, Owned, WorkingOn, Wanted, Untracked }

public static partial class AllItemsIndex
{
    [GeneratedRegex(@" R\d{1,2}[A-D]?$")]
    private static partial Regex RankSuffix();

    /// <summary>Rows of variants grouped under their base item; <paramref name="baseOf"/> names an item's base item when its name does not (a custom item).</summary>
    public static IReadOnlyList<AllItemsRow> Build(IEnumerable<(string Slot, GearItem Item)> items, Func<GearItem, string?>? baseOf = null)
    {
        var list = items.ToList();
        var names = list.Select(x => x.Item.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return list
            .GroupBy(x => (x.Slot, Base: BaseOf(baseOf?.Invoke(x.Item) ?? x.Item.Name, names)))
            .Select(g =>
            {
                var variants = g.Select(x => x.Item.Name).Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(n => string.Equals(n, g.Key.Base, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                    .ThenBy(n => n, StringComparer.Ordinal)
                    .ToList();
                var icon = g.Select(x => x.Item.IconId).FirstOrDefault(id => id > 0);
                return new AllItemsRow(g.Key.Base, g.Key.Slot, icon, variants);
            })
            .OrderBy(r => r.BaseName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string BaseOf(string name, HashSet<string> names)
    {
        var baseName = SetBonusCatalog.BaseName(name);
        var match = RankSuffix().Match(baseName);
        return match.Success && names.Contains(baseName[..match.Index]) ? baseName[..match.Index] : baseName;
    }

    public static List<AllItemsRow> Filter(IReadOnlyList<AllItemsRow> rows, string? search, IReadOnlySet<string> slots,
        StatusFilter status, Func<string, GearOwnershipStatus?> statusOf)
    {
        var term = search?.Trim();
        return rows.Where(r =>
                (slots.Count == 0 || slots.Contains(r.Slot))
                && (string.IsNullOrEmpty(term) || r.Variants.Any(v => v.Contains(term, StringComparison.OrdinalIgnoreCase)))
                && Matches(r, status, statusOf))
            .ToList();
    }

    public static string VariantLabel(string baseName, string variant)
    {
        if (variant.Length > baseName.Length + 3 && variant.StartsWith(baseName + " (", StringComparison.OrdinalIgnoreCase)
            && variant.EndsWith(')'))
            return variant[(baseName.Length + 2)..^1];
        if (variant.Length > baseName.Length + 1 && variant.StartsWith(baseName + " ", StringComparison.OrdinalIgnoreCase)
            && RankSuffix().IsMatch(variant))
            return variant[(baseName.Length + 1)..];
        return variant;
    }

    private static bool Matches(AllItemsRow row, StatusFilter status, Func<string, GearOwnershipStatus?> statusOf) => status switch
    {
        StatusFilter.All => true,
        StatusFilter.Untracked => row.Variants.All(v => statusOf(v) == null),
        StatusFilter.Owned => row.Variants.Any(v => statusOf(v) == GearOwnershipStatus.Owned),
        StatusFilter.WorkingOn => row.Variants.Any(v => statusOf(v) == GearOwnershipStatus.WorkingOn),
        StatusFilter.Wanted => row.Variants.Any(v => statusOf(v) == GearOwnershipStatus.Wanted),
        _ => true
    };
}
