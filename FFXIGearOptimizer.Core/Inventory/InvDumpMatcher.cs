using System.Text.RegularExpressions;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Inventory;

public sealed partial class InvDumpMatcher
{
    private readonly Dictionary<string, string> _names = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<(int Rank, char? Letter, string Name)>> _ranked = new(StringComparer.OrdinalIgnoreCase);

    public InvDumpMatcher(IEnumerable<GearItem> items)
    {
        foreach (var item in items)
        {
            if (string.IsNullOrEmpty(item.Name)) continue;
            _names.TryAdd(item.Name, item.Name);
            if (!string.IsNullOrEmpty(item.Name2)) _names.TryAdd(item.Name2, item.Name);
            foreach (var alias in item.Aliases ?? []) _names.TryAdd(alias, item.Name);

            AddRanked(item.Name, item.Name);
            if (!string.IsNullOrEmpty(item.Name2)) AddRanked(item.Name2, item.Name);
        }
    }

    public string? Match(InvDumpRow row)
    {
        if (!_names.TryGetValue(row.ItemName, out var name)
            && (row.ItemNameLog.Length == 0 || !_names.TryGetValue(row.ItemNameLog, out name)))
            return null;
        if (row.Rank is not { } rank) return name;

        var baseName = RankOf(name) is { } parsed ? parsed.Base : name;
        if (!_ranked.TryGetValue(baseName, out var variants)) return name;

        var letter = PathOf(row.Augments);
        var pick = variants
            .Where(v => v.Rank <= rank && (v.Letter == null || v.Letter == letter))
            .OrderByDescending(v => v.Rank)
            .ThenByDescending(v => v.Letter != null)
            .FirstOrDefault();
        return pick.Name ?? (_names.TryGetValue(baseName, out var b) ? b : name);
    }

    private void AddRanked(string label, string name)
    {
        if (RankOf(label) is not { } r) return;
        if (!_ranked.TryGetValue(r.Base, out var list)) _ranked[r.Base] = list = new();
        if (!list.Any(v => v.Rank == r.Rank && v.Letter == r.Letter)) list.Add((r.Rank, r.Letter, name));
    }

    private static (string Base, int Rank, char? Letter)? RankOf(string label)
    {
        var m = RankPattern().Match(label);
        if (!m.Success) return null;
        var rank = int.Parse(m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value);
        char? letter = m.Groups[4].Success ? char.ToUpperInvariant(m.Groups[4].Value[0]) : null;
        return (m.Groups[1].Value, rank, letter);
    }

    private static char? PathOf(string augments)
    {
        var m = PathPattern().Match(augments);
        return m.Success ? char.ToUpperInvariant(m.Groups[1].Value[0]) : null;
    }

    [GeneratedRegex(@"^(.*?) (?:\(R(\d+)\)|R(\d+)([A-D])?)$", RegexOptions.IgnoreCase)]
    private static partial Regex RankPattern();

    [GeneratedRegex(@"Path:\s*([A-D])", RegexOptions.IgnoreCase)]
    private static partial Regex PathPattern();
}
