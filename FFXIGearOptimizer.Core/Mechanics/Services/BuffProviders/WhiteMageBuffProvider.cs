using System.Collections.Generic;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Services.BuffProviders;

public class WhiteMageBuffProvider : IJobBuffProvider
{
    public string JobAbbreviation => "whm";

    public IEnumerable<BuffDefinition> GetAvailableBuffs(bool isMain, int level)
    {
        var buffs = new List<BuffDefinition>();
        
        if (level >= 40) buffs.Add(new("Haste", "Haste", 40, "Magic"));
        if (level >= 76) buffs.Add(new("Protect V", "ProtectV", 76, "Magic"));
        if (level >= 76) buffs.Add(new("Shell V", "ShellV", 76, "Magic"));
        if (level >= 21) buffs.Add(new("Boost-STR", "BoostStr", 21, "Magic"));

        return buffs;
    }
}
