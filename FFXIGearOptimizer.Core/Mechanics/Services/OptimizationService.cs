using System.Diagnostics;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Enemies.Models;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.Core.Repositories;
using FFXIGearOptimizer.Core.Jobs.Services;
using FFXIGearOptimizer.Core.Spells.Models;
using FFXIGearOptimizer.Core.WeaponSkills.Services;

namespace FFXIGearOptimizer.Core.Mechanics.Services;

public class OptimizationService : IOptimizationService
{
    private readonly IGearService _gearService;
    private readonly ITraitService _traitService;
    private readonly OptimizerState _optimizerState;
    private readonly PlayerState _playerState;
    private readonly IRepository<Enemy> _enemyRepository;
    private readonly HillClimbEvaluatorCore _evaluator;
    private readonly IHillClimbEvaluator? _remote;
    private readonly IRepository<Spell>? _spellRepository;
    private readonly WeaponSkillAccess? _weaponSkills;
    private readonly EngineHost? _engineHost;

    private static readonly string[] AllSlots = {
        "main", "sub", "ranged", "ammo", "head", "neck", "ear1", "ear2",
        "body", "hands", "ring1", "ring2", "back", "waist", "legs", "feet"
    };

    public OptimizationService(
        IGearService gearService,
        ITraitService traitService,
        OptimizerState optimizerState,
        PlayerState playerState,
        IHillClimbStatSource stats,
        IRepository<Enemy> enemyRepository,
        HillClimbEvaluatorCore? evaluatorCore = null,
        IHillClimbEvaluator? remote = null,
        IRepository<Spell>? spellRepository = null,
        WeaponSkillAccess? weaponSkills = null,
        EngineHost? engineHost = null)
    {
        _gearService = gearService;
        _traitService = traitService;
        _optimizerState = optimizerState;
        _playerState = playerState;
        _enemyRepository = enemyRepository;
        _evaluator = evaluatorCore ?? new HillClimbEvaluatorCore(stats);
        _remote = remote;
        _spellRepository = spellRepository;
        _weaponSkills = weaponSkills;
        _engineHost = engineHost;
    }

    internal const int DefaultCooperativeBatchSize = 32;

    internal const int DefaultMinRemoteBatch = 64;

    internal bool ForceCooperative { get; init; }

    internal bool AllowStatOnlyGoals { get; init; }

    internal Func<Task> YieldAsync { get; init; } = () => Task.Delay(1);

    internal int CooperativeBatchSize { get; init; } = DefaultCooperativeBatchSize;

    internal int MinRemoteBatch { get; init; } = DefaultMinRemoteBatch;

    internal bool DisableNarrowing { get; init; }

    internal OptimizationDiagnostics? LastDiagnostics { get; private set; }

    private long _evaluations;

    internal const string NoEngineGoal = "Runs without WS Damage, Spell Damage or Time to TP use the Builder.";

    public Task<BuilderResult> OptimizeGoalsAsync(OptimizationRequest request, IProgress<BuilderProgress>? progress = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var buffs = new BuffSnapshot(_optimizerState.Buffs.Clone(), _optimizerState.Debuffs.Clone());

        if (OperatingSystem.IsBrowser() || ForceCooperative)
            return OptimizeGoalsCoreAsync(request, buffs, new CooperativePacer(YieldAsync, CooperativeBatchSize, ct), progress, ct);

        return Task.Run(() => OptimizeGoalsCoreAsync(request, buffs, pacer: null, progress, ct));
    }

    internal sealed record BuffSnapshot(BuffState Buffs, DebuffState Debuffs);

    private sealed class HillClimbRun(HillClimbRunContext context, CooperativePacer? pacer, IHillClimbEvaluator? remote,
        Func<Task> beforeEvaluation, CancellationToken ct)
    {
        public Guid Id { get; } = Guid.NewGuid();
        public HillClimbRunContext Context { get; } = context;
        public CooperativePacer? Pacer { get; } = pacer;
        public IHillClimbEvaluator? Remote { get; set; } = remote;
        public bool RemoteStarted { get; set; }

        public Func<Task> BeforeEvaluation { get; } = beforeEvaluation;

        public CancellationToken Ct { get; } = ct;
    }

