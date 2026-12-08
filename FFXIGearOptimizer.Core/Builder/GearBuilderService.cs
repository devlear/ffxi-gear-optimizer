using System.Diagnostics;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Jobs.Services;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Builder;

public interface IGearBuilderService
{
    /// <summary>
    /// Builds the best set for <paramref name="request"/>. <paramref name="progress"/> receives a sample at
    /// most every 250 ms while the search runs and one final report before this returns, never after.
    /// Cancelling <paramref name="ct"/> stops early: the best set so far (or, during setup, the locked/empty
    /// set) comes back with ProvenOptimal = false; it does not throw.
    /// </summary>
    Task<BuilderResult> BuildAsync(BuilderRequest request, IProgress<BuilderProgress>? progress = null, CancellationToken ct = default);
}

/// <summary>
/// The exact gear builder: loads and filters gear like the hill-climb, builds pruned candidate pools and
/// runs the branch-and-bound search (spec §5.3–5.4).
/// </summary>
public sealed class GearBuilderService : IGearBuilderService
{
    internal static readonly string[] AllSlots =
        ["main", "sub", "ranged", "ammo", "head", "neck", "ear1", "ear2", "body", "hands", "ring1", "ring2", "back", "waist", "legs", "feet"];

    // Ears and rings each come from one shared list, read once (ear1 / ring1).
    private static readonly string[] LoadSlots =
        ["main", "sub", "ranged", "ammo", "head", "neck", "ear1", "body", "hands", "ring1", "back", "waist", "legs", "feet"];

    private readonly IGearService _gearService;
    private readonly ITraitService _traitService;
    private readonly ISetBonusService? _setBonusService;

    public GearBuilderService(IGearService gearService, ITraitService traitService)
    {
        _gearService = gearService;
        _traitService = traitService;
    }

    /// <summary>A builder that counts gear set bonuses (see <see cref="BuilderSetBonuses"/>).</summary>
    public GearBuilderService(IGearService gearService, ITraitService traitService, ISetBonusService setBonusService)
        : this(gearService, traitService)
    {
        _setBonusService = setBonusService;
    }

    /// <summary>Test seam: this builder with <paramref name="setBonuses"/>.</summary>
    internal GearBuilderService WithSetBonuses(ISetBonusService setBonuses) =>
        new(_gearService, _traitService, setBonuses) { ForceCooperative = ForceCooperative };

    /// <summary>Test switch: run <see cref="BuildAsync"/> on the cooperative path, as in the browser.</summary>
    internal bool ForceCooperative { get; init; }

    /// <summary>
    /// The search's time budget: unlimited (<see cref="TimeSpan.MaxValue"/>) when
    /// <see cref="BuilderRequest.TimeBudgetMs"/> is null, otherwise that value clamped to
    /// [<see cref="BuilderRequest.MinTimeBudgetMs"/>, <see cref="BuilderRequest.MaxTimeBudgetMs"/>].
    /// </summary>
    internal static TimeSpan SearchBudget(BuilderRequest request) =>
        request.TimeBudgetMs is int ms
            ? TimeSpan.FromMilliseconds(Math.Clamp(ms, BuilderRequest.MinTimeBudgetMs, BuilderRequest.MaxTimeBudgetMs))
            : TimeSpan.MaxValue;

    public async Task<BuilderResult> BuildAsync(BuilderRequest request, IProgress<BuilderProgress>? progress = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = await BuildCoreAsync(request, progress, ct);
        // Locked items that can't be worn together (two of one reward group, say): no valid set exists, so the result
        // is the locked items as they are. Say why, and don't call it met.
        var conflicts = LockedConflictWarnings(request.LockedGear);
        return conflicts.Count == 0
            ? result
            : result with { RequirementsMet = false, Warnings = [.. conflicts, .. result.Warnings] };
    }

    /// <summary>
    /// One warning per pair of locked items that can't be worn together (<see cref="GearCompatibility.AreExclusive"/>):
    /// "&lt;A&gt; and &lt;B&gt; are the same reward group; only one can be worn" for two items of one exclusive reward group,
    /// "&lt;A&gt; and &lt;B&gt; can't be worn together" otherwise (a rare duplicate, a JSE earring and Balder). Empty when none.
    /// </summary>
    public static IReadOnlyList<string> LockedConflictWarnings(IReadOnlyDictionary<string, GearItem?>? locked)
    {
        var warnings = new List<string>();
        if (locked == null || locked.Count == 0) return warnings;
        var items = AllSlots
            .Select(slot => locked.FirstOrDefault(kv => string.Equals(kv.Key, slot, StringComparison.OrdinalIgnoreCase)).Value)
            .OfType<GearItem>()
            .ToList();
        for (var i = 0; i < items.Count; i++)
            for (var j = i + 1; j < items.Count; j++)
            {
                if (!GearCompatibility.AreExclusive(items[i], items[j])) continue;
                var sameGroup = GearCompatibility.RewardGroupMask(items[i]) is var mask and not 0
                                && mask == GearCompatibility.RewardGroupMask(items[j]);
                var warning = sameGroup
                    ? $"{items[i].Name} and {items[j].Name} are the same reward group; only one can be worn"
                    : $"{items[i].Name} and {items[j].Name} can't be worn together";
                if (!warnings.Contains(warning)) warnings.Add(warning);
            }
        return warnings;
    }

