using System.Collections.Generic;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Services.BuffProviders;

public class DragoonBuffProvider : IJobBuffProvider
{
    public string JobAbbreviation => "drg";

    public IEnumerable<BuffDefinition> GetAvailableBuffs(bool isMain, int level)
    {
        var buffs = new List<BuffDefinition>();
        
        // DRG mostly has pet-based buffs or self-jumps that aren't strictly "toggles" in this model yet
        // but we could add Fly High or something if needed.

        return buffs;
    }
}
