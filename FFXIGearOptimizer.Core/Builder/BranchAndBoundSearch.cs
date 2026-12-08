using System.Diagnostics;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Builder;

/// <summary>
/// Test seam: stop after <see cref="NodeLimit"/> nodes; run the tasks sequentially, in order; split the
/// work at <see cref="TaskDepth"/> pools instead of the core-count-dependent default. <see cref="YieldSlice"/>:
/// on the cooperative path, the longest the search runs between yields (null = <see cref="BranchAndBoundSearch.DefaultYieldSlice"/>;
/// <see cref="TimeSpan.Zero"/> yields before every task).
/// </summary>
internal sealed record SearchLimits(long NodeLimit = long.MaxValue, bool Sequential = false, int? TaskDepth = null,
    TimeSpan? YieldSlice = null);

/// <summary>
/// Exact depth-first branch-and-bound over candidate pools (spec §5.4).
/// <para>
/// A set's full order is: normalized shortfall (lower is better), the objective tuple (larger is better),
/// then the tie-break of spec §5.2 (more empty slots, fewer unquantified candidates, ordinal item names, and
/// finally a slot-ordered key so the order is total). Feasible sets have shortfall exactly 0, so one order
/// covers both the feasible case and the least-shortfall fallback.
/// </para>
/// <para>
/// <b>Phase A</b> admits only feasible sets and cuts any branch where an AtLeast/AtMost requirement can no
/// longer be met. It also remembers the least-shortfall leaf it reached, which is the answer if the search
/// stops before a feasible set is found. If phase A finishes without a feasible set (proving none exists),
/// <b>phase B</b> searches for the least-shortfall set with a shortfall lower bound.
/// </para>
/// <para>
/// <b>Objective cut and ties.</b> A branch whose optimistic objective is below a task's best is cut. When it
/// <i>ties</i>, it is cut only if it also cannot win the tie-break: the most empty slots it can still reach
/// is fewer than the best's, or equal and the fewest unquantified candidates it can reach is more. Branches
/// that could still tie on both are explored, and the leaf comparison applies the full order. So each task
/// returns the best set of its subtree on the full order.
/// </para>
/// <para>
/// <b>Determinism under parallelism.</b> The work is split into tasks (choices of the first one or two
/// pools). Each task keeps its own best. Tasks cut against the shared best only when the branch is
/// <i>strictly</i> worse on (shortfall, objective), so a branch holding a globally best set is never cut
/// because of another task's timing. Task results are merged in task order with the full order.
/// </para>
/// </summary>
internal sealed class BranchAndBoundSearch
{
    private const double Eps = 1e-9;
    private const int CheckEvery = 1024;

    /// <summary>Cooperative path: the longest the search runs before it yields to the host (about two frames).</summary>
    internal static readonly TimeSpan DefaultYieldSlice = TimeSpan.FromMilliseconds(30);

    private readonly IReadOnlyList<Pool> _originalPools;
    private readonly GoalEvaluator _evaluator;
    private readonly TimeSpan _budget;
    private readonly CancellationToken _ct;
    private readonly SearchLimits _limits;
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    private readonly Choice[][] _pools;      // search order
    private readonly int _n;                 // vector length
    private readonly int _m;                 // objective length
    private readonly bool[] _optimisticUsesMax;
    private readonly bool[] _isMax;          // [i]: a Max stat (StatAggregation.Max): the largest value counts, not the sum
    private readonly double[][] _suffixMax;  // [p][i]: Σ over pools p..end of the max candidate value (Max stat: the max of them)
    private readonly double[][] _suffixMin;
    private readonly int[] _suffixMaxEmpty;  // [p]: Σ over pools p..end of the most empty slots of a choice
    private readonly int[] _suffixMinUnq;    // [p]: number of pools p..end whose choices are all unquantified
    private readonly Choice?[] _maxEmptyChoice;       // [p]: the pool's unique max-empty choice, or null
    private readonly string[][] _suffixNames;         // [p]: names of the distinct items in pools p..end, ordinal
    private readonly bool[] _suffixUniqueMaxEmpty;    // [p]: pools p..end all have a unique max-empty choice

    // Covering bound for ties (see MinEmptySlotsLost). Rows: one per objective term, then one per requirement.
    private readonly int[] _requirementGoal;          // goal index of requirement row m + j
    private readonly double[][] _freeGain;            // [p][row]: Σ over "free" pools p..end of their best gain
    private readonly double[][][] _paidPrefix;        // [p][row][k]: sum of the k largest gains of "paid" pools p..end
    private readonly double[] _base;

    // Set bonuses (GoalEvaluator.SetBonuses): a set's bonus depends on its piece count over the whole set, so it is
    // added at the leaves. _setReach[p][s]: the most pieces of set s pools p..end can still add.
    // _setGain[s][c][row]: a covering row's gain from set s's bonus at c pieces.
    private readonly BuilderSetBonuses? _sets;
    private readonly int[][] _setReach = [];
    private readonly double[][][] _setGain = [];

    private volatile bool _stop;
    private bool _phaseA;
    private Bound? _shared;                  // read with Volatile.Read, written under _sharedLock
    private readonly object _sharedLock = new();
    private long _nodes, _cuts;

    // Progress: workers add their nodes in CheckEvery steps to _liveNodes (so it lags by < CheckEvery per
    // worker); a report is sent by whichever worker wins the compare-exchange on _reporting (see MaybeReport).
    private static readonly long ReportIntervalTicks = Stopwatch.Frequency / 4; // 250 ms
    private readonly IProgress<BuilderProgress>? _progress;
    private long _liveNodes;
    private long _lastReportTicks;           // _clock ticks when the last report returned
    private int _reporting;                  // 1 while a worker is reporting

