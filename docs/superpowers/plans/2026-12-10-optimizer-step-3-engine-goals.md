# Optimizer Step 3: WS Damage and Spell Damage Goals Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The Builder panel offers WS Damage and Spell Damage as goals; a run with one of them is run by the Hill Climb (with its Web Workers) on the Builder's goal model (requirements first, then priorities) and shows in the Builder's result view as "Best found".

**Architecture:** The Hill Climb compares sets by a score vector instead of one number: `[-shortfall, priority 1, priority 2, …]` from the Builder's `GoalEvaluator`, with the engine goal's value (from the existing engine run reader) written into its goal entry. The old weighted Hill Climb becomes a one-entry vector `[fitness]` and behaves as today until step 6 removes it. Workers return score vectors instead of numbers. Runs with no engine goal still go to the exact Builder search.

**Tech Stack:** .NET 10, C# 13, Blazor (MudBlazor), xUnit v3, AwesomeAssertions.

**Spec:** `docs/superpowers/specs/2026-12-09-unified-optimizer-design.md` ("Revision after the spike" wins over the rest).

## Global Constraints

- Never edit `FFXIGearOptimizer.Engine/` or `FFXIGearOptimizer.Engine.Tests/`. App code reaches the engine only through `FFXIGearOptimizer.Core/Engine/`; what the engine can't compute becomes an `EngineWarning` shown in the UI.
- Requirements in a Hill Climb run are met before anything else: sets compare by shortfall on requirements first, then the goals in priority order, using the same `GoalEvaluator`. No weights. A run that ends without a set meeting every requirement says "No set found that meets: …".
- Outcome labels, exactly: "Proven best" (exact search, finished), "Best found" (Hill Climb finished, or an exact search that ended unproven), "Best found (stopped)" (the user pressed Stop). The Hill Climb has no time limit.
- Only one engine goal (WS Damage or Spell Damage) per run.
- Everything that isn't gear (jobs, buffs, target, weapon skill, TP, spell, Magic Burst) is read once when the run starts.
- Browser: Hill Climb runs keep using the existing Web Worker pool; stat-only runs keep their current path.
- Strip code comments except formula comments in every class touched. Never use `git stash`.
- Build and test with `-nodeReuse:false`, then `dotnet build-server shutdown`; leave no dotnet processes.
- Commit messages end with a blank line and `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus

1. Stop in the middle of a goal run: the user expects the best set so far, labelled "Best found (stopped)", not an error or an empty result (Task 4 test).
2. A requirement nobody can meet (Physical Reduction at least 90): the result names it in "No set found that meets: Physical Reduction" and still shows the closest set (Task 4 test).
3. Worker and page disagree: a batch evaluated in a worker must score exactly as the page would, including a goal with no cap (`Cap = +Infinity` through JSON) and the run's stat base (Task 4 worker parity test).
4. Set bonuses and slot-specific stats (ear2 / ring2 `SlotStats`) count toward goals in a Hill Climb run as they do in the Builder (Task 3 tests).
5. WS Damage chosen with no weapon skill or target selected: the panel stops with a clear message instead of running on zeros (Task 5 test).

---

## File Structure

- `Core/Builder/BuilderStatCatalog.cs`, `BuilderStatCatalog.Entries.cs`: engine goal entries (Task 1).
- `Core/Builder/GoalEvaluator.cs`: engine goal entries, validation, `EngineGoals` (Task 1).
- `Core/Builder/GearBuilderService.cs`: rejects engine goals (Task 1).
- `Core/Mechanics/Services/HillClimb/HillClimbScore.cs` (new): comparison of score vectors (Task 2).
- `Core/Mechanics/Services/HillClimb/HillClimbEvaluatorCore.cs`, `IHillClimbEvaluator.cs`, `HillClimbWire.cs`, `HillClimbWorkerHost.cs`, `UI.Shared/Services/Workers/WorkerPoolHillClimbEvaluator.cs`, `Core/Mechanics/Services/OptimizationService.cs`: score vectors (Task 2).
- `Core/Mechanics/Services/HillClimb/GoalRunScorer.cs` (new): a goal run's scoring (Task 3).
- `Core/Mechanics/Models/OptimizationModels.cs`: `Goals`, `StatBase` on the request (Task 3), `Stopped` on the result (Task 4).
- `Core/Mechanics/Services/OptimizationService.cs`, `Core/Mechanics/Interfaces/IOptimizationService.cs`: `OptimizeGoalsAsync` (Task 4).
- `Core/Builder/BuilderModels.cs`, `BuilderResultSummary.cs`, `BuilderResultApply.cs`: `Search`/`Stopped` on the result, labels, auto-apply (Task 4).
- `Core/Builder/BuilderGoalValidation.cs`, `BuilderPresets.cs`, `UI.Shared/Components/Builder/GearBuilderPanel.razor`: the panel (Task 5).

---

### Task 1: WS Damage and Spell Damage in the goal catalog

**Files:**
- Modify: `FFXIGearOptimizer.Core/Builder/BuilderStatCatalog.cs`, `BuilderStatCatalog.Entries.cs`, `GoalEvaluator.cs`, `GearBuilderService.cs`
- Test: `FFXIGearOptimizer.Tests/Builder/BuilderStatCatalogTests.cs`, `FFXIGearOptimizer.Tests/Builder/EngineGoalTests.cs` (new)

**Interfaces:**
- Produces: `BuilderStatDefinition.EngineGoal` (bool, last optional positional parameter, default false); catalog ids `EngineStatNames.WsDamage` ("WS Damage", group `WeaponSkills`) and `EngineStatNames.SpellDamage` ("Spell Damage", group `MagicOffense`), no source keys, Sign 1, no cap; `GoalEvaluator.EngineGoals` (`IReadOnlyList<int>`, goal indexes of engine goals, in goal order).
- An engine goal's entry gets nothing from items, set bonuses or the stat base; its value is whatever the caller writes into `raw[i]` (Task 3 writes the engine's figure).

- [ ] **Step 1: Write the failing tests** in `EngineGoalTests.cs`:

```csharp
[Fact]
public void Catalog_HasWsAndSpellDamage_AsEngineGoals()
{
    var ws = BuilderStatCatalog.Get("WS Damage");
    ws.EngineGoal.Should().BeTrue();
    ws.Category.Should().Be(BuilderStatCatalog.WeaponSkills);
    ws.SourceKeys.Should().BeEmpty();
    BuilderStatCatalog.Get("Spell Damage").Category.Should().Be(BuilderStatCatalog.MagicOffense);
    BuilderStatCatalog.All.Where(s => s.EngineGoal).Select(s => s.Id).Should().BeEquivalentTo("WS Damage", "Spell Damage");
}

