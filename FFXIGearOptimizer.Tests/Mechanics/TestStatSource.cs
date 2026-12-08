using System.Runtime.CompilerServices;
using System.Text.Json;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Mechanics.Services;
using FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Tests.Mechanics;

/// <summary>
/// A hill-climb stat source for tests of the search itself (guards, swaps, batches, pacing, narrowing mechanics), over made-up
/// gear the engine's catalog does not have. By default a goal is <see cref="Linear"/>: the sum, over the set, of the raw item
/// keys the goal reads in <see cref="HillClimbStatInputs"/>, signed by their direction (so "DT" is the reduction, -ΣDT), which
/// is exactly the model narrowing assumes. <paramref name="value"/> overrides it per goal (return null for the default).
/// Counts every set it reads (<see cref="Reads"/>: one per fitness evaluation).
/// </summary>
internal sealed class TestStatSource(Func<HillClimbRunContext, string, IReadOnlyDictionary<string, GearItem?>, double?>? value = null)
    : IHillClimbStatSource
{
    private static readonly ConditionalWeakTable<GearItem, IReadOnlyDictionary<string, double>> RawCache = new();
    private int _reads;
    private int _runs;

    /// <summary>Sets read so far (one per fitness evaluation).</summary>
    public int Reads => Volatile.Read(ref _reads);

    /// <summary>Runs prepared so far.</summary>
    public int Runs => Volatile.Read(ref _runs);

    /// <summary>Items narrowing must keep.</summary>
    public Func<GearItem, bool>? Keep { get; init; }

    /// <summary>Give narrowing no item stats (it must then narrow nothing).</summary>
    public bool NoNarrowingStats { get; init; }

    public IHillClimbRunStats ForRun(HillClimbRunContext context)
    {
        Interlocked.Increment(ref _runs);
        return new Run(this, context);
    }

    /// <summary>The item's numeric raw keys, as its JSON has them (typed properties and extension data).</summary>
    public static IReadOnlyDictionary<string, double> Raw(GearItem item) => RawCache.GetValue(item, i =>
    {
        var stats = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var p in JsonSerializer.SerializeToElement(i, HillClimbWire.Options).EnumerateObject())
            if (p.Value.ValueKind == JsonValueKind.Number) stats[p.Name] = p.Value.GetDouble();
        return stats;
    });

    /// <summary>The linear model of <paramref name="goal"/> on <paramref name="set"/> (0 for a goal the table does not list).</summary>
    public static double Linear(string goal, IReadOnlyDictionary<string, GearItem?> set, string? wsName = null)
    {
        if (HillClimbStatInputs.InputsFor(EngineStatNames.Translate(goal, wsName), out var inputs) != HillClimbStatInputs.GoalInputs.Listed)
            return 0;
        double sum = 0;
        foreach (var item in set.Values)
        {
            if (item is null) continue;
            var raw = Raw(item);
            foreach (var (key, direction) in inputs!)
                sum += direction == InputDirection.Higher ? raw.GetValueOrDefault(key) : -raw.GetValueOrDefault(key);
        }
        return sum;
    }

    private sealed class Run(TestStatSource source, HillClimbRunContext context) : IHillClimbRunStats
    {
        private readonly string[] _goals =
            context.Request.Objectives.Select(o => o.Stat).Concat(context.Request.Constraints.Select(c => c.Stat)).ToArray();

        public int GoalCount => _goals.Length;
        public bool IsSkipped(int goal) => false;
        public IReadOnlyList<EngineWarning> Warnings => [];
        public IReadOnlyList<EngineWarning> Explain(IReadOnlyDictionary<string, GearItem?> set) => [];

        public void Read(IReadOnlyDictionary<string, GearItem?> set, Span<double> values)
        {
            Interlocked.Increment(ref source._reads);
            for (int i = 0; i < _goals.Length; i++)
                values[i] = source.Value(context, _goals[i], set) ?? Linear(_goals[i], set, context.WsName);
        }

        public IReadOnlyDictionary<string, double>? NarrowingStats(GearItem item, string slot) => source.NoNarrowingStats ? null : Raw(item);

        public bool AlwaysKeep(GearItem item, string slot) => source.Keep?.Invoke(item) ?? false;

        public string? SkillOf(GearItem item, string slot) => item.SkillType;
    }

    private double? Value(HillClimbRunContext context, string goal, IReadOnlyDictionary<string, GearItem?> set) => value?.Invoke(context, goal, set);
}
