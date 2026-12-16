# Gear Tab All Items Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every item can be marked on the Gear tab. With "Limit gear to character's inventory" on, the optimizer uses only marked items in every unlocked slot.

**Architecture:**
- **Allow-list:** a new `IncludedItemNames` allow-list is added to both optimizer requests, applied in `GearCandidates.For` and in the hill-climb seed. It is built by `GearExclusions.Build`, which now returns a `GearFilter` record.
- **UI:** a new `AllItemsList.razor` under the set panels builds a base-name index once and renders it with `<Virtualize>` and plain buttons.
- **Scan:** the GearSwap scan marks any known item.

**Tech Stack:** .NET 10, Blazor (MudBlazor 9.5 for the header only), xUnit v3, AwesomeAssertions.

**Spec:** `docs/superpowers/specs/2026-12-15-gear-tab-all-items-design.md`

## Global Constraints

- Never edit `FFXIGearOptimizer.Engine/` or `FFXIGearOptimizer.Engine.Tests/`.
- Strip code comments in every class touched, except formula comments.
- Locked slots are never filtered, on both paths.
- `IncludedItemNames == null` means no limit. The comparer is `StringComparer.OrdinalIgnoreCase` everywhere.
- Copy: "No gear is marked {statuses} for {name}. Mark items on the Gear tab, or turn off Limit gear to character's inventory." and "No marked items for: {Slot}, {Slot}".
- Commits end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- Build with `-nodeReuse:false`, then `dotnet build-server shutdown`.
- Test command: `dotnet test FFXIGearOptimizer.Tests -nodeReuse:false`.

## Review Focus

1. **Variant naming.** A character marked "Nyame Helm (R20B)" must not get plain "Nyame Helm" as a candidate. Matching is by exact name, so this holds. Pinned by a GearCandidates test.
2. **Ignored and included together.** An item that is both marked Owned and ignored stays excluded. Pinned by a `GearExclusionsTests` test.
3. **Filter on, no character active.** Included is null (no limit) and only the ignored items are excluded. Pinned by a test.
4. **Slot names in the empty-slot warning.** The warning names only unlocked slots, never main/sub when "Ignore Main/Sub" is on. Pinned by a `GearBuilderService` test with locked main/sub.
5. **Search for a variant name.** Typing "R20B" or "(TP)" finds the base row. Pinned by an `AllItemsIndex` test.

---

### Task 1: Allow-list in Core (`GearFilter`, requests, candidates, seed, warnings)

**Files:**
- Modify:
  - `FFXIGearOptimizer.Core/Player/GearExclusions.cs`
  - `FFXIGearOptimizer.Core/Gear/GearCandidates.cs`
  - `FFXIGearOptimizer.Core/Builder/BuilderModels.cs`
  - `FFXIGearOptimizer.Core/Mechanics/Models/OptimizationModels.cs`
  - `FFXIGearOptimizer.Core/Builder/GearBuilderService.cs` (~line 109)
  - `FFXIGearOptimizer.Core/Mechanics/Services/OptimizationService.cs` (~lines 211–240)
  - `FFXIGearOptimizer.UI.Shared/Services/OptimizationRequestFactory.cs`
  - `FFXIGearOptimizer.UI.Shared/Components/Builder/GearBuilderPanel.razor` (`BuildExcludedItemNames`, the run method)
- Test:
  - `FFXIGearOptimizer.Tests/Player/GearExclusionsTests.cs` (rewrite to the new return type)
  - `FFXIGearOptimizer.Tests/OptimizationServiceTests.cs`
  - the `GearBuilderService` tests file
  - `FFXIGearOptimizer.Tests/Mechanics/HillClimbWireTests.cs`
  - new `FFXIGearOptimizer.Tests/Gear/GearCandidatesTests.cs`, if no such file exists

**Interfaces:**
- Produces:
  - `public sealed record GearFilter(List<string>? Excluded, List<string>? Included)` in namespace `FFXIGearOptimizer.Core.PlayerConfig`.
  - `GearExclusions.Build(Character? character, bool useInventoryFilter, IReadOnlySet<GearOwnershipStatus> statuses, IEnumerable<string> ignored) → GearFilter`. The set-definition parameter is removed.
  - `GearCandidates.Included(IReadOnlyCollection<string>? names) → HashSet<string>?`. It returns null only when `names` is null; an empty list yields an empty set, meaning nothing allowed.
  - `GearCandidates.For(items, slot, job, excluded, availability, HashSet<string>? included = null)`.
  - `BuilderRequest(..., IReadOnlyDictionary<string,double>? StatBase = null, List<string>? IncludedItemNames = null)`.
  - `OptimizationRequest(..., IReadOnlyDictionary<string,double>? StatBase = null, List<string>? IncludedItemNames = null)`.
  - `OptimizationRequestFactory.Create(player, optimizer, character, lockedSlots, excludedItemNames, goals, statBase, List<string>? includedItemNames = null)`.
  - `GearFilterWarnings.EmptySlots(IReadOnlyDictionary<string,int> candidateCounts) → string?` in `FFXIGearOptimizer.Core/Gear/GearFilterWarnings.cs`. It returns "No marked items for: Ammo, Ranged" (each slot name capitalized, in the order given) or null when no slot is empty.