[Fact]
public void EngineGoal_TakesNothingFromItemsOrBase_AndReadsItsEntry()
{
    var evaluator = new GoalEvaluator([new StatGoal("WS Damage", StatGoalKind.Maximize), new StatGoal("STR", StatGoalKind.Maximize, Priority: 2)],
        statBase: new Dictionary<string, double> { ["WS Damage"] = 99, ["STR"] = 100 });
    var item = new GearItem { Name = "Hat", Type = "Head", STR = 10 };   // use the GearItem's STR property

    evaluator.EngineGoals.Should().Equal(0);
    evaluator.ItemVector(item)[0].Should().Be(0);
    var raw = evaluator.BaseVector();
    raw[0].Should().Be(0);
    raw[0] = 12_345;
    evaluator.Totals(raw)[0].Raw.Should().Be(12_345);
    evaluator.Objective(raw).Should().Equal(12_345, 100);
}

[Theory]
[InlineData(StatGoalKind.Minimize)]
[InlineData(StatGoalKind.AtMost)]
public void EngineGoal_OnlyMaximizeOrAtLeast(StatGoalKind kind)
{
    var act = () => new GoalEvaluator([new StatGoal("WS Damage", kind, kind == StatGoalKind.AtMost ? 1000 : null)]);
    act.Should().Throw<ArgumentException>().WithMessage("*WS Damage can only be maximized or required with At least*");
}

