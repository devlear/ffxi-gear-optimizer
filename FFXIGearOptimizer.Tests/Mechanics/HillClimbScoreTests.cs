using AwesomeAssertions;
using FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;

namespace FFXIGearOptimizer.Tests.Mechanics;

public class HillClimbScoreTests
{
    [Fact] public void LowerShortfallWins_BeforeAnyPriority() =>
        HillClimbScore.IsBetter([-0.1, 0], [-0.2, 1_000]).Should().BeTrue();
    [Fact] public void EqualShortfall_FirstPriorityDecides() =>
        HillClimbScore.IsBetter([0, 5, 0], [0, 4, 99]).Should().BeTrue();
    [Fact] public void Equal_IsNotBetter() =>
        HillClimbScore.IsBetter([0, 5], [0, 5]).Should().BeFalse();
    [Fact] public void OneEntry_IsTheOldFitness() =>
        HillClimbScore.IsBetter([10.5], [10.4]).Should().BeTrue();
}
