using System.Collections.Generic;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Services.BuffProviders;

public class ThiefBuffProvider : IJobBuffProvider
{
    public string JobAbbreviation => "thf";

    public IEnumerable<BuffDefinition> GetAvailableBuffs(bool isMain, int level)
    {
        var buffs = new List<BuffDefinition>();
        
        if (level >= 15) buffs.Add(new("Sneak Attack", "SneakAttack", 15, "Ability"));
        if (level >= 30) buffs.Add(new("Trick Attack", "TrickAttack", 30, "Ability"));

        if (isMain)
        {
            if (level >= 77) buffs.Add(new("Conspirator", "Conspirator", 77, "Ability"));
        }

        return buffs;
    }
}
