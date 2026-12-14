# Optimizer Step 5: One Panel Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace the Command Center's "Hill climb" and "Builder" tabs with one **Optimize** tab, and move the weapon skill, TP, spell and Magic Burst pickers into the Command Center header.

**Architecture:** The Builder panel (`GearBuilderPanel.razor`) becomes the Optimize tab. It already runs engine goals on the Hill Climb and stat goals on the exact search. The pickers that only the Hill climb tab had move into a new header component, `RunPicks.razor`, inside `CommandBar.razor`. It also takes over the live WS and spell damage estimates and the worker warmup. The four casting switches (Celerity, Alacrity, Light Arts, Dark Arts) move to the Party & buffs tab. `OptimizationCommandRow.razor` is no longer rendered, but its file stays until step 6 deletes it.

**Tech Stack:** .NET 10, Blazor (WASM and MAUI hybrid), MudBlazor, xUnit v3, AwesomeAssertions.

**Spec:** `docs/superpowers/specs/2026-12-09-unified-optimizer-design.md`, section "The panel" (step 5 of "Delivery order").

## Global Constraints

- Never edit `FFXIGearOptimizer.Engine/` or `FFXIGearOptimizer.Engine.Tests/`. App code reaches the engine only through `FFXIGearOptimizer.Core/Engine/`.
- Strip code comments in every class or component you touch, except formula comments. XML docs on public members stay.
- The tabs are exactly `["Optimize", "Party & buffs"]`. Optimize is the default tab.
- The preset row order is exactly: Tanky, TP, WS Damage, Nuke, WHM Cure, WHM Idle, WHM Enhancing, then Clear.
- The run button reads "Optimize". While a run is going it reads "Stop", and "Stopping…" once stopped.
- The outcome chip labels stay "Proven best", "Best found" and "Best found (stopped)".
- The engine goal line copy is fixed (see Task 1), e.g. `Engine goal: WS Damage (uses Weapon skill: Savage Blade, TP 1000, Target: Apex Bat)`.
- Build with `-nodeReuse:false`, then run `dotnet build-server shutdown`. Leave no dotnet processes behind. Do not use `git stash`.
- Each commit message ends with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Decisions (mine, stated for review)

- The Hill climb's "Damage" preset is dropped: the TP and WS Damage presets cover it, and the spec's preset list leaves it out.
- **Nuke turns on Magic Burst.** The spec says the Nuke preset is "maximize Spell Damage with Magic Burst". Clear leaves Magic Burst as it is, because it is a header pick, not a goal.
- **The header's WS and spell readouts move to the Stats panel.** It shows a "WS Damage" row whenever a weapon skill is picked, a "Spell Damage" row when a damaging spell is picked, and "Cast Time" and "Recast" rows when any spell is picked. Under those rows it lists the estimate's engine warnings. Today the panel shows these rows only for stats ticked on the Hill climb panel, and nothing will tick them after this change.
- WS modifiers (e.g. "50% STR") become the weapon skill select's tooltip.
- A picked weapon skill that the equipped main and ranged can no longer use is cleared, the same way spells already clear on a job change.
- The Optimize panel is built on page load, so the lazy first-open build goes. Its goal tables already render only for open groups.
- The progress line gains the best set so far, as the spec asks. `BuilderProgress` gets an optional best set, and every place that reports progress fills it in.
- File and type names (`GearBuilderPanel`, `BuilderPresets`, …) stay; step 6 can rename them.

## Review Focus

1. **Weapon swapped after a weapon skill is picked:** the old pick must not stay selected. It clears, and the Stats panel row goes away (Task 3, `RunPicksLogic.KeepIfAvailable`).
2. **No target selected:** the engine goal line reads `Target: none`, and the goal row stays disabled with its hint (Task 1 test `Describe_NoTarget_SaysNone`).
3. **A phone-width header (375 px):** the four new controls wrap and do not overflow sideways (Task 3 CSS; checked in the browser at the end).
4. **Picking a spell that does no damage (a WHM spell):** the Stats panel shows Cast Time and Recast but no Spell Damage row (Task 4 test `Rows_NonDamagingSpell_ShowsTimingOnly`).
5. **Progress before any set is found:** the best-set line is empty, with no crash and no stale set from the previous run (Task 2 test `BestSet_NullOrEmpty_ReturnsNoLines`).

---

### Task 1: Preset order, Nuke's Magic Burst, and the engine goal line

