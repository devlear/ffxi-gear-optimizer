using System.Collections.Generic;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Services.BuffProviders;

public class SummonerBuffProvider : IJobBuffProvider
{
    public string JobAbbreviation => "smn";

    public IEnumerable<BuffDefinition> GetAvailableBuffs(bool isMain, int level)
    {
        var buffs = new List<BuffDefinition>();
        
        if (level >= 1) buffs.Add(new("Avatar's Favor", "AvatarFavor", 1, "Ability"));

        return buffs;
    }
}
