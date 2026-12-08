using FFXIGearOptimizer.Core.PlayerConfig;
using Xunit;

namespace FFXIGearOptimizer.Tests.Player;

[Collection("PlayerState")]
public class PlayerStateTests
{
    // job_base_stats.json entries for the jobs these tests use (copied verbatim).
    private static readonly Core.Data.StaticData.StaticDataStore Store = TestStaticData.JobData(
        baseStats: TestStaticData.Obj(TestStaticData.WarBaseStats, TestStaticData.MnkBaseStats, TestStaticData.ThfBaseStats));

    [Fact]
    public void ChangingJob_UpdatesFinalStats()
    {
        var state = new PlayerState(Store);
        state.MainJob = "war";
        var initialStr = state.FinalStats.STR;
        
        state.MainJob = "mnk";
        
        Assert.NotEqual(initialStr, state.FinalStats.STR);
    }

    [Fact]
    public void ChangingSubJob_UpdatesFinalStats()
    {
        var state = new PlayerState(Store);
        state.MainJob = "war";
        // Default SubJob is "thf" which gives +10 STR
        var initialStr = state.FinalStats.STR;
        
        state.SubJob = "none";
        var newStr = state.FinalStats.STR;
        
        Assert.NotEqual(initialStr, newStr);
    }
}