    public BranchAndBoundSearch(IReadOnlyList<Pool> pools, GoalEvaluator evaluator, TimeSpan budget,
        CancellationToken ct, SearchLimits? limits = null, IProgress<BuilderProgress>? progress = null)
    {
        _originalPools = pools;
        _evaluator = evaluator;
        _budget = budget;
        _ct = ct;
        _limits = limits ?? new SearchLimits();
        _progress = progress;

        var goals = evaluator.ActiveGoals;
        _n = goals.Count;
        _m = evaluator.ObjectiveLength;
        _base = evaluator.BaseVector();
        _optimisticUsesMax = goals.Select(g => g.Kind is StatGoalKind.Maximize or StatGoalKind.AtLeast).ToArray();
        _isMax = Enumerable.Range(0, _n).Select(evaluator.IsMax).ToArray();

        // Priority-1 goals: the Maximize/Minimize goals with the smallest priority.
        var objectiveGoals = goals.Select((g, i) => (g, i))
            .Where(x => x.g.Kind is StatGoalKind.Maximize or StatGoalKind.Minimize).ToList();
        (int Index, double Sign)[] top = objectiveGoals.Count == 0 ? [] : objectiveGoals
            .Where(x => x.g.Priority == objectiveGoals.Min(y => y.g.Priority))
            .Select(x => (Index: x.i, Sign: x.g.Kind == StatGoalKind.Maximize ? 1.0 : -1.0)).ToArray();

        double TopScore(Choice c) => top.Sum(t => t.Sign * c.Vector[t.Index]);
        double TopRange(Choice[] cs) => cs.Length == 0 ? 0
            : top.Sum(t => cs.Max(c => c.Vector[t.Index]) - cs.Min(c => c.Vector[t.Index]));

        // Pools holding a set piece go first: a set's bonus is bounded by the most pieces the remaining pools can
        // add, so fixing the set pools early makes that bound exact high in the tree. Left last (a set piece often
        // has no top-goal value of its own), every branch above them keeps the full bonus open and is rarely cut
        // (WHM Cure with the Kaykaus set: 208M nodes, against 1.9M).
        _pools = pools
            .Select((pool, index) => (Choices: pool.Candidates.Select(c => new Choice(c)).ToArray(), Index: index))
            .OrderByDescending(x => x.Choices.Any(c => c.HoldsSetPiece))
            .ThenByDescending(x => TopRange(x.Choices))
            .ThenBy(x => x.Choices.Length)
            .ThenBy(x => x.Index)
            .Select(x => x.Choices
                .OrderByDescending(TopScore)
                .ThenByDescending(c => c.Empty)
                .ThenBy(c => c.Unquantified ? 1 : 0)
                .ThenBy(c => c.NamesKey, StringComparer.Ordinal)
                .ToArray())
            .ToArray();

        var p = _pools.Length;
        _suffixMax = new double[p + 1][];
        _suffixMin = new double[p + 1][];
        _suffixMax[p] = new double[_n];
        _suffixMin[p] = new double[_n];
        _suffixMaxEmpty = new int[p + 1];
        _suffixMinUnq = new int[p + 1];
        _suffixNames = new string[p + 1][];
        for (var q = 0; q <= p; q++)
            _suffixNames[q] = _pools.Skip(q)
                .SelectMany(cs => cs.SelectMany(c => c.Candidate.Items.Values))
                .OfType<GearItem>().Distinct(ReferenceEqualityComparer.Instance).Cast<GearItem>()
                .Select(i => i.Name).Order(StringComparer.Ordinal).ToArray();
        _maxEmptyChoice = new Choice?[p];
        _suffixUniqueMaxEmpty = new bool[p + 1];
        _suffixUniqueMaxEmpty[p] = true;
        for (var q = p - 1; q >= 0; q--)
        {
            _suffixMax[q] = new double[_n];
            _suffixMin[q] = new double[_n];
            for (var i = 0; i < _n; i++)
            {
                double max = double.NegativeInfinity, min = double.PositiveInfinity;
                foreach (var c in _pools[q])
                {
                    max = Math.Max(max, c.Vector[i]);
                    min = Math.Min(min, c.Vector[i]);
                }
                if (_pools[q].Length == 0) max = min = 0;
                // A Max stat's final value is max(partial, chosen values): at most the best single remaining
                // value (every pool picks one choice, values are >= 0), at least the largest pool minimum.
                _suffixMax[q][i] = _isMax[i] ? Math.Max(_suffixMax[q + 1][i], max) : _suffixMax[q + 1][i] + max;
                _suffixMin[q][i] = _isMax[i] ? Math.Max(_suffixMin[q + 1][i], min) : _suffixMin[q + 1][i] + min;
            }
            _suffixMaxEmpty[q] = _suffixMaxEmpty[q + 1] + (_pools[q].Length == 0 ? 0 : _pools[q].Max(c => c.Empty));
            _suffixMinUnq[q] = _suffixMinUnq[q + 1] + (_pools[q].Length > 0 && _pools[q].All(c => c.Unquantified) ? 1 : 0);
            var maxEmptyChoices = _pools[q].Where(c => c.Empty == _pools[q].Max(x => x.Empty)).ToList();
            _maxEmptyChoice[q] = maxEmptyChoices.Count == 1 ? maxEmptyChoices[0] : null;
            _suffixUniqueMaxEmpty[q] = _suffixUniqueMaxEmpty[q + 1] && _maxEmptyChoice[q] != null;
        }

        _sets = evaluator.SetBonuses;
        if (_sets != null)
        {
            _setReach = new int[p + 1][];
            _setReach[p] = new int[_sets.Count];
            for (var q = p - 1; q >= 0; q--)
            {
                _setReach[q] = new int[_sets.Count];
                for (var s = 0; s < _sets.Count; s++)
                    _setReach[q][s] = _setReach[q + 1][s] + (_pools[q].Length == 0 ? 0 : _pools[q].Max(c => c.SetCount(s)));
            }
        }

        // Rows for the covering bound: each objective term's contribution, then each requirement's
        // contribution in its "good" direction (AtLeast: +v, AtMost: -v).
        var priorities = goals.Where(g => g.Kind is StatGoalKind.Maximize or StatGoalKind.Minimize)
            .Select(g => g.Priority).Distinct().Order().ToArray();
        _requirementGoal = Enumerable.Range(0, _n)
            .Where(i => goals[i].Kind is StatGoalKind.AtLeast or StatGoalKind.AtMost).ToArray();
        var rows = _m + _requirementGoal.Length;
        double Gain(Choice c, int row)
        {
            if (row >= _m)
            {
                var i = _requirementGoal[row - _m];
                return goals[i].Kind == StatGoalKind.AtLeast ? c.Vector[i] : -c.Vector[i];
            }
            // Positive part per goal: a goal already past its cap (or Minimize floor) absorbs a negative
            // contribution, so the term can gain the full positive parts of the other goals. Each scored
            // function is monotone and 1-Lipschitz, so Σ max(0, sign·v) bounds the term's gain; the raw
            // signed sum does not (e.g. MND −5 over its cap, HP +5 under its cap: raw 0, real +5).
            // A Max stat (values and partial >= 0) gains max(partial, v) − partial <= max(0, v) from one pool,
            // and at most the largest such gain over all pools, so the summed gains still bound it.
            double sum = 0;
            for (var i = 0; i < _n; i++)
            {
                if (goals[i].Kind is not (StatGoalKind.Maximize or StatGoalKind.Minimize)) continue;
                if (Array.IndexOf(priorities, goals[i].Priority) != row) continue;
                sum += Math.Max(0, goals[i].Kind == StatGoalKind.Maximize ? c.Vector[i] : -c.Vector[i]);
            }
            return sum;
        }

        if (_sets != null)
        {
            // A set bonus needs no slot of its own (its pieces are paid for by their pools), so the covering bound
            // counts the most a set can still give as free gain, scored like a choice's vector.
            _setGain = new double[_sets.Count][][];
            for (var s = 0; s < _sets.Count; s++)
            {
                _setGain[s] = new double[_sets.MaxPieces(s) + 1][];
                for (var c = 0; c <= _sets.MaxPieces(s); c++)
                {
                    _setGain[s][c] = new double[rows];
                    var asChoice = new Choice(_sets.Vector(s, c));
                    for (var row = 0; row < rows; row++) _setGain[s][c][row] = Math.Max(0, Gain(asChoice, row));
                }
            }
        }

        _freeGain = new double[p + 1][];
        _paidPrefix = new double[p + 1][][];
        for (var start = 0; start <= p; start++)
        {
            _freeGain[start] = new double[rows];
            _paidPrefix[start] = new double[rows][];
            for (var row = 0; row < rows; row++)
            {
                var paid = new List<double>();
                for (var q = start; q < p; q++)
                {
                    if (_pools[q].Length == 0) continue;
                    var maxEmpty = _pools[q].Max(c => c.Empty);
                    var best = Math.Max(0, _pools[q].Max(c => Gain(c, row)));
                    var freeBest = _pools[q].Where(c => c.Empty == maxEmpty).Max(c => Gain(c, row));
                    // A pool whose max-empty choice already gains is "free" (counted at its best gain, no cost);
                    // otherwise any gain needs a choice with fewer empty slots: at least one slot lost.
                    if (freeBest > 0) _freeGain[start][row] += best;
                    else if (best > 0) paid.Add(best);
                }
                paid.Sort((a, b) => b.CompareTo(a));
                var prefix = new double[paid.Count + 1];
                for (var k = 0; k < paid.Count; k++) prefix[k + 1] = prefix[k] + paid[k];
                _paidPrefix[start][row] = prefix;
            }
        }
    }

