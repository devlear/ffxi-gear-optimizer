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
        // The page can toggle buffs while a run is in progress; the run uses them as they were when it started.
        var buffs = new BuffSnapshot(_optimizerState.Buffs.Clone(), _optimizerState.Debuffs.Clone());

        // A browser has one thread: Parallel.ForEachAsync over bodies that finish synchronously never hands
        // it back, so the page freezes for the whole search. There, evaluate one candidate at a time and yield.
        if (OperatingSystem.IsBrowser() || ForceCooperative)
            return OptimizeCoreAsync(request, buffs, new CooperativePacer(YieldAsync, CooperativeBatchSize, ct), ct);

        // The search runs on the thread pool so it never blocks the caller's synchronization context (the
        // desktop UI thread). No token is passed to Task.Run: a cancelled run still returns or throws from the search.
        return Task.Run(() => OptimizeCoreAsync(request, buffs, pacer: null, ct));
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

    private Task CountEvaluation()
    {
        Interlocked.Increment(ref _evaluations);
        return Task.CompletedTask;
    }

    private async Task<OptimizationResult> OptimizeCoreAsync(
        OptimizationRequest request, BuffSnapshot buffs, CooperativePacer? pacer, CancellationToken ct)
    {
        string mainJob = request.MainJob;
        string subJob = request.SubJob;
        Interlocked.Exchange(ref _evaluations, 0);

        if (string.IsNullOrEmpty(mainJob))
        {
            return new OptimizationResult(new Dictionary<string, GearItem?>(), 0, "Main job not selected.");
        }

        // Get context info from request
        string? wsName = request.SelectedWeaponSkill;
        int tp = request.SelectedTpLevel;
        EnemyDto? enemyDto = null;
        if (!string.IsNullOrEmpty(request.SelectedEnemyId))
        {
            var enemy = await _enemyRepository.GetByIdAsync(int.Parse(request.SelectedEnemyId));
            if (enemy != null) enemyDto = new EnemyDto(enemy);
        }
        var spell = await FindSpellAsync(request.SelectedSpell);

        // Initialize best set from the request
        var bestSet = AllSlots.ToDictionary(slot => slot, slot => request.CurrentGear.TryGetValue(slot, out var item) ? item : null);

        // Pre-fetch traits for compatibility checks — check both main and sub job for Dual Wield
        int subJobLevel = 49 + request.MasterLevel / 5;
        var mainTraits = await _traitService.GetActiveTraitsAsync(mainJob, request.MainJobLevel + request.MasterLevel);
        var subTraits  = await _traitService.GetActiveTraitsAsync(subJob, subJobLevel);
        bool hasDualWield = mainTraits.Any(t => t.Name == "Dual Wield") || subTraits.Any(t => t.Name == "Dual Wield");

        // Gear the character cannot have is never a candidate, so it must not survive from the seed either. A locked
        // slot is the user's explicit choice and keeps its item. Done before the guards below, so a conflict is never
        // resolved in favour of an item that is then dropped here.
        if (request.Availability is { } availability)
        {
            foreach (var slot in AllSlots)
            {
                if (bestSet[slot] is { } seeded && !availability.Allows(seeded)
                    && !request.LockedSlots.Contains(slot, StringComparer.OrdinalIgnoreCase))
                    bestSet[slot] = null;
            }
        }

        // The seed can violate any guard the search enforces on candidates (it comes from
        // the caller's live equipped gear, not from this search) — sanitize it once, up
        // front, so bestFitness is computed from a valid starting point.
        SanitizeSeed(bestSet, hasDualWield, wsName, request.LockedSlots);

        bool improved = true;
        int iterations = 0;
        int maxIterations = 5; // Prevent infinite loops

        var excluded = request.ExcludedItemNames is { Count: > 0 }
            ? new HashSet<string>(request.ExcludedItemNames, StringComparer.OrdinalIgnoreCase)
            : null;

        // Candidate items per slot
        var candidates = new Dictionary<string, List<GearItem>>();
        foreach (var slot in AllSlots)
        {
            if (request.LockedSlots.Contains(slot, StringComparer.OrdinalIgnoreCase)) continue;

            // One thread (the browser): a slot's first load parses its gear file (a few hundred ms there), so yield
            // before each one rather than parse every file in one long task.
            if (pacer != null) await pacer.YieldAsync();
            var items = await _gearService.GetEquipmentBySlot(slot);
            candidates[slot] = items
                .Where(i => GearCompatibility.CanEquipIn(i, slot))
                .Where(i => i.Jobs.Contains(mainJob, StringComparer.OrdinalIgnoreCase) || i.Jobs.Contains("All", StringComparer.OrdinalIgnoreCase))
                .Where(i => excluded == null || !excluded.Contains(i.Name))
                .Where(i => request.Availability?.Allows(i) ?? true) // gear the character cannot have (null: no filter)
                .ToList();

            // Add null (empty) as a candidate
            candidates[slot].Add(null!);
        }

        FilterWeaponSkillCandidates(candidates, wsName);

        var candidatesBefore = candidates.ToDictionary(kv => kv.Key, kv => kv.Value.Count);

        // The run's stats (setup, enemy, every candidate mapped to the engine) are made once, here, for the seed, narrowing and
        // the search; the search's context (the narrowed lists) shares them, so no parallel batch builds them again.
        var context = new HillClimbRunContext(request, buffs.Buffs, buffs.Debuffs, mainJob, subJob, wsName, tp, enemyDto, hasDualWield,
            SearchOrder(candidates), spell, request.MagicBurst);
        var runStats = _evaluator.RunStats(context);
        await CountEvaluation();
        double bestFitness = await _evaluator.FitnessAsync(context, bestSet);

        IReadOnlyList<int> unreadGoals = [];
        var inputs = DisableNarrowing ? null : CandidateNarrower.InputsFor(request, out unreadGoals);
        bool narrowed = inputs != null
            && await NarrowCandidatesAsync(candidates, inputs, unreadGoals, bestSet, runStats, pacer);

        Func<Task> beforeEvaluation = pacer == null
            ? CountEvaluation
            : () => { CountEvaluation(); return pacer.BeforeEvaluationAsync(); };
        var searchContext = context with { Candidates = SearchOrder(candidates) };
        _evaluator.ShareRun(context, searchContext);
        var run = new HillClimbRun(searchContext, pacer, _remote, beforeEvaluation, ct);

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
                double localBestFitness = bestFitness;

                // One thread (the browser): yield at least once per slot so the page can repaint and cancel.
                if (pacer != null) await pacer.YieldAsync();

                // One batch per slot, fully evaluated before bestSet changes. Strict '>' in list order keeps the first
                // of equally fit candidates, whichever path evaluated them and in whatever order they finished.
                var results = await EvaluateBatchAsync<GearItem?>(run, slotCandidates,
                    (item, before) => _evaluator.EvaluateCandidateAsync(run.Context, bestSet, slot, item, before),
                    remote => remote.EvaluateCandidatesAsync(run.Id, bestSet, slot, slotCandidates, ct));
                for (int i = 0; i < results.Count; i++)
                {
                    if (results[i] is double fitness && fitness > localBestFitness)
                    {
                        localBestFitness = fitness;
                        bestItemInSlot = slotCandidates[i];
                        improved = true;
                    }
                }

                if (improved)
                {
                    // If we improved, update the set and handle side-effects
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
                                double maxAmmoFitness = -1e9;
                                GearItem? bestAmmo = null;

                                foreach (var a in ammoCandidates)
                                {
                                    double f = await PacedFitnessAsync(run, new Dictionary<string, GearItem?>(bestSet) { ["ammo"] = a });
                                    if (f > maxAmmoFitness) { maxAmmoFitness = f; bestAmmo = a; }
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
                                double maxSubFitness = -1e9;
                                GearItem? bestSub = null;

                                foreach (var s in subCandidates)
                                {
                                    double f = await PacedFitnessAsync(run, new Dictionary<string, GearItem?>(bestSet) { ["sub"] = s });
                                    if (f > maxSubFitness) { maxSubFitness = f; bestSub = s; }
                                }
                                bestSet["sub"] = bestSub;
                            }
                        }
                    }
                    else
                    {
                        bestSet[slot] = bestItemInSlot;
                    }
                    bestFitness = localBestFitness;
                }
            }

            if (!improved)
            {
                var (twoSlotImproved, newFitness) = await TryTwoSlotSwapPacedAsync(run, bestSet, candidates, bestFitness);
                if (twoSlotImproved)
                {
                    bestFitness = newFitness;
                    improved = true;
                }
            }
        }

        LastDiagnostics = new OptimizationDiagnostics(candidatesBefore,
            candidates.ToDictionary(kv => kv.Key, kv => kv.Value.Count), Interlocked.Read(ref _evaluations), narrowed);
        // What the run could not compute as asked, and what the chosen set's figures leave out (an unknown item, a weapon
        // skill or spell with no figure and its reason): computed here, on the page, for the result.
        var warnings = _evaluator.RunStats(run.Context).Explain(bestSet);
        return new OptimizationResult(bestSet, bestFitness, improved ? "Success" : "No further improvement found") { Warnings = warnings };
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
    private async Task<IReadOnlyList<double?>> EvaluateBatchAsync<T>(HillClimbRun run, IReadOnlyList<T> items,
        Func<T, Func<Task>, Task<double?>> evaluateLocal,
        Func<IHillClimbEvaluator, Task<IReadOnlyList<double?>>> evaluateRemote)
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
                // Evaluate this batch locally and keep the rest of the run local.
                run.Remote = null;
            }
        }

        var results = new double?[items.Count];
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
        // A goal the table does not cover: its raw inputs are unknown, so an item that changes it is kept. "Changes" is checked
        // alone in an empty set and in the seed's set (some stats need another slot's item, e.g. a ranged weapon's skill).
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
            // A source that gives no stats for an item leaves no basis to drop anything in its slot.
            if (itemStats.Values.Any(stats => stats == null)) continue;
            candidates[slot] = CandidateNarrower.Narrow(slot, candidates[slot], inputs, item => itemStats[item]!, bestSet[slot],
                item => runStats.AlwaysKeep(item, slot) || ChangesAnUnreadGoal(item, slot), item => runStats.SkillOf(item, slot));
            narrowed = true;
        }
        return narrowed;
    }

    private void FilterWeaponSkillCandidates(Dictionary<string, List<GearItem>> candidates, string? wsName)
    {
        if (string.IsNullOrEmpty(wsName) || _weaponSkills?.Slot(wsName) is not { } targetSlot) return; // Unrecognized weapon skill — don't filter.
        if (!candidates.TryGetValue(targetSlot, out var slotCandidates)) return; // Slot is locked.

        candidates[targetSlot] = slotCandidates.Where(i => i != null && _weaponSkills.CanUse(wsName, i)).ToList();
    }

    private void SanitizeSeed(Dictionary<string, GearItem?> seed, bool hasDualWield, string? wsName, IEnumerable<string> lockedSlots)
    {
        bool IsLocked(string slot) => lockedSlots.Contains(slot, StringComparer.OrdinalIgnoreCase);

        // Locking a slot is an explicit user choice that wins over sanitization — prefer
        // nulling the unlocked member of a conflicting pair (the search can refill it);
        // if both are locked, leave the pair as the user equipped it.
        void NullPreferringUnlocked(string preferredSlot, string fallbackSlot)
        {
            if (!IsLocked(preferredSlot)) seed[preferredSlot] = null;
            else if (!IsLocked(fallbackSlot)) seed[fallbackSlot] = null;
        }

        // Weapon-skill compatibility for the seeded main/ranged weapon (mirrors
        // FilterWeaponSkillCandidates' logic, applied to a single already-chosen item
        // rather than a candidate list) — bails out on a locked target slot, the same
        // way FilterWeaponSkillCandidates bails out on a locked candidate slot.
        if (!string.IsNullOrEmpty(wsName) && _weaponSkills?.Slot(wsName) is { } targetSlot && !IsLocked(targetSlot)
            && seed[targetSlot] is { } weapon && !_weaponSkills.CanUse(wsName, weapon))
            seed[targetSlot] = null;

        if (!GearCompatibility.IsWeaponPairValid(seed["main"], seed["sub"], hasDualWield)) NullPreferringUnlocked("sub", "main");
        if (!GearCompatibility.IsRangedAmmoValid(seed["ranged"], seed["ammo"])) NullPreferringUnlocked("ammo", "ranged");
        // Exclusive items in any two slots (a rare duplicate, JSE earring and Balder, two items of one reward group such as
        // Aesir Torque and Aesir Mantle): keep the one in a locked slot, else the first in slot order.
        for (var i = 0; i < AllSlots.Length; i++)
            for (var j = i + 1; j < AllSlots.Length; j++)
                if (seed.GetValueOrDefault(AllSlots[i]) is { } first && seed.GetValueOrDefault(AllSlots[j]) is { } second
                    && GearCompatibility.AreExclusive(first, second))
                    NullPreferringUnlocked(AllSlots[j], AllSlots[i]);

        // A slot-blocking item (a cloak, Onca Suit) and an item in a slot it blocks: empty the blocked slot.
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
            if (!candidates.TryGetValue(blockerSlot, out var items)) continue; // locked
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

    private Task<(bool Improved, double Fitness)> TryTwoSlotSwapAsync(
        OptimizationRequest request,
        Dictionary<string, GearItem?> bestSet,
        Dictionary<string, List<GearItem>> candidates,
        string mainJob,
        string subJob,
        string? wsName,
        int tp,
        EnemyDto? enemyDto,
        double bestFitness,
        CancellationToken ct)
    {
        var context = new HillClimbRunContext(request, _optimizerState.Buffs.Clone(), _optimizerState.Debuffs.Clone(),
            mainJob, subJob, wsName, tp, enemyDto, HasDualWield: false, SearchOrder(candidates));
        var run = new HillClimbRun(context, pacer: null, remote: null, CountEvaluation, ct);
        return TryTwoSlotSwapPacedAsync(run, bestSet, candidates, bestFitness);
    }

    private async Task<(bool Improved, double Fitness)> TryTwoSlotSwapPacedAsync(
        HillClimbRun run,
        Dictionary<string, GearItem?> bestSet,
        Dictionary<string, List<GearItem>> candidates,
        double bestFitness)
    {
        bool improved = false;
        var ct = run.Ct;

        foreach (var (slot1, slot2) in SwapPairsFor(candidates))
        {
            if (run.Pacer != null) await run.Pacer.YieldAsync();
            if (ct.IsCancellationRequested) break;
            if (!candidates.TryGetValue(slot1, out var slot1Candidates)) continue; // locked
            if (!candidates.TryGetValue(slot2, out var slot2Candidates)) continue; // locked

            // Snapshot this pair's starting values once. Comparing candidates against a
            // stable snapshot — rather than the live bestSet — means accepting one improving
            // combination mid-sweep can't hide a further, better combination that happens to
            // share one of the same two items.
            var originalItem1 = bestSet[slot1];
            var originalItem2 = bestSet[slot2];

            // Both slots must actually change — a change to only one of the two is
            // already covered by the existing single-slot hill-climb.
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

            // One batch per pair of slots, fully evaluated before bestSet changes; the first strictly best pair in list order wins.
            var results = await EvaluateBatchAsync(run, pairs,
                (pair, beforeEvaluation) => _evaluator.EvaluatePairAsync(run.Context, bestSet, slot1, slot2, pair.A, pair.B, beforeEvaluation),
                remote => remote.EvaluatePairsAsync(run.Id, bestSet, slot1, slot2, pairs, ct));

            int bestIndex = -1;
            double pairBestFitness = bestFitness;
            for (int i = 0; i < results.Count; i++)
            {
                if (results[i] is double fitness && fitness > pairBestFitness)
                {
                    pairBestFitness = fitness;
                    bestIndex = i;
                }
            }

            if (bestIndex >= 0)
            {
                bestSet[slot1] = pairs[bestIndex].A;
                bestSet[slot2] = pairs[bestIndex].B;
                bestFitness = pairBestFitness;
                improved = true;
            }
        }

        return (improved, bestFitness);
    }

    /// <summary>
    /// One fitness evaluation outside a batch (the ammo/sub follow-up of a new ranged/main weapon), counted and,
    /// on the cooperative path, preceded by a yield whenever a batch of evaluations has run since the last one.
    /// </summary>
    private async Task<double> PacedFitnessAsync(HillClimbRun run, Dictionary<string, GearItem?> equipment)
    {
        await run.BeforeEvaluation();
        return await _evaluator.FitnessAsync(run.Context, equipment);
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
