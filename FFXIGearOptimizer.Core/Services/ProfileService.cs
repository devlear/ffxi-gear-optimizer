using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using FFXIGearOptimizer.Core.Data.UserData;
using FFXIGearOptimizer.Core.PlayerConfig;

namespace FFXIGearOptimizer.Core.Services;

public class PlayerProfileDto
{
    public string MainJob { get; set; } = "war";
    public string SubJob { get; set; } = "thf";
    public int MainJobLevel { get; set; } = 99;
    public int SubJobLevel { get; set; } = 49;
    public int MasterLevel { get; set; } = 0;
    public int JobPoints { get; set; } = 0;
    public int MeritHP { get; set; } = 45;
    public int MeritMP { get; set; } = 0;
    public int MeritSTR { get; set; } = 15;
    public int MeritDEX { get; set; } = 15;
    public int MeritVIT { get; set; } = 15;
    public int MeritAGI { get; set; } = 15;
    public int MeritINT { get; set; } = 15;
    public int MeritMND { get; set; } = 15;
    public int MeritCHR { get; set; } = 15;
    public int MeritCritRate { get; set; } = 5;
}

/// <summary>Player profiles as JSON documents under the saved-data keys <c>profiles/&lt;name&gt;</c>.</summary>
public class ProfileService
{
    public const string KeyPrefix = "profiles/";

    private readonly IUserDataStore _store;

    public ProfileService(IUserDataStore store)
    {
        _store = store;
    }

    public async Task SaveProfileAsync(string name, PlayerState state)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Profile name cannot be empty", nameof(name));

        var dto = new PlayerProfileDto
        {
            MainJob = state.MainJob,
            SubJob = state.SubJob,
            MainJobLevel = state.MainJobLevel,
            SubJobLevel = state.SubJobLevel,
            MasterLevel = state.MasterLevel,
            JobPoints = state.JobPoints,
            MeritHP = state.MeritHP,
            MeritMP = state.MeritMP,
            MeritSTR = state.MeritSTR,
            MeritDEX = state.MeritDEX,
            MeritVIT = state.MeritVIT,
            MeritAGI = state.MeritAGI,
            MeritINT = state.MeritINT,
            MeritMND = state.MeritMND,
            MeritCHR = state.MeritCHR,
            MeritCritRate = state.MeritCritRate
        };

        var json = JsonSerializer.Serialize(dto, new JsonSerializerOptions { WriteIndented = true });
        await _store.SetAsync(KeyPrefix + name, json);
    }

    public async Task LoadProfileAsync(string name, PlayerState state)
    {
        var json = await _store.GetAsync(KeyPrefix + name);
        if (json == null) return;

        var dto = JsonSerializer.Deserialize<PlayerProfileDto>(json);
        if (dto != null)
        {
            state.MainJob = dto.MainJob;
            state.SubJob = dto.SubJob;
            state.MainJobLevel = dto.MainJobLevel;
            state.SubJobLevel = dto.SubJobLevel;
            state.MasterLevel = dto.MasterLevel;
            state.JobPoints = dto.JobPoints;
            state.MeritHP = dto.MeritHP;
            state.MeritMP = dto.MeritMP;
            state.MeritSTR = dto.MeritSTR;
            state.MeritDEX = dto.MeritDEX;
            state.MeritVIT = dto.MeritVIT;
            state.MeritAGI = dto.MeritAGI;
            state.MeritINT = dto.MeritINT;
            state.MeritMND = dto.MeritMND;
            state.MeritCHR = dto.MeritCHR;
            state.MeritCritRate = dto.MeritCritRate;
        }
    }

    /// <summary>
    /// Names of the saved profiles. Async replacement for the former synchronous <c>GetAvailableProfiles()</c>
    /// (no caller used it; saved data is never read synchronously).
    /// </summary>
    public async Task<string[]> GetAvailableProfilesAsync()
    {
        var keys = await _store.ListKeysAsync(KeyPrefix);
        return keys.Select(k => k[KeyPrefix.Length..])
                   .Where(n => n.Length > 0 && !n.Contains('/'))
                   .ToArray();
    }
}
