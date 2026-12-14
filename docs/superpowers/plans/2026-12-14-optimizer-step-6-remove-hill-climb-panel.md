# Step 6: Remove the Old Hill Climb Panel and Weights — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Delete the old weighted Hill Climb (its panel, `OptimizeAsync`, weights, constraints and fitness) so the goal model is the only way the Hill Climb is driven, keeping the search core and the Web Worker pool.

**Architecture:** The Hill Climb search core (`OptimizationService.SearchAsync`, `HillClimb/*`, the worker wire and pool) already serves the goal path through `OptimizeGoalsAsync`, `GoalRunScorer` and `HillClimbEvaluatorCore.Score`. The weighted path is a second entry (`OptimizeAsync` → `Fitness`) plus an orphan panel. First move every test that drives the search through `OptimizeAsync` onto `OptimizeGoalsAsync` (so the search core keeps its coverage), then delete the weighted code, then the UI leftovers, then the parked step 5 fixes.

**Tech Stack:** .NET 10, C# 13, Blazor (UI.Shared), xUnit v3, AwesomeAssertions, Moq.

**Spec:** `docs/superpowers/specs/2026-12-09-unified-optimizer-design.md` — "Revision after the spike" wins: *"Removal (step 6) removes the old Hill Climb panel (`OptimizationCommandRow.razor`) and its weighted goal model. The Hill Climb search core and its workers stay, driven by the new goal model."*

## Global Constraints

- Never edit `FFXIGearOptimizer.Engine/` or `FFXIGearOptimizer.Engine.Tests/`.
- App code reaches the engine only through `FFXIGearOptimizer.Core/Engine/`.
- Strip comments (XML doc and inline) in every class touched, except formula comments.
- Commits end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- Build with `-nodeReuse:false`, then `dotnet build-server shutdown`; leave no dotnet processes.
- Result labels stay "Proven best" / "Best found" / "Best found (stopped)"; the Hill Climb has no time limit.
- Kept as is: `HillClimbRunContext`, `HillClimbWire` (score-vector wire), `HillClimbWorkerHost`, `WorkerPoolHillClimbEvaluator`, `UI.Wasm.Worker`, `searchWorker(s).js`, `IHillClimbWorkerWarmup`.

## Decisions (rulings; the user can overturn)

1. **Stat-only goal runs stay out of the UI but are allowed for tests.** `OptimizeGoalsAsync` throws `NoEngineGoal` without an engine goal; that stays. A new test seam `internal bool AllowStatOnlyGoals { get; set; }` on `OptimizationService` (same style as `ForceCooperative`) skips that check, so the search-core tests can keep using cheap stat goals (DT, STR, …) instead of the engine. `GoalRunScorer` already handles zero engine goals.
2. **`OptimizationRequest.Objectives` stays** as the internal engine-goal carrier that `GoalRunScorer.PrepareRequest` fills; `Constraints` goes. `OptimizationObjective` loses `Weight`.
3. **The API's `POST /api/optimization/run` is deleted** (`OptimizationEndpoint.cs` and its `Program.cs` mapping). No client calls it; all calculation runs in the browser.
4. **`OptimizationRequestFactory` moves** to `UI.Shared/Services/OptimizationRequestFactory.cs` (namespace `FFXIGearOptimizer.UI.Shared.Services`) without its `objectives`/`constraints` parameters; the `Components/HillClimbing` folder is deleted.
5. **Weighted-only tests are deleted, not ported:** anything that pins weights, constraint penalties, `=` constraints, negative weights or the old panel presets (listed in Task 2).

## Review Focus

- A goal run on the cooperative (browser) path and the parallel path must still pick the same set: the ported `ForceCooperative` parity tests must compare `BestSet` item names, not just "a result came back".
- Worker results must still equal local results after the port: `PoolEvaluator_EndToEnd_MatchesCooperative` and the wire `*_MatchCore` tests compare score vectors / best sets exactly.
- Narrowing must never drop a better item once weight checks are gone: `CandidateNarrower` with only `Maximize`/`Minimize` objectives still returns the same inputs as before for the data tests.
- Exclusions, locked slots, seed sanitizing, JSE/cohort-cloak rules and weapon-skill filtering must keep their tests (ported, not deleted).
- The Stats panel must still show the pick rows (WS Damage, Spell Damage, Cast Time, Recast) after the `EnabledOptimizationStats` loop goes.

