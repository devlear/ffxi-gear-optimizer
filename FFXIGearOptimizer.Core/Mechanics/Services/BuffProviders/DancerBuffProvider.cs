using System.Collections.Generic;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Services.BuffProviders;

public class DancerBuffProvider : IJobBuffProvider
{
    public string JobAbbreviation => "dnc";

    public IEnumerable<BuffDefinition> GetAvailableBuffs(bool isMain, int level)
    {
        var buffs = new List<BuffDefinition>();
        
        if (level >= 35) buffs.Add(new("Saber Dance", "SaberDance", 35, "Ability"));
        if (level >= 45) buffs.Add(new("Fan Dance", "FanDance", 45, "Ability"));

        if (isMain)
        {
            if (level >= 40) buffs.Add(new("Building Flourish", "BuildingFlourish", 40, "Ability"));
            if (level >= 80) buffs.Add(new("Climactic Flourish", "ClimacticFlourish", 80, "Ability"));
            if (level >= 83) buffs.Add(new("Closed Position", "ClosedPosition", 83, "Ability"));
        }

        return buffs;
    }
}