[Fact]
public void OneEngineGoalPerRun()
{
    var act = () => new GoalEvaluator([new StatGoal("WS Damage", StatGoalKind.Maximize), new StatGoal("Spell Damage", StatGoalKind.Maximize, Priority: 2)]);
    act.Should().Throw<ArgumentException>().WithMessage("*Only one of WS Damage and Spell Damage*");
}

[Fact]
public async Task Builder_RejectsEngineGoals()
{
    // GearBuilderService built as the other GearBuilderService tests build it, request with a WS Damage goal
    var act = () => service.BuildAsync(request);
    await act.Should().ThrowAsync<ArgumentException>().WithMessage("*WS Damage*Hill Climb*");
}
```

- [ ] **Step 2: Run** `dotnet test FFXIGearOptimizer.Tests --filter "FullyQualifiedName~EngineGoalTests" -nodeReuse:false`. Expected: compile errors (no `EngineGoal`, `EngineGoals`).

- [ ] **Step 3: Implement.**
  - `BuilderStatDefinition` gains `bool EngineGoal = false` as its last parameter (keep `[JsonIgnore]` on `Derived` as is).
  - Add the two entries (ids from `EngineStatNames`) at the end of `WeaponSkillEntries()` and `MagicOffenseEntries()`.
  - `GoalEvaluator`: `ItemVector` writes 0 for engine goals; `_goalBase` is 0 for them; validation messages exactly `"{id} can only be maximized or required with At least."` and `"Only one of WS Damage and Spell Damage can be a goal in one run."`; expose `EngineGoals`.
  - `GearBuilderService.BuildAsync` throws `ArgumentException($"{id} is computed by the engine; runs with it use the Hill Climb.")` when any goal is an engine goal.
  - Catalog tests that assume every entry has source keys or is in the gear data: exclude `EngineGoal` entries there, and add both ids to any expected-id lists.

- [ ] **Step 4: Run** the Builder tests: `dotnet test FFXIGearOptimizer.Tests --filter "FullyQualifiedName~Builder" -nodeReuse:false`. Expected: all pass.

- [ ] **Step 5: Commit** `feat(builder): WS Damage and Spell Damage as engine goals in the catalog`.

---

### Task 2: The Hill Climb compares score vectors

A refactor with no behaviour change for today's weighted Hill Climb: every fitness becomes a `double[]` score, compared lexicographically; the weighted fitness is the one-entry score `[fitness]`.

**Files:**
- Create: `FFXIGearOptimizer.Core/Mechanics/Services/HillClimb/HillClimbScore.cs`
- Modify: `HillClimbEvaluatorCore.cs`, `IHillClimbEvaluator.cs`, `HillClimbWire.cs`, `HillClimbWorkerHost.cs`, `FFXIGearOptimizer.UI.Shared/Services/Workers/WorkerPoolHillClimbEvaluator.cs`, `OptimizationService.cs`
- Test: `FFXIGearOptimizer.Tests/Mechanics/HillClimbScoreTests.cs` (new); update `HillClimbWireTests`, `HillClimbBatchTests`, `WorkerPoolHillClimbEvaluatorTests`, `OptimizationServiceTests` for the type change only.

**Interfaces:**
- Produces:
  - `public static class HillClimbScore { public static bool IsBetter(ReadOnlySpan<double> a, ReadOnlySpan<double> b); }`: true when `GoalEvaluator.CompareSpans(a, b) > 0`.
  - `HillClimbEvaluatorCore.Score(HillClimbRunContext ctx, IReadOnlyDictionary<string, GearItem?> set) -> double[]` (weighted runs: `[Fitness(ctx, set)]`; Task 3 adds goal runs). `Fitness` stays as is.
  - `EvaluateCandidateAsync` / `EvaluatePairAsync` return `Task<double[]?>`; the ammo/sub follow-up inside picks the best by `IsBetter`.
  - `IHillClimbEvaluator.EvaluateCandidatesAsync` / `EvaluatePairsAsync` return `Task<IReadOnlyList<double[]?>>`.
  - Wire result: `{ runId, scores: [[number, …] | null] }`; `HillClimbWire.DeserializeResult` returns `(Guid RunId, double[]?[] Scores)`.
  - `OptimizationService` keeps `bestScore` (`double[]`) and replaces every `fitness > best` with `HillClimbScore.IsBetter(score, best)`; `OptimizationResult.FitnessScore` is `bestScore[0]`.

- [ ] **Step 1: Write the failing tests** in `HillClimbScoreTests.cs`:

```csharp
[Fact] public void LowerShortfallWins_BeforeAnyPriority() =>
    HillClimbScore.IsBetter([-0.1, 0], [-0.2, 1_000]).Should().BeTrue();