    private sealed class HillClimbSearch(OptimizationRequest request)
    {
        public OptimizationRequest Request { get; } = request;

        public Action<HillClimbSearch>? AfterStep { get; init; }

        public Dictionary<string, GearItem?> BestSet { get; set; } = new();
        public HillClimbRunContext? Context { get; set; }
        public HillClimbRun? Run { get; set; }
        public Dictionary<string, List<GearItem>>? Candidates { get; set; }
        public Dictionary<string, List<GearItem>>? AllCandidates { get; set; }
        public Dictionary<string, int>? CandidatesBefore { get; set; }
        public string? FilterWarning { get; set; }
    }

    private Task CountEvaluation()
    {
        Interlocked.Increment(ref _evaluations);
        return Task.CompletedTask;
    }

    private async Task<BuilderResult> OptimizeGoalsCoreAsync(OptimizationRequest request, BuffSnapshot buffs, CooperativePacer? pacer,
        IProgress<BuilderProgress>? progress, CancellationToken ct)
    {
        var clock = Stopwatch.StartNew();
        if (request.Goals == null) throw new ArgumentException(NoEngineGoal, nameof(request));
        var goals = new GoalEvaluator(request.Goals, null, new DerivedContext(await FindSpellAsync(request.SelectedSpell), buffs.Buffs),
            request.StatBase);
        if (goals.EngineGoals.Count == 0 && !AllowStatOnlyGoals) throw new ArgumentException(NoEngineGoal, nameof(request));

        Interlocked.Exchange(ref _evaluations, 0);
        if (string.IsNullOrEmpty(request.MainJob))
            return new BuilderResult(new Dictionary<string, GearItem?>(), [], false, false, ["Main job not selected."],
                new Dictionary<string, List<string>>(), Stats(null, clock), BuilderSearch.HillClimb);

        var search = new HillClimbSearch(GoalRunScorer.PrepareRequest(request))
        {
            AfterStep = progress == null ? null : s => progress.Report(GoalProgress(s, clock)),
        };
        var stopped = false;
        try
        {
            await SearchAsync(search, buffs, pacer, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested && search.Context != null)
        {
            stopped = true;
        }
        stopped |= ct.IsCancellationRequested;

        var context = search.Run?.Context ?? search.Context!;
        var scorer = _evaluator.GoalScorer(context);
        var runStats = _evaluator.RunStats(context);
        var raw = scorer.Raw(search.BestSet, runStats);
        var totals = scorer.Evaluator.Totals(raw).ToList();
        var met = scorer.Evaluator.IsFeasible(raw);
        var warnings = runStats.Explain(search.BestSet).Select(w => w.ToString()).ToList();
        if (search.FilterWarning is { } filterWarning) warnings.Add(filterWarning);
        if (!met)
            warnings.Add("No set found that meets: "
                + string.Join(", ", totals.Where(t => !t.Met).Select(t => BuilderResultSummary.DisplayName(t.StatId))));

        Dictionary<string, List<SlotAlternative>>? alternatives = null;
        if (request.FindAlternatives && !stopped && search.AllCandidates is { } all)
        {
            try
            {
                alternatives = await SlotAlternatives.FindAsync(search.BestSet,
                    slot => all.GetValueOrDefault(slot) ?? [], set => scorer.Raw(set, runStats), scorer.Evaluator,
                    pacer == null ? null : pacer.YieldAsync, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
            }
        }

        return new BuilderResult(search.BestSet, totals, met, false, warnings, new Dictionary<string, List<string>>(),
            Stats(search, clock), BuilderSearch.HillClimb, stopped, alternatives);
    }

    private BuilderStats Stats(HillClimbSearch? search, Stopwatch clock) =>
        new(Interlocked.Read(ref _evaluations), 0,
            search?.CandidatesBefore ?? new Dictionary<string, int>(),
            search?.Candidates?.ToDictionary(kv => kv.Key, kv => kv.Value.Count) ?? new Dictionary<string, int>(),
            clock.ElapsedMilliseconds);

    private BuilderProgress GoalProgress(HillClimbSearch search, Stopwatch clock)
    {
        var context = search.Run!.Context;
        var scorer = _evaluator.GoalScorer(context);
        var set = search.BestSet;
        var raw = scorer.Raw(set, _evaluator.RunStats(context));
        return new BuilderProgress(Interlocked.Read(ref _evaluations), clock.ElapsedMilliseconds, scorer.Evaluator.Totals(raw),
            scorer.Evaluator.IsFeasible(raw), BuilderProgressText.SetNames(set));
    }

    private async Task SearchAsync(HillClimbSearch search, BuffSnapshot buffs, CooperativePacer? pacer, CancellationToken ct)
    {
        var request = search.Request;
        _engineHost?.UseCustomItems(CustomGearEntry.ForEngine(request.CustomItems));
        string mainJob = request.MainJob;
        string subJob = request.SubJob;

        string? wsName = request.SelectedWeaponSkill;
        int tp = request.SelectedTpLevel;
        EnemyDto? enemyDto = null;
        if (!string.IsNullOrEmpty(request.SelectedEnemyId))
        {
            var enemy = await _enemyRepository.GetByIdAsync(int.Parse(request.SelectedEnemyId));
            if (enemy != null) enemyDto = new EnemyDto(enemy);
        }
        var spell = await FindSpellAsync(request.SelectedSpell);

        var bestSet = AllSlots.ToDictionary(slot => slot, slot => request.CurrentGear.TryGetValue(slot, out var item) ? item : null);
        search.BestSet = bestSet;

        int subJobLevel = 49 + request.MasterLevel / 5;
        bool hasDualWield = await _traitService.HasDualWieldAsync(mainJob, request.MainJobLevel + request.MasterLevel, subJob, subJobLevel);

        var seedExcluded = GearCandidates.Excluded(request.ExcludedItemNames);
        var included = GearCandidates.Included(request.IncludedItemNames);
        foreach (var slot in AllSlots)
        {
            if (bestSet[slot] is not { } seeded || request.LockedSlots.Contains(slot, StringComparer.OrdinalIgnoreCase)) continue;
            if ((request.Availability is { } availability && !availability.Allows(seeded))
                || (seedExcluded?.Contains(seeded.Name) ?? false)
                || (included != null && !included.Contains(seeded.Name)))
                bestSet[slot] = null;
        }

        SanitizeSeed(bestSet, hasDualWield, wsName, request.LockedSlots);
        var baseContext = new HillClimbRunContext(request, buffs.Buffs, buffs.Debuffs, mainJob, subJob, wsName, tp, enemyDto, hasDualWield,
            new Dictionary<string, IReadOnlyList<GearItem?>>(), spell, request.MagicBurst);
        search.Context = baseContext;

        bool improved = true;
        int iterations = 0;
        int maxIterations = 5;

        var excluded = GearCandidates.Excluded(request.ExcludedItemNames);

        var candidates = new Dictionary<string, List<GearItem>>();
        var filteredBefore = new Dictionary<string, int>();
        var filteredAfter = new Dictionary<string, int>();
        foreach (var slot in AllSlots)
        {
            if (request.LockedSlots.Contains(slot, StringComparer.OrdinalIgnoreCase)) continue;

            if (pacer != null) await pacer.YieldAsync();
            var items = (await _gearService.GetEquipmentBySlot(slot))
                .Concat(request.CustomItems?.Where(c => c.Fits(slot)).Select(c => c.Item) ?? []).ToList();
            candidates[slot] = GearCandidates.For(items, slot, mainJob, excluded, request.Availability, included);
            if (included != null)
            {
                filteredBefore[slot] = GearCandidates.For(items, slot, mainJob, excluded, request.Availability).Count;
                filteredAfter[slot] = candidates[slot].Count;
            }

            candidates[slot].Add(null!);
        }

        FilterWeaponSkillCandidates(candidates, wsName);

        var candidatesBefore = candidates.ToDictionary(kv => kv.Key, kv => kv.Value.Count);
        search.CandidatesBefore = candidatesBefore;
        search.FilterWarning = GearFilterWarnings.EmptySlots(filteredBefore, filteredAfter);
        search.Candidates = candidates;
        search.AllCandidates = candidates.ToDictionary(kv => kv.Key, kv => kv.Value.ToList());

        var context = baseContext with { Candidates = SearchOrder(candidates) };
        search.Context = context;
        var runStats = _evaluator.RunStats(context);
        await CountEvaluation();
        double[] bestScore = await _evaluator.ScoreAsync(context, bestSet);

        var inputs = DisableNarrowing ? null : CandidateNarrower.InputsFor(request);
        bool narrowed = inputs != null
            && await NarrowCandidatesAsync(candidates, inputs, bestSet, runStats, pacer,
                _evaluator.GoalScorer(context));

        Func<Task> beforeEvaluation = pacer == null
            ? CountEvaluation
            : () => { CountEvaluation(); return pacer.BeforeEvaluationAsync(); };
        var searchContext = context with { Candidates = SearchOrder(candidates) };
        _evaluator.ShareRun(context, searchContext);
        var run = new HillClimbRun(searchContext, pacer, _remote, beforeEvaluation, ct);
        search.Run = run;
        void AfterStep() => search.AfterStep?.Invoke(search);

        while (improved && iterations < maxIterations)
        {
            improved = false;
            iterations++;

            foreach (var slot in AllSlots)
            {
                if (ct.IsCancellationRequested) break;
                if (request.LockedSlots.Contains(slot, StringComparer.OrdinalIgnoreCase)) continue;

                var slotCandidates = candidates[slot];

                var bestItemInSlot = bestSet[slot];
                double[] localBestScore = bestScore;

                if (pacer != null) await pacer.YieldAsync();

                var results = await EvaluateBatchAsync<GearItem?>(run, slotCandidates,
                    (item, before) => _evaluator.EvaluateCandidateAsync(run.Context, bestSet, slot, item, before),
                    remote => remote.EvaluateCandidatesAsync(run.Id, bestSet, slot, slotCandidates, ct));
                for (int i = 0; i < results.Count; i++)
                {
                    if (results[i] is { } score && HillClimbScore.IsBetter(score, localBestScore))
                    {
                        localBestScore = score;
                        bestItemInSlot = slotCandidates[i];
                        improved = true;
                    }
                }

                if (improved)
                {
                    if (slot == "ranged")
                    {
                        var trial = new Dictionary<string, GearItem?>(bestSet) { ["ranged"] = bestItemInSlot };
                        if (!GearCompatibility.IsRangedAmmoValid(bestItemInSlot, trial["ammo"]))
                        {
                            trial["ammo"] = null;
                            string? targetAmmoType = HillClimbEvaluatorCore.GetRequiredAmmoType(bestItemInSlot);
                            if (targetAmmoType != null)
                            {
                                var ammoCandidates = candidates["ammo"].Where(a => a != null && a.Type == targetAmmoType).ToList();
                                double[]? maxAmmoScore = null;
                                GearItem? bestAmmo = null;

                                foreach (var a in ammoCandidates)
                                {
                                    var f = await PacedScoreAsync(run, new Dictionary<string, GearItem?>(trial) { ["ammo"] = a });
                                    if (maxAmmoScore == null || HillClimbScore.IsBetter(f, maxAmmoScore)) { maxAmmoScore = f; bestAmmo = a; }
                                }
                                trial["ammo"] = bestAmmo;
                            }
                        }
                        bestSet["ranged"] = trial["ranged"];
                        bestSet["ammo"] = trial["ammo"];
                    }
                    else if (slot == "main")
                    {
                        var trial = new Dictionary<string, GearItem?>(bestSet) { ["main"] = bestItemInSlot };
                        if (!GearCompatibility.IsWeaponPairValid(bestItemInSlot, trial["sub"], hasDualWield))
                        {
                            trial["sub"] = null;
                            string? preferredSub = HillClimbEvaluatorCore.GetPreferredSubType(bestItemInSlot, hasDualWield);
                            if (preferredSub != null)
                            {
                                var subCandidates = candidates["sub"].Where(s => s != null && s.Type == preferredSub).ToList();
                                double[]? maxSubScore = null;
                                GearItem? bestSub = null;

                                foreach (var s in subCandidates)
                                {
                                    var f = await PacedScoreAsync(run, new Dictionary<string, GearItem?>(trial) { ["sub"] = s });
                                    if (maxSubScore == null || HillClimbScore.IsBetter(f, maxSubScore)) { maxSubScore = f; bestSub = s; }
                                }
                                trial["sub"] = bestSub;
                            }
                        }
                        bestSet["main"] = trial["main"];
                        bestSet["sub"] = trial["sub"];
                    }
                    else
                    {
                        bestSet[slot] = bestItemInSlot;
                    }
                    bestScore = localBestScore;
                }
                AfterStep();
            }

            if (!improved)
            {
                var (twoSlotImproved, newScore) = await TryTwoSlotSwapPacedAsync(run, bestSet, candidates, bestScore, AfterStep);
                if (twoSlotImproved)
                {
                    bestScore = newScore;
                    improved = true;
                }
            }
        }

        LastDiagnostics = new OptimizationDiagnostics(candidatesBefore,
            candidates.ToDictionary(kv => kv.Key, kv => kv.Value.Count), Interlocked.Read(ref _evaluations), narrowed);
    }

    private async Task<Spell?> FindSpellAsync(string? name)
    {
        if (string.IsNullOrEmpty(name) || _spellRepository == null) return null;
        return (await _spellRepository.GetAllAsync()).FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<GearItem?>> SearchOrder(Dictionary<string, List<GearItem>> candidates) =>
        candidates.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<GearItem?>)kv.Value);

    private async Task<IReadOnlyList<double[]?>> EvaluateBatchAsync<T>(HillClimbRun run, IReadOnlyList<T> items,
        Func<T, Func<Task>, Task<double[]?>> evaluateLocal,
        Func<IHillClimbEvaluator, Task<IReadOnlyList<double[]?>>> evaluateRemote)
    {
        if (run.Remote is { IsReady: true } remote && items.Count >= MinRemoteBatch)
        {
            try
            {
                if (!run.RemoteStarted)
                {
                    await remote.StartRunAsync(run.Id, run.Context, run.Ct);
                    run.RemoteStarted = true;
                }
                var remoteResults = await evaluateRemote(remote);
                if (remoteResults.Count != items.Count)
                    throw new InvalidOperationException($"The remote evaluator returned {remoteResults.Count} results for {items.Count} items.");
                Interlocked.Add(ref _evaluations, items.Count);
                return remoteResults;
            }
            catch (OperationCanceledException) when (run.Ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception)
            {
                run.Remote = null;
            }
        }

        var results = new double[]?[items.Count];
        if (run.Pacer != null)
        {
            for (int i = 0; i < items.Count; i++)
                results[i] = await evaluateLocal(items[i], run.BeforeEvaluation);
        }
        else
        {
            await Parallel.ForEachAsync(Enumerable.Range(0, items.Count), run.Ct, async (i, _) =>
            {
                results[i] = await evaluateLocal(items[i], run.BeforeEvaluation);
            });
        }
        return results;
    }

    private static async Task<bool> NarrowCandidatesAsync(Dictionary<string, List<GearItem>> candidates, IReadOnlyList<NarrowingInput> inputs,
        Dictionary<string, GearItem?> bestSet, IHillClimbRunStats runStats, CooperativePacer? pacer,
        GoalRunScorer goalScorer)
    {
        var goalDirections = Enumerable.Range(0, goalScorer.Evaluator.VectorLength).Select(goalScorer.Evaluator.LowerIsBetter).ToArray();
        bool IsSetPiece(GearItem item) => goalScorer.Evaluator.SetBonuses?.CountsOf([item]).Any(c => c > 0) == true;

        bool narrowed = false;
        foreach (var slot in candidates.Keys.ToList())
        {
            if (pacer != null) await pacer.YieldAsync();
            if (candidates[slot].Count(item => item != null) < 2) continue;
            var itemStats = new Dictionary<GearItem, IReadOnlyDictionary<string, double>?>(ReferenceEqualityComparer.Instance);
            foreach (var item in candidates[slot])
                if (item != null) itemStats.TryAdd(item, runStats.NarrowingStats(item, slot));
            if (itemStats.Values.Any(stats => stats == null)) continue;
            var goals = new GoalDominance(goalDirections, item => goalScorer.ItemVector(slot, item));
            candidates[slot] = CandidateNarrower.Narrow(slot, candidates[slot], inputs, item => itemStats[item]!, bestSet[slot],
                item => runStats.AlwaysKeep(item, slot) || IsSetPiece(item),
                item => runStats.SkillOf(item, slot), goals);
            narrowed = true;
        }
        return narrowed;
    }

    private void FilterWeaponSkillCandidates(Dictionary<string, List<GearItem>> candidates, string? wsName)
    {
        if (string.IsNullOrEmpty(wsName) || _weaponSkills?.Slot(wsName) is not { } targetSlot) return;
        if (!candidates.TryGetValue(targetSlot, out var slotCandidates)) return;

        candidates[targetSlot] = slotCandidates.Where(i => i != null && _weaponSkills.CanUse(wsName, i)).ToList();
    }

    private void SanitizeSeed(Dictionary<string, GearItem?> seed, bool hasDualWield, string? wsName, IEnumerable<string> lockedSlots)
    {
        bool IsLocked(string slot) => lockedSlots.Contains(slot, StringComparer.OrdinalIgnoreCase);

        void NullPreferringUnlocked(string preferredSlot, string fallbackSlot)
        {
            if (!IsLocked(preferredSlot)) seed[preferredSlot] = null;
            else if (!IsLocked(fallbackSlot)) seed[fallbackSlot] = null;
        }

        if (!string.IsNullOrEmpty(wsName) && _weaponSkills?.Slot(wsName) is { } targetSlot && !IsLocked(targetSlot)
            && seed[targetSlot] is { } weapon && !_weaponSkills.CanUse(wsName, weapon))
            seed[targetSlot] = null;

        if (!GearCompatibility.IsWeaponPairValid(seed["main"], seed["sub"], hasDualWield)) NullPreferringUnlocked("sub", "main");
        if (!GearCompatibility.IsRangedAmmoValid(seed["ranged"], seed["ammo"])) NullPreferringUnlocked("ammo", "ranged");
        for (var i = 0; i < AllSlots.Length; i++)
            for (var j = i + 1; j < AllSlots.Length; j++)
                if (seed.GetValueOrDefault(AllSlots[i]) is { } first && seed.GetValueOrDefault(AllSlots[j]) is { } second
                    && GearCompatibility.AreExclusive(first, second))
                    NullPreferringUnlocked(AllSlots[j], AllSlots[i]);

        foreach (var blockerSlot in AllSlots)
            foreach (var blockedSlot in GearCompatibility.BlockableSlots)
                if (seed.GetValueOrDefault(blockedSlot) != null
                    && GearCompatibility.BlocksSlot(seed.GetValueOrDefault(blockerSlot), blockedSlot))
                    NullPreferringUnlocked(blockedSlot, blockerSlot);
    }

    private static readonly (string Slot1, string Slot2)[] TwoSlotSwapPairs =
    {
        ("ear1", "ear2"), ("ring1", "ring2"), ("body", "head")
    };

    internal static IReadOnlyList<(string Slot1, string Slot2)> SwapPairsFor(IReadOnlyDictionary<string, List<GearItem>> candidates)
    {
        var pairs = new List<(string Slot1, string Slot2)>(TwoSlotSwapPairs);
        foreach (var blockerSlot in AllSlots)
        {
            if (!candidates.TryGetValue(blockerSlot, out var items)) continue;
            var blocked = 0;
            foreach (var item in items) blocked |= GearCompatibility.BlockedSlotMask(item);
            if (blocked == 0) continue;
            foreach (var blockedSlot in GearCompatibility.BlockableSlots)
            {
                if ((blocked & GearCompatibility.SlotMask(blockedSlot)) == 0) continue;
                if (!candidates.ContainsKey(blockedSlot) || pairs.Contains((blockerSlot, blockedSlot))) continue;
                pairs.Add((blockerSlot, blockedSlot));
            }
        }
        return pairs;
    }

    private static bool IsSameItem(GearItem? a, GearItem? b) =>
        (a == null && b == null) || (a != null && b != null && a.Name == b.Name);

    private async Task<(bool Improved, double[] Score)> TryTwoSlotSwapPacedAsync(
        HillClimbRun run,
        Dictionary<string, GearItem?> bestSet,
        Dictionary<string, List<GearItem>> candidates,
        double[] bestScore,
        Action? afterPair = null)
    {
        bool improved = false;
        var ct = run.Ct;

        foreach (var (slot1, slot2) in SwapPairsFor(candidates))
        {
            if (run.Pacer != null) await run.Pacer.YieldAsync();
            if (ct.IsCancellationRequested) break;
            if (!candidates.TryGetValue(slot1, out var slot1Candidates)) continue;
            if (!candidates.TryGetValue(slot2, out var slot2Candidates)) continue;

            var originalItem1 = bestSet[slot1];
            var originalItem2 = bestSet[slot2];

            var pairs = new List<(GearItem? A, GearItem? B)>();
            foreach (var item1 in slot1Candidates)
            {
                if (IsSameItem(item1, originalItem1)) continue;
                foreach (var item2 in slot2Candidates)
                {
                    if (IsSameItem(item2, originalItem2)) continue;
                    pairs.Add((item1, item2));
                }
            }

            var results = await EvaluateBatchAsync(run, pairs,
                (pair, beforeEvaluation) => _evaluator.EvaluatePairAsync(run.Context, bestSet, slot1, slot2, pair.A, pair.B, beforeEvaluation),
                remote => remote.EvaluatePairsAsync(run.Id, bestSet, slot1, slot2, pairs, ct));

            int bestIndex = -1;
            double[] pairBestScore = bestScore;
            for (int i = 0; i < results.Count; i++)
            {
                if (results[i] is { } score && HillClimbScore.IsBetter(score, pairBestScore))
                {
                    pairBestScore = score;
                    bestIndex = i;
                }
            }

            if (bestIndex >= 0)
            {
                bestSet[slot1] = pairs[bestIndex].A;
                bestSet[slot2] = pairs[bestIndex].B;
                bestScore = pairBestScore;
                improved = true;
            }
            afterPair?.Invoke();
        }

        return (improved, bestScore);
    }

    private async Task<double[]> PacedScoreAsync(HillClimbRun run, Dictionary<string, GearItem?> equipment)
    {
        await run.BeforeEvaluation();
        return await _evaluator.ScoreAsync(run.Context, equipment);
    }

    private sealed class CooperativePacer(Func<Task> yieldAsync, int batchSize, CancellationToken ct)
    {
        private int _sinceYield;

        public async Task YieldAsync()
        {
            await yieldAsync();
            _sinceYield = 0;
            ct.ThrowIfCancellationRequested();
        }

        public Task BeforeEvaluationAsync()
        {
            if (++_sinceYield <= batchSize) return Task.CompletedTask;
            return YieldThenCountAsync();
        }

        private async Task YieldThenCountAsync()
        {
            await YieldAsync();
            _sinceYield = 1;
        }
    }
}

internal sealed record OptimizationDiagnostics(
    IReadOnlyDictionary<string, int> CandidatesBefore,
    IReadOnlyDictionary<string, int> CandidatesAfter,
    long Evaluations,
    bool Narrowed);
