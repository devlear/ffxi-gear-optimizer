using System.Text.Json;
using FFXIGearOptimizer.Core.Data.StaticData;
using FFXIGearOptimizer.Core.Engine;
using Microsoft.Extensions.DependencyInjection;

namespace FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;

/// <summary>
/// The worker side of the hill-climb wire (<see cref="HillClimbWire"/>): one instance per worker, holding the current run's
/// context. A batch's item references are resolved against the run's candidate lists (see <see cref="HillClimbWire"/>), and the
/// batch is evaluated by <see cref="HillClimbEvaluatorCore"/>, the same fitness code the local search runs. A batch it cannot
/// evaluate (no run started, another run's id, a bad message, an index out of range or a failed evaluation) gets an error result.
/// </summary>
public sealed class HillClimbWorkerHost(HillClimbEvaluatorCore core)
{
    /// <summary>
    /// A worker's host from its container (<c>AddCoreDataServices</c> over the site's static data): the static data is loaded
    /// and the engine's <see cref="GameData"/> built here, once for the worker's life (the container's <see cref="EngineHost"/>
    /// is a singleton), so a data error fails the worker's init rather than its first batch, and no run or batch rebuilds it.
    /// </summary>
    public static async Task<HillClimbWorkerHost> CreateAsync(IServiceProvider services, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        await services.LoadStaticDataAsync(ct);
        _ = services.GetRequiredService<EngineHost>().Data;
        return new HillClimbWorkerHost(services.GetRequiredService<HillClimbEvaluatorCore>());
    }

    // The current run, replaced as one reference so a batch never sees one run's id with another's context.
    private CurrentRun? _run;

    /// <summary>The current run's id, or null before the first start.</summary>
    internal Guid? RunId => _run?.Id;

    /// <summary>The current run's context, or null before the first start.</summary>
    internal HillClimbRunContext? Context => _run?.Context;

    /// <summary>Starts a run (replacing any earlier one) from a start message.</summary>
    public void Start(string startJson)
    {
        var start = HillClimbWire.DeserializeStart(startJson);
        _run = new CurrentRun(start.RunId, HillClimbWire.ContextOf(start));
    }

    /// <summary>Evaluates a candidates message; the result JSON is <c>{ runId, fitness }</c> or <c>{ runId, error }</c>.</summary>
    public Task<string> EvaluateCandidatesAsync(string batchJson) =>
        EvaluateAsync(batchJson, HillClimbWire.DeserializeCandidates, m => m.RunId, async (ctx, message) =>
        {
            var m = HillClimbWire.Decode(message, ctx.Candidates);
            var fitness = new double?[m.Items.Length];
            for (int i = 0; i < fitness.Length; i++)
                fitness[i] = await core.EvaluateCandidateAsync(ctx, m.BestSet, m.Slot, m.Items[i]);
            return fitness;
        });

    /// <summary>Evaluates a pairs message; the result JSON is <c>{ runId, fitness }</c> or <c>{ runId, error }</c>.</summary>
    public Task<string> EvaluatePairsAsync(string batchJson) =>
        EvaluateAsync(batchJson, HillClimbWire.DeserializePairs, m => m.RunId, async (ctx, message) =>
        {
            var m = HillClimbWire.Decode(message, ctx.Candidates);
            var fitness = new double?[m.Items.Length];
            for (int i = 0; i < fitness.Length; i++)
                fitness[i] = await core.EvaluatePairAsync(ctx, m.BestSet, m.Slot1, m.Slot2, m.Items[i].A, m.Items[i].B);
            return fitness;
        });

    private async Task<string> EvaluateAsync<TMessage>(string batchJson, Func<string, TMessage> deserialize, Func<TMessage, Guid> runIdOf,
        Func<HillClimbRunContext, TMessage, Task<double?[]>> evaluate)
    {
        TMessage message;
        try
        {
            message = deserialize(batchJson);
        }
        catch (JsonException ex)
        {
            return HillClimbWire.SerializeError(Guid.Empty, $"Bad batch message: {ex.Message}");
        }

        var runId = runIdOf(message);
        // Read once, so a start that arrives mid-batch cannot change the context this batch uses.
        var run = _run;
        if (run == null || run.Id != runId)
            return HillClimbWire.SerializeError(runId, run == null ? "No run has started." : $"Batch is for run {runId}, current run is {run.Id}.");

        try
        {
            return HillClimbWire.SerializeResult(runId, await evaluate(run.Context, message));
        }
        catch (Exception ex)
        {
            return HillClimbWire.SerializeError(runId, $"{ex.GetType().Name}: {ex.Message}");
        }
    }

    private sealed record CurrentRun(Guid Id, HillClimbRunContext Context);
}
