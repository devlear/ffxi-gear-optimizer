using System.Collections.Concurrent;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Tests.Mechanics;
using FFXIGearOptimizer.UI.Shared.Services.Workers;

namespace FFXIGearOptimizer.Tests.Workers;

/// <summary>
/// The browser's worker pool behind <see cref="IHillClimbEvaluator"/>, with the JS module replaced by a fake transport:
/// chunking and reassembly, failure handling, cancellation, and the same result as the cooperative path end to end.
/// </summary>
public class WorkerPoolHillClimbEvaluatorTests
{
    // ---- Fakes ----

    /// <summary>
    /// A scripted transport. <see cref="OnSend"/> answers each batch message; by default every item's fitness is its index
    /// in the whole batch (read from the item's name), so reassembly order is visible.
    /// </summary>
    private sealed class FakeTransport(int workers = 3) : IWorkerPoolTransport
    {
        public readonly ConcurrentQueue<(int Worker, string Kind, string Json)> Sends = new();
        public readonly ConcurrentQueue<string> Broadcasts = new();
        public readonly ConcurrentQueue<string> Warnings = new();
        public Func<int, string, string, CancellationToken, Task<string>>? OnSend;
        public Exception? StartError;

        public Task<int> StartAsync(string baseUrl) =>
            StartError != null ? Task.FromException<int>(StartError) : Task.FromResult(workers);

        public Task BroadcastStartAsync(byte[] utf8Json)
        {
            Broadcasts.Enqueue(System.Text.Encoding.UTF8.GetString(utf8Json));
            return Task.CompletedTask;
        }

        public async Task<string> SendAsync(int worker, string kind, string json, CancellationToken ct)
        {
            Sends.Enqueue((worker, kind, json));
            var reply = OnSend != null ? OnSend(worker, kind, json, ct) : Task.FromResult(IndexFitness(json));
            // Like a real worker, never reply synchronously: otherwise the first worker's loop would take every chunk
            // before the other loops start.
            await Task.Yield();
            return await reply;
        }

        public Task WarnAsync(string message)
        {
            Warnings.Enqueue(message);
            return Task.CompletedTask;
        }
    }

    /// <summary>Items named "i{index}", so a result can name the batch index it belongs to.</summary>
    private static List<GearItem?> Items(int count) =>
        Enumerable.Range(0, count).Select(i => (GearItem?)new GearItem { Name = $"i{i}" }).ToList();

    private static int IndexOf(GearItem? item) => int.Parse(item!.Name[1..]);

    /// <summary>
    /// A batch's items, decoded with no run lists: <see cref="Context"/> has none, so the pool sends these tests' items as JSON.
    /// </summary>
    private static GearItem?[] ItemsOf(string candidatesJson) => HillClimbWire.DecodeCandidates(candidatesJson).Items;

    /// <summary>A result whose fitness for each item is that item's batch index.</summary>
    private static string IndexFitness(string candidatesJson)
    {
        var message = HillClimbWire.DecodeCandidates(candidatesJson);
        return HillClimbWire.SerializeResult(message.RunId, message.Items.Select(i => new[] { (double)IndexOf(i) }).ToArray());
    }

    /// <summary>Waits until <paramref name="condition"/> holds: the pool sends each chunk from its own task, after a yield.</summary>
    private static async Task WaitUntil(Func<bool> condition)
    {
        var waited = System.Diagnostics.Stopwatch.StartNew();
        while (!condition())
        {
            if (waited.Elapsed > TimeSpan.FromSeconds(5)) throw new TimeoutException("The condition did not hold within 5 s.");
            await Task.Delay(1);
        }
    }

    private static readonly IReadOnlyDictionary<string, GearItem?> EmptySet = new Dictionary<string, GearItem?>();

    private static HillClimbRunContext Context() => new(
        new OptimizationRequest([], [], [], "WAR", "NONE", 99, 0, 0, new Dictionary<string, GearItem?>()),
        new BuffState(), new DebuffState(), "WAR", "NONE", null, 1000, null, false,
        new Dictionary<string, IReadOnlyList<GearItem?>>());

