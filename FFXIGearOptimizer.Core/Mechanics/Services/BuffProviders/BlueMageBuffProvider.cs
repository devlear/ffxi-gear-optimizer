using System.Collections.Generic;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Services.BuffProviders;

public class BlueMageBuffProvider : IJobBuffProvider
{
    public string JobAbbreviation => "blu";

    public IEnumerable<BuffDefinition> GetAvailableBuffs(bool isMain, int level)
    {
        var buffs = new List<BuffDefinition>();
        
        if (level >= 99) buffs.Add(new("Mighty Guard", "MightyGuard", 99, "Ability"));

        return buffs;
    }
}
