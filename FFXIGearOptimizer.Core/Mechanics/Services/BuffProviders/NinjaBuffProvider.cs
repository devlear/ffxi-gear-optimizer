using System.Collections.Generic;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Services.BuffProviders;

public class NinjaBuffProvider : IJobBuffProvider
{
    public string JobAbbreviation => "nin";

    public IEnumerable<BuffDefinition> GetAvailableBuffs(bool isMain, int level)
    {
        var buffs = new List<BuffDefinition>();
        
        if (isMain)
        {
            if (level >= 60) buffs.Add(new("Innin", "Innin", 60, "Ability"));
            if (level >= 60) buffs.Add(new("Yonin", "Yonin", 60, "Ability"));
            if (level >= 95) buffs.Add(new("Sange", "Sange", 95, "Ability"));
            if (level >= 77) buffs.Add(new("Futae", "Futae", 77, "Ability"));
        }

        return buffs;
    }
}