[Fact] public void EqualShortfall_FirstPriorityDecides() =>
    HillClimbScore.IsBetter([0, 5, 0], [0, 4, 99]).Should().BeTrue();
[Fact] public void Equal_IsNotBetter() =>
    HillClimbScore.IsBetter([0, 5], [0, 5]).Should().BeFalse();
[Fact] public void OneEntry_IsTheOldFitness() =>
    HillClimbScore.IsBetter([10.5], [10.4]).Should().BeTrue();
```

and in `HillClimbWireTests`: a result with `[[1.5, 2], null]` round-trips through `SerializeResult` / `DeserializeResult`.

- [ ] **Step 2: Run** `dotnet test FFXIGearOptimizer.Tests --filter "FullyQualifiedName~HillClimbScoreTests|FullyQualifiedName~HillClimbWireTests" -nodeReuse:false`. Expected: compile errors.

- [ ] **Step 3: Implement** the interfaces above. `searchWorkers.js` passes result JSON through unparsed; confirm and leave it.

- [ ] **Step 4: Run** the whole app suite: `dotnet test FFXIGearOptimizer.Tests -nodeReuse:false`. Expected: all pass, with existing tests changed only where the result type changed (a `double?` read becomes `[0]` of a `double[]?`). Any changed assertion value is a regression: stop and report it.

- [ ] **Step 5: Commit** `refactor(hill-climb): compare score vectors`.

---

### Task 3: A goal run's score

**Files:**
- Create: `FFXIGearOptimizer.Core/Mechanics/Services/HillClimb/GoalRunScorer.cs`
- Modify: `OptimizationModels.cs` (request), `HillClimbEvaluatorCore.cs` (constructor takes an optional `ISetBonusService? setBonuses = null`; DI already registers the service)
- Test: `FFXIGearOptimizer.Tests/Mechanics/GoalRunScorerTests.cs` (new)

**Interfaces:**
- Consumes: Task 1's `EngineGoal` / `EngineGoals`; Task 2's `Score`.
- Produces:
  - `OptimizationRequest` gains, last: `List<StatGoal>? Goals = null, IReadOnlyDictionary<string, double>? StatBase = null`. `Goals != null` makes the run a goal run.
  - In a goal run the request's `Objectives` are exactly the engine goals, in goal order, each `new OptimizationObjective(id, OptimizationTarget.Maximize)`, and `Constraints` is empty. `GoalRunScorer.PrepareRequest(OptimizationRequest) -> OptimizationRequest` does that rewrite (Task 4 calls it before the run starts, so workers get the rewritten request).
  - `internal sealed class GoalRunScorer` made once per run context (keep it beside the run reader in `HillClimbEvaluatorCore`, keyed by the context like `_runs`):
    - built from `ctx.Request.Goals`, the set bonus catalog, `new DerivedContext(ctx.Spell, ctx.Buffs)`, `ctx.Request.StatBase`;
    - `double[] Raw(IReadOnlyDictionary<string, GearItem?> set, IHillClimbRunStats run)`: `BaseVector()`, plus each item's `ItemVector(item, weather, slot)` (weather `GearWeather.ActiveElement(ctx.Buffs)`; item vectors cached per (slot, item) for the run, thread-safe), plus each set's bonus vector for its piece count, then each engine goal's entry set to the run reader's value for its objective (a skipped objective gives 0);
    - `double[] Score(raw)`: `[-Shortfall(raw), ..Objective(raw)]`;
    - `GoalEvaluator Evaluator` (for totals in Task 4).
  - `HillClimbEvaluatorCore.Score` returns the goal score for goal runs.

- [ ] **Step 1: Write the failing tests** in `GoalRunScorerTests.cs`, using the fake run reader in `Tests/Mechanics/TestStatSource.cs` for the engine figure (extend it to return a fixed WS Damage per set if it can't):

```csharp
[Fact] public void PrepareRequest_ObjectivesAreTheEngineGoals_ConstraintsEmpty()
// Goals [Physical Reduction AtLeast 50, WS Damage Maximize P1, STR Maximize P2] →
// Objectives == [("WS Damage", Maximize, 1.0)], Constraints empty, Goals unchanged.

