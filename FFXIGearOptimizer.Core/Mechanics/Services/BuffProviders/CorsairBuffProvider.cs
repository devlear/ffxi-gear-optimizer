using System.Collections.Generic;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Services.BuffProviders;

public class CorsairBuffProvider : IJobBuffProvider
{
    public string JobAbbreviation => "cor";

    public IEnumerable<BuffDefinition> GetAvailableBuffs(bool isMain, int level)
    {
        var buffs = new List<BuffDefinition>();
        
        if (isMain)
        {
            if (level >= 95) buffs.Add(new("Triple Shot", "TripleShot", 95, "Ability"));
        }

        return buffs;
    }
}
