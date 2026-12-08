using System.Collections.Generic;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Services.BuffProviders;

public class BlackMageBuffProvider : IJobBuffProvider
{
    public string JobAbbreviation => "blm";

    public IEnumerable<BuffDefinition> GetAvailableBuffs(bool isMain, int level)
    {
        var buffs = new List<BuffDefinition>();
        
        if (isMain)
        {
            if (level >= 1) buffs.Add(new("Manafont", "Manafont", 1, "Ability"));
            if (level >= 87) buffs.Add(new("Manawell", "Manawell", 87, "Ability"));
        }

        return buffs;
    }
}