---

### Task 1: Port the search-core tests to the goal path

Weighted code still exists in this task; only tests and one test seam change. Every test listed below stops calling `OptimizeAsync` / `Fitness` / `CalculateFitnessAsync` and runs through `OptimizeGoalsAsync` (or `HillClimbEvaluatorCore.Score`) with `Goals`.

**Files:**
- Modify: `FFXIGearOptimizer.Core/Mechanics/Services/OptimizationService.cs` (add the seam only)
- Modify tests: `Tests/OptimizationServiceTests.cs` (both classes), `Tests/Mechanics/HillClimbBatchTests.cs`, `HillClimbRunCacheTests.cs`, `HillClimbWireTests.cs`, `OptimizationServicePerformanceTests.cs`, `NarrowingDataTests.cs`, `SpellDamageGoalDataTests.cs`, `SpellDamageGoalTests.cs`, `CandidateNarrowerTests.cs`, `GoalRunScorerTests.cs`, `Tests/Gear/GearSlotStatsTests.cs`, `RewardGroupExclusivityTests.cs`, `Tests/Missions/GearAvailabilityDataTests.cs`, `Tests/EngineAdapter/EngineHillClimbStatsTests.cs`, `Tests/Workers/WorkerPoolHillClimbEvaluatorTests.cs`

**Interfaces:**
- Produces: `OptimizationService.AllowStatOnlyGoals` (internal, settable); shared fixture `OptimizationExclusionTests.NarrowingRequest(List<StatGoal> goals, …)` returning an `OptimizationRequest` with `Objectives = []`, `Constraints = []`, `Goals = goals`.

- [ ] **Step 1:** Add `internal bool AllowStatOnlyGoals { get; set; }`; in `OptimizeGoalsCoreAsync` throw `NoEngineGoal` for zero engine goals only when it is false (`request.Goals == null` still throws). Add test `GoalHillClimbTests.StatOnlyGoals_RunWhenTheSeamAllowsThem`: DT `Minimize` goal (or the DT catalog id the fixtures use), `AllowStatOnlyGoals = true`, asserts a `BuilderResult` with `Search == BuilderSearch.HillClimb` and the defending ring equipped (reuse `VrRingGear`).
- [ ] **Step 2:** Port the fixtures (`NarrowingRequest`, `NarrowingCases`, `CooperativeFixtureRequest`, `HillClimbBatchTests.CaseFixture`/`Cases`, `HillClimbRunCacheTests.WsContext`) from objectives/constraints to `Goals`. Mapping: `Maximize`/`Minimize` objective → `StatGoal(id, Maximize|Minimize)`; `>=` constraint → `StatGoal(id, AtLeast, value)`; several weighted objectives → separate goals with priorities 1, 2, … in descending weight order. Use `BuilderStatCatalog` ids (check `BuilderStatCatalog.Get(id)` exists; the hill-climb names may differ).
- [ ] **Step 3:** Port each `OptimizeAsync` test to `OptimizeGoalsAsync` with `AllowStatOnlyGoals = true` (WS/Spell tests use real engine goals and need no seam). Assertions on `FitnessScore` become assertions on `BestSet` item names and/or `Totals`; parity tests (cooperative vs parallel, remote vs local, narrowed vs unnarrowed, worker vs core) compare `BestSet` names and `Totals.Select(t => t.Raw)` for equality. Direct `Core().Fitness(ctx, set)` calls become `Core().Score(ctx, set)` with a `Goals` context.
- [ ] **Step 4:** Repoint the reflection tests: `IsSwapPairValid_*` and `IsHeadgearBlocked_*` call `HillClimbEvaluatorCore.IsSwapPairValid` directly; delete the four `TryTwoSlotSwapAsync_*` tests (production uses `TryTwoSlotSwapPacedAsync`, covered by `OptimizeAsync_EscapesLocalOptimum_ViaTwoSlotRingSwap` once ported).
- [ ] **Step 5:** Leave the weighted-only tests listed in Task 2 untouched (Task 2 deletes them with their code).
- [ ] **Step 6:** Run `dotnet test FFXIGearOptimizer.Tests -nodeReuse:false`. Expected: all pass; the test count equals the old count minus the 4 deleted `TryTwoSlotSwapAsync_*` plus 1. Then `grep -rn "OptimizeAsync\|\.Fitness(\|FitnessScore\|CalculateFitnessAsync" FFXIGearOptimizer.Tests` lists only the Task 2 tests.
- [ ] **Step 7:** Commit `test(optimizer): drive the hill-climb tests through the goal model`.

