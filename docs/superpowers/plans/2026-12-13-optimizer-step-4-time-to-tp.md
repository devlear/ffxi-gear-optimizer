# Optimizer Step 4: Time to TP Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** "Time to TP" becomes the third engine goal: the seconds of melee auto-attack it takes to go from 0 TP to the Command Center's TP against the selected target. Users can minimize it or require it at most N seconds. Runs with it use the Hill Climb, like WS Damage and Spell Damage.

**Architecture:**
- The engine already computes this, so nothing in `FFXIGearOptimizer.Engine/` changes. `MeleeRoundCalculator.Compute(..., MeleeOptions { TargetTP, StartTP = 0 })` returns `MeleeRoundResult.SecondsToTarget` against any `EnemyStats`.
- The adapter in `Core/Engine/` gets a new `EngineStatSource.TimeToTp`. The Hill Climb run reader (`EngineHillClimbStats.Run`) reads it per set, using the same item-effect totals the stat sheet used.
- Engine goals get a direction, so Time to TP is lower-is-better (`Minimize` / `AtMost`). WS Damage and Spell Damage stay `Maximize` / `AtLeast`.
- Everything after that works unchanged from step 3: `GoalRunScorer`, `OptimizeGoalsAsync`, workers, the result chips and auto-apply.

**Tech Stack:** .NET 10, C# 13, Blazor (MudBlazor), xUnit v3, AwesomeAssertions, Moq.

**Spec:** `docs/superpowers/specs/2026-12-09-unified-optimizer-design.md`. Read "Revision after the spike" first, delivery item 4. Then read "Engine goals" for the Time to TP definition: "seconds to reach the target TP from 0, in melee, against the selected target. Minimized." The revision says the `PlayerStats` erratum is not needed.

## Global Constraints

- Never edit `FFXIGearOptimizer.Engine/` or `FFXIGearOptimizer.Engine.Tests/`. App code reaches the engine only through `FFXIGearOptimizer.Core/Engine/`. Anything the engine can't compute becomes an `EngineWarning`, never a silent 0.
- The goal's id and display name is exactly `Time to TP` (`EngineStatNames.TimeToTp`).
- It is lower-is-better. The only kinds allowed are `Minimize` and `AtMost`. It has no cap.
- At most one engine goal per run (WS Damage, Spell Damage, Time to TP).
  - The message becomes exactly: `Only one of WS Damage, Spell Damage and Time to TP can be a goal in one run.`
  - It is `BuilderGoalValidation.TwoEngineGoals`, and `GoalEvaluator` throws the same text.
- Inputs:
  - **Target TP:** the Command Center's TP (`OptimizerState.SelectedTpLevel`, carried as `HillClimbRunContext.Tp`), valid 1000–3000.
  - **Start TP:** 0.
  - **Target:** the selected enemy, built exactly as for WS Damage, with debuffs and buffs.
  - **No target:** Time to TP can't run. The validation message is exactly: `Time to TP needs a target selected in the Command Center.`
- A set with no time (no TP gained, no melee weapon, an engine error) scores `EngineHillClimbStats.NoTimeToTp` = `86400` seconds (one day; finite, so the shortfall arithmetic stays finite). It also gets an Explain warning: `"Time to TP" has no time for this set: <reason>`. It is never 0.
- Strip code comments in every class touched, except formula comments. XML doc comments follow the codebase convention.
- Build and test with `-nodeReuse:false`, then run `dotnet build-server shutdown`. Leave no dotnet processes.
- Commits end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Rulings made in this plan (the spec leaves them open)

- **Target TP is the Command Center's TP:** the same number WS Damage uses, default 1000. A separate field would duplicate it, and step 5's single panel shows one TP. If wrong, a user who wants the time to 1000 while their WS TP is 2000 has to change the TP for that run.
- **Narrowing treats Dual Wield, Martial Arts and Delay as two-way:** an item is compared on them only when they are equal. In the engine (`MeleeRoundCalculator` lines 92–117), DW and Martial Arts shorten the round but also lower `tpDelay` and so TP per hit, so neither direction is safe to drop on. Every other numeric key is "higher is better" (the `AllStats` rule). This costs some narrowing (more candidates kept), never a wrong drop.
- **Preset "TP"** = Time to TP, Minimize, priority 1, matching the spec's preset list.

