using Xunit;
using FFXIGearOptimizer.Core.Mechanics.Services;
using System.Linq;

namespace FFXIGearOptimizer.Tests.Mechanics;

public class BuffRegistryTests
{
    [Fact]
    public void GetAvailableBuffs_FiltersBySubjobLevelCap()
    {
        // RDM has Haste II at level 96
        var mainBuffs = BuffRegistry.GetAvailableBuffs("rdm", true, 99);
        var subBuffs = BuffRegistry.GetAvailableBuffs("rdm", false, 49);

        Assert.Contains(mainBuffs, b => b.Name == "Haste II");
        Assert.DoesNotContain(subBuffs, b => b.Name == "Haste II");
        
        // Both should have Haste (RDM level 48)
        Assert.Contains(mainBuffs, b => b.Name == "Haste");
        Assert.Contains(subBuffs, b => b.Name == "Haste");
    }

    [Fact]
    public void GetAvailableBuffs_HandlesInvalidJob()
    {
        var buffs = BuffRegistry.GetAvailableBuffs("invalid", true);
        Assert.Empty(buffs);
    }

    [Fact]
    public void GetAvailableBuffs_RespectsMainJobSpecificBuffs()
    {
        // Blood Rage is level 87 WAR
        var warMain = BuffRegistry.GetAvailableBuffs("war", true);
        var warSub = BuffRegistry.GetAvailableBuffs("war", false);

        Assert.Contains(warMain, b => b.Name == "Blood Rage");
        Assert.DoesNotContain(warSub, b => b.Name == "Blood Rage");
        
        // Warcry is level 35 WAR
        Assert.Contains(warMain, b => b.Name == "Warcry");
        Assert.Contains(warSub, b => b.Name == "Warcry");
    }
}
