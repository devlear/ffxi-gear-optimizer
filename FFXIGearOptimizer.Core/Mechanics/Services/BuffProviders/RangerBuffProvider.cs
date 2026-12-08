using System.Collections.Generic;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Services.BuffProviders;

public class RangerBuffProvider : IJobBuffProvider
{
    public string JobAbbreviation => "rng";

    public IEnumerable<BuffDefinition> GetAvailableBuffs(bool isMain, int level)
    {
        var buffs = new List<BuffDefinition>();
        
        if (level >= 1) buffs.Add(new("Sharpshot", "Sharpshot", 1, "Ability"));
        if (level >= 30) buffs.Add(new("Barrage", "Barrage", 30, "Ability"));

        if (isMain)
        {
            if (level >= 15) buffs.Add(new("Velocity Shot", "VelocityShot", 15, "Ability"));
            if (level >= 79) buffs.Add(new("Double Shot", "DoubleShot", 79, "Ability"));
            if (level >= 99) buffs.Add(new("Hover Shot", "HoverShot", 99, "Ability"));
        }

        return buffs;
    }
}