## Review Focus

1. **Main hand empty or not a melee weapon:** the run must not crash. Every set scores `NoTimeToTp`, the result shows the Explain warning, and an empty main can't make the goal look met.
2. **Off-hand weapon on a DW job with Ignore Main/Sub off:** the main→sub follow-up must score real dual-wield sets. Time to TP for Main + Sub must equal the public `ComputeTimeToTp` for the same set.
3. **Time to TP AtMost N as a requirement** with Physical Reduction maximized: shortfall first, so a set that misses the time requirement never beats one that meets it.
4. **TP outside 1000–3000** (a saved value): the goal is skipped with a warning, the same as WS Damage's TP check, not computed against a wrong target.
5. **Two engine goals** (Time to TP plus WS Damage): both the panel validation and `GoalEvaluator` reject it with the exact new message.

---

### Task 1: Time to TP in the engine adapter

**Files:**
- Modify: `FFXIGearOptimizer.Core/Engine/EngineStatNames.cs` (new `EngineStatSource.TimeToTp`, const `TimeToTp = "Time to TP"`, table entry)
- Modify: `FFXIGearOptimizer.Core/Engine/EngineCalculator.cs` (public `ComputeTimeToTp`, internal core)
- Modify: `FFXIGearOptimizer.Core/Mechanics/Models/CalculationModels.cs` (new result record)
- Modify: `FFXIGearOptimizer.Core/Engine/EngineHillClimbStats.cs` (`GoalKind.TimeToTp`, `NoTimeToTp`, Read, Explain)
- Modify: `FFXIGearOptimizer.Core/Mechanics/Services/HillClimbStatInputs.cs` (narrowing inputs)
- Test: `FFXIGearOptimizer.Tests/EngineAdapter/TimeToTpTests.cs` (new), `FFXIGearOptimizer.Tests/Mechanics/HillClimbStatInputsTests.cs`

**Interfaces:**
- Produces:
  - `public sealed record TimeToTpResult(double Seconds) { CalculationStatus Status = Ok; string? Reason; IReadOnlyList<EngineWarning> Warnings = []; }` in `CalculationModels.cs`.
  - `public TimeToTpResult ComputeTimeToTp(EnginePlayerSetup setup, EngineEnemy enemy, int targetTp, IEnumerable<KeyValuePair<string, GearItem?>> gear)`. Use the enemy type that `ComputeWs` takes.
  - `internal` core used by the run reader. It takes the already computed `PlayerStats` and item-effect totals, like `SpellCore` does.
  - `EngineStatNames.TimeToTp`; `EngineStatSource.TimeToTp`; `EngineHillClimbStats.NoTimeToTp = 86400`.
  - `HillClimbStatInputs.InputsFor(TimeToTp goal)` returns `GoalInputs.AllStats`, with two-way keys (below).

- [ ] **Step 1: Write the failing tests** in `TimeToTpTests.cs`. Build the setup, enemy and real gear the same way `EngineHillClimbStatsTests` does for WS Damage. For example: WAR, Naegling, Apex Bat, TP 1000.
  - `ComputeTimeToTp_MatchesTheMeleeRoundsSecondsToTarget`: the result equals `MeleeRoundCalculator.Compute(stats, enemy, loadout, effects, itemEffects, new MeleeOptions { TargetTP = 1000 }).SecondsToTarget` for the same inputs. Status is Ok and Seconds is > 0.
  - `ComputeTimeToTp_IsShorterWithMoreStoreTp`: the same set plus a Store TP item gives strictly fewer seconds.
  - `ComputeTimeToTp_ToAHigherTp_TakesLonger`: target 2000 > target 1000.
  - `RunReader_TimeToTp_EqualsComputeTimeToTp`: through `EngineHillClimbStats.ForRun` with an objective `Time to TP`, `Read` gives the same seconds as `ComputeTimeToTp`, within 1e-9. Do this for a two-handed set, and for a dual-wield set (NIN main + sub).
  - `RunReader_TimeToTp_WithNoEnemy_IsSkippedWithAWarning`: `IsSkipped(0)` is true, and a warning names `Goal "Time to TP"` with `No enemy is selected.`.
  - `RunReader_TimeToTp_WithTpOutsideRange_IsSkipped`: Tp 500 gives skipped, with a warning containing `outside 1000–3000`.
  - `RunReader_TimeToTp_WithEmptyMain_ScoresNoTimeToTp`: `Read` gives `86400`, and `Explain` contains `"Time to TP" has no time for this set:`.
