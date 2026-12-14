using System.Globalization;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;

namespace FFXIGearOptimizer.Tests.Mechanics;

/// <summary>What the search tests compare in a goal run's <see cref="BuilderResult"/>: the equipped names and the goals' raw totals.</summary>
internal static class GoalRunAsserts
{
    public static Dictionary<string, string?> Names(BuilderResult result) =>
        result.BestSet.ToDictionary(kv => kv.Key, kv => kv.Value?.Name);

    /// <summary>Each score vector in full, so two runs compare every entry (the shortfall and each priority), not just the first.</summary>
    public static string?[] Scores(IEnumerable<double[]?> scores) =>
        scores.Select(s => s == null ? null : string.Join(",", s.Select(v => v.ToString("R", CultureInfo.InvariantCulture)))).ToArray();

    public static double[] Raws(BuilderResult result) => result.Totals.Select(t => t.Raw).ToArray();

    /// <summary>The two runs ended on the same set: the same item in every slot and the same raw total for every goal.</summary>
    public static void ShouldMatch(this BuilderResult actual, BuilderResult expected, string because = "")
    {
        Names(actual).Should().BeEquivalentTo(Names(expected), because);
        Raws(actual).Should().Equal(Raws(expected), because);
    }

    /// <summary>The run's score as the search ranks it: the negated shortfall, then each priority's sum (Minimize goals negated).</summary>
    public static double[] Rank(BuilderResult result)
    {
        var rank = new List<double> { -result.Totals.Sum(t => t.Shortfall) };
        foreach (var priority in result.Totals.Where(t => t.Goal.Kind is StatGoalKind.Maximize or StatGoalKind.Minimize)
                     .Select(t => t.Goal.Priority).Distinct().Order())
            rank.Add(result.Totals.Where(t => t.Goal.Priority == priority && t.Goal.Kind is StatGoalKind.Maximize or StatGoalKind.Minimize)
                .Sum(t => t.Goal.Kind == StatGoalKind.Minimize ? -t.Scored : t.Scored));
        return [.. rank];
    }

    /// <summary>Positive when <paramref name="a"/> ranks above <paramref name="b"/>, negative when below, 0 when equal.</summary>
    public static int CompareRank(BuilderResult a, BuilderResult b) => GoalEvaluator.Compare(Rank(a), Rank(b));
}