- [ ] **Step 1: Write the failing tests**

`GearExclusionsTests` (replace the existing 7):
- `Build_FilterOff_IncludedNull_ExcludedIsIgnored`: `Build(OwnsR0(), false, OwnedOnly, ["Moonshade Earring"])` → `Included == null`, `Excluded` equivalent to `["Moonshade Earring"]`.
- `Build_FilterOn_IncludedIsMarkedWithChosenStatus`: the character has Clemency Kote Owned and Nyame Helm Wanted, with OwnedOnly → `Included` equivalent to `["Clemency Kote"]`.
- `Build_FilterOn_ExcludedIsOnlyIgnored`: filter on, ignored `[]` → `Excluded == null`.
- `Build_FilterOn_NoCharacter_IncludedNull`: `Build(null, true, OwnedOnly, ["X"])` → `Included == null`, `Excluded` equivalent to `["X"]`.
- `Build_FilterOn_NothingMarked_IncludedEmpty`: a character with no ownership → `Included` is not null and is empty.
- `Build_IgnoredAndOwned_StaysExcluded`: Clemency Kote is Owned and ignored → `Excluded` contains it, `Included` contains it (both are applied; exclusion wins in `For`).

`GearCandidatesTests`:
- `For_Included_KeepsOnlyIncludedNames`: items "Nyame Helm", "Nyame Helm (R20B)", "Sakpata's Helm", all head with jobs All; included `{"Nyame Helm (R20B)"}` → only "Nyame Helm (R20B)".
- `For_IncludedNull_KeepsAll` → 3 items.
- `For_ExcludedWinsOverIncluded`: included `{"Sakpata's Helm"}`, excluded `{"Sakpata's Helm"}` → empty.

`OptimizationServiceTests`, built like the existing `OptimizeGoals_ExcludedItemInCurrentGear_IsReplaced_WhenSlotNotLocked`:
- `OptimizeGoals_SeededItemNotIncluded_IsReplaced_WhenSlotNotLocked`.
- `OptimizeGoals_LockedSlot_KeepsItsItem_WhenNotIncluded`.

`GearBuilderService` tests:
- `Build_IncludedItemNames_LimitsCandidates`: the best set uses only included items.
- `Build_IncludedItemNames_WarnsEmptyUnlockedSlots_NotLocked`: main/sub locked, ammo has no included item → `Warnings` contains "No marked items for: Ammo" and no warning mentions Main or Sub.

`HillClimbWireTests`: set `IncludedItemNames: ["A"]` in the existing round-trip request and assert `received.Request.IncludedItemNames.Should().Equal(["A"])`.

`GearFilterWarningsTests`: `EmptySlots({ammo:0, ranged:0, head:3})` → "No marked items for: Ammo, Ranged"; all non-zero → null.

- [ ] **Step 2: Run the tests and watch them fail**

Run: `dotnet test FFXIGearOptimizer.Tests -nodeReuse:false --filter "FullyQualifiedName~GearExclusions|FullyQualifiedName~GearCandidates|FullyQualifiedName~GearFilterWarnings|FullyQualifiedName~HillClimbWire|FullyQualifiedName~OptimizationServiceTests|FullyQualifiedName~GearBuilderService"`
Expected: the build fails (no `GearFilter`, no `IncludedItemNames`).

- [ ] **Step 3: Implement**

- `GearExclusions.Build` as in Interfaces.
- `GearCandidates.For` adds `.Where(i => included == null || included.Contains(i.Name))`.
- **Both services:** build `included` from the request and pass it to `For`.
  - The `OptimizationService` seed also clears an unlocked seeded item whose name isn't in `included`.
  - Both services collect `candidateCounts` for unlocked slots, counted before the hill climb adds its `null` entry. When `included != null`, they add `GearFilterWarnings.EmptySlots(...)` to the result's `Warnings`.
- **Panel:** `BuildExcludedItemNames` becomes `BuildGearFilter()` returning `GearFilter`, and both requests get `Excluded` and `Included`. Remove the now-unused `GearSetRepo` fetch there.

- [ ] **Step 4: Run the tests and watch them pass**

