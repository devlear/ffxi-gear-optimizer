# Limbus ranks, Ignore button and gear search lag Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Stop the optimizer picking Limbus ranks and items the player doesn't have, and make the gear browser search responsive.

**Architecture:** Limbus sets join `gear-sets.json` with a per-set one-rank-owned flag enforced in `CharacterState`. Ignored items live on the character (or the session) and join the request's `ExcludedItemNames`, built by a new pure Core helper. The search fix follows a measurement.

**Tech Stack:** .NET 10, Blazor (MudBlazor 9.5), xUnit v3, AwesomeAssertions.

**Spec:** `docs/superpowers/specs/2026-12-15-limbus-ignore-search-design.md`

## Global Constraints
- Never edit `FFXIGearOptimizer.Engine/` or `FFXIGearOptimizer.Engine.Tests/`.
- Strip code comments in every class touched, except formula comments.
- Item name matching is case-insensitive (`StringComparer.OrdinalIgnoreCase`), as everywhere in ownership code.
- Build with `dotnet build -nodeReuse:false`, then `dotnet build-server shutdown`; leave no dotnet processes running.
- Commits end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus
1. A saved character from before this change (no `IgnoredItems` in its JSON) loads with an empty ignore list, not null.
2. An ignored item that is in a locked slot stays equipped: locks win over exclusions.
3. Switching characters: each character's ignore list is its own; the no-character session list never shows on a character.
4. A scan that finds a Limbus piece never leaves two ranks of one piece Owned.
5. Sets without `oneRankOwned` keep today's behavior (both Boii +1 and +2 can be Owned).

---

### Task 1: Limbus sets with one rank owned per piece

**Files:**
- Modify: `FFXIGearOptimizer.Data/StaticData/gear-sets.json`
- Modify: `FFXIGearOptimizer.Core/GearSets/Model/GearSetDefinition.cs`
- Modify: `FFXIGearOptimizer.Core/Player/CharacterState.cs` (`ApplyScanResults`, new `CycleOwnership`)
- Modify: `FFXIGearOptimizer.UI.Shared/Components/Characters/CharacterGearTab.razor` (call the Core method)
- Test: `FFXIGearOptimizer.Tests/CharacterStateTests.cs`, new `FFXIGearOptimizer.Tests/Data/StaticData/GearSetDataTests.cs`

**Interfaces:**
- Produces: `bool GearSetDefinition.OneRankOwned` (JSON `oneRankOwned`, default false);
  `void CharacterState.CycleOwnership(Character character, string itemName, IReadOnlyList<GearSetDefinition> setDefinitions)`
  (no save; the caller saves).

- [ ] **Step 1: Data.** Add sets Clemency, Duty, Indomitable, Revelation, Sworn with `"oneRankOwned": true`. Each piece's
  variants are `["<base>", "<base> (R30)"]` for the 25 `(R30)` names in `gear_overrides.json` (Clemency Somen/Haramaki/Kote/
  Haidate/Sune-Ate; Duty Crown/Cyclas/Gauntlets/Flanchard/Sollerets; Indomitable Petasos/Coat/Gloves/Tonban/Sabots;
  Revelation Masque/Platemail/Gauntlets/Brais/Sabatons; Sworn Crown/Platemail/Gauntlets/Brais/Sabatons). Slots use the
  file's keys (`head`, `body`, `hands`, `legs`, `feet`).