**Files:**
- Modify: `FFXIGearOptimizer.Core/Builder/BuilderPresets.cs`
- Create: `FFXIGearOptimizer.Core/Builder/EngineGoalLine.cs`
- Test: `FFXIGearOptimizer.Tests/Builder/BuilderPresetsTests.cs`, `FFXIGearOptimizer.Tests/Builder/EngineGoalLineTests.cs`

**Interfaces:**
- Produces: `BuilderPresets.All`, whose keys enumerate in spec order; `BuilderPresets.TurnsOnMagicBurst(string presetName) : bool`; `EngineGoalLine.Describe(IEnumerable<string> activeGoalIds, string? weaponSkill, int tp, string? spell, bool magicBurst, string? targetName) : string?`.

- [ ] **Step 1: Write the failing tests**

In `BuilderPresetsTests.Presets_MatchSpec`, replace the `BeEquivalentTo` key check with an ordered check:
```csharp
BuilderPresets.All.Keys.Should().Equal("Tanky", "TP", "WS Damage", "Nuke", "WHM Cure", "WHM Idle", "WHM Enhancing");
```
Add:
```csharp
[Fact]
public void OnlyNuke_TurnsOnMagicBurst()
{
    BuilderPresets.TurnsOnMagicBurst("Nuke").Should().BeTrue();
    BuilderPresets.All.Keys.Where(k => k != "Nuke").Should().OnlyContain(k => !BuilderPresets.TurnsOnMagicBurst(k));
}
```
`EngineGoalLineTests` (the ids are `EngineStatNames.WsDamage`, `.SpellDamage` and `.TimeToTp`):
```csharp
Describe_WsDamage            → (["WS Damage"], "Savage Blade", 1000, null, false, "Apex Bat")
                               == "Engine goal: WS Damage (uses Weapon skill: Savage Blade, TP 1000, Target: Apex Bat)"
Describe_SpellDamage_Burst   → (["Spell Damage"], null, 1000, "Fire VI", true, "Apex Bat")
                               == "Engine goal: Spell Damage (uses Spell: Fire VI, Magic Burst, Target: Apex Bat)"
Describe_SpellDamage_NoBurst → same with magicBurst false
                               == "Engine goal: Spell Damage (uses Spell: Fire VI, Target: Apex Bat)"
Describe_TimeToTp            → (["Time to TP"], null, 2000, null, false, "Apex Bat")
                               == "Engine goal: Time to TP (uses TP 2000, Target: Apex Bat)"
Describe_NoTarget_SaysNone   → (["WS Damage"], "Savage Blade", 1000, null, false, null)
                               == "Engine goal: WS Damage (uses Weapon skill: Savage Blade, TP 1000, Target: none)"
Describe_NoWeaponSkill_SaysNone → (["WS Damage"], null, 1000, null, false, "Apex Bat") contains "Weapon skill: none"
Describe_StatGoalsOnly_ReturnsNull → (["HP", "MND"], …) is null
Describe_MixedGoals_UsesTheEngineGoal → (["HP", "Time to TP"], …) starts with "Engine goal: Time to TP"
```

- [ ] **Step 2: Run them and see them fail**

Run: `dotnet test FFXIGearOptimizer.Tests -nodeReuse:false --filter "FullyQualifiedName~BuilderPresetsTests|FullyQualifiedName~EngineGoalLineTests"`
Expected: build errors for `TurnsOnMagicBurst` and `EngineGoalLine`; the key-order assertion fails.

- [ ] **Step 3: Implement**

Reorder the `All` dictionary literal to the spec order. `TurnsOnMagicBurst` returns `presetName == "Nuke"`. `EngineGoalLine.Describe` picks the first id in `activeGoalIds` that is one of the three engine goal ids and returns null if there is none. A blank weapon skill, spell or target reads `none`.

- [ ] **Step 4: Run the tests again and see them pass**

Same command. Expected: all pass, and the test count goes up by 9.

- [ ] **Step 5: Commit**

`git commit -m "feat(builder): spec preset order, Nuke turns on Magic Burst, engine goal line"`

---

### Task 2: Best set so far in progress

