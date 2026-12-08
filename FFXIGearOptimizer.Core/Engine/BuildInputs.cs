using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.PlayerConfig;

namespace FFXIGearOptimizer.Core.Engine;

/// <summary>
/// What the app knows about the character for <see cref="EngineMapping.CreateBuild(string?, string?, BuildInputs)"/>: levels,
/// the main job's total job points, and the general merits the app stores. Defaults are the capped values, used where the
/// app has no data (<see cref="From(OptimizationRequest)"/> has no merits).
/// </summary>
/// <param name="MasterLevel">0–50.</param>
/// <param name="JobPoints">Total job points spent in the main job, 0–2100.</param>
/// <param name="MainJobLevel">The engine computes a level-99 main job; anything lower is a warning.</param>
/// <param name="SubJobLevel">
/// Null = the master level's cap. The engine derives the sub job level from the master level, so a lower one is a warning.
/// </param>
public sealed record BuildInputs(int MasterLevel, int JobPoints, int MainJobLevel = 99, int? SubJobLevel = null)
{
    public int MeritHP { get; init; } = 15;
    public int MeritMP { get; init; } = 15;
    public int MeritSTR { get; init; } = 15;
    public int MeritDEX { get; init; } = 15;
    public int MeritVIT { get; init; } = 15;
    public int MeritAGI { get; init; } = 15;
    public int MeritINT { get; init; } = 15;
    public int MeritMND { get; init; } = 15;
    public int MeritCHR { get; init; } = 15;
    public int MeritCritRate { get; init; } = 5;

    /// <summary>Everything the player panel holds: levels, job points and the general merits.</summary>
    public static BuildInputs From(PlayerState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return new(state.MasterLevel, state.JobPoints, state.MainJobLevel, state.SubJobLevel)
        {
            MeritHP = state.MeritHP, MeritMP = state.MeritMP,
            MeritSTR = state.MeritSTR, MeritDEX = state.MeritDEX, MeritVIT = state.MeritVIT, MeritAGI = state.MeritAGI,
            MeritINT = state.MeritINT, MeritMND = state.MeritMND, MeritCHR = state.MeritCHR, MeritCritRate = state.MeritCritRate,
        };
    }

    /// <summary>A hill-climb request: levels and job points (it carries no merits or sub job level, so those are capped).</summary>
    public static BuildInputs From(OptimizationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new(request.MasterLevel, request.JobPoints, request.MainJobLevel);
    }
}