    /// <summary>
    /// Lower bound on the empty slots a completion of this branch (pools p..end) must give up, relative to
    /// taking every pool's max-empty choice, to reach <paramref name="target"/> on every objective term and,
    /// in phase A, to meet every requirement. int.MaxValue when it can't be reached at all.
    /// Each term's final value is at most its current value plus the summed per-pool gains, where a
    /// choice's gain is Σ over the term's goals of max(0, sign·v). Each goal's scored (capped) value is
    /// monotone and 1-Lipschitz in its raw value, so its change is at most max(0, Σ sign·v) ≤ Σ max(0, sign·v)
    /// over the pools. Requirement rows use raw values, which are not capped.
    /// </summary>
    /// <param name="setCounts">Set pieces chosen so far: the set bonuses this branch can still reach count as free gain.</param>
    private int MinEmptySlotsLost(int p, double[] partial, double[] target, double[] buffer, int[] setCounts)
    {
        _evaluator.ObjectiveInto(partial, buffer);
        var lost = 0;
        for (var t = 0; t < _m; t++)
            lost = Math.Max(lost, PoolsNeeded(p, t, target[t] - Eps - buffer[t] - SetGain(p, t, setCounts)));
        if (_phaseA)
            for (var j = 0; j < _requirementGoal.Length; j++)
            {
                var i = _requirementGoal[j];
                var g = _evaluator.ActiveGoals[i];
                var need = g.Kind == StatGoalKind.AtLeast ? g.Value!.Value - Eps - partial[i] : partial[i] - g.Value!.Value - Eps;
                lost = Math.Max(lost, PoolsNeeded(p, _m + j, need - SetGain(p, _m + j, setCounts)));
            }
        return lost;
    }

    /// <summary>The most covering row <paramref name="row"/> can gain from set bonuses over the piece counts still reachable.</summary>
    private double SetGain(int p, int row, int[] setCounts)
    {
        if (_sets == null) return 0;
        double total = 0;
        for (var s = 0; s < _sets.Count; s++)
        {
            var high = Math.Min(_sets.MaxPieces(s), setCounts[s] + _setReach[p][s]);
            double best = 0;
            for (var c = Math.Min(setCounts[s], high); c <= high; c++) best = Math.Max(best, _setGain[s][c][row]);
            total += best;
        }
        return total;
    }

    private int PoolsNeeded(int p, int row, double need)
    {
        var have = _freeGain[p][row];
        if (need <= have) return 0;
        var prefix = _paidPrefix[p][row];
        for (var k = 1; k < prefix.Length; k++)
            if (have + prefix[k] >= need) return k;
        return int.MaxValue;
    }

    /// <summary>Runs the search, each phase's tasks on the thread pool (or in order with <see cref="SearchLimits.Sequential"/>).</summary>
    public BuilderResult Run()
    {
        // This phase runner never returns an incomplete task, so the whole run completes synchronously.
        var run = RunCoreAsync((tasks, results) =>
        {
            RunTasks(tasks, results);
            return Task.CompletedTask;
        });
        Debug.Assert(run.IsCompleted);
        return run.GetAwaiter().GetResult();
    }

    /// <summary>
    /// The same search and result as <see cref="Run"/>, for a single-threaded host (the browser): each
    /// phase runs its tasks one at a time on the calling thread and awaits <paramref name="yieldAsync"/>
    /// before the first and then about every <see cref="SearchLimits.YieldSlice"/>: a task still running when
    /// its slice ends pauses, leaving the rest of its subtree as new tasks that run next (see
    /// <see cref="Worker.Run"/>). So the host can repaint and deliver progress; a cancel or an elapsed budget
    /// then stops the search before the next task.
    /// </summary>
    public Task<BuilderResult> RunAsync(Func<Task> yieldAsync)
    {
        ArgumentNullException.ThrowIfNull(yieldAsync);
        return RunCoreAsync((tasks, results) => RunTasksCooperativelyAsync(tasks, results, yieldAsync));
    }

