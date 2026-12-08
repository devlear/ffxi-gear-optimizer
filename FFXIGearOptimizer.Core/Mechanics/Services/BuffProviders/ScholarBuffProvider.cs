using System.Collections.Generic;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Services.BuffProviders;

public class ScholarBuffProvider : IJobBuffProvider
{
    public string JobAbbreviation => "sch";

    public IEnumerable<BuffDefinition> GetAvailableBuffs(bool isMain, int level)
    {
        var buffs = new List<BuffDefinition>();
        
        if (level >= 80) buffs.Add(new("Protect V", "ProtectV", 80, "Magic"));
        if (level >= 80) buffs.Add(new("Shell V", "ShellV", 80, "Magic"));
        if (level >= 20) buffs.Add(new("Storm", "Storm", 20, "Magic"));
        if (level >= 99) buffs.Add(new("Storm II", "Storm2", 99, "Magic"));

        if (isMain)
        {
            if (level >= 99) buffs.Add(new("Embrava", "Embrava", 99, "Ability"));
        }

        return buffs;
    }
}
