using FFXIGearOptimizer.Core.Mechanics.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Interfaces;

public interface IOptimizationService
{
    Task<OptimizationResult> OptimizeAsync(OptimizationRequest request, CancellationToken ct = default);
}
