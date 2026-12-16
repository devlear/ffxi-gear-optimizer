# Limbus ranks, Ignore button and gear search lag — design

## Why
A COR/DNC Magic Accuracy optimize equipped mostly Clemency R30, which takes a long time to get. The R0 pieces are easy to
get. The optimizer needs to know which Limbus rank you have, and you need a quick way to say "not this item" on any result.
The gear browser's search box also freezes the screen for a few seconds while typing.

## Goals
1. Limbus gear on the Characters > Gear tab, per piece, with R0 and R30 chips.
2. An Ignore button on optimizer results, so the next run doesn't pick that item.
3. Typing in the gear browser's search box stays responsive.

## Non-goals (later, in this order)
- R15, R20 and R25 Limbus stats (needs BG Wiki data per rank).
- All ~7,500 items on the Gear tab (needs a decision on what the inventory filter does with unmarked items).

## Approaches considered (item 1)
- **A. Limbus sets on the Gear tab, per piece (picked).** Matches how Limbus is upgraded: one piece at a time. Works
  through the existing "Limit gear to character's inventory" filter.
- B. One "Limbus rank" setting on the Odyssey tab, like the Odyssey and Nyame ranks. One click and always applied, but it
  can't show mixed ranks. Not picked.

## Design
### 1. Limbus sets on the Gear tab
- Add five sets to `FFXIGearOptimizer.Data/StaticData/gear-sets.json`: Clemency, Duty, Indomitable, Revelation, Sworn.
  Each piece has two variants: the base item (R0) and `<name> (R30)`. That's 25 pieces from `gear_overrides.json`.
- A piece is upgraded in place, so someone with R30 Clemency Kote has no R0 Kote. The Limbus sets get
  `"oneRankOwned": true` in `gear-sets.json`: marking one rank of a piece Owned removes Owned from its other rank.
  Wanted and Working On aren't touched, so "own R0, working on R30" still works.
- The Gear tab, the GearSwap scan and the inventory filter already read this file. With the filter on, an unmarked
  or replaced rank is excluded, the same as the other 20 sets.
- The GearSwap scan finds the base name in lua files, so it marks R0 Owned. If you have R30, mark R30 Owned once and
  R0 is cleared; a later scan doesn't re-add R0 when another rank of that piece is already Owned.

### 2. Ignore button
- Each row in the result's "Changed slots" list gets an Ignore button next to the new item.
- Ignored items are saved on the character (`Character.IgnoredItems`, a list of item names). With no character
  selected, they're kept in `OptimizerState` for the session only.
- Ignored items are always excluded from the optimizer, whether or not the inventory filter is on. They're added to the
  request's `ExcludedItemNames`, so the hill climb workers get them too.
- The Optimize panel shows "Ignored (N)" with a chip per item; clicking a chip's × un-ignores it.
- Ignoring doesn't rerun the optimizer and doesn't change the shown result.
- My call: only changed slots get the button. Ignoring an item that's already equipped and kept isn't covered.

### 3. Gear browser search lag
- Measure first: time a keystroke in the browser with the full list, and find where the time goes (filtering,
  `ToList()` on every render, the list re-rendering, or something outside the browser re-rendering).
- Fix that cause. Target: each keystroke updates the list in well under 100 ms on the WASM site.

## Tests
- Gear sets: the five Limbus sets load, and every variant name exists in the gear data.
- One rank owned: marking R30 Owned clears R0 Owned (and the reverse); Wanted/Working On stay; a scan doesn't re-add R0
  when R30 is Owned; sets without the flag behave as today.
- Ignore: an ignored item is in the request's excluded names with and without the inventory filter; un-ignoring removes
  it; it's saved with the character.
- Search: before and after timings in the PR, plus the existing test suites.
