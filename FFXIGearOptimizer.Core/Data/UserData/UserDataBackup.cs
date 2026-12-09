using System.Text.Json;
using System.Text.Json.Nodes;
using FFXIGearOptimizer.Core.Data;
using FFXIGearOptimizer.Core.GearSets.Saved;
using FFXIGearOptimizer.Core.Services;
using FFXIGearOptimizer.Core.Settings;

namespace FFXIGearOptimizer.Core.Data.UserData;

public sealed record BackupSummary(int Version, DateTimeOffset? ExportedAt, int Characters, int Profiles, bool HasSettings, int GearSets = 0);

public sealed class BackupFormatException(string message, Exception? inner = null) : Exception(message, inner);

public sealed class UserDataBackup(IUserDataStore store)
{
    public const string Format = "ffxi-gear-optimizer-backup";
    public const int CurrentVersion = 1;

    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    private static readonly string[] SingleKeys = [CharacterRepository.Key, CharacterRepository.ActiveKey, AppSettingsService.Key, SavedGearSetRepository.Key];

    public async Task<string> ExportAsync(DateTimeOffset exportedAt, CancellationToken ct = default)
    {
        var documents = new JsonObject();
        foreach (var key in await BackedUpKeysAsync(ct))
        {
            var json = await store.GetAsync(key, ct);
            if (json is null) continue;
            documents[key] = ParseDocument(json, key);
        }

        var root = new JsonObject
        {
            ["format"] = Format,
            ["version"] = CurrentVersion,
            ["exportedAt"] = exportedAt.ToString("O"),
            ["documents"] = documents,
        };
        return root.ToJsonString(WriteOptions);
    }

    public static BackupSummary Read(string fileContents) => Summarize(Parse(fileContents));

    public async Task<BackupSummary> ImportAsync(string fileContents, CancellationToken ct = default)
    {
        var backup = Parse(fileContents);

        foreach (var key in await BackedUpKeysAsync(ct))
            await store.DeleteAsync(key, ct);

        foreach (var (key, value) in backup.Documents)
            await store.SetAsync(key, value!.ToJsonString(WriteOptions), ct);

        return Summarize(backup);
    }

    private sealed record ParsedBackup(int Version, DateTimeOffset? ExportedAt, JsonObject Documents);

    private static ParsedBackup Parse(string fileContents)
    {
        JsonNode? node;
        try
        {
            node = JsonNode.Parse(fileContents);
        }
        catch (JsonException ex)
        {
            throw new BackupFormatException("This file isn't a backup from FFXI Gear Optimizer: it isn't valid JSON.", ex);
        }

        if (node is not JsonObject root || root["format"]?.GetValueKind() != JsonValueKind.String
            || root["format"]!.GetValue<string>() != Format)
            throw new BackupFormatException("This file isn't a backup from FFXI Gear Optimizer.");

        if (root["version"] is not JsonValue versionNode || !versionNode.TryGetValue(out int version) || version < 1)
            throw new BackupFormatException("This backup has no valid version number.");
        if (version > CurrentVersion)
            throw new BackupFormatException(
                $"This backup was made by a newer version of FFXI Gear Optimizer (backup version {version}; this site reads up to {CurrentVersion}). Reload the page to get the latest version and try again.");

        root = Migrate(root, version);

        if (root["documents"] is not JsonObject documents)
            throw new BackupFormatException("This backup has no saved data in it.");

        foreach (var (key, value) in documents)
        {
            if (!IsBackedUpKey(key))
                throw new BackupFormatException($"This backup holds an unknown entry \"{key}\".");
            if (value is null)
                throw new BackupFormatException($"The backup entry \"{key}\" is empty.");
        }

        if (documents[CharacterRepository.Key] is { } characters && characters is not JsonArray)
            throw new BackupFormatException("The characters in this backup aren't a list.");
        if (documents[SavedGearSetRepository.Key] is { } gearSets && gearSets is not JsonArray)
            throw new BackupFormatException("The saved gear sets in this backup aren't a list.");

        DateTimeOffset? exportedAt = root["exportedAt"] is JsonValue at && at.TryGetValue(out string? text)
            && DateTimeOffset.TryParse(text, out var parsed) ? parsed : null;

        return new ParsedBackup(version, exportedAt, documents);
    }

    private static JsonObject Migrate(JsonObject root, int version)
    {
        return root;
    }

    private static BackupSummary Summarize(ParsedBackup backup) => new(
        backup.Version,
        backup.ExportedAt,
        backup.Documents[CharacterRepository.Key] is JsonArray characters ? characters.Count : 0,
        backup.Documents.Count(d => d.Key.StartsWith(ProfileService.KeyPrefix, StringComparison.Ordinal)),
        backup.Documents.ContainsKey(AppSettingsService.Key),
        backup.Documents[SavedGearSetRepository.Key] is JsonArray gearSets ? gearSets.Count : 0);

    private async Task<IReadOnlyList<string>> BackedUpKeysAsync(CancellationToken ct)
    {
        var keys = new List<string>(SingleKeys);
        keys.AddRange(await store.ListKeysAsync(ProfileService.KeyPrefix, ct));
        return keys;
    }

    private static bool IsBackedUpKey(string key) =>
        SingleKeys.Contains(key)
        || (key.StartsWith(ProfileService.KeyPrefix, StringComparison.Ordinal) && key.Length > ProfileService.KeyPrefix.Length);

    private static JsonNode ParseDocument(string json, string key)
    {
        try
        {
            return JsonNode.Parse(json) ?? throw new BackupFormatException($"Saved data \"{key}\" is empty.");
        }
        catch (JsonException ex)
        {
            throw new BackupFormatException($"Saved data \"{key}\" couldn't be read, so it can't be exported.", ex);
        }
    }
}