    /// <summary>Seed, phase A, phase B and the result; <paramref name="runTasks"/> fills a phase's task results.</summary>
    private async Task<BuilderResult> RunCoreAsync(Func<List<SearchTask>, (Best? Best, Best? Fallback)[], Task> runTasks)
    {
        if (_budget <= TimeSpan.Zero || _ct.IsCancellationRequested) _stop = true;

        // An invalid seed (locked items that conflict) is neither a bound nor a candidate: it is returned
        // only when the search finds no set at all.
        var (seed, seedValid) = Greedy();
        var candidates = new List<Best?> { seedValid ? seed : null };
        Best? feasible = null;

        // Phase A: feasible sets only; also remembers the least-shortfall leaf it reached.
        _phaseA = true;
        _shared = seedValid && seed.Shortfall == 0 ? new Bound(0, seed.Objective, seed.Raw) : null;
        _lastReportTicks = _clock.ElapsedTicks;
        if (!_stop)
        {
            var (best, fallback) = await RunPhaseAsync(runTasks);
            feasible = best;
            candidates.Add(fallback);
        }
        if (seedValid && seed.Shortfall == 0 && (feasible == null || seed.BetterThan(feasible))) feasible = seed;

        // Phase B: phase A finished without a feasible set, so none exists: least shortfall.
        if (feasible == null && !_stop)
        {
            _phaseA = false;
            _shared = seedValid ? new Bound(seed.Shortfall, seed.Objective, seed.Raw) : null;
            candidates.Add((await RunPhaseAsync(runTasks)).Best);
        }

        var result = feasible ?? candidates.OfType<Best>().DefaultIfEmpty(seed).Aggregate((a, b) => b.BetterThan(a) ? b : a);
        var built = BuildResult(result, provenOptimal: !_stop);

        // Every worker has finished (Parallel.For has joined, or the tasks ran in order), so no sampled
        // report can follow this one.
        _progress?.Report(new BuilderProgress(built.Stats.NodesVisited, built.Stats.ElapsedMs, built.Totals, built.RequirementsMet));
        return built;
    }

    // ---- set bonuses ---------------------------------------------------------------------------

    /// <summary>Adds each set's bonus at its piece count to <paramref name="raw"/>.</summary>
    private void AddSetBonuses(int[] counts, double[] raw)
    {
        for (var s = 0; s < _sets!.Count; s++)
            _evaluator.Combine(raw, _sets.Vector(s, counts[s]), raw);
    }

    /// <summary>
    /// Adds to <paramref name="optimistic"/> the best bonus each set can still reach from pool <paramref name="p"/> on:
    /// per goal, the largest (Maximize/AtLeast) or smallest (Minimize/AtMost) value over the piece counts it can end with.
    /// </summary>
    private void AddOptimisticSetBonuses(int p, int[] counts, double[] optimistic, double[] buffer)
    {
        for (var s = 0; s < _sets!.Count; s++)
        {
            var low = counts[s];
            var high = Math.Min(_sets.MaxPieces(s), low + _setReach[p][s]);
            for (var i = 0; i < _n; i++)
            {
                var value = _sets.Vector(s, low)[i];
                for (var c = low + 1; c <= high; c++)
                {
                    var v = _sets.Vector(s, c)[i];
                    value = _optimisticUsesMax[i] ? Math.Max(value, v) : Math.Min(value, v);
                }
                buffer[i] = value;
            }
            _evaluator.Combine(optimistic, buffer, optimistic);
        }
    }

    // ---- search ------------------------------------------------------------------------------

    private async Task<(Best? Best, Best? Fallback)> RunPhaseAsync(
        Func<List<SearchTask>, (Best? Best, Best? Fallback)[], Task> runTasks)
    {
        var tasks = MakeTasks();
        var results = new (Best? Best, Best? Fallback)[tasks.Count];
        await runTasks(tasks, results);

        Best? best = null, fallback = null;
        foreach (var (b, f) in results)
        {
            if (b != null && (best == null || b.BetterThan(best))) best = b;
            if (f != null && (fallback == null || f.BetterThan(fallback))) fallback = f;
        }
        return (best, fallback);
    }

    /// <summary>
    /// One at a time on the calling thread, in DFS order, awaiting <paramref name="yieldAsync"/> before the
    /// first task and then whenever <see cref="SearchLimits.YieldSlice"/> has passed since the last yield. A task
    /// still running when the slice ends pauses (<see cref="Worker.PauseAtTicks"/>) and hands back the rest of
    /// its subtree as tasks, which run next, after the yield. The worker keeps its best across tasks, as one
    /// sequential search would, so the split costs no pruning; the full order is total, so the set found is the
    /// same. The phase's best and fallback are the worker's, in <paramref name="results"/>[0].
    /// </summary>
    private async Task RunTasksCooperativelyAsync(List<SearchTask> tasks, (Best? Best, Best? Fallback)[] results,
        Func<Task> yieldAsync)
    {
        var worker = new Worker(this);
        var sliceTicks = (long)((_limits.YieldSlice ?? DefaultYieldSlice).TotalSeconds * Stopwatch.Frequency);
        var pending = new Stack<SearchTask>(Enumerable.Reverse(tasks));
        long? lastYield = null;
        (Best? Best, Best? Fallback) running = (null, null);
        while (pending.Count > 0 && !_stop)
        {
            if (lastYield == null || _clock.ElapsedTicks - lastYield.Value >= sliceTicks)
            {
                await yieldAsync();
                lastYield = _clock.ElapsedTicks;
            }
            CheckBudgetAndCancel();
            if (_stop) break;

            worker.PauseAtTicks = lastYield.Value + sliceTicks;
            running = worker.Run(pending.Pop(), keepBest: true);
            // The rest of a paused task, in DFS order: push it back so it runs before the tasks after it.
            for (var k = worker.Remainder.Count - 1; k >= 0; k--) pending.Push(worker.Remainder[k]);
        }
        if (results.Length > 0) results[0] = running;
        _nodes += worker.Nodes;
        _cuts += worker.Cuts;
    }

    private void RunTasks(List<SearchTask> tasks, (Best? Best, Best? Fallback)[] results)
    {
        if (_limits.Sequential)
        {
            var worker = new Worker(this);
            for (var i = 0; i < tasks.Count && !_stop; i++) results[i] = worker.Run(tasks[i]);
            _nodes += worker.Nodes;
            _cuts += worker.Cuts;
        }
        else
        {
            Parallel.For(0, tasks.Count,
                () => new Worker(this),
                (index, _, worker) =>
                {
                    if (!_stop) results[index] = worker.Run(tasks[index]);
                    return worker;
                },
                worker =>
                {
                    Interlocked.Add(ref _nodes, worker.Nodes);
                    Interlocked.Add(ref _cuts, worker.Cuts);
                });
        }
    }

