using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Mechanics.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Interfaces;

public interface IOptimizationService
{
    Task<BuilderResult> OptimizeGoalsAsync(OptimizationRequest request, IProgress<BuilderProgress>? progress = null,
        CancellationToken ct = default);
}
