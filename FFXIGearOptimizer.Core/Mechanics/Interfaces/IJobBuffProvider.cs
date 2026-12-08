using System.Collections.Generic;
using FFXIGearOptimizer.Core.Mechanics.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Interfaces;

public interface IJobBuffProvider
{
    string JobAbbreviation { get; }
    IEnumerable<BuffDefinition> GetAvailableBuffs(bool isMain, int level);
}
