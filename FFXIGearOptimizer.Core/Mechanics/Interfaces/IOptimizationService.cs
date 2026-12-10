using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Mechanics.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Interfaces;

public interface IOptimizationService
{
    Task<OptimizationResult> OptimizeAsync(OptimizationRequest request, CancellationToken ct = default);

    /// <summary>
    /// A Hill Climb over the request's Builder goals (<see cref="OptimizationRequest.Goals"/>, with WS Damage or Spell Damage):
    /// sets compare by requirement shortfall, then by goal priority. A cancelled run returns the best set so far, stopped.
    /// </summary>
    /// <exception cref="ArgumentException">The request has no engine goal, or its goals are invalid.</exception>
    Task<BuilderResult> OptimizeGoalsAsync(OptimizationRequest request, IProgress<BuilderProgress>? progress = null,
        CancellationToken ct = default);
}
