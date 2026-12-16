using FFXIGearOptimizer.Core.PlayerConfig;

namespace FFXIGearOptimizer.Core.Inventory;

public sealed record InvDumpOwn(string Name, GearOwnershipStatus? Current);

public sealed record InvDumpImportPlan(IReadOnlyList<InvDumpOwn> ToOwn, IReadOnlyList<string> Missing)
{
    public bool IsEmpty => ToOwn.Count == 0 && Missing.Count == 0;
}

public static class InvDumpImport
{
    public static InvDumpImportPlan Plan(Character character, IEnumerable<string> matchedNames, IReadOnlySet<string> knownItemNames)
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

        return new InvDumpImportPlan(toOwn, missing);
    }
}
