using System.Collections.Generic;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Services.BuffProviders;

public class BeastmasterBuffProvider : IJobBuffProvider
{
    public string JobAbbreviation => "bst";

    public IEnumerable<BuffDefinition> GetAvailableBuffs(bool isMain, int level)
    {
        var buffs = new List<BuffDefinition>();
        
        if (isMain)
        {
            if (level >= 1) buffs.Add(new("Rage", "Rage", 1, "Ability"));
            if (level >= 1) buffs.Add(new("Frenzied Rage", "FrenziedRage", 1, "Ability"));
        }

        return buffs;
    }
}
