using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.WeaponSkills.Interfaces;
using FFXIGearOptimizer.Core.WeaponSkills.Models;
using EngineWeaponSkill = FFXIGearOptimizer.Engine.WeaponSkills.WeaponSkill;
using WsKind = FFXIGearOptimizer.Engine.WeaponSkills.WsKind;

namespace FFXIGearOptimizer.Core.WeaponSkills.Services;

/// <summary>The engine's weapon skills (<see cref="EngineHost"/>, GameData.WeaponSkills) as the app's <see cref="WeaponSkill"/> summaries.</summary>
public class WeaponSkillService : IWeaponSkillService
{
    private readonly EngineHost _host;
    private readonly WeaponSkillAccess _access;

    public WeaponSkillService(EngineHost host, WeaponSkillAccess access)
    {
        _host = host;
        _access = access;
    }

    public Task<IEnumerable<WeaponSkill>> GetWeaponSkillsAsync() =>
        Task.FromResult<IEnumerable<WeaponSkill>>((_host.Data.WeaponSkills?.All ?? []).Select(ToApp).ToList());

    public Task<WeaponSkill?> GetWeaponSkillAsync(string name) =>
        Task.FromResult(_host.Data.WeaponSkills?.Find(name) is { } ws ? ToApp(ws) : null);

    private WeaponSkill ToApp(EngineWeaponSkill ws) => new()
    {
        Name = ws.Name,
        WeaponType = ws.WeaponType,
        BaseFtp = ws.Ftp.Select(f => f is { } v ? (double?)(double)v : null).ToArray(),
        FtpReplication = ws.FtpReplicates,
        WscModifiers = ws.Wsc?.ToDictionary(p => p.Key, p => (double)p.Value) ?? new(),
        NumHits = ws.Hits,
        IsMagical = ws.Kind == WsKind.Magical,
        IsHybrid = ws.Kind == WsKind.Hybrid,
        Element = ws.Element?.ToString() ?? "None",
        Skillchain = ws.Skillchain.ToArray(),
        AccessWeapons = _access.AccessWeapons(ws.Name).ToArray(),
    };
}