**Files:**
- Modify: `FFXIGearOptimizer.Core/Builder/BuilderModels.cs:32` (`BuilderProgress`)
- Modify: `FFXIGearOptimizer.Core/Builder/BranchAndBoundSearch.cs` (both `new BuilderProgress(` sites, about lines 372 and 527)
- Modify: `FFXIGearOptimizer.Core/Builder/GearBuilderService.cs` (about line 207)
- Modify: `FFXIGearOptimizer.Core/Mechanics/Services/OptimizationService.cs` (about line 256)
- Modify: `FFXIGearOptimizer.Core/Builder/BuilderProgressText.cs`
- Test: `FFXIGearOptimizer.Tests/Builder/BuilderProgressTextTests.cs`, plus a progress test beside the existing tests for each producer

**Interfaces:**
- Produces: `BuilderProgress(long NodesVisited, long ElapsedMs, IReadOnlyList<StatTotal>? BestTotals, bool HasFeasible, IReadOnlyDictionary<string, string>? BestSet = null)`. `BestSet` maps a slot to an item name, and empty slots are left out. `BuilderProgressText.BestSet(BuilderProgress p) : IReadOnlyList<(string Slot, string Item)>` is in `BuilderResultSummary.SlotOrder`.

- [ ] **Step 1: Write the failing tests**