- [ ] **Step 2: Run them and confirm they fail.** Run `dotnet test FFXIGearOptimizer.Tests -nodeReuse:false --filter "FullyQualifiedName~TimeToTpTests"`. Expected: they fail to compile (missing members).
- [ ] **Step 3: Implement.**
  - `ComputeTimeToTp` mirrors `ComputeTp` but uses the selected enemy's stats and `MeleeOptions { TargetTP = targetTp }`.
  - A `double.PositiveInfinity` result, or an `ArgumentException`, becomes Status `InvalidInput` (or `NoDamage` for infinity) with a reason. Its Seconds is then irrelevant.
  - In the run reader:
    - The enemy is built when `wantsWs || wantsSpell || wantsTp`.
    - The TP range check is shared with WS Damage.
    - `_needStats` includes `GoalKind.TimeToTp`.
    - `Read` uses the core with the `stats` and `totals` already computed. Any non-Ok result or infinity becomes `NoTimeToTp`.
    - `Explain` adds the warning from the Global Constraints.
  - **Check one thing first:** that the item-effect totals `StatsCore` returns are the ones a melee round (no WS) wants. That is what `ComputeTp` passes as `player.ItemEffects`. If they differ, resolve them for the round, and say so in the report.
- [ ] **Step 4: Narrowing inputs.**
  - Time to TP returns `GoalInputs.AllStats`. In the narrower, the keys `Dual Wield`, `Martial Arts` and `Delay` are compared both ways (must be equal) for this goal only. Add whatever small API `HillClimbStatInputs` and `CandidateNarrower` need: for example, an out list of two-way keys next to `AllStats`.
  - Test `TimeToTp_ComparesDualWieldMartialArtsAndDelayBothWays` in `HillClimbStatInputsTests`: an item with more DW and otherwise equal stats does **not** dominate one with less DW, and vice versa. Two items that differ only in Store TP: the higher one dominates.
- [ ] **Step 5: Run the task's tests, then the full `FFXIGearOptimizer.Tests` suite.** Expected: all pass.
- [ ] **Step 6: Commit** with `feat(engine-adapter): Time to TP from the melee round against the selected target`.

### Task 2: Time to TP as a lower-is-better engine goal, preset and panel

**Files:**
- Modify: `FFXIGearOptimizer.Core/Builder/BuilderStatCatalog.cs` and `BuilderStatCatalog.Entries.cs` (engine-goal direction; `Time to TP` entry in the melee category)
- Modify: `FFXIGearOptimizer.Core/Builder/GoalEvaluator.cs` (direction check per engine goal; one-engine-goal message)
- Modify: `FFXIGearOptimizer.Core/Builder/BuilderGoalValidation.cs` (Time to TP needs a target; new `TwoEngineGoals` text; three-way exclusivity)
- Modify: `FFXIGearOptimizer.Core/Builder/BuilderPresets.cs` (preset `TP`)
- Modify: `FFXIGearOptimizer.Core/Mechanics/Services/OptimizationService.cs` (`NoEngineGoal` text: `Runs without WS Damage, Spell Damage or Time to TP use the Builder.`)
- Modify: `FFXIGearOptimizer.UI.Shared/Components/Builder/GearBuilderPanel.razor` (`Allows`, `IsDisabled`, the hint and the value format for Time to TP; pass `hasTarget` for it)
- Test: `FFXIGearOptimizer.Tests/Builder/EngineGoalTests.cs`, `BuilderGoalValidationTests.cs`, `BuilderPresetsTests.cs`, `FFXIGearOptimizer.Tests/Mechanics/GoalHillClimbTests.cs`

**Interfaces:**
- Consumes: Task 1's `EngineStatNames.TimeToTp`, `EngineStatSource.TimeToTp`, `EngineHillClimbStats.NoTimeToTp`.
- Produces:
  - `BuilderStatDefinition` gets a way to say an engine goal is lower-is-better. For example, `EngineGoalLowerIsBetter`, or `EngineGoalEntry(id, category, lowerIsBetter: true)`. Pick one and use it everywhere.
  - `BuilderGoalValidation.Check(...)` keeps its signature. Time to TP uses its existing `hasTarget`.