### Task 2: Delete the weighted model from Core and the API

**Files:**
- Modify: `Core/Mechanics/Interfaces/IOptimizationService.cs`, `Core/Mechanics/Services/OptimizationService.cs`, `Core/Mechanics/Models/OptimizationModels.cs`, `Core/Mechanics/Services/HillClimb/HillClimbEvaluatorCore.cs`, `HillClimbScore.cs`, `GoalRunScorer.cs`, `IHillClimbStatSource.cs`, `Core/Mechanics/Services/CandidateNarrower.cs`, `Core/Engine/EngineHillClimbStats.cs`, `Core/Engine/EngineStatNames.cs` (comments only)
- Delete: `FFXIGearOptimizer.API/Endpoints/OptimizationEndpoint.cs`; its mapping in `FFXIGearOptimizer.API/Program.cs`
- Modify: `UI.Shared/Components/HillClimbing/OptimizationRequestFactory.cs` only as far as needed to compile (Task 3 moves it); `OptimizationCommandRow.razor` is deleted here because it no longer compiles.
- Tests: delete the weighted-only tests below.

**Interfaces:**
- Consumes: Task 1's ported tests.
- Produces: `IOptimizationService` with one member, `OptimizeGoalsAsync`. `OptimizationObjective(string Stat, OptimizationTarget Target)`. `OptimizationRequest` without `Constraints` (first parameter stays `Objectives`). `HillClimbEvaluatorCore.Score` always scores through `GoalScorer`; a context whose `Request.Goals` is null throws `ArgumentException`.

- [ ] **Step 1:** Delete the weighted-only tests: `GoalHillClimbTests.OldWeightedRuns_AreUnchanged`; `OptimizationServiceTests.CalculateFitness_RespectsConstraints_ByApplyingPenalty`, `CalculateFitness_ReturnsPositiveValue_WhenObjectivesMet`; `OptimizationExclusionTests.Optimize_DtFloor_SatisfiedByReduction`, `Fitness_UnmetFloor_PenaltyShrinksAsShortfallShrinks`, `Optimize_UnreachableConstraint_MatchesUnnarrowed`, `Optimize_PdtFloorCountsPdtAndDt`, `Optimize_TankyDtFloorReachable`, `Optimize_FloorReachedWhenHpWinsEachSlot`, `Optimize_NegativeWeight_MatchesUnnarrowed`; `OptimizationServicePerformanceTests.Presets_RealData_NarrowedFitnessAtLeastUnnarrowed_AndReportsCost`; `CandidateNarrowerTests` cases for `=` constraints, negative/zero weights and constraint inputs; `HillClimbWireTests` constraint/weight round-trips (keep each test, dropping only the constraint and weight values).
- [ ] **Step 2:** Remove from `OptimizationService`: `OptimizeAsync`, `OptimizeCoreAsync`, `CalculateFitnessAsync`, `TryTwoSlotSwapAsync`, the `IsSwapPairValid` wrapper, and `BestScore` use on the weighted branch of `SearchAsync` (`HillClimbSearch.GoalRun` goes if every run is a goal run). Remove `OptimizeAsync` from `IOptimizationService`.
- [ ] **Step 3:** Remove `OptimizationResult`, `ConstraintOperator`, `OptimizationConstraint`, `OptimizationRequest.Constraints`, `OptimizationObjective.Weight`. Remove `Fitness`, `FitnessAsync`, `ConstraintPenaltyBase`, `ConstraintPenaltyPerUnit` and the `Goals == null` branch from `HillClimbEvaluatorCore`. In `CandidateNarrower.InputsFor` drop the `=`-constraint bail, the weight checks and the constraint loop. In `EngineHillClimbStats` read goals from `Objectives` only. `GoalRunScorer.PrepareRequest` no longer sets `Constraints`.
- [ ] **Step 4:** Delete the API endpoint file and its `Program.cs` line; delete `OptimizationCommandRow.razor`; drop the `objectives`/`constraints` parameters of `OptimizationRequestFactory.Create` and update `GearBuilderPanel.razor`'s call.
- [ ] **Step 5:** Strip comments in every class touched; fix the stale "weighted"/"fitness"/`MapStatName` comments listed in `EngineStatNames.cs:66-67, 89`, `IHillClimbStatSource.cs`, `HillClimbScore.cs` by deleting them.
- [ ] **Step 6:** `dotnet build FFXIGearOptimizer.slnx -nodeReuse:false` (or the solution file present) → 0 errors; `dotnet test FFXIGearOptimizer.Tests -nodeReuse:false` → all pass. `grep -rn "OptimizationConstraint\|ConstraintOperator\|OptimizeAsync\|FitnessScore\|\.Weight\b" --include=*.cs --include=*.razor` over app projects (not `Engine/`, `bin/`, `obj/`) → no hits for the weighted model.
- [ ] **Step 7:** Commit `refactor(optimizer): remove the weighted hill climb and its endpoint`.