    private static async Task<WorkerPoolHillClimbEvaluator> ReadyPool(IWorkerPoolTransport transport, int minRemoteBatch = 64,
        TimeSpan? chunkTimeout = null)
    {
        var pool = new WorkerPoolHillClimbEvaluator(transport)
        {
            MinRemoteBatch = minRemoteBatch,
            ChunkTimeout = chunkTimeout ?? WorkerPoolHillClimbEvaluator.DefaultChunkTimeout,
        };
        pool.EnsureStarted();
        await pool.Started;
        return pool;
    }

    // ---- Tests ----

    [Fact]
    public async Task PoolEvaluator_OutOfOrderChunks_ReassembledInOrder()
    {
        var completions = new ConcurrentQueue<int>();
        var transport = new FakeTransport(workers: 3)
        {
            // Earlier chunks take longer, so they finish after later ones.
            OnSend = async (_, _, json, ct) =>
            {
                var first = IndexOf(ItemsOf(json)[0]);
                await Task.Delay(5 + (100 - first) / 4, ct);
                completions.Enqueue(first);
                return IndexFitness(json);
            },
        };
        var pool = await ReadyPool(transport);
        var runId = Guid.NewGuid();
        await pool.StartRunAsync(runId, Context(), TestContext.Current.CancellationToken);

        var results = await pool.EvaluateCandidatesAsync(runId, EmptySet, "head", Items(100), TestContext.Current.CancellationToken);

        results.Select(r => r![0]).Should().Equal(Enumerable.Range(0, 100).Select(i => (double)i));
        transport.Sends.Should().HaveCount(6, "a batch of 100 on 3 workers is split into 2 chunks per worker");
        transport.Sends.Select(s => s.Worker).Distinct().Should().BeEquivalentTo([0, 1, 2], "chunks go round-robin");
        transport.Sends.Should().AllSatisfy(s => s.Kind.Should().Be("candidates"));
        completions.Should().NotBeInAscendingOrder("the chunks finished out of order");
        transport.Broadcasts.Should().ContainSingle();
        pool.IsReady.Should().BeTrue();
    }

    [Fact]
    public async Task PoolEvaluator_StaleRunResults_Ignored()
    {
        var ct = TestContext.Current.CancellationToken;
        var held = new ConcurrentQueue<(TaskCompletionSource<string> Reply, string Json)>();
        var holdReplies = true;
        var transport = new FakeTransport(workers: 3)
        {
            OnSend = (_, _, json, _) =>
            {
                if (!holdReplies) return Task.FromResult(IndexFitness(json));
                var reply = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
                held.Enqueue((reply, json));
                return reply.Task;
            },
        };
        var pool = await ReadyPool(transport);

        // Run A is stopped while its chunks are out.
        var runA = Guid.NewGuid();
        await pool.StartRunAsync(runA, Context(), ct);
        using var stopA = new CancellationTokenSource();
        var batchA = pool.EvaluateCandidatesAsync(runA, EmptySet, "head", Items(100), stopA.Token);
        await WaitUntil(() => held.Count >= 3);
        await Task.Delay(20, ct);
        held.Should().HaveCount(3);
        stopA.Cancel();
        Func<Task> waitA = () => batchA;
        await waitA.Should().ThrowAsync<OperationCanceledException>();

        // Run B evaluates normally; then A's replies arrive late, including an error result like a worker's for a stale batch.
        holdReplies = false;
        var runB = Guid.NewGuid();
        await pool.StartRunAsync(runB, Context(), ct);
        var resultsB = await pool.EvaluateCandidatesAsync(runB, EmptySet, "head", Items(100), ct);
        var late = held.ToArray();
        late[0].Reply.SetResult(HillClimbWire.SerializeError(runA, $"Batch is for run {runA}, current run is {runB}."));
        late[1].Reply.SetResult(IndexFitness(late[1].Json));
        late[2].Reply.SetException(new InvalidOperationException("late failure"));
        await Task.Delay(20, ct);

        resultsB.Select(r => r![0]).Should().Equal(Enumerable.Range(0, 100).Select(i => (double)i));
        pool.IsReady.Should().BeTrue("a cancelled run's late replies are not failures");
        transport.Warnings.Should().BeEmpty();
        var resultsAfter = await pool.EvaluateCandidatesAsync(runB, EmptySet, "head", Items(70), ct);
        resultsAfter.Select(r => r![0]).Should().Equal(Enumerable.Range(0, 70).Select(i => (double)i));
    }