[Fact] public void Score_ShortfallFirst_ThenPriorities()
// Goals [Physical Reduction AtLeast 50, WS Damage Maximize P1, STR Maximize P2], StatBase { STR = 100 }.
// Set A: PDT −50 on body, WS Damage 10 000 (fake), STR +5 → score [0, 10 000, 105].
// Set B: no PDT, WS Damage 20 000 → score [-1, 20 000, 100]. HillClimbScore.IsBetter(A, B) is true.

[Fact] public void Score_CountsSetBonuses()
// Two pieces of a set whose 2-piece bonus is DT −10, PDT −40 on the items: Physical Reduction totals 50 and is met.

[Fact] public void Score_ReadsSlotStats_ByTheSlotTheItemIsIn()
// An earring with SlotStats { ear2: { STR 7 } }: STR +7 in ear2, +0 in ear1.

[Fact] public void Score_IsTheSameOnEveryThread()
// The same set scored in Parallel.For 64 times gives 64 equal vectors.
```

- [ ] **Step 2: Run** `dotnet test FFXIGearOptimizer.Tests --filter "FullyQualifiedName~GoalRunScorerTests" -nodeReuse:false`. Expected: compile errors.

- [ ] **Step 3: Implement** the interfaces above.

- [ ] **Step 4: Run** `dotnet test FFXIGearOptimizer.Tests --filter "FullyQualifiedName~GoalRunScorer|FullyQualifiedName~HillClimb|FullyQualifiedName~Builder" -nodeReuse:false`. Expected: all pass.

- [ ] **Step 5: Commit** `feat(hill-climb): score goal runs with the Builder's goal model`.

---

### Task 4: `OptimizeGoalsAsync`

**Files:**
- Modify: `OptimizationService.cs`, `Core/Mechanics/Interfaces/IOptimizationService.cs`, `OptimizationModels.cs` (result), `Core/Builder/BuilderModels.cs`, `BuilderResultSummary.cs`, `BuilderResultApply.cs`
- Test: `FFXIGearOptimizer.Tests/Mechanics/GoalHillClimbTests.cs` (new), `FFXIGearOptimizer.Tests/Builder/BuilderResultSummaryTests.cs`, `BuilderResultApplyTests.cs`, `FFXIGearOptimizer.Tests/Workers/` worker parity test

