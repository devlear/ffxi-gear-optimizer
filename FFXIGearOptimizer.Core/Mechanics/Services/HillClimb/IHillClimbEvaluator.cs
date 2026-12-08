using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;

/// <summary>
/// Evaluates hill-climb batches outside <see cref="OptimizationService"/> (the browser's worker pool). Each result list
/// is in the batch's order; a null result is a skipped candidate or pair, which never wins.
/// </summary>
public interface IHillClimbEvaluator
{
    /// <summary>Whether batches can be sent now. When false, the service evaluates locally.</summary>
    bool IsReady { get; }

    /// <summary>Hands over a run's fixed inputs. Called once per run, before its first batch.</summary>
    Task StartRunAsync(Guid runId, HillClimbRunContext context, CancellationToken ct);

    /// <summary>The fitness of <paramref name="bestSet"/> with each item in <paramref name="slot"/> (see <see cref="HillClimbEvaluatorCore.EvaluateCandidateAsync"/>).</summary>
    Task<IReadOnlyList<double?>> EvaluateCandidatesAsync(Guid runId, IReadOnlyDictionary<string, GearItem?> bestSet,
        string slot, IReadOnlyList<GearItem?> items, CancellationToken ct);

    /// <summary>The fitness of <paramref name="bestSet"/> with each pair in the two slots (see <see cref="HillClimbEvaluatorCore.EvaluatePairAsync"/>).</summary>
    Task<IReadOnlyList<double?>> EvaluatePairsAsync(Guid runId, IReadOnlyDictionary<string, GearItem?> bestSet,
        string slot1, string slot2, IReadOnlyList<(GearItem? A, GearItem? B)> pairs, CancellationToken ct);
}
