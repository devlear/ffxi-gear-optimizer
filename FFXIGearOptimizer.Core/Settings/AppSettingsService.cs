using System.Text.Json;
using FFXIGearOptimizer.Core.Data.UserData;

namespace FFXIGearOptimizer.Core.Settings;

/// <summary>App settings as one JSON document under the saved-data key <c>settings</c>.</summary>
public class AppSettingsService
{
    public const string Key = "settings";

    private readonly IUserDataStore _store;
    private static readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = true };

    public AppSettingsService(IUserDataStore store)
    {
        _store = store;
    }

    public async Task<string?> GetGearSwapFolderAsync()
    {
        var settings = await LoadAsync();
        return string.IsNullOrEmpty(settings.GearSwapFolder) ? null : settings.GearSwapFolder;
    }

    public async Task SetGearSwapFolderAsync(string folder)
    {
        var settings = await LoadAsync();
        settings.GearSwapFolder = folder;
        await SaveAsync(settings);
    }

    private async Task<AppSettings> LoadAsync()
    {
        try
        {
            var json = await _store.GetAsync(Key);
            if (json == null) return new AppSettings();
            return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
        }
        catch { return new AppSettings(); }
    }

    private async Task SaveAsync(AppSettings settings)
    {
        var json = JsonSerializer.Serialize(settings, _jsonOptions);
        await _store.SetAsync(Key, json);
    }
}