    private async Task<BuilderResult> BuildCoreAsync(BuilderRequest request, IProgress<BuilderProgress>? progress,
        CancellationToken ct)
    {
        var clock = Stopwatch.StartNew();
        var evaluator = new GoalEvaluator(request.Goals ?? [], _setBonusService?.Catalog);
        var locked = request.LockedGear ?? new Dictionary<string, GearItem?>();

        if (evaluator.ActiveGoals.Count == 0)
            return ReportFinal(LockedOrEmpty(locked, clock, provenOptimal: true), progress);

        // Setup honours ct between (and, through WaitAsync, during) the loads, so a Stop while the gear is
        // still loading returns at once even when the gear or trait service ignores cancellation.
        var mainJob = request.MainJob ?? string.Empty;
        var itemsBySlot = new Dictionary<string, IReadOnlyList<GearItem>>();
        bool hasDualWield;
        // One thread (the browser): a slot's first load parses its gear file (hundreds of ms there), so hand
        // control back to the host before each load and before the pools are built, not once for all of them.
        var cooperative = OperatingSystem.IsBrowser() || ForceCooperative;
        Task YieldIfCooperative() => cooperative ? CooperativeYieldAsync() : Task.CompletedTask;
        try
        {
            ct.ThrowIfCancellationRequested();

            // Dual Wield from the main or sub job, exactly as OptimizationService.OptimizeAsync checks it.
            var subJobLevel = 49 + request.MasterLevel / 5;
            var mainTraits = await _traitService.GetActiveTraitsAsync(mainJob, request.MainJobLevel + request.MasterLevel).WaitAsync(ct);
            var subTraits = await _traitService.GetActiveTraitsAsync(request.SubJob ?? string.Empty, subJobLevel).WaitAsync(ct);
            hasDualWield = mainTraits.Any(t => t.Name == "Dual Wield") || subTraits.Any(t => t.Name == "Dual Wield");

            var excluded = request.ExcludedItemNames is { Count: > 0 }
                ? new HashSet<string>(request.ExcludedItemNames, StringComparer.OrdinalIgnoreCase)
                : null;

            foreach (var slot in LoadSlots)
            {
                // A locked slot's pool is pinned to its locked item, so its list is never read (and the weapon and
                // ranged lists, the slowest to load, are skipped when the UI ignores those slots).
                if (!NeedsItems(slot, locked)) continue;
                await YieldIfCooperative();
                ct.ThrowIfCancellationRequested();
                var items = await _gearService.GetEquipmentBySlot(slot).WaitAsync(ct);
                itemsBySlot[slot] = items
                    .Where(i => i != null && GearCompatibility.CanEquipIn(i, slot))
                    .Where(i => i.Jobs.Contains(mainJob, StringComparer.OrdinalIgnoreCase) || i.Jobs.Contains("All", StringComparer.OrdinalIgnoreCase))
                    .Where(i => excluded == null || !excluded.Contains(i.Name))
                    .Where(i => request.Availability?.Allows(i) ?? true) // gear the character cannot have (null: no filter)
                    .ToList();
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return ReportFinal(LockedOrEmpty(locked, clock, provenOptimal: false), progress);
        }

        // The budget covers the search only. Setup (trait lookup, a cold load of the gear files, pool
        // building) is a fixed cost unrelated to the goals; counting it against the budget let a slow
        // setup leave the search no time at all, returning the greedy seed (often the empty set).
        BuilderResult? result = null;
        var weather = GearWeather.Canonical(request.StormElement);
        if (cooperative)
        {
            // One thread: no Task.Run; the pools are built one at a time and the search yields between its
            // tasks, so the page stays live.
            IReadOnlyList<Pool>? pools = null;
            try
            {
                pools = await CandidatePools.BuildAsync(itemsBySlot, locked, hasDualWield, evaluator, CooperativeYieldAsync,
                    weather, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
            }
            if (pools != null && !ct.IsCancellationRequested)
                result = await SearchCooperativeAsync(pools, evaluator, SearchBudget(request), ct, progress,
                    CooperativeYieldAsync); // sends the final report
        }
        else
        {
            // The CPU-bound part runs on the thread pool so it never blocks the caller's synchronization context.
            result = await Task.Run(() =>
            {
                if (ct.IsCancellationRequested) return null;
                var pools = CandidatePools.Build(itemsBySlot, locked, hasDualWield, evaluator, weather: weather);
                if (ct.IsCancellationRequested) return null;
                return Search(pools, evaluator, SearchBudget(request), ct, progress); // sends the final report
            }, CancellationToken.None);
        }

        if (result == null)
            return ReportFinal(LockedOrEmpty(locked, clock, provenOptimal: false), progress);
        return result with { Stats = result.Stats with { ElapsedMs = clock.ElapsedMilliseconds } };
    }

    /// <summary>
    /// Exact branch-and-bound search over <paramref name="pools"/>, starting from <see cref="GoalEvaluator.BaseVector"/>.
    /// ProvenOptimal is false when <paramref name="budget"/> elapses or <paramref name="ct"/> is cancelled.
    /// <paramref name="progress"/> gets a sample at most every 250 ms and one final report before this returns.
    /// </summary>
    public static BuilderResult Search(IReadOnlyList<Pool> pools, GoalEvaluator evaluator, TimeSpan budget, CancellationToken ct,
        IProgress<BuilderProgress>? progress = null)
        => Search(pools, evaluator, budget, ct, new SearchLimits(), progress);

    /// <summary>Test seam: <see cref="Search(IReadOnlyList{Pool}, GoalEvaluator, TimeSpan, CancellationToken, IProgress{BuilderProgress})"/> with a node limit and sequential tasks.</summary>
    internal static BuilderResult Search(IReadOnlyList<Pool> pools, GoalEvaluator evaluator, TimeSpan budget,
        CancellationToken ct, SearchLimits limits, IProgress<BuilderProgress>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(pools);
        ArgumentNullException.ThrowIfNull(evaluator);
        return new BranchAndBoundSearch(pools, evaluator, budget, ct, limits, progress).Run();
    }

    /// <summary>
    /// <see cref="Search(IReadOnlyList{Pool}, GoalEvaluator, TimeSpan, CancellationToken, IProgress{BuilderProgress})"/>
    /// for a single-threaded host (the browser): the same result, but the search runs its tasks one at a
    /// time on the calling thread and awaits <paramref name="yieldAsync"/> before each, so the host can
    /// repaint, deliver progress and observe a cancel. <paramref name="yieldAsync"/> defaults to
    /// <c>Task.Delay(1)</c>, which hands control back to the browser's event loop.
    /// </summary>
    public static Task<BuilderResult> SearchCooperativeAsync(IReadOnlyList<Pool> pools, GoalEvaluator evaluator,
        TimeSpan budget, CancellationToken ct, IProgress<BuilderProgress>? progress = null, Func<Task>? yieldAsync = null)
        => SearchCooperativeAsync(pools, evaluator, budget, ct, new SearchLimits(), progress, yieldAsync);

    /// <summary>Test seam: <see cref="SearchCooperativeAsync(IReadOnlyList{Pool}, GoalEvaluator, TimeSpan, CancellationToken, IProgress{BuilderProgress}, Func{Task})"/> with search limits.</summary>
    internal static Task<BuilderResult> SearchCooperativeAsync(IReadOnlyList<Pool> pools, GoalEvaluator evaluator,
        TimeSpan budget, CancellationToken ct, SearchLimits limits, IProgress<BuilderProgress>? progress = null,
        Func<Task>? yieldAsync = null)
    {
        ArgumentNullException.ThrowIfNull(pools);
        ArgumentNullException.ThrowIfNull(evaluator);
        return new BranchAndBoundSearch(pools, evaluator, budget, ct, limits, progress)
            .RunAsync(yieldAsync ?? (() => Task.Delay(1)));
    }

    /// <summary>
    /// False when every slot that reads <paramref name="loadSlot"/>'s list is locked: ears and rings share one
    /// list (loaded as ear1 / ring1), so it is needed while either of the pair is free.
    /// </summary>
    internal static bool NeedsItems(string loadSlot, IReadOnlyDictionary<string, GearItem?> locked) => loadSlot switch
    {
        "ear1" => !(locked.ContainsKey("ear1") && locked.ContainsKey("ear2")),
        "ring1" => !(locked.ContainsKey("ring1") && locked.ContainsKey("ring2")),
        _ => !locked.ContainsKey(loadSlot)
    };

    /// <summary>
    /// The cooperative path's yield: <c>Task.Delay(1)</c> in the browser, which hands control back to its event
    /// loop so the page can paint and take input; elsewhere (tests) a plain <see cref="Task.Yield"/>.
    /// </summary>
    private static async Task CooperativeYieldAsync()
    {
        if (OperatingSystem.IsBrowser()) await Task.Delay(1);
        else await Task.Yield();
    }

    /// <summary>The final report for a run that ended without a search (no goals, or cancelled during setup).</summary>
    private static BuilderResult ReportFinal(BuilderResult result, IProgress<BuilderProgress>? progress)
    {
        progress?.Report(new BuilderProgress(result.Stats.NodesVisited, result.Stats.ElapsedMs, result.Totals, result.RequirementsMet));
        return result;
    }

    /// <param name="provenOptimal">true when there is nothing to search (no goals); false when setup was cancelled.</param>
    private static BuilderResult LockedOrEmpty(IReadOnlyDictionary<string, GearItem?> locked, Stopwatch clock, bool provenOptimal)
    {
        var set = AllSlots.ToDictionary(s => s, s => locked.GetValueOrDefault(s));
        var stats = new BuilderStats(0, 0, new Dictionary<string, int>(), new Dictionary<string, int>(), clock.ElapsedMilliseconds);
        return new BuilderResult(set, [], provenOptimal, provenOptimal, [], new Dictionary<string, List<string>>(), stats);
    }
}
