using FFXIGearOptimizer.Core.Builder;

namespace FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;

/// <summary>
/// A set's hill-climb score is a vector compared lexicographically: the first entry that differs decides. A weighted run's
/// score is the one entry <c>[fitness]</c>.
/// </summary>
public static class HillClimbScore
{
    /// <summary>True when <paramref name="a"/> is strictly better than <paramref name="b"/>; equal scores are not better.</summary>
    public static bool IsBetter(ReadOnlySpan<double> a, ReadOnlySpan<double> b) => GoalEvaluator.CompareSpans(a, b) > 0;
}