- [ ] **Step 2: Failing tests.**
  - `GearSetDataTests.EveryVariant_ExistsInGearData`: every variant in `GameData/static/gear-sets.json` is a `Name` in the
    gear files (list as in `GearStatValueTests`) or an `"Add": true` name in `data/gear_overrides.json`.
  - `GearSetDataTests.LimbusSets_AreOneRankOwned`: the five sets load with `OneRankOwned == true` and 5 pieces each.
  - `CycleOwnership_UntrackedToWantedToWorkingOnToOwnedToUntracked` (today's cycle, moved from the razor).
  - `CycleOwnership_OwnedR30_ClearsOwnedR0_WhenOneRankOwned`: R0 Owned, cycle R30 from WorkingOn → R30 Owned, R0 entry removed.
  - `CycleOwnership_KeepsOtherRankWantedOrWorkingOn`: R0 WorkingOn stays when R30 becomes Owned.
  - `CycleOwnership_BothRanksOwned_AllowedWithoutFlag` (Boii defs from `MakeSetDefs`).
  - `ApplyScanResults_SkipsBaseRank_WhenAnotherRankOwned`: R30 Owned, scan finds R0 → added 0, R0 not added.
  - `ApplyScanResults_NeverOwnsTwoRanksOfOnePiece`: scan finds R0 and R30 → exactly one of the two is Owned.
- [ ] **Step 3: Run** `dotnet test FFXIGearOptimizer.Tests --filter "FullyQualifiedName~CharacterStateTests|FullyQualifiedName~GearSetDataTests"`. Expected: new tests FAIL.
- [ ] **Step 4: Implement.** `CycleOwnership` holds the razor's cycle; when the new status is Owned and the item's piece is in a
  `OneRankOwned` set, remove Owned entries for the piece's other variants. `ApplyScanResults` skips a name whose piece is
  in a `OneRankOwned` set and already has an Owned variant (counting ones added earlier in the same scan). The razor's
  `CycleOwnership` calls the Core method, then `SaveAsync`.
- [ ] **Step 5: Run** the same filter, then the full app suite. Expected: PASS.
- [ ] **Step 6: Commit** `feat(gear): Limbus sets on the Gear tab, one rank owned per piece`.

### Task 2: Ignore button

**Files:**
- Modify: `FFXIGearOptimizer.Core/Player/Model/Character.cs` (`List<string> IgnoredItems`)
- Modify: `FFXIGearOptimizer.Core/Player/OptimizerState.cs` (`HashSet<string> SessionIgnoredItems`, OrdinalIgnoreCase)
- Create: `FFXIGearOptimizer.Core/Player/GearExclusions.cs`
- Modify: `FFXIGearOptimizer.UI.Shared/Components/Builder/GearBuilderPanel.razor` (button, "Ignored (N)" chips, use `GearExclusions`)
- Test: new `FFXIGearOptimizer.Tests/Player/GearExclusionsTests.cs`, `FFXIGearOptimizer.Tests/CharacterStateTests.cs`

**Interfaces:**
- Produces: `static class GearExclusions` with
  - `ICollection<string> IgnoredFor(Character? character, OptimizerState state)` — the character's list, or the session set.
  - `List<string>? Build(Character? character, bool useInventoryFilter, IReadOnlySet<GearOwnershipStatus> statuses, IEnumerable<GearSetDefinition> setDefinitions, IEnumerable<string> ignored)` —
    today's `BuildExcludedItemNames` rule (only when `useInventoryFilter` and a character) plus every ignored name; null when empty.

- [ ] **Step 1: Failing tests** (`GearExclusionsTests`):
  - `Build_IncludesIgnored_WithFilterOff` and `Build_IncludesIgnored_WithFilterOn`.
  - `Build_FilterOn_ExcludesTrackedUnowned` (today's rule, unchanged).
  - `Build_ReturnsNull_WhenNothingExcluded`.
  - `IgnoredFor_NoCharacter_UsesSessionSet` and `IgnoredFor_Character_UsesCharacterList_NotSession`.
  - `CharacterStateTests.Load_OldCharacterWithoutIgnoredItems_HasEmptyList` (Review Focus 1).
  - Builder test: a locked slot whose item is ignored keeps that item in the result (Review Focus 2); place it beside the
    existing `GearBuilderService` exclusion tests.
- [ ] **Step 2: Run** `dotnet test FFXIGearOptimizer.Tests --filter "FullyQualifiedName~GearExclusions|FullyQualifiedName~CharacterStateTests"`. Expected: FAIL.
- [ ] **Step 3: Implement** `GearExclusions`; `Character.IgnoredItems` defaults to an empty list and a null from old JSON is
  normalized on load. In `GearBuilderPanel`: an "Ignore" text button on each "Changed slots" row with a new item (adds
  `c.After` to `IgnoredFor`, saves the character when one is active, doesn't rerun); an "Ignored (N)" line under the
  filter checkboxes with a closable chip per item (close removes it and saves); `RunBuilder` uses `GearExclusions.Build`.
  If locks lose to exclusions in `GearCandidates`, make the locked item win.
- [ ] **Step 4: Run** the filter, then the full app suite. Expected: PASS.
- [ ] **Step 5: Check in the app** (`preview_start` "site"): optimize, ignore one changed item, rerun, the item isn't picked;
  un-ignore it, it can be picked again; reload, the list is still there for the character.
- [ ] **Step 6: Commit** `feat(optimizer): Ignore button on optimizer results`.

### Task 3: Gear browser search lag

**Files:**
- Modify: `FFXIGearOptimizer.UI.Shared/Components/Equipment/GearBrowser.razor` (and whatever the measurement points to)

- [ ] **Step 1: Measure** on the local site, slot with the most items (body, ~800) and BROWSE_ALL: time from keydown to the
  list updating, with the browser's performance profiler or `performance.now()` around input events. Find which renders
  run per keystroke (the browser only, or its parent page too) and how long filtering and `ToList()` take.
- [ ] **Step 2: Fix the measured cause.** Candidates: cache the filtered list and recompute only when the search text
  changes; debounce input (`DebounceInterval` ~250 ms instead of `Immediate`); stop the parent re-rendering per keystroke.
  Pick by the measurement, not all of them.
- [ ] **Step 3: Measure again.** Expected: each keystroke updates in well under 100 ms. Record before/after numbers for the PR.
- [ ] **Step 4: Run** the full app suite. Expected: PASS.
- [ ] **Step 5: Commit** `fix(gear-browser): typing in the search box no longer freezes the page`.
