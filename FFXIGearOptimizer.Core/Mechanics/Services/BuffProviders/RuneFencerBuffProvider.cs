using System.Collections.Generic;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Services.BuffProviders;

public class RuneFencerBuffProvider : IJobBuffProvider
{
    public string JobAbbreviation => "run";

    public IEnumerable<BuffDefinition> GetAvailableBuffs(bool isMain, int level)
    {
        var buffs = new List<BuffDefinition>();
        
        if (level >= 70) buffs.Add(new("Protect IV", "ProtectIV", 70, "Magic"));
        if (level >= 86) buffs.Add(new("Shell V", "ShellV", 86, "Magic"));
        if (level >= 5) buffs.Add(new("Swordplay", "Swordplay", 5, "Ability"));

        if (isMain)
        {
            if (level >= 85) buffs.Add(new("Temper", "Temper", 85, "Ability"));
        }

        return buffs;
    }
}