    public static TheoryData<string> Failures() => new("throws", "errorReply", "errorResult", "otherRun", "wrongCount");

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task PoolEvaluator_TransportError_MarksUnavailableAndThrows(string failure)
    {
        var ct = TestContext.Current.CancellationToken;
        var runId = Guid.NewGuid();
        var transport = new FakeTransport(workers: 3)
        {
            OnSend = (worker, _, json, _) => worker != 1 ? Task.FromResult(IndexFitness(json)) : failure switch
            {
                "throws" => Task.FromException<string>(new InvalidOperationException("worker 1 crashed")),
                // The JS pool rejects the promise on a { type: 'error' } reply; interop surfaces it as an exception.
                "errorReply" => Task.FromException<string>(new Microsoft.JSInterop.JSException("The worker is not initialized; send init first.")),
                "errorResult" => Task.FromResult(HillClimbWire.SerializeError(runId, "No run has started.")),
                "otherRun" => Task.FromResult(HillClimbWire.SerializeResult(Guid.NewGuid(), new double[]?[ItemsOf(json).Length])),
                "wrongCount" => Task.FromResult(HillClimbWire.SerializeResult(runId, [[1.0]])),
                _ => throw new ArgumentOutOfRangeException(nameof(failure)),
            },
        };
        var pool = await ReadyPool(transport);
        await pool.StartRunAsync(runId, Context(), ct);

        Func<Task> evaluate = () => pool.EvaluateCandidatesAsync(runId, EmptySet, "head", Items(100), ct);

        await evaluate.Should().ThrowExactlyAsync<InvalidOperationException>();
        pool.IsReady.Should().BeFalse("one failure makes the pool unavailable for the session");
        transport.Warnings.Should().ContainSingle();
        var sends = transport.Sends.Count;
        await evaluate.Should().ThrowAsync<InvalidOperationException>("an unavailable pool takes no more batches");
        transport.Sends.Should().HaveCount(sends);
    }

    [Fact]
    public async Task PoolEvaluator_ZeroWorkers_NotReady()
    {
        var pool = await ReadyPool(new FakeTransport(workers: 0));
        pool.IsReady.Should().BeFalse();

        var failing = new FakeTransport { StartError = new InvalidOperationException("boot failed") };
        var failed = await ReadyPool(failing);
        failed.IsReady.Should().BeFalse();
        failing.Warnings.Should().ContainSingle().Which.Should().Contain("boot failed");

        var notStarted = new WorkerPoolHillClimbEvaluator(new FakeTransport());
        notStarted.IsReady.Should().BeFalse("the pool is ready only after it has started");
    }

    [Fact]
    public async Task PoolEvaluator_EnsureStarted_StartsOnce()
    {
        var starts = 0;
        var transport = new CountingStartTransport(() => Interlocked.Increment(ref starts));
        var pool = new WorkerPoolHillClimbEvaluator(transport);
        pool.EnsureStarted();
        pool.EnsureStarted();
        await pool.Started;
        pool.EnsureStarted();

        starts.Should().Be(1);
        pool.IsReady.Should().BeTrue();
    }

    private sealed class CountingStartTransport(Action onStart) : IWorkerPoolTransport
    {
        public Task<int> StartAsync(string baseUrl) { onStart(); return Task.FromResult(2); }
        public Task BroadcastStartAsync(byte[] utf8Json) => Task.CompletedTask;
        public Task<string> SendAsync(int worker, string kind, string json, CancellationToken ct) => Task.FromResult(IndexFitness(json));
        public Task WarnAsync(string message) => Task.CompletedTask;
    }

