using FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;
using FFXIGearOptimizer.Core.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace FFXIGearOptimizer.UI.Shared.Services.Workers;

/// <summary>
/// Evaluates hill-climb batches on the browser's Web Workers (<c>js/searchWorkers.js</c>, one
/// <see cref="HillClimbWorkerHost"/> per worker). A singleton for the whole session.
/// <list type="bullet">
/// <item>Ready only once <see cref="EnsureStarted"/> has brought up at least one worker; until then runs stay local.</item>
/// <item>A run's start message carries its candidate lists as full item JSON, written in time slices so the page keeps
/// painting. Batch messages then name items by their index in those lists (<see cref="HillClimbItemIndex"/>); the shared part
/// of a batch (its current set) is written once and reused by each of its chunks.</item>
/// <item>A batch is split by <see cref="ChunkPlanner"/>. Each worker takes the next unsent chunk (in index order) as soon as it
/// has replied to its previous one, so a fast worker takes more chunks than a slow one. Results are put back in batch
/// order, whichever worker finished first.</item>
/// <item>Any failure (a rejected send, no reply within <see cref="DefaultChunkTimeout"/>, an error result, a result for
/// another run or of the wrong size) makes the pool
/// unavailable for the session, logs why to the console and throws, so <c>OptimizationService</c> falls back to local evaluation.</item>
/// <item>On cancel, no more chunks are sent and the pool stops awaiting; replies that arrive later are ignored.</item>
/// </list>
/// </summary>
public sealed class WorkerPoolHillClimbEvaluator : IHillClimbEvaluator, IHillClimbWorkerWarmup, IAsyncDisposable
{
    /// <summary>The smallest batch split across workers; matches <c>OptimizationService.DefaultMinRemoteBatch</c>.</summary>
    internal const int DefaultMinRemoteBatch = 64;

    /// <summary>
    /// The longest a chunk may go without a reply before the worker counts as hung (a remote failure). Generous: a WS DAMAGE
    /// chunk takes well under a second. searchWorkers.js has the same limit and terminates a worker that reaches it.
    /// </summary>
    internal static readonly TimeSpan DefaultChunkTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// The longest the start message is written without handing control back to the browser; well under the single-thread
    /// search's own pauses.
    /// </summary>
    internal static readonly TimeSpan DefaultStartWriteSlice = TimeSpan.FromMilliseconds(30);

    private readonly IWorkerPoolTransport _transport;
    private readonly Func<string> _baseUrl;
    private readonly Lock _startGate = new();
    private Task? _startTask;
    private int _workers;
    private volatile bool _unavailable;
    private int _nextWorker;
    // The started run and its item lookup, replaced as one reference.
    private StartedRun? _run;

    /// <param name="nav">Gives the site's base URL, where the workers load the worker app's settings and <c>GameData/</c>.</param>
    public WorkerPoolHillClimbEvaluator(IJSRuntime js, NavigationManager nav)
        : this(new JsWorkerPoolTransport(js), () => nav.BaseUri)
    {
    }

    /// <summary>Test seam: the pool behind a fake transport.</summary>
    internal WorkerPoolHillClimbEvaluator(IWorkerPoolTransport transport)
        : this(transport, () => "/")
    {
    }

    private WorkerPoolHillClimbEvaluator(IWorkerPoolTransport transport, Func<string> baseUrl)
    {
        _transport = transport;
        _baseUrl = baseUrl;
    }

    /// <summary>Batches at least this size are split into two chunks per worker; smaller ones go to one worker whole.</summary>
    internal int MinRemoteBatch { get; init; } = DefaultMinRemoteBatch;

    /// <summary>Test seam: see <see cref="DefaultChunkTimeout"/>.</summary>
    internal TimeSpan ChunkTimeout { get; init; } = DefaultChunkTimeout;

    /// <summary>
    /// Test seam: how writing the start message hands control back to the browser (default <c>Task.Delay(1)</c>, which returns
    /// to the event loop, as the single-thread search does).
    /// </summary>
    internal Func<Task> StartPauseAsync { get; init; } = () => Task.Delay(1);

    /// <summary>Test seam: see <see cref="DefaultStartWriteSlice"/>.</summary>
    internal TimeSpan StartWriteSlice { get; init; } = DefaultStartWriteSlice;

    /// <summary>Completes when the start begun by <see cref="EnsureStarted"/> has finished (successfully or not).</summary>
    internal Task Started => _startTask ?? Task.CompletedTask;

    public bool IsReady => _workers > 0 && !_unavailable;

    public void EnsureStarted()
    {
        lock (_startGate)
            _startTask ??= StartCoreAsync();
    }

    private async Task StartCoreAsync()
    {
        try
        {
            // 0 = no workers (?workers=off, no Worker support, or a boot failure the module has already logged).
            _workers = Math.Max(0, await _transport.StartAsync(_baseUrl()));
        }
        catch (Exception ex)
        {
            await WarnAsync($"Hill-climb workers could not start; runs stay single-thread. {ex.Message}");
        }
    }

    public async Task StartRunAsync(Guid runId, HillClimbRunContext context, CancellationToken ct)
    {
        ThrowIfNotReady();
        ct.ThrowIfCancellationRequested();
        // Batches of an earlier run must not resolve against this run's lists, so the old lookup goes first.
        _run = null;
        try
        {
            var index = HillClimbItemIndex.For(context);
            var json = await HillClimbWire.SerializeStartUtf8Async(runId, context, StartPauseAsync, StartWriteSlice);
            ct.ThrowIfCancellationRequested();
            await _transport.BroadcastStartAsync(json);
            _run = new StartedRun(runId, index);
        }
        catch (Exception ex) when (!(ex is OperationCanceledException && ct.IsCancellationRequested))
        {
            throw await FailAsync("starting a run", ex);
        }
    }

