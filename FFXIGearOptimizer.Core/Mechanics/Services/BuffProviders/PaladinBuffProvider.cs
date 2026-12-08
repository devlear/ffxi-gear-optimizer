using System.Collections.Generic;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Services.BuffProviders;

public class PaladinBuffProvider : IJobBuffProvider
{
    public string JobAbbreviation => "pld";

    public IEnumerable<BuffDefinition> GetAvailableBuffs(bool isMain, int level)
    {
        var buffs = new List<BuffDefinition>();
        
        if (level >= 90) buffs.Add(new("Protect V", "ProtectV", 90, "Magic"));
        if (level >= 68) buffs.Add(new("Shell IV", "ShellIV", 68, "Magic"));

        if (isMain)
        {
            if (level >= 95) buffs.Add(new("Divine Emblem", "DivineEmblem", 95, "Ability"));
            if (level >= 99) buffs.Add(new("Enlight II", "Enlight2", 99, "Ability"));
        }

        return buffs;
    }
}