**Interfaces:**
- Consumes: Tasks 1–3.
- Produces:
  - `Task<BuilderResult> IOptimizationService.OptimizeGoalsAsync(OptimizationRequest request, IProgress<BuilderProgress>? progress = null, CancellationToken ct = default)`.
    - Throws `ArgumentException` when `request.Goals` is null or has no engine goal (`"Runs without WS Damage or Spell Damage use the Builder."`), or when `GoalEvaluator` rejects the goals.
    - Runs the same search as `OptimizeAsync` (seed, guards, weapon skill filter, workers, swaps) on `GoalRunScorer.PrepareRequest(request)`.
    - Narrowing: an item is kept when the run reader says `AlwaysKeep`, or when no other item in its slot beats it on the goal vector (`CandidatePools.Dominates` on `GoalRunScorer.Evaluator` item vectors), or when today's narrower keeps it on the engine goal's inputs.
    - Stop: a cancelled goal run returns the best set so far with `Stopped = true` instead of throwing.
    - Progress: after each slot and swap pair, `BuilderProgress(evaluations, elapsedMs, totals of the best set, best set meets every requirement)`.
  - `BuilderResult` gains, last: `BuilderSearch Search = BuilderSearch.Exact, bool Stopped = false`; `public enum BuilderSearch { Exact, HillClimb }`.
  - The goal run's result: `BestSet`; `Totals = Evaluator.Totals(raw of best)`; `RequirementsMet = IsFeasible`; `ProvenOptimal = false`; `Warnings` = the run's engine warnings as text, then, when requirements aren't met, `"No set found that meets: " + the unmet goals' display names joined by ", "`; `EquivalentOptions` empty; `Stats(evaluations, 0, candidates before, candidates after, elapsedMs)`; `Search = HillClimb`; `Stopped`.
  - `BuilderResultSummary.Outcome(BuilderResult result, bool stoppedByUser)`: `"Proven best"` when proven; `"Best found (stopped)"` when `stoppedByUser || result.Stopped`; otherwise `"Best found"`.
  - `BuilderResultApply.ShouldAutoApply`: also true for a Hill Climb result that wasn't stopped (still only when it equips an unlocked slot).

- [ ] **Step 1: Write the failing tests.** `GoalHillClimbTests` builds `OptimizationService` the way `OptimizationServiceTests` does, with a small gear list and the fake stat source:

```csharp
[Fact] public async Task MeetsTheRequirement_BeforeRaisingWsDamage()
// Goals [Physical Reduction AtLeast 50, WS Damage Maximize]. A high-damage body with no PDT and a lower-damage body with PDT −50:
// the PDT body is chosen; RequirementsMet; Search == HillClimb; ProvenOptimal false; Outcome == "Best found".

[Fact] public async Task UnmeetableRequirement_SaysSo_AndKeepsTheClosestSet()
// Physical Reduction AtLeast 90 with at most 60 available: RequirementsMet false,
// Warnings contains "No set found that meets: Physical Reduction"; the set with the most reduction is chosen.

[Fact] public async Task Stop_ReturnsTheBestSetSoFar()
// Cooperative run (ForceCooperative, YieldAsync cancels the token on its 3rd call): no exception,
// Stopped true, BestSet not empty, Outcome(result, false) == "Best found (stopped)".

[Fact] public async Task WithoutAnEngineGoal_Throws()
// Goals [STR Maximize] → ArgumentException "*use the Builder*".

[Fact] public async Task OldWeightedRuns_AreUnchanged()
// OptimizeAsync on a weighted request still returns the same set and FitnessScore as before this task (pin current values).