    /// <param name="Blocked">The slots the prefix's items block (<see cref="GearCompatibility.BlockedSlotMask"/>).</param>
    /// <param name="Occupied">The blockable slots the prefix fills (<see cref="GearCompatibility.SlotMask"/>).</param>
    /// <param name="Groups">The reward groups the prefix's items use (<see cref="GearCompatibility.RewardGroupMask"/>).</param>
    private sealed record SearchTask(Choice[] Prefix, int Blocked, int Occupied, ulong Groups);

    /// <summary>Choices of the first pool (or the first two when the first is small), in DFS order.</summary>
    private List<SearchTask> MakeTasks()
    {
        var depth = _pools.Length == 0 ? 0
            : _limits.TaskDepth is int pinned ? Math.Clamp(pinned, 1, _pools.Length)
            : _pools[0].Length >= 2 * Environment.ProcessorCount || _pools.Length == 1 ? 1 : 2;

        var tasks = new List<SearchTask>();
        void Expand(int p, List<Choice> prefix, int blocked, int occupied, ulong groups)
        {
            if (p == depth)
            {
                tasks.Add(new SearchTask(prefix.ToArray(), blocked, occupied, groups));
                return;
            }
            foreach (var c in _pools[p])
            {
                if (c.ConflictsWith(blocked, occupied, groups)) continue;
                prefix.Add(c);
                Expand(p + 1, prefix, blocked | c.Blocks, occupied | c.Occupies, groups | c.Groups);
                prefix.RemoveAt(prefix.Count - 1);
            }
        }
        Expand(0, [], 0, 0, 0);
        return tasks;
    }

    /// <summary>Called by a worker every <see cref="CheckEvery"/> nodes: budget/cancellation, then progress.</summary>
    private void Checkpoint()
    {
        CheckBudgetAndCancel();
        if (_progress == null) return;
        Interlocked.Add(ref _liveNodes, CheckEvery);
        if (!_stop) MaybeReport();
    }

    private void CheckBudgetAndCancel()
    {
        if (_clock.Elapsed >= _budget || _ct.IsCancellationRequested) _stop = true;
    }

    /// <summary>
    /// Sends a sample when at least 250 ms passed since the previous report <i>returned</i>. Thread-safe:
    /// only the worker that wins the compare-exchange on <see cref="_reporting"/> reports, one at a time, and
    /// it moves <see cref="_lastReportTicks"/> after Report returns. So two reports are always ≥ 250 ms apart,
    /// even when the reporting thread is preempted between deciding to report and calling Report.
    /// </summary>
    private void MaybeReport()
    {
        if (_clock.ElapsedTicks - Interlocked.Read(ref _lastReportTicks) < ReportIntervalTicks) return;
        if (Interlocked.CompareExchange(ref _reporting, 1, 0) != 0) return;
        try
        {
            // Re-check: another worker may have reported between the first check and taking the flag.
            if (_clock.ElapsedTicks - Interlocked.Read(ref _lastReportTicks) < ReportIntervalTicks) return;

            Bound? best;
            lock (_sharedLock) best = _shared;
            // In phase A the shared best is only ever a feasible set; in phase B none exists.
            var totals = best == null ? null : _evaluator.Totals(best.Raw);
            _progress!.Report(new BuilderProgress(Interlocked.Read(ref _liveNodes), _clock.ElapsedMilliseconds, totals,
                best != null && _phaseA));
            Interlocked.Exchange(ref _lastReportTicks, _clock.ElapsedTicks);
        }
        finally
        {
            Volatile.Write(ref _reporting, 0);
        }
    }

    private void Publish(double shortfall, double[] objective, double[] raw)
    {
        var current = Volatile.Read(ref _shared);
        if (current != null && !current.IsBeatenBy(shortfall, objective)) return;
        lock (_sharedLock)
        {
            current = _shared;
            if (current == null || current.IsBeatenBy(shortfall, objective))
                Volatile.Write(ref _shared, new Bound(shortfall, (double[])objective.Clone(), raw));
        }
    }

    private sealed class Worker
    {
        private readonly BranchAndBoundSearch _s;
        private readonly Choice[] _chosen;
        private readonly double[][] _partial;
        private readonly double[] _optimistic;
        private readonly double[] _objective;
        private readonly double[] _partialObjective;
        private readonly int[][] _counts;   // [depth][set]: set pieces chosen so far
        private readonly double[] _leafRaw; // a leaf's raw totals with its set bonuses
        private readonly double[] _setBuffer;
        private Best? _local;
        private Best? _fallback;

        public long Nodes, Cuts;

        /// <summary>
        /// Cooperative path: the search clock time (ticks) at which <see cref="Run"/> pauses, checked every
        /// <see cref="CheckEvery"/> nodes. long.MaxValue (the default): never.
        /// </summary>
        public long PauseAtTicks = long.MaxValue;

        /// <summary>
        /// After a paused <see cref="Run"/>: the part of its subtree it did not search, as tasks in DFS order
        /// (the node it paused at, then the untried siblings of each node on its path, deepest first). Empty
        /// when the task finished.
        /// </summary>
        public List<SearchTask> Remainder { get; } = [];

        private bool _pausing;

        public Worker(BranchAndBoundSearch s)
        {
            _s = s;
            _chosen = new Choice[s._pools.Length];
            _partial = new double[s._pools.Length + 1][];
            for (var i = 0; i < _partial.Length; i++) _partial[i] = new double[s._n];
            _optimistic = new double[s._n];
            _objective = new double[s._m];
            _partialObjective = new double[s._m];
            var sets = s._sets?.Count ?? 0;
            _counts = new int[s._pools.Length + 1][];
            for (var i = 0; i < _counts.Length; i++) _counts[i] = new int[sets];
            _leafRaw = new double[s._n];
            _setBuffer = new double[s._n];
        }

        private static void AddCounts(int[] a, Choice c, int[] into)
        {
            for (var s = 0; s < into.Length; s++) into[s] = a[s] + c.SetCount(s);
        }

