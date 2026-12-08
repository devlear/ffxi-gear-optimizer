using FFXIGearOptimizer.Core.WeaponSkills.Models;

namespace FFXIGearOptimizer.Core.WeaponSkills.Interfaces;

/// <summary>The weapon skills the engine knows (its weaponskills.json), for lists and the WS details the UI shows.</summary>
public interface IWeaponSkillService
{
    Task<IEnumerable<WeaponSkill>> GetWeaponSkillsAsync();
    Task<WeaponSkill?> GetWeaponSkillAsync(string name);
}
