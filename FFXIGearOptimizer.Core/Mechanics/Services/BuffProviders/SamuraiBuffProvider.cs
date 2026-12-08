using System.Collections.Generic;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Services.BuffProviders;

public class SamuraiBuffProvider : IJobBuffProvider
{
    public string JobAbbreviation => "sam";

    public IEnumerable<BuffDefinition> GetAvailableBuffs(bool isMain, int level)
    {
        var buffs = new List<BuffDefinition>();
        
        if (level >= 25) buffs.Add(new("Hasso", "Hasso", 25, "Ability"));
        if (level >= 35) buffs.Add(new("Seigan", "Seigan", 35, "Ability"));
        if (level >= 30) buffs.Add(new("Meditate", "Meditate", 30, "Ability"));

        return buffs;
    }
}