        /// <param name="keepBest">Start from the best and fallback of this worker's earlier tasks instead of none.</param>
        public (Best?, Best?) Run(SearchTask task, bool keepBest = false)
        {
            if (!keepBest)
            {
                _local = null;
                _fallback = null;
            }
            _pausing = false;
            Remainder.Clear();
            Array.Copy(_s._base, _partial[0], _s._n);
            int empty = 0, unq = 0;
            for (var d = 0; d < task.Prefix.Length; d++)
            {
                _chosen[d] = task.Prefix[d];
                _s._evaluator.Combine(_partial[d], task.Prefix[d].Vector, _partial[d + 1]);
                AddCounts(_counts[d], task.Prefix[d], _counts[d + 1]);
                empty += task.Prefix[d].Empty;
                unq += task.Prefix[d].Unquantified ? 1 : 0;
            }
            Dfs(task.Prefix.Length, task.Blocked, task.Occupied, task.Groups, empty, unq);
            return (_local, _fallback);
        }

        /// <param name="blocked">The slots the chosen items block.</param>
        /// <param name="occupied">The blockable slots the chosen items fill.</param>
        /// <param name="groups">The reward groups the chosen items use.</param>
        private void Dfs(int p, int blocked, int occupied, ulong groups, int empty, int unq)
        {
            if (_pausing)
            {
                // Not visited yet: the whole subtree is left for later (and the node is counted then).
                Remainder.Add(new SearchTask(_chosen[..p], blocked, occupied, groups));
                return;
            }
            if (++Nodes % CheckEvery == 0)
            {
                _s.Checkpoint();
                if (_s._clock.ElapsedTicks >= PauseAtTicks) _pausing = true;
            }
            if (Nodes > _s._limits.NodeLimit) _s._stop = true;
            if (_s._stop) return;

            var partial = _partial[p];
            if (p == _s._pools.Length)
            {
                if (_s._sets != null)
                {
                    Array.Copy(partial, _leafRaw, partial.Length);
                    _s.AddSetBonuses(_counts[p], _leafRaw);
                    partial = _leafRaw;
                }
                Leaf(partial, empty, unq);
                return;
            }

            if (Cut(p, partial, empty, unq))
            {
                Cuts++;
                return;
            }

            var next = _partial[p + 1];
            var pool = _s._pools[p];
            for (var k = 0; k < pool.Length; k++)
            {
                var c = pool[k];
                if (c.ConflictsWith(blocked, occupied, groups)) continue;
                _s._evaluator.Combine(partial, c.Vector, next);
                if (_s._sets != null) AddCounts(_counts[p], c, _counts[p + 1]);
                _chosen[p] = c;
                Dfs(p + 1, blocked | c.Blocks, occupied | c.Occupies, groups | c.Groups, empty + c.Empty,
                    unq + (c.Unquantified ? 1 : 0));
                if (_s._stop) return;
                if (_pausing)
                {
                    // Paused below: this node's untried choices are left for later, after the deeper remainder.
                    for (var rest = k + 1; rest < pool.Length; rest++)
                    {
                        var r = pool[rest];
                        if (r.ConflictsWith(blocked, occupied, groups)) continue;
                        _chosen[p] = r;
                        Remainder.Add(new SearchTask(_chosen[..(p + 1)], blocked | r.Blocks, occupied | r.Occupies,
                            groups | r.Groups));
                    }
                    return;
                }
            }
        }

        /// <summary>
        /// True when no completion of this branch can beat <paramref name="best"/> on the tie-break
        /// (assuming it ties on shortfall and objective): it can't reach as many empty slots, or reaches
        /// exactly as many but can't get down to as few unquantified candidates. Names are not bounded.
        /// </summary>
        private bool CannotWinTie(int p, double[] partial, int empty, int unq, Best best)
        {
            // A tying set must reach the best's objective on every term (and, in phase A, every
            // requirement); covering those deficits costs at least `lost` empty slots.
            var lost = _s.MinEmptySlotsLost(p, partial, best.Objective, _partialObjective, _counts[p]);
            if (lost == int.MaxValue) return true;
            var maxEmpty = empty + _s._suffixMaxEmpty[p] - lost;
            if (maxEmpty != best.Empty) return maxEmpty < best.Empty;
            var minUnq = unq + _s._suffixMinUnq[p];
            if (minUnq != best.Unquantified) return minUnq > best.Unquantified;

            // With nothing to cover, a set that keeps as many empty slots as the best takes the max-empty
            // choice in every remaining pool. When that choice is unique in each pool, the only completion
            // that can tie is fixed: compare its tie-break directly (an invalid completion is not cut).
            if (lost > 0 || !_s._suffixUniqueMaxEmpty[p]) return NamesCannotWin(p, best);
            var completion = new Choice?[_chosen.Length];
            Array.Copy(_chosen, completion, p);
            for (var q = p; q < completion.Length; q++) completion[q] = _s._maxEmptyChoice[q];
            return !Best.TieBreakBetter(completion, best.Set);
        }

        /// <summary>
        /// For a branch that can only tie the best on empty slots: a tying set has as many items as the
        /// best (every choice of a pool fills the same slots, as in <see cref="CandidatePools.Build"/>), so its
        /// sorted name list is at least merge(chosen names, the smallest remaining item names).
        /// True when that bound is already larger than the best's names (it can't win; equal is not cut).
        /// </summary>
        private bool NamesCannotWin(int p, Best best)
        {
            var bestNames = best.SortedNames;
            var chosen = new List<string>();
            for (var q = 0; q < p; q++) chosen.AddRange(_chosen[q].Names);
            var rest = bestNames.Length - chosen.Count;
            var pool = _s._suffixNames[p];
            if (rest < 0 || rest > pool.Length) return false; // can't tie on item count: leave it to the leaves
            chosen.Sort(StringComparer.Ordinal);

            int a = 0, b = 0;
            for (var k = 0; k < bestNames.Length; k++)
            {
                string next;
                if (b >= rest || (a < chosen.Count && string.CompareOrdinal(chosen[a], pool[b]) <= 0)) next = chosen[a++];
                else next = pool[b++];
                var c = string.CompareOrdinal(next, bestNames[k]);
                if (c != 0) return c > 0;
            }
            return false;
        }

