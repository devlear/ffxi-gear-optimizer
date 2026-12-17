using System.Text.Json;
using FFXIGearOptimizer.Core.Data.UserData;

namespace FFXIGearOptimizer.Core.GearSets.Saved;

public class SavedGearSetRepository
{
    public const string Key = "gear-sets";

    private readonly IUserDataStore _store;
    private static readonly JsonSerializerOptions _options = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

    public SavedGearSetRepository(IUserDataStore store)
    {
        _store = store;
    }

    public async Task<List<SavedGearSet>> GetAllAsync()
    {
        var json = await _store.GetAsync(Key);
        if (json == null) return new List<SavedGearSet>();
        var sets = JsonSerializer.Deserialize<List<SavedGearSet>>(json, _options) ?? new List<SavedGearSet>();
        foreach (var set in sets)
            set.Slots = new Dictionary<string, string?>(set.Slots ?? new(), StringComparer.OrdinalIgnoreCase);
        return sets;
    }

    public async Task<List<SavedGearSet>> GetForAsync(Guid? characterId, string mainJob)
    {
        var sets = await GetAllAsync();
        return sets.Where(s => s.BelongsTo(characterId, mainJob))
                   .OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
                   .ToList();
    }

    public async Task<bool> SaveAsync(SavedGearSet set)
    {
        ArgumentNullException.ThrowIfNull(set);
        set.Name = (set.Name ?? "").Trim();
        if (set.Name.Length == 0) throw new ArgumentException("Set name cannot be empty", nameof(set));
        if (string.IsNullOrWhiteSpace(set.MainJob)) throw new ArgumentException("Set main job cannot be empty", nameof(set));

        var sets = await GetAllAsync();
        var replaced = sets.RemoveAll(s => s.SameSetAs(set)) > 0;
        sets.Add(set);
        await WriteAsync(sets);
        return replaced;
    }

    public async Task<bool> DeleteAsync(Guid? characterId, string mainJob, string name)
    {
        var sets = await GetAllAsync();
        var removed = sets.RemoveAll(s => s.BelongsTo(characterId, mainJob)
            && string.Equals(s.Name, name?.Trim(), StringComparison.OrdinalIgnoreCase)) > 0;
        if (removed) await WriteAsync(sets);
        return removed;
    }

    /// <summary>Renames an item in every saved set of one character, any job, and saves if anything changed.</summary>
    public async Task<int> RenameItemForAsync(Guid characterId, string from, string to)
    {
        var sets = await GetAllAsync();
        var changed = SavedGearSet.RenameItem(sets.Where(s => s.CharacterId == characterId), from, to);
        if (changed > 0) await WriteAsync(sets);
        return changed;
    }

    /// <summary>How many of one character's saved sets, any job, hold the item.</summary>
    public async Task<int> SetsUsingAsync(Guid characterId, string name)
    {
        var sets = await GetAllAsync();
        return sets.Count(s => s.CharacterId == characterId && SavedGearSet.CountUses([s], name) > 0);
    }

    private Task WriteAsync(List<SavedGearSet> sets) => _store.SetAsync(Key, JsonSerializer.Serialize(sets, _options));
}