- `BestSet_NullOrEmpty_ReturnsNoLines`: `BestSet(new BuilderProgress(1, 1, null, false))` is empty, and so is the same call with an empty dictionary.
- `BestSet_FollowsSlotOrder`: `{ ["feet"]="A", ["main"]="B", ["head"]="C" }` gives `[("main","B"), ("head","C"), ("feet","A")]`.
- For each producer (the exact search's live report, its final report, `GearBuilderService`'s report, and `OptimizationService.OptimizeGoalsAsync`'s report), collect every reported `BuilderProgress` from a small existing fixture run. Assert that the last report carries a non-empty `BestSet` equal to the result's `BestSet` names, with nulls left out. Reuse the fixtures in the existing tests for each producer. Name the tests `<Producer>_Progress_CarriesBestSet`.

- [ ] **Step 2: Run them and see them fail**

Run: `dotnet test FFXIGearOptimizer.Tests -nodeReuse:false --filter "FullyQualifiedName~Progress"`
Expected: a compile error on `BestSet`.

- [ ] **Step 3: Implement**

Add the optional parameter. At each producer, build the dictionary from the set it already holds for its best totals. Do not add a second pass over the search. Use the existing ordinal-ignore-case comparer for slots.

- [ ] **Step 4: Run the tests again and see them pass**

Same filter, then the whole `FFXIGearOptimizer.Tests`. Expected: all pass.

- [ ] **Step 5: Commit**

`git commit -m "feat(builder): progress reports the best set so far"`

---

### Task 3: Header picks (weapon skill, TP, spell, Magic Burst)

**Files:**
- Create: `FFXIGearOptimizer.UI.Shared/Components/CommandCenter/RunPicks.razor`
- Create: `FFXIGearOptimizer.UI.Shared/Services/RunPicksLogic.cs`
- Modify: `FFXIGearOptimizer.UI.Shared/Components/CommandCenter/CommandBar.razor` (put `<RunPicks />` in its own `cc-bar-group cc-picks` after the Target group)
- Test: `FFXIGearOptimizer.Tests/UI/RunPicksLogicTests.cs`

**Interfaces:**
- Consumes: `WeaponSkillAccess.ForWeapon(GearItem?)`, `WeaponSkillAccess.UnrestrictedForType(string)`, `SpellCatalog.CastableBy(...)`, `DamageEstimates.SetWs` / `SetSpell`, `IHillClimbWorkerWarmup.EnsureStarted()` (all used as in `OptimizationCommandRow.razor:331-414` today).
- Produces:
  - `RunPicksLogic.AvailableWeaponSkills(WeaponSkillAccess access, GearItem? main, GearItem? ranged, string mainJob) : IReadOnlyList<string>`. It is today's `UpdateAvailableWs`: distinct, and hand-to-hand skills for MNK, PUP or DNC with an empty main.
  - `RunPicksLogic.KeepIfAvailable(string? picked, IEnumerable<string> available) : string?`. It returns `picked` if `available` holds it (ignoring case), and otherwise null; blank in, null out.

- [ ] **Step 1: Write the failing tests**

- `AvailableWeaponSkills_EmptyMainOnMnk_AddsHandToHand`, and `…_EmptyMainOnWar_AddsNone`.
- `AvailableWeaponSkills_MainAndRanged_AreMergedDistinct`.
- `KeepIfAvailable_Present_KeepsIt` (with different case), `KeepIfAvailable_Missing_ReturnsNull`, and `KeepIfAvailable_Blank_ReturnsNull`.

Build `WeaponSkillAccess` the way the existing tests that use it do (search `FFXIGearOptimizer.Tests` for `WeaponSkillAccess`).

- [ ] **Step 2: Run them and see them fail**

Run: `dotnet test FFXIGearOptimizer.Tests -nodeReuse:false --filter "FullyQualifiedName~RunPicksLogicTests"`
Expected: a compile error.

- [ ] **Step 3: Implement `RunPicksLogic`, then `RunPicks.razor`**

The component uses native controls in the header's style (`cc-select`, and `cc-num` for TP), each with a visible label:
- `Weapon skill`: a select with `-- None --` plus the available skills. Its `title` is the picked skill's modifiers, e.g. `50% STR, 50% MND`. Bind to `OptimizerState.SelectedWeaponSkill`.
- `TP`: a number input, min 1000, max 3000, step 1000, bound to `OptimizerState.SelectedTpLevel`. Clamp a typed value to the range.
- `Spell`: a select with `-- None --` plus the castable spells, bound to `OptimizerState.SelectedSpell`.
- `Magic burst`: a checkbox bound to `OptimizerState.MagicBurst`.

Every change calls `OptimizerState.NotifyChanged()`. Carry over today's recalculation triggers from `OptimizationCommandRow.razor`: job change, equipment change, main or ranged change, and `OptimizerState.StateChanged`. On each, recompute the lists, apply `KeepIfAvailable` to the weapon skill (the spell keeps its existing clearing rule), and refresh `DamageEstimates` the way `CalculateWsAsync` and `CalculateSpellAsync` do. Call `Warmup.EnsureStarted()` on first render. Do not re-raise `StateChanged` from inside its own handler, so there is no loop. On phones (max-width 700px), the group stacks like `.cc-target`: full width, and the controls 44 px tall.

- [ ] **Step 4: Run the tests again and see them pass, then build UI.Shared**

Run the filter above, then `dotnet build FFXIGearOptimizer.UI.Shared -nodeReuse:false`. Expected: tests pass, and 0 errors.

- [ ] **Step 5: Commit**

`git commit -m "feat(command-center): weapon skill, TP, spell and Magic Burst picks in the header"`

---

### Task 4: Stats panel rows from the picks; casting switches on Party & buffs

**Files:**
- Modify: `FFXIGearOptimizer.UI.Shared/Services/DamageEstimates.cs` (add `PickRows`)
- Modify: `FFXIGearOptimizer.UI.Shared/Components/CommandCenter/StatsPanel.razor`
- Modify: `FFXIGearOptimizer.UI.Shared/Components/Party/ActiveBuffs.razor`
- Test: `FFXIGearOptimizer.Tests/UI/DamageEstimatesTests.cs`

**Interfaces:**
- Produces: `DamageEstimates.PickRows(string? weaponSkill, string? spell, bool spellDealsDamage) : IReadOnlyList<string>`. It returns the goal names to show, in this order: `"WS Damage"`, `EngineStatNames.SpellDamage`, `SpellTiming.CastTimeGoal`, `SpellTiming.RecastGoal`.

- [ ] **Step 1: Write the failing tests**

- `Rows_NoPicks_ShowsNothing` → empty.
- `Rows_WeaponSkill_ShowsWsDamage` → `["WS Damage"]`.
- `Rows_DamagingSpell_ShowsDamageAndTiming` → `["Spell Damage", "Cast Time", "Recast"]`.
- `Rows_NonDamagingSpell_ShowsTimingOnly` → `["Cast Time", "Recast"]`.
- `Rows_Both` → all four, in order.

- [ ] **Step 2: Run them and see them fail**

Run: `dotnet test FFXIGearOptimizer.Tests -nodeReuse:false --filter "FullyQualifiedName~DamageEstimatesTests"`
Expected: a compile error.

- [ ] **Step 3: Implement**

In `StatsPanel`, render a `Line` for each `PickRows(...)` name through the existing `GetStatValue`. Work out `spellDealsDamage` from the spell's `Type` (not `SpellType.Other`), the way `OptimizationCommandRow.SelectedSpellDealsDamage` does. Skip a name that the `EnabledOptimizationStats` loop already shows, so no row appears twice. Below the lines, add `<EngineWarningList Warnings="Estimates.Ws?.Warnings" Title="WS damage leaves out:" />` and the same for `Estimates.Spell` with the title "Spell damage leaves out:".

In `ActiveBuffs`, after the party cards, add a "Casting" caption and four `MudSwitch`es bound to `OptimizerState.Buffs.Celerity`, `.Alacrity`, `.LightArts` and `.DarkArts`. Use the labels from `OptimizationCommandRow.razor:180-183`. Each switch calls `OptimizerState.NotifyChanged()` after it changes.

- [ ] **Step 4: Run the tests again and see them pass, then build UI.Shared**

Expected: tests pass, and 0 errors.

- [ ] **Step 5: Commit**

`git commit -m "feat(command-center): stats rows follow the header picks; casting switches on Party & buffs"`

---

### Task 5: The Optimize tab

**Files:**
- Modify: `FFXIGearOptimizer.UI.Shared/Pages/Calculator.razor`
- Modify: `FFXIGearOptimizer.UI.Shared/Components/Builder/GearBuilderPanel.razor`
- Modify: `FFXIGearOptimizer.UI.Shared/Components/Builder/BuilderProgressLine.razor`

**Interfaces:**
- Consumes: `BuilderPresets.TurnsOnMagicBurst` and `EngineGoalLine.Describe` (Task 1); `BuilderProgress.BestSet` and `BuilderProgressText.BestSet` (Task 2).

- [ ] **Step 1: Change `Calculator.razor`**

- `TabNames = ["Optimize", "Party & buffs"]`, with constants `OptimizeTab = 0` and `PartyTab = 1`, and Optimize as the default.
- Panel 0 renders `<GearBuilderPanel />` straight away. Drop `_builderOpened` and the `ActiveTab` setter logic.
- Panel 1 renders `<ActiveBuffs />`. `<OptimizationCommandRow />` is no longer rendered, and its `@using` goes if nothing else uses it.
- Strip the comments, as the constraints say. Do not touch the CSS, apart from the mobile `.cc-run-pin` rule's comment.

- [ ] **Step 2: Change `GearBuilderPanel.razor`**

- Button text: `Optimize`, `Stop` or `Stopping…`. Error prefix `Optimize failed: `. The result section's `aria-label` is `Optimize result`.
- `ApplyPreset(name)`: once the goals are applied, if `BuilderPresets.TurnsOnMagicBurst(name)`, set `OptimizerState.MagicBurst = true` and call `OptimizerState.NotifyChanged()`.
- Under the presets row, show `EngineGoalLine.Describe(activeIds, OptimizerState.SelectedWeaponSkill, OptimizerState.SelectedTpLevel, OptimizerState.SelectedSpell, OptimizerState.MagicBurst, OptimizerState.SelectedEnemy?.Name)`, where `activeIds` are the rows with a `Kind`. Show it only when it is not null, in a `div` with class `cc-engine-line` and `role="status"`, at 13 px in a muted color. The goal rows' `Kind` changes do not raise events, so the line must update on the same render as the goal select: compute it inline in the markup.
- Progress: `BuilderProgressLine.Show(string text, IReadOnlyList<(string Slot, string Item)> bestSet)`. The line keeps its text and adds a compact wrapped list below it: `Slot: Item` chips, labelled with `SlotLabel`. `GearBuilderPanel` passes `BuilderProgressText.BestSet(p)`. The list resets to empty when a run starts.
- Strip comments in both files.

- [ ] **Step 3: Build and run the full app suite**

Run `dotnet build FFXIGearOptimizer.UI.Wasm -nodeReuse:false`, then `dotnet test FFXIGearOptimizer.Tests -nodeReuse:false`, then `dotnet build-server shutdown`.
Expected: 0 errors, and every test passes, with the count higher than the 2001 on main.

- [ ] **Step 4: Commit**

`git commit -m "feat(command-center): one Optimize tab replaces Hill climb and Builder"`

---

### After the tasks (controller)

1. **Browser check** on the site preview: WAR, Naegling, Apex Bat.
   - The header shows Weapon skill, TP, Spell and Magic burst, and at 375 px wide nothing overflows.
   - Picking Savage Blade shows the WS Damage row in the Stats panel.
   - The tabs are Optimize and Party & buffs, and the casting switches are on Party & buffs.
   - The WS Damage preset shows the engine goal line. Running it shows the best-set chips while it runs, then the result with an outcome chip.
   - The Nuke preset turns on Magic burst.
   - Take before and after screenshots and send them to the user.
2. **Final whole-branch review** on opus, then one fix wave and a scoped re-review.
3. **Run the full app and engine suites**, then ask before pushing and opening the PR.