    [Fact]
    public async Task PoolEvaluator_Cancel_StopsSending()
    {
        var ct = TestContext.Current.CancellationToken;
        // The replies never come and the transport ignores the token: the pool must stop awaiting on its own.
        var transport = new FakeTransport(workers: 3) { OnSend = (_, _, _, _) => new TaskCompletionSource<string>().Task };
        var pool = await ReadyPool(transport);
        var runId = Guid.NewGuid();
        await pool.StartRunAsync(runId, Context(), ct);
        using var stop = new CancellationTokenSource();

        var batch = pool.EvaluateCandidatesAsync(runId, EmptySet, "head", Items(100), stop.Token);
        await WaitUntil(() => transport.Sends.Count >= 3);
        await Task.Delay(20, ct);
        transport.Sends.Should().HaveCount(3, "each worker gets its first chunk; the second waits for the first's reply");
        var stopped = System.Diagnostics.Stopwatch.StartNew();
        stop.Cancel();
        Func<Task> wait = () => batch;

        await wait.Should().ThrowAsync<OperationCanceledException>();
        stopped.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(1));
        await Task.Delay(50, ct);
        transport.Sends.Should().HaveCount(3, "no chunk is sent after the stop");
        pool.IsReady.Should().BeTrue("a stop is not a failure");
        transport.Warnings.Should().BeEmpty();
    }

    [Fact]
    public async Task PoolEvaluator_SlowWorker_FastWorkersTakeMoreChunks()
    {
        var ct = TestContext.Current.CancellationToken;
        // Worker 0 takes 300 ms per chunk, the others reply at once.
        var transport = new FakeTransport(workers: 3)
        {
            OnSend = async (worker, _, json, token) =>
            {
                if (worker == 0) await Task.Delay(300, token);
                return IndexFitness(json);
            },
        };
        var pool = await ReadyPool(transport);
        var runId = Guid.NewGuid();
        await pool.StartRunAsync(runId, Context(), ct);

        var results = await pool.EvaluateCandidatesAsync(runId, EmptySet, "head", Items(100), ct);

        results.Select(r => r![0]).Should().Equal(Enumerable.Range(0, 100).Select(i => (double)i), "results are identical and in order");
        var perWorker = transport.Sends.GroupBy(s => s.Worker).ToDictionary(g => g.Key, g => g.Count());
        transport.Sends.Should().HaveCount(6);
        // Worker 0 normally takes the first chunk, but on a starved thread pool workers 1 and 2 may drain all six before
        // its loop starts; either way the slow worker never gets a second chunk.
        int slow = perWorker.GetValueOrDefault(0);
        slow.Should().BeLessThanOrEqualTo(1, "the slow worker is still on its first chunk when the others have taken the rest");
        (perWorker.GetValueOrDefault(1) + perWorker.GetValueOrDefault(2)).Should().Be(6 - slow);
        // Chunks are taken in index order, whichever worker takes them. (Each is written after a yield, so on the test's
        // thread pool two workers' sends may be recorded in either order; each worker's own sends stay ascending.)
        transport.Sends.Select(s => IndexOf(ItemsOf(s.Json)[0])).Should().BeEquivalentTo([0, 17, 34, 51, 68, 84]);
        transport.Sends.GroupBy(s => s.Worker).Should().AllSatisfy(g =>
            g.Select(s => IndexOf(ItemsOf(s.Json)[0])).Should().BeInAscendingOrder());
    }

    [Fact]
    public async Task PoolEvaluator_NoReply_TimesOutMarksUnavailableAndIgnoresLateReply()
    {
        var ct = TestContext.Current.CancellationToken;
        var hung = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        string? hungJson = null;
        // Worker 1 never replies (until the test releases it late); the others reply at once.
        var transport = new FakeTransport(workers: 3)
        {
            OnSend = (worker, _, json, _) =>
            {
                if (worker != 1) return Task.FromResult(IndexFitness(json));
                hungJson = json;
                return hung.Task;
            },
        };
        var pool = await ReadyPool(transport, chunkTimeout: TimeSpan.FromMilliseconds(150));
        var runId = Guid.NewGuid();
        await pool.StartRunAsync(runId, Context(), ct);
        var started = System.Diagnostics.Stopwatch.StartNew();

        Func<Task> evaluate = () => pool.EvaluateCandidatesAsync(runId, EmptySet, "head", Items(100), ct);

        (await evaluate.Should().ThrowExactlyAsync<InvalidOperationException>())
            .WithInnerExceptionExactly<TimeoutException>();
        started.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(2));
        pool.IsReady.Should().BeFalse("a hung worker makes the pool unavailable for the session");
        transport.Warnings.Should().ContainSingle().Which.Should().Contain("no reply within 0.15 s");

        // The late reply changes nothing: no second warning, still unavailable, and no further sends.
        var sends = transport.Sends.Count;
        hung.SetResult(IndexFitness(hungJson!));
        await Task.Delay(20, ct);
        transport.Warnings.Should().ContainSingle();
        pool.IsReady.Should().BeFalse();
        transport.Sends.Should().HaveCount(sends);
    }

    [Fact]
    public async Task PoolEvaluator_HungWorker_RunFallsBackToCooperativeResult()
    {
        var ct = TestContext.Current.CancellationToken;
        var fixture = HillClimbBatchTests.CaseFixture("HpMax");
        var cooperative = await fixture.Service(cooperative: true).OptimizeAsync(fixture.Request, ct);

        var transport = new HostTransport(() => new HillClimbWorkerHost(fixture.Core()), hangWorker: 2);
        var pool = await ReadyPool(transport, minRemoteBatch: 1, chunkTimeout: TimeSpan.FromMilliseconds(100));
        var result = await fixture.Service(cooperative: true, pool, minRemoteBatch: 1).OptimizeAsync(fixture.Request, ct);

        pool.IsReady.Should().BeFalse();
        transport.Warnings.Should().ContainSingle();
        result.FitnessScore.Should().Be(cooperative.FitnessScore);
        HillClimbBatchTests.Names(result).Should().BeEquivalentTo(HillClimbBatchTests.Names(cooperative));
    }

    /// <summary>
    /// Three "workers", each a real <see cref="HillClimbWorkerHost"/> fed through the wire format, replying after a seeded
    /// random delay, stand in for the browser's pool.
    /// </summary>
    private sealed class HostTransport(Func<HillClimbWorkerHost> newHost, int workers = 3, int? hangWorker = null) : IWorkerPoolTransport
    {
        private readonly HillClimbWorkerHost[] _hosts = Enumerable.Range(0, workers).Select(_ => newHost()).ToArray();
        private readonly Random _random = new(5);
        public int Sends;
        public readonly ConcurrentQueue<string> Warnings = new();
        public readonly ConcurrentQueue<string> Batches = new();

        public Task<int> StartAsync(string baseUrl) => Task.FromResult(workers);

        public Task BroadcastStartAsync(byte[] utf8Json)
        {
            var json = System.Text.Encoding.UTF8.GetString(utf8Json);
            foreach (var host in _hosts) host.Start(json);
            return Task.CompletedTask;
        }

        public async Task<string> SendAsync(int worker, string kind, string json, CancellationToken ct)
        {
            Interlocked.Increment(ref Sends);
            Batches.Enqueue(json);
            if (worker == hangWorker) return await new TaskCompletionSource<string>().Task;
            int delay;
            lock (_random) delay = _random.Next(0, 3);
            for (int i = 0; i < delay; i++) await Task.Delay(1, ct);
            return kind switch
            {
                "candidates" => await _hosts[worker].EvaluateCandidatesAsync(json),
                "pairs" => await _hosts[worker].EvaluatePairsAsync(json),
                _ => throw new ArgumentOutOfRangeException(nameof(kind)),
            };
        }

        public Task WarnAsync(string message)
        {
            Warnings.Enqueue(message);
            return Task.CompletedTask;
        }
    }

    [Theory]
    [MemberData(nameof(HillClimbBatchTests.Cases), MemberType = typeof(HillClimbBatchTests))]
    public async Task PoolEvaluator_EndToEnd_MatchesCooperative(string caseName)
    {
        var ct = TestContext.Current.CancellationToken;
        var fixture = HillClimbBatchTests.CaseFixture(caseName);
        var cooperative = await fixture.Service(cooperative: true).OptimizeAsync(fixture.Request, ct);

        var transport = new HostTransport(() => new HillClimbWorkerHost(fixture.Core()));
        var pool = await ReadyPool(transport, minRemoteBatch: 1);
        var result = await fixture.Service(cooperative: true, pool, minRemoteBatch: 1).OptimizeAsync(fixture.Request, ct);

        transport.Sends.Should().BeGreaterThan(0);
        transport.Warnings.Should().BeEmpty();
        pool.IsReady.Should().BeTrue();
        // Every item in every batch (candidates, pair members and the current set) is in its slot's list: indices only.
        transport.Batches.Should().AllSatisfy(json => json.Should().NotContain("\"Name\""));
        transport.Batches.Should().Contain(json => json.Contains("\"pairs\":[["), "the run reaches a pair batch");
        result.FitnessScore.Should().Be(cooperative.FitnessScore);
        HillClimbBatchTests.Names(result).Should().BeEquivalentTo(HillClimbBatchTests.Names(cooperative));
        result.Status.Should().Be(cooperative.Status);
        HillClimbBatchTests.ExpectCaseResult(caseName, cooperative);
    }

    [Fact]
    public async Task PoolEvaluator_InListItems_SentAsIndices_SharedSetReusedPerChunk()
    {
        var ct = TestContext.Current.CancellationToken;
        var heads = Items(100);
        var ring = new GearItem { Name = "Listed Ring" };
        var outsider = new GearItem { Name = "Unlisted Body" };
        var context = Context() with
        {
            Candidates = new Dictionary<string, IReadOnlyList<GearItem?>> { ["head"] = [null, .. heads], ["ring1"] = [null, ring] },
        };
        var bestSet = new Dictionary<string, GearItem?> { ["head"] = heads[3], ["ring1"] = ring, ["body"] = outsider, ["feet"] = null };
        var hosts = new ConcurrentDictionary<int, (GearItem?[] Items, Dictionary<string, GearItem?> Set)>();
        string? startJson = null;
        var transport = new FakeTransport(workers: 3)
        {
            OnSend = (_, _, json, _) =>
            {
                var start = HillClimbWire.DeserializeStart(startJson!);
                var decoded = HillClimbWire.Decode(HillClimbWire.DeserializeCandidates(json), HillClimbWire.ContextOf(start).Candidates);
                hosts[IndexOf(decoded.Items[0])] = (decoded.Items, decoded.BestSet);
                return Task.FromResult(HillClimbWire.SerializeResult(decoded.RunId,
                    decoded.Items.Select(i => new[] { (double)IndexOf(i) }).ToArray()));
            },
        };
        var pool = await ReadyPool(transport);
        var runId = Guid.NewGuid();
        await pool.StartRunAsync(runId, context, ct);
        startJson = transport.Broadcasts.Single();

        var results = await pool.EvaluateCandidatesAsync(runId, bestSet, "head", heads, ct);

        results.Select(r => r![0]).Should().Equal(Enumerable.Range(0, 100).Select(i => (double)i));
        transport.Sends.Should().HaveCount(6);
        var sets = transport.Sends.Select(s => s.Json[..s.Json.IndexOf("\"items\":", StringComparison.Ordinal)]).Distinct().ToList();
        sets.Should().ContainSingle("every chunk of a batch shares one written set");
        sets[0].Should().Contain("\"head\":4").And.Contain("\"ring1\":1").And.Contain("\"feet\":null")
            .And.Contain("Unlisted Body", "an item outside its slot's list travels as JSON");
        transport.Sends.Should().AllSatisfy(s => s.Json[s.Json.IndexOf("\"items\":", StringComparison.Ordinal)..].Should().NotContain("Name"));
        hosts.Values.Should().AllSatisfy(h =>
        {
            h.Set["head"]!.Name.Should().Be("i3");
            h.Set["ring1"]!.Name.Should().Be("Listed Ring");
            h.Set["body"]!.Name.Should().Be("Unlisted Body");
            h.Set["feet"].Should().BeNull();
        });
    }

    [Fact]
    public async Task PoolEvaluator_StartRun_WrittenInSlices()
    {
        var ct = TestContext.Current.CancellationToken;
        int pauses = 0;
        var transport = new FakeTransport(workers: 2);
        var pool = new WorkerPoolHillClimbEvaluator(transport)
        {
            StartPauseAsync = async () => { Interlocked.Increment(ref pauses); await Task.Yield(); },
            StartWriteSlice = TimeSpan.Zero,
        };
        pool.EnsureStarted();
        await pool.Started;
        var context = Context() with
        {
            Candidates = new Dictionary<string, IReadOnlyList<GearItem?>> { ["head"] = [null, .. Items(10)], ["neck"] = Items(5) },
        };
        var runId = Guid.NewGuid();

        await pool.StartRunAsync(runId, context, ct);

        pauses.Should().Be(16, "a zero slice hands control back before every item");
        transport.Broadcasts.Should().ContainSingle().Which.Should().Be(HillClimbWire.SerializeStart(runId, context));
    }
}
