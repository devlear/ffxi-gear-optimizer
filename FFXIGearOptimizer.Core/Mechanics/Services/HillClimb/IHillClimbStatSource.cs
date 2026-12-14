using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;

public interface IHillClimbStatSource
{
    IHillClimbRunStats ForRun(HillClimbRunContext context);
}

public interface IHillClimbRunStats
{
    int GoalCount { get; }

    bool IsSkipped(int goal);

    void Read(IReadOnlyDictionary<string, GearItem?> set, Span<double> values);

    IReadOnlyList<EngineWarning> Warnings { get; }

    IReadOnlyList<EngineWarning> Explain(IReadOnlyDictionary<string, GearItem?> set);

    IReadOnlyDictionary<string, double>? NarrowingStats(GearItem item, string slot);

    bool AlwaysKeep(GearItem item, string slot);

    string? SkillOf(GearItem item, string slot);
}
