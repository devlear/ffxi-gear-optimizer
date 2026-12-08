// FFXIGearOptimizer.Core/Data/CharacterRepository.cs
using FFXIGearOptimizer.Core.Data.UserData;
using FFXIGearOptimizer.Core.PlayerConfig;
using System.Text.Json;

namespace FFXIGearOptimizer.Core.Data;

/// <summary>Characters as one JSON document under the saved-data key <c>characters</c>.</summary>
public class CharacterRepository
{
    public const string Key = "characters";

    private readonly IUserDataStore _store;
    private static readonly JsonSerializerOptions _options = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

    public CharacterRepository(IUserDataStore store)
    {
        _store = store;
    }

    public async Task<List<Character>> GetAllAsync()
    {
        var json = await _store.GetAsync(Key);
        if (json == null) return new List<Character>();
        var characters = JsonSerializer.Deserialize<List<Character>>(json, _options) ?? new List<Character>();
        MarkUnversionedAsV1(json, characters);
        return characters;
    }

    /// <summary>
    /// A character saved before <see cref="Character.SchemaVersion"/> existed has no such property, and deserializing
    /// would leave the new-character default (current version); set those to 1 so the load migrates them.
    /// </summary>
    private static void MarkUnversionedAsV1(string json, List<Character> characters)
    {
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return;
        var i = 0;
        foreach (var element in doc.RootElement.EnumerateArray())
        {
            if (i >= characters.Count) break;
            var hasVersion = element.ValueKind == JsonValueKind.Object && element.EnumerateObject()
                .Any(p => string.Equals(p.Name, nameof(Character.SchemaVersion), StringComparison.OrdinalIgnoreCase));
            if (!hasVersion) characters[i].SchemaVersion = 1;
            i++;
        }
    }

    /// <summary>Throws <see cref="UserDataStoreException"/> when the store cannot save.</summary>
    public async Task SaveAsync(List<Character> characters)
    {
        var json = JsonSerializer.Serialize(characters, _options);
        await _store.SetAsync(Key, json);
    }

    /// <summary>The saved-data key of the last active character (<see cref="ActiveCharacterSelection"/>).</summary>
    public const string ActiveKey = "active-character";

    /// <summary>The last active character and main job; null when none was saved or the document can't be read.</summary>
    public async Task<ActiveCharacterSelection?> GetActiveAsync()
    {
        var json = await _store.GetAsync(ActiveKey);
        if (json == null) return null;
        try
        {
            return JsonSerializer.Deserialize<ActiveCharacterSelection>(json, _options);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Saves the active character and main job (<paramref name="selection"/>); null records "no character".
    /// Throws <see cref="UserDataStoreException"/> when the store cannot save.
    /// </summary>
    public async Task SaveActiveAsync(ActiveCharacterSelection? selection)
    {
        var json = JsonSerializer.Serialize(selection ?? new ActiveCharacterSelection(null, null), _options);
        await _store.SetAsync(ActiveKey, json);
    }
}

/// <summary>The active character (<see cref="Character.Id"/>, null for no character) and its main job id.</summary>
public sealed record ActiveCharacterSelection(Guid? CharacterId, string? JobId);
