using AwesomeAssertions;
using FFXIGearOptimizer.Core.PlayerConfig;

namespace FFXIGearOptimizer.Tests.Player;

/// <summary>
/// Many PlayerStates (one per Blazor circuit) are built and recalculated in parallel over one shared,
/// read-only static data store. (The old static caches and ResetCache() are gone: job data is per instance.)
/// </summary>
[Collection("PlayerState")]
public class PlayerStateConcurrencyTests
{
    // job_base_stats.json entries for the jobs this test uses (copied verbatim).
    private static readonly Core.Data.StaticData.StaticDataStore Store = TestStaticData.JobData(
        baseStats: TestStaticData.Obj(TestStaticData.WarBaseStats, TestStaticData.SamBaseStats, TestStaticData.ThfBaseStats));

    [Fact]
    public void ConcurrentResetAndRecalculate_DoesNotThrow()
    {
        var exception = Record.Exception(() =>
            Parallel.For(0, 500, i =>
            {
                var state = new PlayerState(Store);
                state.MainJob = "war";
                state.SubJob = "sam";
                _ = state.FinalStats.STR;
            }));

        exception.Should().BeNull();
    }
}
