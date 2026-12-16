# Gear tab: All items list, and an inventory filter for every slot

## Why

The Gear tab only lists the 25 sets, so a character can't mark most of what they own. "Limit gear to character's inventory" therefore only filters set pieces: every other item is treated as owned. This is piece 1 of the InvDump work. Piece 2 is the InvDump import button, which marks items Owned, and piece 3 is custom augmented items. Both build on this list.

## Goals

- Every item (8,847 entries, 7,613 base items) can be found and marked on the Gear tab.
- With the inventory filter on, the optimizer uses only marked items in every unlocked slot.
- The Gear tab stays responsive while typing or filtering.

## Non-goals

- The InvDump import and custom augments (pieces 2 and 3).
- Changing the 25 set panels. They stay exactly as they are (the user chose layout B).

## Approaches

- **A. One searchable list that replaces the set panels.** Rejected: the user wants to keep the set view.
- **B. Keep the set panels and add an "All items" list below them.** Chosen by the user. Set pieces appear in both places. Both views use the same ownership data, so marking an item in one updates the other.

## Design

### All items list (`CharacterGearTab.razor`, new child component `AllItemsList.razor`)

- An "All items" section below the set panels, collapsed until opened, so the tab loads as fast as today.
- **Controls:**
  - A search box: case-insensitive substring on the base name and every variant name, debounced by about 250 ms.
  - Slot chips: Head, Body, Hands, Legs, Feet, Neck, Waist, Ear, Ring, Back, Ammo, Ranged, Weapons, Shield/Grip. None selected means all slots.
  - Status filter: All, Owned, Working On, Wanted, Untracked. A row matches when any of its variants has that status. A row matches Untracked when none of its variants is tracked.
  - A count: "Showing N of 7,613".
- **Rows:**
  - One row per base item, grouped by `SetBonuses.BaseName` ("Cichol's Mantle (TP)" → "Cichol's Mantle"), with icon and base name.
  - One chip per variant. An item with no variants gets a single chip for itself.
  - Clicking a chip calls the existing `CharacterState.CycleOwnership(...)` (untracked → Wanted → Working On → Owned → untracked; the one-rank-owned rule applies) and then saves.
- **Speed:**
  - The index (base name → variants, slot, icon) is built once per page visit.
  - Rows use `<Virtualize>` with a fixed row height. Chips sit on one line and scroll horizontally, so every row has the same height.
  - Chips are plain `<button>`s with CSS colors, not MudChip. MudBlazor controls are used only in the header.
  - Filtering is plain LINQ over the index on each debounced change.

### Inventory filter for every slot (Core)

- `OptimizationRequest` and `BuilderRequest` gain `List<string>? IncludedItemNames = null`. Null means no limit. A list means only those names are candidates in unlocked slots.
- `GearCandidates.For(...)` takes a matching `HashSet<string>? included` and keeps an item only if `included` is null or contains its name. It is applied together with the existing exclusions and availability.
- **Engine path:** the `OptimizationService` seed clears an unlocked slot whose seeded item isn't included, the same way it clears excluded items today.
- **Locked slots are never filtered**, on both paths.
- `GearExclusions.Build` returns `GearFilter(List<string>? Excluded, List<string>? Included)`:
  - **Included:** with the filter on and a character active, the character's items with a chosen status. Otherwise null.
  - **Excluded:** the ignored items only. The old "unmarked set variants" rule is now covered by Included and is removed.
- Workers receive the new field. `HillClimbWireTests` is extended to cover it round-tripping.

### Clear messages

- **Nothing marked.** If the filter is on and the active character has no items with the chosen statuses, the optimizer panel shows "No gear is marked Owned (or the statuses you ticked) for <name>. Mark items on the Gear tab, or turn off Limit gear to character's inventory." and does not run.
- **Empty slots.** When the filter leaves an unlocked slot with no candidates, the result warnings say "No marked items for: Ammo, Ranged". Those slots stay empty.
- **One-time notice.** The first time the filter is on for a character that only has set items marked, a notice says that the filter now applies to all slots and links to the Gear tab.

### GearSwap scan

- `ApplyScanResults` marks any known gear item found in the GearSwap files, not just set variants. It keeps the one-rank-owned skip.
- This is my call: without it, a user would have to mark hundreds of items by hand before the InvDump import exists.

## Left to the builder

- Exact CSS, chip colors (reuse the set panel's Wanted/Working On/Owned colors), and the row height.
- Which slot each `GearItem` belongs to, taken from its source file or `Slot` field, whichever the model already exposes.

## Tests

- **`GearExclusionsTests`:**
  - Included holds the marked names.
  - Excluded holds only the ignored names.
  - Both are null when the filter is off.
- **`GearCandidates`:** only included items are candidates. Included null means everything.
- **`OptimizationServiceTests`:**
  - A seeded item that isn't included is replaced in an unlocked slot.
  - A locked slot keeps its item.
- **`GearBuilderService`:** included-only candidates are used, and locked slots are untouched.
- **`HillClimbWireTests`:** `IncludedItemNames` round-trips.
- **`CharacterStateTests`:** the scan marks a non-set item and still applies the one-rank skip.
- **App check, with screenshots:**
  - Search, slot and status filters work.
  - Typing doesn't freeze the page (measure the long-task time, as was done for Find a stat).
  - An optimize run with the filter on uses only marked items.
