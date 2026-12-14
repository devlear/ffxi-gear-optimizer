using System.Globalization;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;

namespace FFXIGearOptimizer.Tests.Mechanics;

internal static class GoalRunAsserts
{
    public static Dictionary<string, string?> Names(BuilderResult result) =>
        result.BestSet.ToDictionary(kv => kv.Key, kv => kv.Value?.Name);

    public static string?[] Scores(IEnumerable<double[]?> scores) =>
        scores.Select(s => s == null ? null : string.Join(",", s.Select(v => v.ToString("R", CultureInfo.InvariantCulture)))).ToArray();

    public static double[] Raws(BuilderResult result) => result.Totals.Select(t => t.Raw).ToArray();

    public static void ShouldMatch(this BuilderResult actual, BuilderResult expected, string because = "")
    {
        Names(actual).Should().BeEquivalentTo(Names(expected), because);
        Raws(actual).Should().Equal(Raws(expected), because);
    }

    public static double[] Rank(BuilderResult result)
    {
        var rank = new List<double> { -result.Totals.Sum(t => t.Shortfall) };
        foreach (var priority in result.Totals.Where(t => t.Goal.Kind is StatGoalKind.Maximize or StatGoalKind.Minimize)
                     .Select(t => t.Goal.Priority).Distinct().Order())
            rank.Add(result.Totals.Where(t => t.Goal.Priority == priority && (t.Goal.Kind is StatGoalKind.Maximize or StatGoalKind.Minimize))
                .Sum(t => t.Goal.Kind == StatGoalKind.Minimize ? -t.Scored : t.Scored));
        return [.. rank];
    }

    public static int CompareRank(BuilderResult a, BuilderResult b) => GoalEvaluator.Compare(Rank(a), Rank(b));
}
