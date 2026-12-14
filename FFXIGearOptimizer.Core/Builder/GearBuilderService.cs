using System.Diagnostics;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Jobs.Services;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Builder;

public interface IGearBuilderService
{
    Task<BuilderResult> BuildAsync(BuilderRequest request, IProgress<BuilderProgress>? progress = null, CancellationToken ct = default);
}

public sealed class GearBuilderService : IGearBuilderService
{
    internal static readonly string[] AllSlots =
        ["main", "sub", "ranged", "ammo", "head", "neck", "ear1", "ear2", "body", "hands", "ring1", "ring2", "back", "waist", "legs", "feet"];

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

    public GearBuilderService(IGearService gearService, ITraitService traitService, ISetBonusService setBonusService)
        : this(gearService, traitService)
    {
        _setBonusService = setBonusService;
    }

    internal GearBuilderService WithSetBonuses(ISetBonusService setBonuses) =>
        new(_gearService, _traitService, setBonuses) { ForceCooperative = ForceCooperative };

    internal bool ForceCooperative { get; init; }

    internal static TimeSpan SearchBudget(BuilderRequest request) =>
        request.TimeBudgetMs is int ms
            ? TimeSpan.FromMilliseconds(Math.Clamp(ms, BuilderRequest.MinTimeBudgetMs, BuilderRequest.MaxTimeBudgetMs))
            : TimeSpan.MaxValue;

    public async Task<BuilderResult> BuildAsync(BuilderRequest request, IProgress<BuilderProgress>? progress = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = await BuildCoreAsync(request, progress, ct);
        var conflicts = LockedConflictWarnings(request.LockedGear);
        return conflicts.Count == 0
            ? result
            : result with { RequirementsMet = false, Warnings = [.. conflicts, .. result.Warnings] };
    }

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
        var evaluator = new GoalEvaluator(request.Goals ?? [], _setBonusService?.Catalog,
            new DerivedContext(request.Spell, request.Buffs), request.StatBase);
        if (evaluator.EngineGoals.Count > 0)
            throw new ArgumentException(
                $"{evaluator.ActiveGoals[evaluator.EngineGoals[0]].StatId} is computed by the engine; runs with it use the Hill Climb.",
                nameof(request));
        var locked = request.LockedGear ?? new Dictionary<string, GearItem?>();

        if (evaluator.ActiveGoals.Count == 0)
            return ReportFinal(LockedOrEmpty(locked, clock, provenOptimal: true), progress);

        var mainJob = request.MainJob ?? string.Empty;
        var itemsBySlot = new Dictionary<string, IReadOnlyList<GearItem>>();
        bool hasDualWield;
        var cooperative = OperatingSystem.IsBrowser() || ForceCooperative;
        Task YieldIfCooperative() => cooperative ? CooperativeYieldAsync() : Task.CompletedTask;
        try
        {
            ct.ThrowIfCancellationRequested();

            var subJobLevel = 49 + request.MasterLevel / 5;
            var mainTraits = await _traitService.GetActiveTraitsAsync(mainJob, request.MainJobLevel + request.MasterLevel).WaitAsync(ct);
            var subTraits = await _traitService.GetActiveTraitsAsync(request.SubJob ?? string.Empty, subJobLevel).WaitAsync(ct);
            hasDualWield = mainTraits.Any(t => t.Name == "Dual Wield") || subTraits.Any(t => t.Name == "Dual Wield");

            var excluded = request.ExcludedItemNames is { Count: > 0 }
                ? new HashSet<string>(request.ExcludedItemNames, StringComparer.OrdinalIgnoreCase)
                : null;

            foreach (var slot in LoadSlots)
            {
                if (!NeedsItems(slot, locked)) continue;
                await YieldIfCooperative();
                ct.ThrowIfCancellationRequested();
                var items = await _gearService.GetEquipmentBySlot(slot).WaitAsync(ct);
                itemsBySlot[slot] = items
                    .Where(i => i != null && GearCompatibility.CanEquipIn(i, slot))
                    .Where(i => i.Jobs.Contains(mainJob, StringComparer.OrdinalIgnoreCase) || i.Jobs.Contains("All", StringComparer.OrdinalIgnoreCase))
                    .Where(i => excluded == null || !excluded.Contains(i.Name))
                    .Where(i => request.Availability?.Allows(i) ?? true)
                    .ToList();
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return ReportFinal(LockedOrEmpty(locked, clock, provenOptimal: false), progress);
        }

        BuilderResult? result = null;
        var weather = GearWeather.Canonical(request.StormElement);
        if (cooperative)
        {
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
                    CooperativeYieldAsync);
        }
        else
        {
            result = await Task.Run(() =>
            {
                if (ct.IsCancellationRequested) return null;
                var pools = CandidatePools.Build(itemsBySlot, locked, hasDualWield, evaluator, weather: weather);
                if (ct.IsCancellationRequested) return null;
                return Search(pools, evaluator, SearchBudget(request), ct, progress);
            }, CancellationToken.None);
        }