        private bool Cut(int p, double[] partial, int empty, int unq)
        {
            var max = _s._suffixMax[p];
            var min = _s._suffixMin[p];
            for (var i = 0; i < _optimistic.Length; i++)
            {
                var rest = _s._optimisticUsesMax[i] ? max[i] : min[i];
                _optimistic[i] = _s._isMax[i] ? Math.Max(partial[i], rest) : partial[i] + rest;
            }
            if (_s._sets != null) _s.AddOptimisticSetBonuses(p, _counts[p], _optimistic, _setBuffer);

            double lowerBound;
            var shared = Volatile.Read(ref _s._shared);
            if (_s._phaseA)
            {
                // AtLeast: partial + suffixMax < value; AtMost: partial + suffixMin > value.
                if (!_s._evaluator.IsFeasible(_optimistic)) return true;
                lowerBound = 0;
            }
            else
            {
                lowerBound = _s._evaluator.Shortfall(_optimistic);
                if (_local != null && lowerBound > _local.Shortfall + Eps) return true;
                if (shared != null && lowerBound > shared.Shortfall + Eps) return true;
            }

            // Objective: Objective() applies the caps to partial + suffixMax (Maximize) / suffixMin (Minimize).
            // Only branches that cannot hold a set with a strictly smaller shortfall are compared.
            _s._evaluator.ObjectiveInto(_optimistic, _objective);
            if (_local != null && lowerBound >= _local.Shortfall - Eps)
            {
                var c = GoalEvaluator.CompareSpans(_objective, _local.Objective);
                if (c < 0 || (c == 0 && CannotWinTie(p, partial, empty, unq, _local))) return true;
            }
            // Shared best: strictly worse only, so other tasks' timing never removes a best-key set.
            if (shared != null && lowerBound >= shared.Shortfall - Eps
                && GoalEvaluator.CompareSpans(_objective, shared.Objective) < 0) return true;
            return false;
        }

        private void Leaf(double[] raw, int empty, int unq)
        {
            var shortfall = _s._evaluator.Shortfall(raw);
            _s._evaluator.ObjectiveInto(raw, _objective);

            if (_s._phaseA && !_s._evaluator.IsFeasible(raw))
            {
                // Not an answer in phase A, but the least-shortfall leaf reached so far is the answer
                // if the search stops before any feasible set is found.
                if (Improves(_fallback, raw, shortfall, empty, unq, out var better)) _fallback = better;
                Cuts++;
                return;
            }

            if (Improves(_local, raw, shortfall, empty, unq, out var best))
            {
                _local = best;
                _s.Publish(shortfall, best!.Objective, best.Raw); // best.Raw is a private snapshot, never mutated
            }
        }

        /// <summary>True (with the new best) when this leaf beats <paramref name="current"/> on the full order.</summary>
        private bool Improves(Best? current, double[] raw, double shortfall, int empty, int unq, out Best? best)
        {
            best = null;
            if (current != null)
            {
                var c = Best.CompareKeys(shortfall, _objective, current.Shortfall, current.Objective);
                if (c < 0) return false;
                if (c == 0)
                {
                    if (empty != current.Empty) { if (empty < current.Empty) return false; }
                    else if (unq != current.Unquantified) { if (unq > current.Unquantified) return false; }
                    else
                    {
                        var tie = Snapshot(raw, shortfall);
                        if (!tie.BetterThan(current)) return false;
                        best = tie;
                        return true;
                    }
                }
            }
            best = Snapshot(raw, shortfall);
            return true;
        }

        private Best Snapshot(double[] raw, double shortfall) =>
            new((Choice[])_chosen.Clone(), (double[])raw.Clone(), shortfall, (double[])_objective.Clone());
    }

    /// <summary>
    /// First valid choice per pool in search order: a quick starting answer and bound. A choice must also
    /// fit beside what every choice of some pool fills or blocks (a locked item), so an unlocked pool never
    /// takes, say, Onca Suit while legs is locked. Valid is false only when no valid set exists (the locked
    /// items conflict with each other); the seed is then the first choice of each pool, and is used only if
    /// the search finds nothing else.
    /// </summary>
    private (Best Seed, bool Valid) Greedy()
    {
        var chosen = new Choice[_pools.Length];
        var raw = (double[])_base.Clone();
        int forcedBlocked = 0, forcedOccupied = 0;
        var forcedGroups = new ulong[_pools.Length]; // [p]: the reward groups every choice of pool p uses (a locked item's)
        ulong allForcedGroups = 0;
        for (var p = 0; p < _pools.Length; p++)
            if (_pools[p].Length > 0)
            {
                forcedBlocked |= _pools[p].Aggregate(~0, (mask, c) => mask & c.Blocks);
                forcedOccupied |= _pools[p].Aggregate(~0, (mask, c) => mask & c.Occupies);
                forcedGroups[p] = _pools[p].Aggregate(~0UL, (mask, c) => mask & c.Groups);
                allForcedGroups |= forcedGroups[p];
            }

        int blocked = forcedBlocked, occupied = forcedOccupied;
        ulong groups = 0;
        var valid = true;
        var counts = new int[_sets?.Count ?? 0];
        for (var p = 0; p < _pools.Length; p++)
        {
            // Every other pool keeps clear of a pool's forced groups; the pool itself may use them.
            var reserved = groups | (allForcedGroups & ~forcedGroups[p]);
            var c = _pools[p].FirstOrDefault(x => !x.ConflictsWith(blocked, occupied, reserved));
            if (c == null)
            {
                c = _pools[p].FirstOrDefault();
                if (c == null) continue;
                valid = false;
            }
            chosen[p] = c;
            blocked |= c.Blocks;
            occupied |= c.Occupies;
            groups |= c.Groups;
            _evaluator.Combine(raw, c.Vector, raw);
            for (var s = 0; s < counts.Length; s++) counts[s] += c.SetCount(s);
        }
        if (_sets != null) AddSetBonuses(counts, raw);
        return (new Best(chosen, raw, _evaluator.Shortfall(raw), _evaluator.Objective(raw)), valid);
    }

    // ---- result ------------------------------------------------------------------------------

    private BuilderResult BuildResult(Best best, bool provenOptimal)
    {
        var set = GearBuilderService.AllSlots.ToDictionary(s => s, _ => (GearItem?)null);
        var equivalents = new Dictionary<string, List<string>>();
        foreach (var choice in best.Set)
        {
            if (choice == null) continue;
            foreach (var (slot, item) in choice.Candidate.Items) set[slot] = item;
            foreach (var alternative in choice.Candidate.Equivalents)
                foreach (var (slot, item) in alternative)
                {
                    if (item == null || item.Name == choice.Candidate.Items.GetValueOrDefault(slot)?.Name) continue;
                    if (!equivalents.TryGetValue(slot, out var names)) equivalents[slot] = names = [];
                    if (!names.Contains(item.Name)) names.Add(item.Name);
                }
        }

        var warnings = new List<string>();
        foreach (var statId in _evaluator.ActiveGoals.Select(g => g.StatId).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var def = BuilderStatCatalog.Get(statId);
            var count = set.Values.Count(i => i != null && GearStatReader.HasUnquantified(i, def));
            if (count > 0)
                warnings.Add($"{statId}: {count} item{(count == 1 ? " has" : "s have")} unquantified values");
        }

        var stats = new BuilderStats(_nodes, _cuts,
            _originalPools.ToDictionary(p => p.Name, p => p.SizeBeforePruning),
            _originalPools.ToDictionary(p => p.Name, p => p.Candidates.Count),
            _clock.ElapsedMilliseconds);

        return new BuilderResult(set, _evaluator.Totals(best.Raw).ToList(), _evaluator.IsFeasible(best.Raw),
            provenOptimal, warnings, equivalents, stats);
    }

