using System.Collections.Generic;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Services.BuffProviders;

public class RedMageBuffProvider : IJobBuffProvider
{
    public string JobAbbreviation => "rdm";

    public IEnumerable<BuffDefinition> GetAvailableBuffs(bool isMain, int level)
    {
        var buffs = new List<BuffDefinition>();
        
        if (level >= 48) buffs.Add(new("Haste", "Haste", 48, "Magic"));
        if (level >= 96) buffs.Add(new("Haste II", "Haste2", 96, "Magic"));
        if (level >= 48) buffs.Add(new("Flurry", "Flurry", 48, "Magic"));
        if (level >= 96) buffs.Add(new("Flurry II", "Flurry2", 96, "Magic"));
        if (level >= 33) buffs.Add(new("Phalanx", "Phalanx", 33, "Magic"));
        if (level >= 75) buffs.Add(new("Phalanx II", "Phalanx2", 75, "Magic"));
        if (level >= 77) buffs.Add(new("Protect V", "ProtectV", 77, "Magic"));
        if (level >= 77) buffs.Add(new("Shell V", "ShellV", 77, "Magic"));

        if (isMain)
        {
            if (level >= 1) buffs.Add(new("Chainspell", "Chainspell", 1, "Ability"));
            if (level >= 40) buffs.Add(new("Composure", "Composure", 40, "Ability"));
            if (level >= 96) buffs.Add(new("Temper II", "Temper2", 96, "Ability"));
        }

        return buffs;
    }
}
