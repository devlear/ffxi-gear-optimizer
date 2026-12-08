using System.Collections.Generic;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Services.BuffProviders;

public class WarriorBuffProvider : IJobBuffProvider
{
    public string JobAbbreviation => "war";

    public IEnumerable<BuffDefinition> GetAvailableBuffs(bool isMain, int level)
    {
        var buffs = new List<BuffDefinition>();
        
        if (level >= 15) buffs.Add(new("Berserk", "Berserk", 15, "Ability"));
        if (level >= 35) buffs.Add(new("Warcry", "Warcry", 35, "Ability"));
        if (level >= 45) buffs.Add(new("Aggressor", "Aggressor", 45, "Ability"));
        if (level >= 10) buffs.Add(new("Defender", "Defender", 10, "Ability"));

        if (isMain)
        {
            if (level >= 1) buffs.Add(new("Mighty Strikes", "MightyStrikes", 1, "Ability"));
            if (level >= 87) buffs.Add(new("Blood Rage", "BloodRage", 87, "Ability"));
            if (level >= 77) buffs.Add(new("Restraint", "Restraint", 77, "Ability"));
        }

        return buffs;
    }
}