[Fact] public async Task ReportsProgress()
// Progress gets at least one report with BestTotals for every goal.
```

Worker parity (in the worker tests' style, `HillClimbWorkerHost` with the real core): a goal-run start message whose goals include `Cap = double.PositiveInfinity` and a `StatBase`, then a candidates batch; the worker's scores equal `core.EvaluateCandidateAsync` on the page for every item.

`BuilderResultSummaryTests`: the three labels; `BuilderResultApplyTests`: a finished Hill Climb result auto-applies, a stopped one doesn't.

- [ ] **Step 2: Run** `dotnet test FFXIGearOptimizer.Tests --filter "FullyQualifiedName~GoalHillClimb|FullyQualifiedName~BuilderResult|FullyQualifiedName~Worker" -nodeReuse:false`. Expected: compile errors or failures.

- [ ] **Step 3: Implement** the interfaces above. Keep the old `OptimizeAsync` path's behaviour exactly (cancellation still throws there).

- [ ] **Step 4: Run** the whole app suite: `dotnet test FFXIGearOptimizer.Tests -nodeReuse:false`. Expected: all pass.

- [ ] **Step 5: Commit** `feat(hill-climb): goal runs return a Builder result`.

---

### Task 5: The Builder panel runs WS and Spell Damage goals

**Files:**
- Modify: `FFXIGearOptimizer.Core/Builder/BuilderGoalValidation.cs`, `BuilderPresets.cs`, `FFXIGearOptimizer.UI.Shared/Components/Builder/GearBuilderPanel.razor`
- Test: `FFXIGearOptimizer.Tests/Builder/BuilderGoalValidationTests.cs`, `BuilderPresetsTests.cs`

**Interfaces:**
- Consumes: Task 4's `OptimizeGoalsAsync`, `Outcome`, `ShouldAutoApply`.
- Produces:
  - `BuilderGoalValidation.Check(IEnumerable<string> activeStatIds, bool hasSpell, bool hasWeaponSkill = true, bool hasTarget = true)`. New messages, exactly:
    - `"WS Damage needs a weapon skill and a target selected in the Command Center."`
    - `"Spell Damage needs a spell and a target selected in the Command Center."`
    - `"Only one of WS Damage and Spell Damage can be a goal in one run."`
  - Presets `"WS Damage"`: `[WS Damage Maximize P1]`; `"Nuke"`: `[Spell Damage Maximize P1]`.
  - Panel:
    - WS Damage and Spell Damage rows are disabled with the hints `"Select a weapon skill and a target in the Command Center"` / `"Select a spell and a target in the Command Center"` when their inputs are missing, and allow only Maximize and At least.
    - With an engine goal, Build sends an `OptimizationRequest` (built as `OptimizationCommandRow.razor` builds it: equipped gear as `CurrentGear`, locked and ignored slots as `LockedSlots`, weapon skill, TP, target, spell, Magic Burst, availability, `BuildInputs.From(PlayerState)`) with `Goals` and `StatBase` to `OptimizationService.OptimizeGoalsAsync`; otherwise it calls the Builder as today.
    - The result chip uses `Outcome`. It is "ok" for "Proven best" and "Best found", "warn" for "Best found (stopped)".
    - The not-applied note says `"This set was not applied: the search was stopped."` when stopped.

- [ ] **Step 1: Write the failing tests:**

```csharp
[Fact] public void WsDamage_NeedsWeaponSkillAndTarget() =>
    BuilderGoalValidation.Check(["WS Damage"], hasSpell: true, hasWeaponSkill: false, hasTarget: true)
        .Should().Be("WS Damage needs a weapon skill and a target selected in the Command Center.");
[Fact] public void SpellDamage_NeedsTarget() =>
    BuilderGoalValidation.Check(["Spell Damage"], hasSpell: true, hasWeaponSkill: true, hasTarget: false)
        .Should().Be("Spell Damage needs a spell and a target selected in the Command Center.");
[Fact] public void TwoEngineGoals_AreRejected() =>
    BuilderGoalValidation.Check(["WS Damage", "Spell Damage"], true, true, true)
        .Should().Be("Only one of WS Damage and Spell Damage can be a goal in one run.");
[Fact] public void Presets_WsDamageAndNuke() { /* the two presets above, by Shape as in BuilderPresetsTests */ }
```

- [ ] **Step 2: Run** `dotnet test FFXIGearOptimizer.Tests --filter "FullyQualifiedName~BuilderGoalValidation|FullyQualifiedName~BuilderPresets" -nodeReuse:false`. Expected: failures.

- [ ] **Step 3: Implement** the interfaces above.

- [ ] **Step 4: Run** the whole app suite, then check the panel in the preview (`preview_start` name "site"): WAR with Savage Blade and a target, preset "WS Damage", Build. Expect the progress line while running, a "Best found" chip, the WS Damage value in the goal list, and the set applied. Then Stop mid-run on a second run: "Best found (stopped)". Take before/after screenshots into the task's report folder. Stop the preview afterwards.

- [ ] **Step 5: Commit** `feat(builder): WS Damage and Spell Damage goals run on the Hill Climb`.

---

### Task 6: Full suites

- [ ] **Step 1: Run** `dotnet test FFXIGearOptimizer.Tests -nodeReuse:false` and `dotnet test FFXIGearOptimizer.Engine.Tests -nodeReuse:false`. Expected: all pass, and `git diff main --stat -- FFXIGearOptimizer.Engine FFXIGearOptimizer.Engine.Tests` is empty.
- [ ] **Step 2: Run** `dotnet build-server shutdown`; confirm no dotnet processes are left.