    // ---- data ----------------------------------------------------------------------------------

    private sealed class Choice
    {
        /// <summary>A bare vector, for bound arithmetic only (a set bonus scored like a choice).</summary>
        public Choice(double[] vector)
        {
            Candidate = new Candidate(new Dictionary<string, GearItem?>(), vector, false);
            Vector = vector;
            Names = [];
            NamesKey = SlotKey = "";
        }

        public Choice(Candidate candidate)
        {
            Candidate = candidate;
            Vector = candidate.Vector;
            _setCounts = candidate.SetCounts;
            foreach (var (slot, item) in candidate.Items)
            {
                if (item == null) continue;
                Blocks |= GearCompatibility.BlockedSlotMask(item);
                Occupies |= GearCompatibility.SlotMask(slot);
            }
            Groups = candidate.RewardGroups;
            Empty = candidate.Items.Values.Count(i => i == null);
            Unquantified = candidate.HasUnquantified;
            Names = candidate.Items.Values.Where(i => i != null).Select(i => i!.Name).ToArray();
            NamesKey = string.Join('\u001f', Names.Order(StringComparer.Ordinal));
            SlotKey = string.Join('|', candidate.Items.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => $"{kv.Key}={kv.Value?.Name}"));
        }

        private readonly int[]? _setCounts;

        /// <summary>Pieces of tracked set <paramref name="s"/> this choice holds.</summary>
        public int SetCount(int s) => _setCounts == null ? 0 : _setCounts[s];

        /// <summary>True when this choice holds a piece of any tracked set.</summary>
        public bool HoldsSetPiece => _setCounts != null && _setCounts.Any(n => n > 0);

        public Candidate Candidate { get; }
        public double[] Vector { get; }
        /// <summary>The slots this choice's items block (a cloak blocks head, Onca Suit legs).</summary>
        public int Blocks { get; }

        /// <summary>The blockable slots (head, hands, legs, feet) this choice fills.</summary>
        public int Occupies { get; }

        /// <summary>The exclusive reward groups this choice's items use (<see cref="Candidate.RewardGroups"/>).</summary>
        public ulong Groups { get; }

        /// <summary>
        /// True when this choice can't join chosen items that block <paramref name="blocked"/>, fill <paramref name="occupied"/>
        /// and use the reward groups <paramref name="groups"/> (a set holds one item of each group).
        /// </summary>
        public bool ConflictsWith(int blocked, int occupied, ulong groups) =>
            (Blocks & occupied) != 0 || (Occupies & blocked) != 0 || (Groups & groups) != 0;
        public int Empty { get; }
        public bool Unquantified { get; }
        public string[] Names { get; }
        public string NamesKey { get; }
        public string SlotKey { get; }
    }

    /// <summary>The shared bound: a key, plus the raw totals of the set it came from (for progress only).</summary>
    private sealed record Bound(double Shortfall, double[] Objective, double[] Raw)
    {
        public bool IsBeatenBy(double shortfall, double[] objective) =>
            Best.CompareKeys(shortfall, objective, Shortfall, Objective) > 0;
    }

    private sealed class Best
    {
        public Best(Choice?[] set, double[] raw, double shortfall, double[] objective)
        {
            Set = set;
            Raw = raw;
            Shortfall = shortfall;
            Objective = objective;
            Empty = set.Sum(c => c?.Empty ?? 0);
            Unquantified = set.Count(c => c?.Unquantified == true);
            SortedNames = set.Where(c => c != null).SelectMany(c => c!.Names).Order(StringComparer.Ordinal).ToArray();
        }

        public string[] SortedNames { get; }

        public Choice?[] Set { get; }
        public double[] Raw { get; }
        public double Shortfall { get; }
        public double[] Objective { get; }
        public int Empty { get; }
        public int Unquantified { get; }

        private static string NamesKey(Choice?[] set) =>
            string.Join('\u001f', set.Where(c => c != null).SelectMany(c => c!.Names).Order(StringComparer.Ordinal));

        private static string SlotKey(Choice?[] set) => string.Join('\u001e', set.Select(c => c?.SlotKey));

        /// <summary>The tie-break alone: more empty slots, fewer unquantified candidates, names, slot key.</summary>
        public static bool TieBreakBetter(Choice?[] a, Choice?[] b)
        {
            int emptyA = a.Sum(c => c?.Empty ?? 0), emptyB = b.Sum(c => c?.Empty ?? 0);
            if (emptyA != emptyB) return emptyA > emptyB;
            int unqA = a.Count(c => c?.Unquantified == true), unqB = b.Count(c => c?.Unquantified == true);
            if (unqA != unqB) return unqA < unqB;
            var names = string.CompareOrdinal(NamesKey(a), NamesKey(b));
            if (names != 0) return names < 0;
            return string.CompareOrdinal(SlotKey(a), SlotKey(b)) < 0;
        }

        /// <summary>Positive when (shortfall a, objective a) is better: lower shortfall, then larger objective.</summary>
        public static int CompareKeys(double shortfallA, double[] objectiveA, double shortfallB, double[] objectiveB)
        {
            if (shortfallA < shortfallB - Eps) return 1;
            if (shortfallA > shortfallB + Eps) return -1;
            return GoalEvaluator.CompareSpans(objectiveA, objectiveB);
        }

        /// <summary>Full order: key, then more empty slots, fewer unquantified candidates, item names (ordinal).</summary>
        public bool BetterThan(Best other)
        {
            var c = CompareKeys(Shortfall, Objective, other.Shortfall, other.Objective);
            if (c != 0) return c > 0;
            if (Empty != other.Empty) return Empty > other.Empty;
            if (Unquantified != other.Unquantified) return Unquantified < other.Unquantified;
            return TieBreakBetter(Set, other.Set);
        }
    }
}