Same command. Expected: all pass. Then the full suite: `dotnet test FFXIGearOptimizer.Tests -nodeReuse:false` → all pass.

- [ ] **Step 5: Commit**

`feat(optimizer): inventory filter limits every slot to marked items`

### Task 2: Nothing-marked block and set-only notice in the optimizer panel

**Files:**
- Modify: `GearBuilderPanel.razor`
- Create: `FFXIGearOptimizer.Core/Player/GearFilterNotice.cs`
- Test: `FFXIGearOptimizer.Tests/Player/GearFilterNoticeTests.cs`

**Interfaces:**
- Consumes: `GearFilter` from Task 1.
- Produces:
  - `GearFilterNotice.NothingMarked(Character c, IReadOnlySet<GearOwnershipStatus> statuses) → string?`. It returns the exact copy "No gear is marked Owned for Staesse. Mark items on the Gear tab, or turn off Limit gear to character's inventory.", with statuses joined as "Owned or Working On" in Owned, Working On, Wanted order. It returns null when something is marked.
  - `GearFilterNotice.OnlySetPieces(Character c, IReadOnlySet<GearOwnershipStatus> statuses, IEnumerable<GearSetDefinition> sets) → string?`. It returns "Only set pieces are marked for {name}. The inventory filter now covers every slot, so mark your other gear on the Gear tab." when every marked name is a set variant, and null otherwise (including when nothing is marked).

**Ruling vs spec:** the spec's "one-time notice" is shown whenever the condition holds, not saved as seen. That avoids a new persisted flag, and the notice disappears by itself once any non-set item is marked.

- [ ] **Step 1: Write the failing tests**
  - `NothingMarked_NoOwnership_ReturnsCopy`: the exact string above for character "Staesse", OwnedOnly.
  - `NothingMarked_TwoStatuses_JoinsWithOr`: {Owned, WorkingOn} → "...marked Owned or Working On for...".
  - `NothingMarked_WantedOnlyMarked_OwnedChosen_ReturnsCopy`.
  - `NothingMarked_SomethingMarked_Null`.
  - `OnlySetPieces_AllMarkedAreSetVariants_ReturnsCopy`.
  - `OnlySetPieces_NonSetItemMarked_Null`.
- [ ] **Step 2: Run them and watch them fail** (`--filter FullyQualifiedName~GearFilterNotice`). Expected: build error.
- [ ] **Step 3: Implement**
  - When the filter is on, the panel shows `NothingMarked` as a `MudAlert` Severity.Warning under the filter checkboxes, and the run method returns early with `_error` set to the same text.
  - It shows `OnlySetPieces` as Severity.Info at the same spot.
- [ ] **Step 4: Run them and watch them pass**, then run the full suite.
- [ ] **Step 5: Commit** `feat(optimizer): say when the inventory filter has nothing to use`

### Task 3: GearSwap scan marks any known item

**Files:**
- Modify: `FFXIGearOptimizer.Core/Player/CharacterState.cs` (`ApplyScanResults`), `CharacterGearTab.razor` (`ScanGearSwap` caller)
- Test: `FFXIGearOptimizer.Tests/CharacterStateTests.cs`

**Interfaces:**
- Produces: `ApplyScanResults(Character character, IEnumerable<string> foundItemNames, List<GearSetDefinition> setDefinitions, IReadOnlySet<string> knownItemNames) → int`. `knownItemNames` is every equipment name; an item is marked only if it's in this set. The one-rank skip is kept.

- [ ] **Step 1: Write the failing tests**
  - `ApplyScanResults_MarksNonSetKnownItem`: found `["Moonshade Earring"]`, known contains it → added 1, status Owned.
  - `ApplyScanResults_SkipsUnknownName`: found `["Not An Item"]` → 0.
  - Update the existing scan tests to pass a known set containing their names. `SkipsBaseRank_WhenAnotherRankOwned` and `NeverOwnsTwoRanksOfOnePiece` must still pass.
- [ ] **Step 2: Run them and watch them fail** (`--filter FullyQualifiedName~CharacterStateTests`). Expected: build error on the new parameter.
- [ ] **Step 3: Implement.** The Gear tab passes the names from its `GearService.GetAllEquipment()` load (it already builds an icon lookup there; keep a name set too, including aliases).
- [ ] **Step 4: Run them and watch them pass**, then run the full suite.
- [ ] **Step 5: Commit** `feat(gear): GearSwap scan marks every known item`

### Task 4: All items list on the Gear tab

**Files:**
- Create:
  - `FFXIGearOptimizer.Core/GearSets/AllItemsIndex.cs`
  - `FFXIGearOptimizer.UI.Shared/Components/Characters/AllItemsList.razor`
