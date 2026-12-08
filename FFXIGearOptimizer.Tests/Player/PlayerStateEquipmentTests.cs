using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;
using Xunit;

namespace FFXIGearOptimizer.Tests.Player;

[Collection("PlayerState")]
public class PlayerStateEquipmentTests
{
    // job_base_stats.json entry for the job this test uses (copied verbatim).
    private static readonly Core.Data.StaticData.StaticDataStore Store = TestStaticData.JobData(
        baseStats: TestStaticData.Obj(TestStaticData.WarBaseStats));

    [Fact]
    public void EquippingItem_UpdatesFinalStats()
    {
        var state = new PlayerState(Store);
        state.MainJob = "war";
        state.SubJob = "none";
        var initialStr = state.FinalStats.STR;
        
        var ring = new GearItem { Name = "Test Ring", STR = 5 };
        state.Equipment["ring1"].EquippedItem = ring;
        
        Assert.Equal(initialStr + 5, state.FinalStats.STR);
    }
}
