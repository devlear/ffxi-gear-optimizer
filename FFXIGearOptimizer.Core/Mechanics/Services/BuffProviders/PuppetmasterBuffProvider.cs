using System.Collections.Generic;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Services.BuffProviders;

public class PuppetmasterBuffProvider : IJobBuffProvider
{
    public string JobAbbreviation => "pup";

    public IEnumerable<BuffDefinition> GetAvailableBuffs(bool isMain, int level)
    {
        var buffs = new List<BuffDefinition>();
        
        // PUP is very complex with attachments, skipping for now.

        return buffs;
    }
}