- Modify: `CharacterGearTab.razor` (render `<AllItemsList>` below `</MudExpansionPanels>`)
- Test: `FFXIGearOptimizer.Tests/GearSets/AllItemsIndexTests.cs`

**Interfaces:**
- Produces:
  - `public sealed record AllItemsRow(string BaseName, string Slot, int IconId, IReadOnlyList<string> Variants)`.
  - `public static class AllItemsIndex`:
    - `Build(IEnumerable<(string Slot, GearItem Item)> items) → IReadOnlyList<AllItemsRow>`. It groups by `(Slot, SetBonuses.BaseName(Name))`. Variants are ordered with the base name first, then ordinal. Rows are ordered by BaseName (OrdinalIgnoreCase). IconId is the first non-zero among the variants.
    - `Filter(IReadOnlyList<AllItemsRow> rows, string? search, IReadOnlySet<string> slots, StatusFilter status, Func<string, GearOwnershipStatus?> statusOf) → List<AllItemsRow>`.
  - `public enum StatusFilter { All, Owned, WorkingOn, Wanted, Untracked }`.
- **Slot labels and how the list loads them** (via `GearService.GetEquipmentBySlot(slot)`):

  | Label | Loaded from |
  |---|---|
  | Head, Body, Hands, Legs, Feet, Neck, Waist, Back, Ammo, Ranged | the slot of the same name |
  | Ear | `ear1` |
  | Ring | `ring1` |
  | Weapons | `main` |
  | Shield/Grip | `sub` minus names already in `main` |

- [ ] **Step 1: Write the failing tests**
  - `Build_GroupsVariantsUnderBaseName`: "Nyame Helm", "Nyame Helm (R20B)", "Nyame Helm (R30A)" in Head → 1 row, Variants `["Nyame Helm","Nyame Helm (R20B)","Nyame Helm (R30A)"]`.
  - `Build_VariantOnlyItem_RowNamedByBase`: "Cichol's Mantle (TP)", "Cichol's Mantle (WS STR)" → 1 row "Cichol's Mantle" with 2 variants.
  - `Filter_SearchMatchesVariantName`: search "r20b" → the Nyame row.
  - `Filter_SearchMatchesBaseName_CaseInsensitive`: search "nyame".
  - `Filter_SlotChips`: slots {"Back"} → only Back rows; an empty set → all rows.
  - `Filter_StatusOwned_AnyVariantOwned`: "Nyame Helm (R20B)" Owned → the row matches Owned.
  - `Filter_StatusUntracked_NoVariantTracked`: a row with one Wanted variant doesn't match Untracked.
- [ ] **Step 2: Run them and watch them fail** (`--filter FullyQualifiedName~AllItemsIndex`). Expected: build error.
- [ ] **Step 3: Implement `AllItemsIndex`, then `AllItemsList.razor`**
  - **Parameters:** `[Parameter] Character Character`, `[Parameter] List<GearSetDefinition> SetDefs`, `[Parameter] EventCallback Changed`.
  - **Section:** collapsed header "All items" (a plain clickable header, not MudExpansionPanels). The index is built on first open.
  - **Header controls:**
    - a native `<input type="search">` with a 250 ms debounce (`System.Threading.Timer`, or a `CancellationTokenSource` plus `Task.Delay`, then `InvokeAsync(StateHasChanged)`)
    - slot toggle buttons
    - a native `<select>` for status
    - "Showing N of M"
  - **Body:** `<Virtualize Items="_filtered" ItemSize="40">`. Each row is one line: `<img>` icon (same icon URL helper as the set panels), base name, and a horizontally scrolling chip strip.
  - **Chips:** `<button class="cc-own-chip cc-own-@status">` with the variant suffix as its label (the full name when it's the base), and a title attribute holding the full name.
  - **Click:** `CharacterState.CycleOwnership(Character, name, SetDefs)`, then `await CharacterState.SaveAsync()`, then `Changed.InvokeAsync()`, so the set panels re-render.
  - **CSS:** chip colors match the set panel MudChip colors (Wanted = warning, Working On = info, Owned = success, Untracked = default). Row height is fixed at 40 px.
- [ ] **Step 4: Run them and watch them pass**, then run the full suite.
- [ ] **Step 5: App check.** Run the local site (`.claude/launch.json`) and open Characters → Gear → All items.
  - Typing "nyame" or "r20b" finds the rows.
  - The Back chip works.
  - Marking a chip updates the set panel.
  - Measure the long-task time for 5 keystrokes with a PerformanceObserver: it should be under 200 ms in total.
  - Take before/after screenshots.
  - Optimize with the filter on: the result uses only marked items, and the empty-slot warning shows.
- [ ] **Step 6: Commit** `feat(gear): All items list on the Gear tab`
