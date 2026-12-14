using FFXIGearOptimizer.Core.Builder;

namespace FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;

public static class HillClimbScore
{
    public static bool IsBetter(ReadOnlySpan<double> a, ReadOnlySpan<double> b) => GoalEvaluator.CompareSpans(a, b) > 0;
}
