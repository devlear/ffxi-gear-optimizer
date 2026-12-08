using System.Collections.Generic;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Services.BuffProviders;

public class MonkBuffProvider : IJobBuffProvider
{
    public string JobAbbreviation => "mnk";

    public IEnumerable<BuffDefinition> GetAvailableBuffs(bool isMain, int level)
    {
        var buffs = new List<BuffDefinition>();
        
        if (level >= 10) buffs.Add(new("Focus", "Focus", 10, "Ability"));
        if (level >= 15) buffs.Add(new("Dodge", "Dodge", 15, "Ability"));

        if (isMain)
        {
            if (level >= 77) buffs.Add(new("Footwork", "Footwork", 77, "Ability"));
            if (level >= 87) buffs.Add(new("Impetus", "Impetus", 87, "Ability"));
        }

        return buffs;
    }
}
