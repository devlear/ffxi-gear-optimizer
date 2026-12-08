using System.Collections.Generic;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Services.BuffProviders;

public class DarkKnightBuffProvider : IJobBuffProvider
{
    public string JobAbbreviation => "drk";

    public IEnumerable<BuffDefinition> GetAvailableBuffs(bool isMain, int level)
    {
        var buffs = new List<BuffDefinition>();
        
        if (level >= 5) buffs.Add(new("Last Resort", "LastResort", 5, "Ability"));

        if (isMain)
        {
            if (level >= 99) buffs.Add(new("Endark II", "Endark2", 99, "Ability"));
        }

        return buffs;
    }
}