### Task 3: UI leftovers

**Files:**
- Move: `UI.Shared/Components/HillClimbing/OptimizationRequestFactory.cs` → `UI.Shared/Services/OptimizationRequestFactory.cs` (namespace `FFXIGearOptimizer.UI.Shared.Services`); delete the `Components/HillClimbing` folder; drop the `@using …Components.HillClimbing` in `GearBuilderPanel.razor`.
- Modify: `Core/Player/OptimizerState.cs` (delete `EnabledOptimizationStats`, `ToggleOptimizationStat`), `UI.Shared/Components/CommandCenter/StatsPanel.razor` (delete the enabled-stats loop and `IsShownStat` if unused; the `PickRows` rows always show), `UI.Shared/Services/DamageEstimates.cs` (delete `GoalApplies`), `Tests/UI/DamageEstimatesTests.cs` (delete `GoalApplies_NeedsItsWeaponSkillOrSpell`).

**Interfaces:**
- Consumes: Task 2's `OptimizationRequestFactory.Create(player, optimizer, character, lockedSlots, excludedItemNames, goals, statBase)`.

- [ ] **Step 1:** Make the move and deletions above; strip comments in the touched classes.
- [ ] **Step 2:** Check nothing is left: `grep -rn "EnabledOptimizationStats\|ToggleOptimizationStat\|GoalApplies\|Components.HillClimbing" --include=*.cs --include=*.razor` over app projects → no hits.
- [ ] **Step 3:** Build UI.Wasm and Desktop (`-f net10.0-windows10.0.19041.0`) with `-nodeReuse:false` → 0 errors; app tests pass.
- [ ] **Step 4:** Commit `refactor(command-center): drop the old panel's state and stats rows`.

### Task 4: Parked step 5 fixes in `RunPicks.razor`

**Files:**
- Modify: `UI.Shared/Components/CommandCenter/RunPicks.razor`

- [ ] **Step 1:** Subscribe to the `PlayerState` events only after the spell list has loaded (same place `StateChanged` is subscribed), so a saved spell is never cleared during the first load.
- [ ] **Step 2:** Set `_wsListStale = false` only after the weapon-skill list is computed successfully.
- [ ] **Step 3:** Close the lost-refresh window: in the refresh loop's `finally`, if `_dirty` is set after `_refreshing` is cleared, start another refresh.
- [ ] **Step 4:** Build UI.Shared; app tests pass. Commit `fix(command-center): run picks keep the saved spell and never drop a refresh`.

### Task 5: Verify

- [ ] **Step 1:** Full suites: `dotnet test FFXIGearOptimizer.Tests` and `dotnet test FFXIGearOptimizer.Engine.Tests` (engine count unchanged at 827).
- [ ] **Step 2:** Browser check on the `site` preview: Optimize tab with WAR, Naegling, Apex Bat, Savage Blade → WS Damage run ends "Best found" with the best-set chips during the run; a Tanky (stat-only) run ends "Proven best"; Stats panel shows the WS Damage row; no console errors besides hot-reload 404s. Before/after screenshots.