    public Task<IReadOnlyList<double?>> EvaluateCandidatesAsync(Guid runId, IReadOnlyDictionary<string, GearItem?> bestSet,
        string slot, IReadOnlyList<GearItem?> items, CancellationToken ct) =>
        EvaluateAsync(runId, "candidates", HillClimbWire.PrepareCandidates(runId, IndexFor(runId), bestSet, slot, items), ct);

    public Task<IReadOnlyList<double?>> EvaluatePairsAsync(Guid runId, IReadOnlyDictionary<string, GearItem?> bestSet,
        string slot1, string slot2, IReadOnlyList<(GearItem? A, GearItem? B)> pairs, CancellationToken ct) =>
        EvaluateAsync(runId, "pairs", HillClimbWire.PreparePairs(runId, IndexFor(runId), bestSet, slot1, slot2, pairs), ct);

    /// <summary>The lookup of the started run; for any other run id, none (every item then travels as JSON).</summary>
    private HillClimbItemIndex IndexFor(Guid runId) =>
        _run is { } run && run.Id == runId ? run.Index : HillClimbItemIndex.Empty;

    private async Task<IReadOnlyList<double?>> EvaluateAsync(Guid runId, string kind, HillClimbWire.BatchMessage batch,
        CancellationToken ct)
    {
        ThrowIfNotReady();
        ct.ThrowIfCancellationRequested();
        int workers = _workers;
        int count = batch.Count;
        var results = new double?[count];
        var chunks = ChunkPlanner.Plan(count, workers, MinRemoteBatch);
        if (chunks.Count == 0) return results;

        int first = _nextWorker;
        // Rotate which worker starts, so a one-chunk batch doesn't always land on worker 0.
        _nextWorker = (first + Math.Min(workers, chunks.Count)) % workers;

        // Stopped by the caller's token, or by the first failure so the other workers send nothing more.
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        // The next unsent chunk; every worker loop takes from it, so the chunks go out in index order.
        int nextChunk = -1;
        var queues = new Task[Math.Min(workers, chunks.Count)];
        for (int k = 0; k < queues.Length; k++)
            queues[k] = SendQueueAsync((first + k) % workers);

        try
        {
            await Task.WhenAll(queues);
        }
        catch (Exception) when (ct.IsCancellationRequested)
        {
            throw new OperationCanceledException(ct);
        }
        catch (Exception ex)
        {
            throw await FailAsync($"evaluating {kind}", ex);
        }
        return results;

        // One worker's loop: take the next unsent chunk, send it, wait for the reply, repeat until none is left.
        async Task SendQueueAsync(int worker)
        {
            try
            {
                while (true)
                {
                    // One task per chunk's serialisation, so the first wave of chunks is not written in one long task.
                    await Task.Yield();
                    stop.Token.ThrowIfCancellationRequested();
                    int c = Interlocked.Increment(ref nextChunk);
                    if (c >= chunks.Count) return;
                    var (offset, length) = chunks[c].GetOffsetAndLength(count);
                    // WaitAsync: stop awaiting on cancel, or after the timeout (a TimeoutException, so a failure), even if
                    // the reply never comes; a late reply is then ignored (the JS pool matches replies by message id).
                    string reply;
                    try
                    {
                        reply = await _transport.SendAsync(worker, kind, batch.Serialize(chunks[c]), stop.Token)
                            .WaitAsync(ChunkTimeout, stop.Token);
                    }
                    catch (TimeoutException)
                    {
                        throw new TimeoutException($"Worker {worker} sent no reply within {ChunkTimeout.TotalSeconds:0.###} s.");
                    }
                    var (resultRunId, fitness) = HillClimbWire.DeserializeResult(reply);
                    if (resultRunId != runId)
                        throw new InvalidOperationException($"Worker {worker} returned a result for run {resultRunId}, expected {runId}.");
                    if (fitness.Length != length)
                        throw new InvalidOperationException($"Worker {worker} returned {fitness.Length} results for {length} items.");
                    Array.Copy(fitness, 0, results, offset, length);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                stop.Cancel();
                throw;
            }
        }
    }

    private void ThrowIfNotReady()
    {
        if (!IsReady) throw new InvalidOperationException("The hill-climb worker pool is not ready.");
    }

    /// <summary>Makes the pool unavailable for the session, logs why, and returns the exception to throw.</summary>
    private async Task<Exception> FailAsync(string doing, Exception ex)
    {
        _unavailable = true;
        var message = $"Hill-climb workers failed while {doing}; this and later runs use the single-thread search. {ex.Message}";
        await WarnAsync(message);
        return new InvalidOperationException(message, ex);
    }

    private async Task WarnAsync(string message)
    {
        try
        {
            await _transport.WarnAsync(message);
        }
        catch (Exception)
        {
            // Logging must never turn a fallback into a failure.
        }
    }

    private sealed record StartedRun(Guid Id, HillClimbItemIndex Index);

    public async ValueTask DisposeAsync()
    {
        if (_transport is IAsyncDisposable disposable) await disposable.DisposeAsync();
    }
}
