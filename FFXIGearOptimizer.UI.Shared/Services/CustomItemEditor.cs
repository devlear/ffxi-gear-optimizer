using FFXIGearOptimizer.Core.Gear.Custom;
using FFXIGearOptimizer.Core.GearSets.Saved;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;

namespace FFXIGearOptimizer.UI.Shared.Services;

public sealed class CustomItemEditor(CharacterState characters, SavedGearSetRepository savedSets, CharacterGearCatalog catalog, PlayerState player)
{
    public async Task<string?> SaveAsync(Character character, CustomItem item)
    {
        var before = Snapshot.Of(character);
        var oldName = character.CustomItems.FirstOrDefault(c => c.Id == item.Id)?.Name;
        var renamed = oldName != null && !string.Equals(oldName, item.Name, StringComparison.Ordinal);
        var setsRenamed = false;
        try
        {
            CharacterState.SaveCustomItem(character, item);
            if (renamed)
            {
                await savedSets.RenameItemForAsync(character.Id, oldName!, item.Name);
                setsRenamed = true;
            }
            await PersistAsync();
        }
        catch (Exception ex)
        {
            before.Restore(character);
            if (setsRenamed)
                try { await savedSets.RenameItemForAsync(character.Id, item.Name, oldName!); }
                catch (Exception) { }
            return $"Could not save \"{item.Name}\": {ex.Message}";
        }

        var renames = renamed
            ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [oldName!] = item.Name }
            : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        return await RefreshAsync(character, before.CustomNames, renames);
    }

    public async Task<string?> DeleteAsync(Character character, Guid id)
    {
        var before = Snapshot.Of(character);
        var name = character.CustomItems.FirstOrDefault(c => c.Id == id)?.Name ?? "";
        try
        {
            CharacterState.DeleteCustomItem(character, id);
            await PersistAsync();
        }
        catch (Exception ex)
        {
            before.Restore(character);
            return $"Could not delete \"{name}\": {ex.Message}";
        }
        return await RefreshAsync(character, before.CustomNames, new Dictionary<string, string>());
    }

    public static int RefreshEquipped(PlayerState player, IReadOnlyDictionary<string, string> renames,
        IReadOnlyCollection<string> customNamesBefore, IEnumerable<GearItem> customGear)
    {
        var current = new Dictionary<string, GearItem>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in customGear) current.TryAdd(item.Name, item);
        var wasCustom = new HashSet<string>(customNamesBefore, StringComparer.OrdinalIgnoreCase);

        var changed = 0;
        foreach (var slot in player.Equipment.Values)
        {
            if (slot.EquippedItem is not { } equipped || !wasCustom.Contains(equipped.Name)) continue;
            var name = renames.TryGetValue(equipped.Name, out var to) ? to : equipped.Name;
            if (!current.TryGetValue(name, out var fresh) || fresh == equipped) continue;
            slot.EquippedItem = fresh;
            changed++;
        }
        return changed;
    }

    private async Task PersistAsync()
    {
        await characters.SaveAsync();
        if (characters.SaveError is { } error) throw new InvalidOperationException(error);
    }

    private async Task<string?> RefreshAsync(Character character, IReadOnlyCollection<string> customNamesBefore,
        IReadOnlyDictionary<string, string> renames)
    {
        if (!ReferenceEquals(character, characters.ActiveCharacter)) return null;
        try
        {
            catalog.Refresh();
            var gear = (await catalog.CustomEntriesAsync()).Select(e => e.Item);
            RefreshEquipped(player, renames, customNamesBefore, gear);
            return null;
        }
        catch (Exception ex)
        {
            return $"Saved, but the equipped gear could not be updated: {ex.Message}";
        }
    }

    private sealed record Snapshot(
        List<CustomItem> CustomItems, List<(GearPieceOwnership Entry, string ItemName)> Ownership, List<string> Ignored)
    {
        public IReadOnlyCollection<string> CustomNames => CustomItems.Select(c => c.Name).ToList();

        public static Snapshot Of(Character c) => new(
            [.. c.CustomItems],
            c.GearOwnership.Select(o => (o, o.ItemName)).ToList(),
            [.. c.IgnoredItems]);

        public void Restore(Character c)
        {
            c.CustomItems.Clear();
            c.CustomItems.AddRange(CustomItems);
            foreach (var (entry, name) in Ownership) entry.ItemName = name;
            c.GearOwnership.Clear();
            c.GearOwnership.AddRange(Ownership.Select(o => o.Entry));
            c.IgnoredItems.Clear();
            c.IgnoredItems.AddRange(Ignored);
        }
    }
}
