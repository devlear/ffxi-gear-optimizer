using System.Text.Json;
using FFXIGearOptimizer.Core.Data.StaticData;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Mechanics.Models;
using Microsoft.Extensions.DependencyInjection;

namespace FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;

public sealed class HillClimbWorkerHost(HillClimbEvaluatorCore core, EngineHost? engineHost = null)
{
    public static async Task<HillClimbWorkerHost> CreateAsync(IServiceProvider services, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        await services.LoadStaticDataAsync(ct);
        var engineHost = services.GetRequiredService<EngineHost>();
        _ = engineHost.Data;
        return new HillClimbWorkerHost(services.GetRequiredService<HillClimbEvaluatorCore>(), engineHost);
    }

    private CurrentRun? _run;

    internal Guid? RunId => _run?.Id;

    internal HillClimbRunContext? Context => _run?.Context;

    public void Start(string startJson)
    {
        var start = HillClimbWire.DeserializeStart(startJson);
        var context = HillClimbWire.ContextOf(start);
        engineHost?.UseCustomItems(CustomGearEntry.ForEngine(context.Request.CustomItems));
        _run = new CurrentRun(start.RunId, context);
    }

    public Task<string> EvaluateCandidatesAsync(string batchJson) =>
        EvaluateAsync(batchJson, HillClimbWire.DeserializeCandidates, m => m.RunId, async (ctx, message) =>
        {
            var m = HillClimbWire.Decode(message, ctx.Candidates);
            var scores = new double[]?[m.Items.Length];
            for (int i = 0; i < scores.Length; i++)
                scores[i] = await core.EvaluateCandidateAsync(ctx, m.BestSet, m.Slot, m.Items[i]);
            return scores;
        });

    public Task<string> EvaluatePairsAsync(string batchJson) =>
        EvaluateAsync(batchJson, HillClimbWire.DeserializePairs, m => m.RunId, async (ctx, message) =>
        {
            var m = HillClimbWire.Decode(message, ctx.Candidates);
            var scores = new double[]?[m.Items.Length];
            for (int i = 0; i < scores.Length; i++)
                scores[i] = await core.EvaluatePairAsync(ctx, m.BestSet, m.Slot1, m.Slot2, m.Items[i].A, m.Items[i].B);
            return scores;
        });

    private async Task<string> EvaluateAsync<TMessage>(string batchJson, Func<string, TMessage> deserialize, Func<TMessage, Guid> runIdOf,
        Func<HillClimbRunContext, TMessage, Task<double[]?[]>> evaluate)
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
