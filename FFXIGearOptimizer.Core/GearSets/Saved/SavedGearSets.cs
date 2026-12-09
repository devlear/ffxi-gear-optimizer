using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;

namespace FFXIGearOptimizer.Core.GearSets.Saved;

public static class SavedGearSets
{
    public static SavedGearSet Capture(string name, PlayerState state, Guid? characterId, DateTimeOffset savedAt)
    {
        ArgumentNullException.ThrowIfNull(state);
        return new SavedGearSet
        {
            Name = (name ?? "").Trim(),
            MainJob = state.MainJob,
            SubJob = state.SubJob,
            CharacterId = characterId,
            SavedAt = savedAt,
            Slots = state.Equipment.ToDictionary(kv => kv.Key, kv => kv.Value.EquippedItem?.Name, StringComparer.OrdinalIgnoreCase),
        };
    }

    public static IReadOnlyList<string> Apply(SavedGearSet set, PlayerState state, IEnumerable<GearItem> catalog)
    {
        ArgumentNullException.ThrowIfNull(set);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(catalog);

        var lookup = BuildLookup(catalog);
        var missing = new List<string>();
        foreach (var (slotKey, slot) in state.Equipment)
        {
            if (slot.IsLocked) continue;
            var itemName = set.Slots.TryGetValue(slotKey, out var n) ? n : null;
            if (string.IsNullOrWhiteSpace(itemName))
            {
                slot.EquippedItem = null;
                continue;
            }
            if (lookup.TryGetValue(itemName, out var item))
            {
                slot.EquippedItem = item;
            }
            else
            {
                slot.EquippedItem = null;
                missing.Add(itemName);
            }
        }
        return missing;
    }

    private static Dictionary<string, GearItem> BuildLookup(IEnumerable<GearItem> catalog)
    {
        var items = catalog.ToList();
        var lookup = new Dictionary<string, GearItem>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
            if (!string.IsNullOrEmpty(item.Name)) lookup.TryAdd(item.Name, item);
        foreach (var item in items)
        {
            if (!string.IsNullOrEmpty(item.Name2)) lookup.TryAdd(item.Name2, item);
            foreach (var alias in item.Aliases ?? [])
                if (!string.IsNullOrEmpty(alias)) lookup.TryAdd(alias, item);
        }
        return lookup;
    }
}
