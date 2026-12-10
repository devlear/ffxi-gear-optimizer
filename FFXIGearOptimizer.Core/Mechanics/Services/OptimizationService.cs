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

    private static readonly string[] AllSlots = {
        "main", "sub", "ranged", "ammo", "head", "neck", "ear1", "ear2",
        "body", "hands", "ring1", "ring2", "back", "waist", "legs", "feet"
    };

    /// <param name="stats">Where the fitness reads its goals (the engine, <see cref="EngineHillClimbStats"/>, in the app).</param>
    /// <param name="evaluatorCore">The fitness code; when null, one is built on <paramref name="stats"/>.</param>
    /// <param name="remote">
    /// Evaluates large batches elsewhere (the browser's workers). Null when the host registers none (desktop, API):
    /// every batch is then evaluated locally.
    /// </param>
    /// <param name="spellRepository">The spells a request's <see cref="OptimizationRequest.SelectedSpell"/> names; without it no run has a spell.</param>
    /// <param name="weaponSkills">
    /// Which weapons can perform the request's weapon skill (the engine's weaponskills.json); the search keeps only those in the
    /// weapon skill's slot. Without it the weapon slots are not filtered by weapon skill.
    /// </param>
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
        WeaponSkillAccess? weaponSkills = null)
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
    }

    /// <summary>
    /// Fitness evaluations between yields on the cooperative path. One evaluation costs well under 0.2 ms on
    /// desktop .NET (TANKY preset, WHM/THF, real data), so 32 is under ~7 ms there and ~70 ms in a browser
    /// running ~10x slower: the page stays responsive.
    /// </summary>
    internal const int DefaultCooperativeBatchSize = 32;

    /// <summary>The smallest batch sent to the remote evaluator; smaller ones are evaluated locally, where messaging costs nothing.</summary>
    internal const int DefaultMinRemoteBatch = 64;

    /// <summary>Test switch: run <see cref="OptimizeAsync"/> on the cooperative path, as in the browser.</summary>
    internal bool ForceCooperative { get; init; }

    /// <summary>Test seam: how the cooperative path hands control back to the host (default <c>Task.Delay(1)</c>).</summary>
    internal Func<Task> YieldAsync { get; init; } = () => Task.Delay(1);

    /// <summary>Test seam: the most fitness evaluations the cooperative path runs between two yields.</summary>
    internal int CooperativeBatchSize { get; init; } = DefaultCooperativeBatchSize;

    /// <summary>The smallest batch the remote evaluator gets (see <see cref="DefaultMinRemoteBatch"/>).</summary>
    internal int MinRemoteBatch { get; init; } = DefaultMinRemoteBatch;

    /// <summary>Test switch: search every candidate, without candidate narrowing (the unnarrowed baseline).</summary>
    internal bool DisableNarrowing { get; init; }

    /// <summary>
    /// What the last completed run searched: candidates per unlocked slot before and after narrowing, and fitness
    /// evaluations. For diagnostics only: it and the evaluation counter are per instance, so runs that overlap on
    /// one instance mix their counts.
    /// </summary>
    internal OptimizationDiagnostics? LastDiagnostics { get; private set; }

    /// <summary>
    /// Fitness evaluations in the current run, for <see cref="LastDiagnostics"/>; shared by overlapping runs on this instance.
    /// A remote batch counts one per item.
    /// </summary>
    private long _evaluations;

    public Task<OptimizationResult> OptimizeAsync(OptimizationRequest request, CancellationToken ct = default)
    {
        var buffs = new BuffSnapshot(_optimizerState.Buffs.Clone(), _optimizerState.Debuffs.Clone());

        if (OperatingSystem.IsBrowser() || ForceCooperative)
            return OptimizeCoreAsync(request, buffs, new CooperativePacer(YieldAsync, CooperativeBatchSize, ct), ct);

        return Task.Run(() => OptimizeCoreAsync(request, buffs, pacer: null, ct));
    }

    internal const string NoEngineGoal = "Runs without WS Damage or Spell Damage use the Builder.";

    public Task<BuilderResult> OptimizeGoalsAsync(OptimizationRequest request, IProgress<BuilderProgress>? progress = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var buffs = new BuffSnapshot(_optimizerState.Buffs.Clone(), _optimizerState.Debuffs.Clone());

        if (OperatingSystem.IsBrowser() || ForceCooperative)
            return OptimizeGoalsCoreAsync(request, buffs, new CooperativePacer(YieldAsync, CooperativeBatchSize, ct), progress, ct);

        return Task.Run(() => OptimizeGoalsCoreAsync(request, buffs, pacer: null, progress, ct));
    }

    /// <summary>The buffs and debuffs one run evaluates against, copied from <see cref="OptimizerState"/> when it starts.</summary>
    internal sealed record BuffSnapshot(BuffState Buffs, DebuffState Debuffs);

    /// <summary>
    /// One run's evaluation state: its fixed inputs, how it paces and counts local evaluations, and whether it still
    /// uses the remote evaluator (it stops after the remote evaluator's first failure).
    /// </summary>
    private sealed class HillClimbRun(HillClimbRunContext context, CooperativePacer? pacer, IHillClimbEvaluator? remote,
        Func<Task> beforeEvaluation, CancellationToken ct)
    {
        public Guid Id { get; } = Guid.NewGuid();
        public HillClimbRunContext Context { get; } = context;
        public CooperativePacer? Pacer { get; } = pacer;
        public IHillClimbEvaluator? Remote { get; set; } = remote;
        public bool RemoteStarted { get; set; }

        /// <summary>Runs before each local fitness evaluation: counts it, and on the cooperative path yields when a batch has run.</summary>
        public Func<Task> BeforeEvaluation { get; } = beforeEvaluation;

        public CancellationToken Ct { get; } = ct;
    }

    /// <summary>
    /// One search's state as it goes: the best set (changed in place), the run's context once its inputs are known (without
    /// candidates until they are loaded), the candidates, and, when the search finishes, its score and whether the last pass improved.
    /// A goal run reads it after a stop to return the best set so far.
    /// </summary>
    private sealed class HillClimbSearch(OptimizationRequest request, bool goalRun)
    {
        public OptimizationRequest Request { get; } = request;
        public bool GoalRun { get; } = goalRun;

        /// <summary>Called after each slot and each swap pair.</summary>
        public Action<HillClimbSearch>? AfterStep { get; init; }

        public Dictionary<string, GearItem?> BestSet { get; set; } = new();
        public double[] BestScore { get; set; } = [];
        public bool Improved { get; set; }
        public HillClimbRunContext? Context { get; set; }
        public HillClimbRun? Run { get; set; }
        public Dictionary<string, List<GearItem>>? Candidates { get; set; }
        public Dictionary<string, int>? CandidatesBefore { get; set; }
    }

    private Task CountEvaluation()
    {
        Interlocked.Increment(ref _evaluations);
        return Task.CompletedTask;
    }

    private async Task<OptimizationResult> OptimizeCoreAsync(
        OptimizationRequest request, BuffSnapshot buffs, CooperativePacer? pacer, CancellationToken ct)
    {
        Interlocked.Exchange(ref _evaluations, 0);
        if (string.IsNullOrEmpty(request.MainJob))
        {
            return new OptimizationResult(new Dictionary<string, GearItem?>(), 0, "Main job not selected.");
        }

        var search = new HillClimbSearch(request, goalRun: false);
        await SearchAsync(search, buffs, pacer, ct);

        var warnings = _evaluator.RunStats(search.Run!.Context).Explain(search.BestSet);
        return new OptimizationResult(search.BestSet, search.BestScore[0], search.Improved ? "Success" : "No further improvement found")
            { Warnings = warnings };
    }

    private async Task<BuilderResult> OptimizeGoalsCoreAsync(OptimizationRequest request, BuffSnapshot buffs, CooperativePacer? pacer,
        IProgress<BuilderProgress>? progress, CancellationToken ct)
    {
        var clock = Stopwatch.StartNew();
        if (request.Goals == null) throw new ArgumentException(NoEngineGoal, nameof(request));
        var goals = new GoalEvaluator(request.Goals, null, new DerivedContext(await FindSpellAsync(request.SelectedSpell), buffs.Buffs),
            request.StatBase);
        if (goals.EngineGoals.Count == 0) throw new ArgumentException(NoEngineGoal, nameof(request));

        Interlocked.Exchange(ref _evaluations, 0);
        if (string.IsNullOrEmpty(request.MainJob))
            return new BuilderResult(new Dictionary<string, GearItem?>(), [], false, false, ["Main job not selected."],
                new Dictionary<string, List<string>>(), Stats(null, clock), BuilderSearch.HillClimb);

        var search = new HillClimbSearch(GoalRunScorer.PrepareRequest(request), goalRun: true)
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
        if (!met)
            warnings.Add("No set found that meets: "
                + string.Join(", ", totals.Where(t => !t.Met).Select(t => BuilderResultSummary.DisplayName(t.StatId))));

        return new BuilderResult(search.BestSet, totals, met, false, warnings, new Dictionary<string, List<string>>(),
            Stats(search, clock), BuilderSearch.HillClimb, stopped);
    }

    private BuilderStats Stats(HillClimbSearch? search, Stopwatch clock) =>
        new(Interlocked.Read(ref _evaluations), 0,
            search?.CandidatesBefore ?? new Dictionary<string, int>(),
            search?.Candidates?.ToDictionary(kv => kv.Key, kv => kv.Value.Count) ?? new Dictionary<string, int>(),
            clock.ElapsedMilliseconds);

    /// <summary>The goal run's progress: evaluations so far, elapsed time, and the totals of the best set and whether it meets every requirement.</summary>
    private BuilderProgress GoalProgress(HillClimbSearch search, Stopwatch clock)
    {
        var context = search.Run!.Context;
        var scorer = _evaluator.GoalScorer(context);
        var raw = scorer.Raw(search.BestSet, _evaluator.RunStats(context));
        return new BuilderProgress(Interlocked.Read(ref _evaluations), clock.ElapsedMilliseconds, scorer.Evaluator.Totals(raw),
            scorer.Evaluator.IsFeasible(raw));
    }

    /// <summary>
    /// The Hill Climb: seeds the best set from the request's gear, loads and filters the candidates, narrows them, then improves
    /// one slot at a time and by two-slot swaps until a pass changes nothing (at most five passes). Results land in <paramref name="search"/>.
    /// </summary>
    private async Task SearchAsync(HillClimbSearch search, BuffSnapshot buffs, CooperativePacer? pacer, CancellationToken ct)
    {
        var request = search.Request;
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
        var mainTraits = await _traitService.GetActiveTraitsAsync(mainJob, request.MainJobLevel + request.MasterLevel);
        var subTraits  = await _traitService.GetActiveTraitsAsync(subJob, subJobLevel);
        bool hasDualWield = mainTraits.Any(t => t.Name == "Dual Wield") || subTraits.Any(t => t.Name == "Dual Wield");

        if (request.Availability is { } availability)
        {
            foreach (var slot in AllSlots)
            {
                if (bestSet[slot] is { } seeded && !availability.Allows(seeded)
                    && !request.LockedSlots.Contains(slot, StringComparer.OrdinalIgnoreCase))
                    bestSet[slot] = null;
            }
        }

        SanitizeSeed(bestSet, hasDualWield, wsName, request.LockedSlots);
        var baseContext = new HillClimbRunContext(request, buffs.Buffs, buffs.Debuffs, mainJob, subJob, wsName, tp, enemyDto, hasDualWield,
            new Dictionary<string, IReadOnlyList<GearItem?>>(), spell, request.MagicBurst);
        search.Context = baseContext;

        bool improved = true;
        int iterations = 0;
        int maxIterations = 5;

        var excluded = request.ExcludedItemNames is { Count: > 0 }
            ? new HashSet<string>(request.ExcludedItemNames, StringComparer.OrdinalIgnoreCase)
            : null;

        var candidates = new Dictionary<string, List<GearItem>>();
        foreach (var slot in AllSlots)
        {
            if (request.LockedSlots.Contains(slot, StringComparer.OrdinalIgnoreCase)) continue;

            if (pacer != null) await pacer.YieldAsync();
            var items = await _gearService.GetEquipmentBySlot(slot);
            candidates[slot] = items
                .Where(i => GearCompatibility.CanEquipIn(i, slot))
                .Where(i => i.Jobs.Contains(mainJob, StringComparer.OrdinalIgnoreCase) || i.Jobs.Contains("All", StringComparer.OrdinalIgnoreCase))
                .Where(i => excluded == null || !excluded.Contains(i.Name))
                .Where(i => request.Availability?.Allows(i) ?? true)
                .ToList();

            candidates[slot].Add(null!);
        }

        FilterWeaponSkillCandidates(candidates, wsName);

        var candidatesBefore = candidates.ToDictionary(kv => kv.Key, kv => kv.Value.Count);
        search.CandidatesBefore = candidatesBefore;
        search.Candidates = candidates;

        var context = baseContext with { Candidates = SearchOrder(candidates) };
        search.Context = context;
        var runStats = _evaluator.RunStats(context);
        await CountEvaluation();
        double[] bestScore = await _evaluator.ScoreAsync(context, bestSet);

        IReadOnlyList<int> unreadGoals = [];
        var inputs = DisableNarrowing ? null : CandidateNarrower.InputsFor(request, out unreadGoals);
        var unnarrowed = search.GoalRun && inputs != null ? new Dictionary<string, List<GearItem>>(candidates) : null;
        bool narrowed = inputs != null
            && await NarrowCandidatesAsync(candidates, inputs, unreadGoals, bestSet, runStats, pacer);
        if (narrowed && unnarrowed != null) KeepGoalUndominated(candidates, unnarrowed, context, bestSet, runStats);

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
                        var oldAmmo = bestSet["ammo"];
                        bestSet["ranged"] = bestItemInSlot;
                        if (!GearCompatibility.IsRangedAmmoValid(bestItemInSlot, oldAmmo))
                        {
                            bestSet["ammo"] = null;
                            string? targetAmmoType = HillClimbEvaluatorCore.GetRequiredAmmoType(bestItemInSlot);
                            if (targetAmmoType != null)
                            {
                                var ammoCandidates = candidates["ammo"].Where(a => a != null && a.Type == targetAmmoType).ToList();
                                double[]? maxAmmoScore = null;
                                GearItem? bestAmmo = null;

                                foreach (var a in ammoCandidates)
                                {
                                    var f = await PacedScoreAsync(run, new Dictionary<string, GearItem?>(bestSet) { ["ammo"] = a });
                                    if (maxAmmoScore == null || HillClimbScore.IsBetter(f, maxAmmoScore)) { maxAmmoScore = f; bestAmmo = a; }
                                }
                                bestSet["ammo"] = bestAmmo;
                            }
                        }
                    }
                    else if (slot == "main")
                    {
                        var oldSub = bestSet["sub"];
                        bestSet["main"] = bestItemInSlot;
                        if (!GearCompatibility.IsWeaponPairValid(bestItemInSlot, oldSub, hasDualWield))
                        {
                            bestSet["sub"] = null;
                            string? preferredSub = HillClimbEvaluatorCore.GetPreferredSubType(bestItemInSlot, hasDualWield);
                            if (preferredSub != null)
                            {
                                var subCandidates = candidates["sub"].Where(s => s != null && s.Type == preferredSub).ToList();
                                double[]? maxSubScore = null;
                                GearItem? bestSub = null;

                                foreach (var s in subCandidates)
                                {
                                    var f = await PacedScoreAsync(run, new Dictionary<string, GearItem?>(bestSet) { ["sub"] = s });
                                    if (maxSubScore == null || HillClimbScore.IsBetter(f, maxSubScore)) { maxSubScore = f; bestSub = s; }
                                }
                                bestSet["sub"] = bestSub;
                            }
                        }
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

        search.BestScore = bestScore;
        search.Improved = improved;
        LastDiagnostics = new OptimizationDiagnostics(candidatesBefore,
            candidates.ToDictionary(kv => kv.Key, kv => kv.Value.Count), Interlocked.Read(ref _evaluations), narrowed);
    }

    /// <summary>
    /// For a goal run, puts back the items narrowing dropped that no other item in their slot beats on the run's goal vector
    /// (<see cref="GoalRunScorer.ItemVector"/>, compared as <see cref="CandidatePools.Dominates"/> does, with
    /// <see cref="CandidateNarrower.Narrow"/>'s ties, paired and typed slots and protected items), and the pieces of a set with a bonus.
    /// An item is kept when the run says to keep it, when narrowing on the engine goal's inputs kept it, or when no item dominates it.
    /// </summary>
    private void KeepGoalUndominated(Dictionary<string, List<GearItem>> candidates, Dictionary<string, List<GearItem>> unnarrowed,
        HillClimbRunContext context, Dictionary<string, GearItem?> bestSet, IHillClimbRunStats runStats)
    {
        var scorer = _evaluator.GoalScorer(context);
        var goals = scorer.Evaluator;
        var entries = Enumerable.Range(0, goals.VectorLength).Select(i => i.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        var inputs = entries
            .Select((entry, i) => new NarrowingInput(entry, goals.LowerIsBetter(i) ? InputDirection.Lower : InputDirection.Higher))
            .ToList();
        bool IsSetPiece(GearItem item) => goals.SetBonuses?.CountsOf([item]).Any(c => c > 0) == true;

        foreach (var (slot, all) in unnarrowed)
        {
            if (candidates[slot].Count == all.Count) continue;
            var kept = new HashSet<GearItem>(candidates[slot].Where(i => i != null), ReferenceEqualityComparer.Instance);
            var undominated = CandidateNarrower.Narrow(slot, all, inputs,
                item => entries.Zip(scorer.ItemVector(slot, item)).ToDictionary(e => e.First, e => e.Second),
                bestSet[slot], item => runStats.AlwaysKeep(item, slot) || IsSetPiece(item), item => runStats.SkillOf(item, slot));
            kept.UnionWith(undominated.Where(i => i != null));
            candidates[slot] = all.Where(i => i == null || kept.Contains(i)).ToList();
        }
    }

    /// <summary>The spell named <paramref name="name"/> (case-insensitive), or null when none is named or found.</summary>
    private async Task<Spell?> FindSpellAsync(string? name)
    {
        if (string.IsNullOrEmpty(name) || _spellRepository == null) return null;
        return (await _spellRepository.GetAllAsync()).FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The run's candidate lists as the evaluators read them, in search order.</summary>
    private static IReadOnlyDictionary<string, IReadOnlyList<GearItem?>> SearchOrder(Dictionary<string, List<GearItem>> candidates) =>
        candidates.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<GearItem?>)kv.Value);

    /// <summary>
    /// Evaluates one batch (a slot's candidates or one swap's pairs) and returns its results in list order; null = skipped.
    /// A batch of at least <see cref="MinRemoteBatch"/> items goes to the remote evaluator while it is ready. If that throws
    /// (other than for this run's cancellation), the batch is evaluated locally and the run stops using it. Locally, the
    /// batch runs in parallel on the desktop, filling an index-addressed array, and one item at a time with the pacer in
    /// the browser.
    /// </summary>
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

    /// <summary>
    /// Drops the candidates another item beats on every input the run reads (<see cref="CandidateNarrower"/>).
    /// Items are compared on their raw stats as the run's fitness sees them (<see cref="IHillClimbRunStats.NarrowingStats"/>,
    /// the engine's item), read once per item for the run; items whose effect is not a sum of their stats are kept
    /// (<see cref="IHillClimbRunStats.AlwaysKeep"/>). Returns whether any slot was narrowed: a slot with fewer than two items
    /// has nothing to compare. On the cooperative path it yields before each slot, so the page stays responsive.
    /// </summary>
    private static async Task<bool> NarrowCandidatesAsync(Dictionary<string, List<GearItem>> candidates, IReadOnlyList<NarrowingInput> inputs,
        IReadOnlyList<int> unreadGoals, Dictionary<string, GearItem?> bestSet, IHillClimbRunStats runStats, CooperativePacer? pacer)
    {
        var emptySet = new Dictionary<string, GearItem?>();
        double[]? emptyValues = null;
        var seedValues = new Dictionary<string, double[]>();
        double[] Read(Dictionary<string, GearItem?> set)
        {
            var values = new double[runStats.GoalCount];
            runStats.Read(set, values);
            return values;
        }
        bool Differ(double[] a, double[] b) => unreadGoals.Any(goal => a[goal] != b[goal]);
        bool ChangesAnUnreadGoal(GearItem item, string slot)
        {
            if (unreadGoals.Count == 0) return false;
            emptyValues ??= Read(emptySet);
            if (Differ(Read(new Dictionary<string, GearItem?> { [slot] = item }), emptyValues)) return true;
            var withoutSlot = new Dictionary<string, GearItem?>(bestSet) { [slot] = null };
            if (!seedValues.TryGetValue(slot, out var seedWithout)) seedValues[slot] = seedWithout = Read(withoutSlot);
            withoutSlot[slot] = item;
            return Differ(Read(withoutSlot), seedWithout);
        }

        bool narrowed = false;
        foreach (var slot in candidates.Keys.ToList())
        {
            if (pacer != null) await pacer.YieldAsync();
            if (candidates[slot].Count(item => item != null) < 2) continue;
            var itemStats = new Dictionary<GearItem, IReadOnlyDictionary<string, double>?>(ReferenceEqualityComparer.Instance);
            foreach (var item in candidates[slot])
                if (item != null) itemStats.TryAdd(item, runStats.NarrowingStats(item, slot));
            if (itemStats.Values.Any(stats => stats == null)) continue;
            candidates[slot] = CandidateNarrower.Narrow(slot, candidates[slot], inputs, item => itemStats[item]!, bestSet[slot],
                item => runStats.AlwaysKeep(item, slot) || ChangesAnUnreadGoal(item, slot), item => runStats.SkillOf(item, slot));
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

    /// <summary>
    /// The two-slot swaps to try: <see cref="TwoSlotSwapPairs"/>, then (blocker slot, blocked slot) for each other
    /// slot a candidate blocks, e.g. ("body", "legs") when Onca Suit is a body candidate. A single-slot move can't put
    /// a blocker on while the slot it blocks holds an item; this pair puts it on and empties (or changes) that slot
    /// at once. Runs with no blocking candidate get exactly <see cref="TwoSlotSwapPairs"/>.
    /// </summary>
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

    private bool IsSwapPairValid(string slot1, string slot2, Dictionary<string, GearItem?> testSet) =>
        HillClimbEvaluatorCore.IsSwapPairValid(slot1, slot2, testSet);

    private static bool IsSameItem(GearItem? a, GearItem? b) =>
        (a == null && b == null) || (a != null && b != null && a.Name == b.Name);

    private Task<(bool Improved, double[] Score)> TryTwoSlotSwapAsync(
        OptimizationRequest request,
        Dictionary<string, GearItem?> bestSet,
        Dictionary<string, List<GearItem>> candidates,
        string mainJob,
        string subJob,
        string? wsName,
        int tp,
        EnemyDto? enemyDto,
        double[] bestScore,
        CancellationToken ct)
    {
        var context = new HillClimbRunContext(request, _optimizerState.Buffs.Clone(), _optimizerState.Debuffs.Clone(),
            mainJob, subJob, wsName, tp, enemyDto, HasDualWield: false, SearchOrder(candidates));
        var run = new HillClimbRun(context, pacer: null, remote: null, CountEvaluation, ct);
        return TryTwoSlotSwapPacedAsync(run, bestSet, candidates, bestScore);
    }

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

    /// <summary>
    /// One score evaluation outside a batch (the ammo/sub follow-up of a new ranged/main weapon), counted and,
    /// on the cooperative path, preceded by a yield whenever a batch of evaluations has run since the last one.
    /// </summary>
    private async Task<double[]> PacedScoreAsync(HillClimbRun run, Dictionary<string, GearItem?> equipment)
    {
        await run.BeforeEvaluation();
        return await _evaluator.ScoreAsync(run.Context, equipment);
    }

    /// <summary>The fitness of <paramref name="equipment"/> (see <see cref="HillClimbEvaluatorCore.FitnessAsync"/>), counted.</summary>
    private async Task<double> CalculateFitnessAsync(
        OptimizationRequest request,
        Dictionary<string, GearItem?> equipment,
        string mainJob,
        string subJob,
        string? wsName,
        int tp,
        EnemyDto? enemy,
        BuffSnapshot buffs)
    {
        await CountEvaluation();
        var context = new HillClimbRunContext(request, buffs.Buffs, buffs.Debuffs, mainJob, subJob, wsName, tp, enemy,
            HasDualWield: false, new Dictionary<string, IReadOnlyList<GearItem?>>());
        return await _evaluator.FitnessAsync(context, equipment);
    }

    /// <summary>
    /// Paces one cooperative <see cref="OptimizeAsync"/> run: hands control back to the host at least once per
    /// slot and pair, and at most every <c>batchSize</c> fitness evaluations, then observes the token.
    /// </summary>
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

/// <summary>
/// One run's search size: candidates per unlocked slot (the empty choice included) before and after narrowing,
/// the fitness evaluations it made, and whether narrowing ran.
/// </summary>
internal sealed record OptimizationDiagnostics(
    IReadOnlyDictionary<string, int> CandidatesBefore,
    IReadOnlyDictionary<string, int> CandidatesAfter,
    long Evaluations,
    bool Narrowed);