        if (result == null)
            return ReportFinal(LockedOrEmpty(locked, clock, provenOptimal: false), progress);
        return result with { Stats = result.Stats with { ElapsedMs = clock.ElapsedMilliseconds } };
    }

    public static BuilderResult Search(IReadOnlyList<Pool> pools, GoalEvaluator evaluator, TimeSpan budget, CancellationToken ct,
        IProgress<BuilderProgress>? progress = null)
        => Search(pools, evaluator, budget, ct, new SearchLimits(), progress);

    internal static BuilderResult Search(IReadOnlyList<Pool> pools, GoalEvaluator evaluator, TimeSpan budget,
        CancellationToken ct, SearchLimits limits, IProgress<BuilderProgress>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(pools);
        ArgumentNullException.ThrowIfNull(evaluator);
        return new BranchAndBoundSearch(pools, evaluator, budget, ct, limits, progress).Run();
    }

    public static Task<BuilderResult> SearchCooperativeAsync(IReadOnlyList<Pool> pools, GoalEvaluator evaluator,
        TimeSpan budget, CancellationToken ct, IProgress<BuilderProgress>? progress = null, Func<Task>? yieldAsync = null)
        => SearchCooperativeAsync(pools, evaluator, budget, ct, new SearchLimits(), progress, yieldAsync);

    internal static Task<BuilderResult> SearchCooperativeAsync(IReadOnlyList<Pool> pools, GoalEvaluator evaluator,
        TimeSpan budget, CancellationToken ct, SearchLimits limits, IProgress<BuilderProgress>? progress = null,
        Func<Task>? yieldAsync = null)
    {
        ArgumentNullException.ThrowIfNull(pools);
        ArgumentNullException.ThrowIfNull(evaluator);
        return new BranchAndBoundSearch(pools, evaluator, budget, ct, limits, progress)
            .RunAsync(yieldAsync ?? (() => Task.Delay(1)));
    }

    internal static bool NeedsItems(string loadSlot, IReadOnlyDictionary<string, GearItem?> locked) => loadSlot switch
    {
        "ear1" => !(locked.ContainsKey("ear1") && locked.ContainsKey("ear2")),
        "ring1" => !(locked.ContainsKey("ring1") && locked.ContainsKey("ring2")),
        _ => !locked.ContainsKey(loadSlot)
    };

    private static async Task CooperativeYieldAsync()
    {
        if (OperatingSystem.IsBrowser()) await Task.Delay(1);
        else await Task.Yield();
    }

    private static BuilderResult ReportFinal(BuilderResult result, IProgress<BuilderProgress>? progress)
    {
        progress?.Report(new BuilderProgress(result.Stats.NodesVisited, result.Stats.ElapsedMs, result.Totals, result.RequirementsMet,
            BuilderProgressText.SetNames(result.BestSet)));
        return result;
    }

    private static BuilderResult LockedOrEmpty(IReadOnlyDictionary<string, GearItem?> locked, Stopwatch clock, bool provenOptimal)
    {
        var set = AllSlots.ToDictionary(s => s, s => locked.GetValueOrDefault(s));
        var stats = new BuilderStats(0, 0, new Dictionary<string, int>(), new Dictionary<string, int>(), clock.ElapsedMilliseconds);
        return new BuilderResult(set, [], provenOptimal, provenOptimal, [], new Dictionary<string, List<string>>(), stats);
    }
}