- [ ] **Step 1: Write the failing tests.**
  - `EngineGoalTests`:
    - `TimeToTp_IsAnEngineGoal_InTheCatalog`, lower is better.
    - `GoalEvaluator_TimeToTp_AllowsMinimizeAndAtMost` (no throw).
    - `GoalEvaluator_TimeToTp_RejectsMaximizeAndAtLeast`: throws `Time to TP can only be minimized or capped with At most.`
    - `GoalEvaluator_TwoEngineGoals_Throw`: Time to TP plus WS Damage throws the exact new message.
    - `WsDamage_StillRejectsMinimize`: no regression.
    - `TimeToTp_Minimize_ScoresFewerSecondsHigher`: `CompareSpans` of a 5 s vector against a 6 s vector is > 0.
    - `TimeToTp_AtMost6_ShortfallIsZeroAt6_AndPositiveAt7`.
  - `BuilderGoalValidationTests`:
    - `TimeToTp_WithoutATarget_IsRejected`, with the exact message.
    - `TimeToTp_WithATarget_NeedsNoWeaponSkillOrSpell` (returns null when hasWeaponSkill and hasSpell are false).
    - `TwoEngineGoals_TimeToTpAndSpellDamage_IsRejected`, with the exact new message.
  - `BuilderPresetsTests`: `TpPreset_MinimizesTimeToTpAtPriority1`.
  - `GoalHillClimbTests`, using the stand-in stat source the existing goal-run tests use:
    - `TimeToTp_Minimize_PicksTheFasterItem`: of two heads, the one with fewer seconds is chosen, and the result is `Search == HillClimb`.
    - `TimeToTp_AtMostRequirement_ComesBeforeThePriorityGoal`: Time to TP AtMost 6, then Physical Reduction Maximize. The set that meets 6 s wins over a tankier set at 7 s.
    - `TimeToTp_NoTimeSet_NeverMeetsAnAtMostRequirement`: a stand-in returning `NoTimeToTp` reports the requirement as unmet.
- [ ] **Step 2: Run them and confirm they fail.** Run `dotnet test FFXIGearOptimizer.Tests -nodeReuse:false --filter "FullyQualifiedName~EngineGoalTests|FullyQualifiedName~BuilderGoalValidationTests|FullyQualifiedName~BuilderPresetsTests|FullyQualifiedName~GoalHillClimbTests"`. Expected: the new tests fail.
- [ ] **Step 3: Implement the catalog, evaluator, validation, preset and message changes.**
  - The engine-goal direction check uses the same wording as `ValidateDerived`.
  - The step 3 code paths (`GoalRunScorer.PrepareRequest`, narrowing, `OptimizeGoalsAsync`) shouldn't need changes: the evaluator already orients Minimize goals. Verify that, and say so in the report.
  - **Catalog coverage:** if `BuilderStatCatalogCoverageTests` or `BuilderStatCatalogTests` count entries, update the counts and say so.
- [ ] **Step 4: Panel** (`GearBuilderPanel.razor`):
  - `Allows`: Time to TP offers only Minimize and At most. The other engine goals are unchanged.
  - `IsDisabled`: Time to TP is disabled with no target.
  - Hint: `Seconds of melee to reach the Command Center's TP from 0, against the selected target.`
  - The result value shows seconds to 2 decimals (for example `5.37 s`). Reuse the existing value formatting if it already takes a unit.
  - The `TP` preset button appears with the others.
- [ ] **Step 5: Run the full `FFXIGearOptimizer.Tests` suite.** Expected: all pass.
- [ ] **Step 6: Commit** with `feat(builder): Time to TP goal runs on the Hill Climb`.

### Task 3 (controller): browser check

Not an implementer task. The controller starts the `site` preview and checks:
- WAR, Naegling, Apex Bat, TP 1000, preset **TP**: a progress line, then "Best found", a Time to TP value in seconds, and the set applied.
- The same setup with Time to TP **At most** set below what the set reaches: the result says the requirement isn't met ("No set found that meets: …").
- No target selected: the Time to TP row is disabled.

Screenshots are sent to the user. Any defect goes back to the Task 2 implementer.
