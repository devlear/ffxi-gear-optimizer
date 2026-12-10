# Spike: an exact bound for weapon-skill damage

**Date:** 2026-12-09. **Branch:** `spike/ws-bound` (throwaway). **Serves:** "The search" and "Running in the browser" in `2026-12-09-unified-optimizer-design.md`.

**Verdict: FAIL.** No search finished within its budget, in any configuration, for either case. On desktop the best configuration would need weeks (SAM) to years (WAR) single-threaded. In the browser an engine call is about 36× slower. The node bound is about 2× the real optimum at the root and prunes nothing above the 8th of 10–12 pools. Step 2 should not go ahead on this design without a decision from the user (see "What this means").

## Inputs

| | Case 1 | Case 2 |
|---|---|---|
| Character | WAR/SAM 99, ML 0, JP 0, capped merits (the `BuildInputs` default) | SAM/WAR 99, ML 0, JP 0 |
| Weapons (fixed) | Naegling + Blurred Shield +1 | Masamune + Utu Grip (the unaugmented `Masamune` entry, not `Masamune R15`) |
| Ranged, ammo | empty (fixed) | empty (fixed) |
| Weapon skill | Savage Blade at 1000 TP | Tachi: Fudo at 1000 TP |
| Buffs, debuffs | none (a new `OptimizerState`) | none |

- **Target: Apex Bat** (Lv 135, DEF 1338, EVA 1224). This is a substitute: `enemies.json` has only three enemies (DEF 1338, 1530 and 1704), and none is in the 1,000–1,300 range. Apex Bat is the nearest.
- **Gear:** every item for the main job from the builder's gear lists (filtered by job and `CanEquipIn`, as `GearBuilderService` does). No availability filter. Every item mapped to the engine's catalog; none was missing.

## What was built

`FFXIGearOptimizer.Core/Spike/WsBoundSpike.cs`, the `/spike` page and an explicit desktop test harness (`FFXIGearOptimizer.Tests/Spike/WsBoundSpikeRun.cs`). All of it lives only on the spike branch.

- **Pools:** body, legs, head, hands, feet, neck, waist, back, then ears and rings. Ears and rings are pair pools, or two single-slot pools under (c). Each pool includes the empty choice. Blockers (Onca Suit, cloaks) come before the slots they block. Reward groups and `AreExclusive` are respected.
- **Keys:** every summed gear key the engine reads (`GearKeys.ByName`, read by reflection) plus raw `ftp`. Each item's key vector is its raw numbers, plus its ear2 slot stats in ear2. Its item effects are resolved for this WS and converted into keys: fTP goes to `ftp`, WS-phase accuracy to `Weapon Skill Accuracy`, and the other stats to the matching key. No armor in the data has a raw `WSC` array.
- **Dominance:** within a pool, B is dropped when some A has at least as much of every key and holds every set B belongs to. A must have no exclusivity group and block no slot. An item with an item effect is never dropped. Pair pools use the builder's k = 2 rule (two dominators with different names).
- **Order:** best first within a pool, by the engine's WS damage of the fixed weapons plus that choice alone.
- **Node bound:** see the next section.
- **Leaf:** `EngineCalculator.WsCore` on the real engine `GearSet`. This is the same code path as `ComputeWs`, minus the name lookup. The best set is re-checked through the public `ComputeWs`, and every run's figure matched.

## How the bound works

1. Before the search, for each depth k: per key, sum over pools k…n of the largest value any choice in that pool has (≥ 0, because the empty choice is in every pool). Then add, for every set with a member in those pools, the largest value of that key over all of the set's tiers. Set tiers are read by reflection from the engine's `ItemCatalog.Sets`.
2. That vector becomes one synthetic engine `Item`, built with the internal constructor `Item(string, int, ItemFamily, Dictionary<string, JsonElement>)` by reflection. Its family is that of pool k's first slot. It is not in the item-effect catalog, so it carries no effects. Everything it needs to carry for these WSs is a plain key.
3. At a node of depth k, the synthetic item goes into pool k's first (empty) slot. `WsCore` is called on the chosen items plus the synthetic item, and the branch is cut when the result is ≤ the best leaf so far.

The synthetic items are fixed per depth, so a bound costs exactly one engine call. That call costs the same as a leaf: about 0.017 ms on desktop and 0.61 ms in the browser.

## Tightenings tried

- **(a)** Best-first by bound: compute every child's bound, visit the children in bound order, and stop at the first one ≤ best.
- **(b)** Dominance only on the keys the WS reads: the WS's WSC attributes, STR, DEX, Attack, Accuracy, Weapon Skill Accuracy, the weapon's skill, WSD, Crit Rate, Crit Damage, DA/TA/QA, DA/TA Damage%, Double Damage%, OA2–OA8, PDL, TP Bonus, `ftp` and Fencer. Fencer was added because the probe showed it changes Savage Blade's damage.
- **(c)** Extra: split each pair pool into two single-slot pools, so the second earring and ring get their own bound. A symmetry rule keeps one order per pair unless an item has slot stats.
- **(d)** Extra: seed the incumbent with the Hill Climb's damage. This is still exact: the search then proves that no set beats it.

## Numbers (desktop, single thread, 120 s budget per run)

Measured with `dotnet test --filter FullyQualifiedName~WsBoundSpikeRun -- xUnit.Explicit=only` on a 6-core machine (Debug build). Pools are shown as before → after dominance. "Completed" was **no** for every run.

### WAR, Savage Blade

| Mode | Pools after dominance | Nodes | Leaves | Bound evals | ms/bound | Best (at stop) | Deepest cut |
|---|---|---|---|---|---|---|---|
| baseline | 103/89/110/87/88/92/117/78, ears 10,391 pairs, rings 20,959 pairs | 6.88 M | 6.86 M | 20.8 k | 0.0175 | 11,571 | depth 9 only |
| (a) | same | 6.88 M | 6.88 M | 31.9 k | 0.0172 | 11,571 | none |
| (b) | 28/29/30/26/27/20/37/14, ears 565, rings 1,046 | 6.83 M | 5.93 M | 0.91 M | 0.0174 | 11,571 | depth 8–9 |
| (a)+(b) | same | 5.88 M | 5.87 M | 0.90 M | 0.0176 | 11,571 | none |
| (b)+(c) | ear1/ear2 31, ring1/ring2 47 | 6.34 M | 0.81 M | 5.53 M | 0.0180 | 11,571 | depth 9–11 |
| (b)+(c)+(d) | same | 6.57 M | 0 | 6.57 M | 0.0176 | 13,239 (seed) | depth 8–11 |
| (a)+(b)+(c)+(d) | same | 0.24 M | 0 | 6.57 M | 0.0176 | 13,239 (seed) | none |

- Root bound: 25,902 (pair pools) or 29,594 (split pools), against a best known of 13,239. The bound is about 2.0–2.2× too high.
- Hill Climb: 13,239 in 2.1 s.

### SAM, Tachi: Fudo

| Mode | Pools after dominance | Nodes | Leaves | Bound evals | ms/bound | Best (at stop) | Deepest cut |
|---|---|---|---|---|---|---|---|
| baseline | 89/66/82/76/64/101/115/78, ears 10,682 pairs, rings 20,146 pairs | 8.36 M | 8.36 M | 425 | 0.0161 | 6,435 | none |
| (a) | same | 8.35 M | 8.35 M | 11.3 k | 0.0142 | 6,435 | none |
| (b) | 22/22/18/22/21/27/34/10, ears 466, rings 673 | 7.49 M | 5.89 M | 1.60 M | 0.0159 | 6,435 | depth 8–9 |
| (a)+(b) | same | 5.87 M | 5.85 M | 1.59 M | 0.0159 | 6,435 | none |
| (b)+(c) | ear1/ear2 28, ring1/ring2 38 | 7.15 M | 0.38 M | 6.77 M | 0.0160 | 6,435 | depth 9–11 |
| (b)+(c)+(d) | same | 7.43 M | 0 | 7.43 M | 0.0156 | 7,483 (seed) | depth 7–11 |
| (a)+(b)+(c)+(d) | same | 0.36 M | 0 | 7.37 M | 0.0158 | 7,483 (seed) | none |

- Root bound: 15,669 (pair pools) or 17,970 (split pools), against a best known of 7,483. The bound is about 2.1–2.4× too high.
- Hill Climb: 7,483 in 2.0 s.

### Time to finish (estimates)

- **What limits the search is the number of nodes, not the cost of an engine call.** With the best configuration, (b)+(c)+(d), nothing is cut above the 8th pool (WAR) or the 7th pool (SAM). The tree above that level is complete:
  - **WAR:** 28·29·30·26·27·20·37 ≈ 1.3 × 10^10 nodes at the back pool, visited at about 270/s. That is about 5 × 10^7 s, or roughly 1.5 years, on one desktop core.
  - **SAM:** 22·22·18·22·21·27·34 ≈ 3.7 × 10^9 nodes, at about 1,500/s. That is about 2.5 × 10^6 s, or roughly a month.
- These figures assume pruning stays the same in later subtrees. They are orders of magnitude over the threshold, not precise numbers.
- **Browser:** multiply by about 36 (next section). Dividing by (cores − 1) = 5 workers changes nothing.

### Browser measurement (partial)

- The local preview (`site`, port 5230) was run with `/spike?modes=bc&budget=60&case=WAR&hc=0` in the desktop app's built-in browser. The Browser pane was hidden during the run, so timings may be pessimistic.
- `navigator.hardwareConcurrency` = **6**.
- WAR (b)+(c): 93,445 nodes in 60 s. **0.61 ms per engine call** (0.63 ms per bound evaluation), against 0.017–0.018 ms on desktop: about 36× slower. Setup took 4.8 s.
- The page prints a "worker estimate" as single-thread time ÷ 5. For a run that was stopped by its budget, that figure only restates the budget: it is not a completion estimate.
- The seeded and Hill Climb runs were not measured in the browser. In a hidden tab the cooperative Hill Climb yields through `Task.Delay(1)`, which the browser throttles, so it barely progressed. The controller should re-run `/spike?modes=base,a,b,ab,bcd&budget=120` with the pane visible if browser numbers are wanted for every mode.
- The gate does not depend on these numbers: desktop already fails by orders of magnitude.

## Sanity floor (Hill Climb)

- In every unseeded run the spike's best at the time limit (WAR 11,571, SAM 6,435) was **below** the Hill Climb's (13,239 and 7,483). The first descent goes into Onca Suit (best "alone" on the body, but it blocks legs), and the search never left that subtree. This is a timed-out search, not a wrong bound.
- In the seeded runs nothing beat the Hill Climb in 120 s, so the spike's best = Hill Climb's (spike ≥ hill climb: true).
- No search finished, so whether the Hill Climb's set is optimal is unproven for both cases.

## Monotonicity probe

- Method: on the best set (the Hill Climb's set in the final run, Onca-based sets in earlier runs), +1…+50 of every key any pool item has, in steps of 1, on a cloned set-free and effect-free item (the back piece) or an empty slot.
- **Violations: none**, in either case, in any run. WS damage never decreased for any key.
- So no key needs to leave dominance or be bounded differently for these two WSs. Physical WSs whose formulas involve caps were not tested. Neither were hybrid or magical WSs (spell-like dSTAT and magic accuracy) or ranged WSs.
- Keys that changed damage at the Hill Climb's set:
  - **WAR:** STR, DEX, MND, Accuracy, Attack, DA, TA, QA, WSD, TP Bonus, Sword Skill, Weapon Skill Accuracy, ftp.
  - **SAM:** STR, DEX, Accuracy, Attack, DA, TA, QA, WSD, TP Bonus, Great Katana Skill, Weapon Skill Accuracy, ftp.
  - At the Onca-based set, Fencer also changed WAR's damage; that is why it is in (b).
- Every key that changed damage is inside the narrowed set (b). The probe checks only the sets it ran on, so (b) is safe there, not proven safe in general.

## Unboundable items

These 10 items are kept in every pool (never dropped by dominance), for both cases:

- **Obis** (Hachirin-no-Obi, Karin, Hyorin, Furin, Dorin, Rairin, Suirin, Korin, Anrin): forced day/weather.
- **Orpheus's Sash:** affinity.

For each one, the damage of the real item alone was compared with a synthetic copy of its key vector (no effects). They were equal for both WSs: these effects only touch magic damage, so the bound stays exact for physical WSs. They would matter for hybrid and magical WSs.

The other armor effects in the data are bounded through keys:

- Fotia Gorget and Fotia Belt: fTP.
- Elemental gorgets and belts: fTP plus WS-phase accuracy.
- Twilight Cape: day/weather bonus. It has no effect on these WSs.

## What this means

- **The approach as designed fails the gate.** Per-key "best any remaining item could add" is about 2× the real optimum at the root, because no single set has every slot's best value of every key at once. With 10–12 gear pools of 20–40 survivors each, a bound that loose prunes only in the last three or four pools.
- **Engine speed is not the problem.** At 0.017 ms per call the desktop already makes 50–60 k engine calls a second. The node count is the problem.
- None of the tightenings fixes it:
  - **(a)** reduces visited nodes but spends one engine call per child.
  - **(b)** shrinks pools 3–4× and the pair pools 20×; it is the most useful step.
  - **(c)** moves cuts one level up.
  - **(d)** gives a good incumbent immediately but does not change the bound.
- Options to bring to the user:
  1. **A much tighter bound.** For example, per-slot best-of-the-WS's-damage-gradient bounds with a proven-concave or monotone surrogate, or Lagrangian bounds. This is research, with no guarantee it gets within reach.
  2. **Exactness only on a small candidate set.** Narrow each slot to its top few items by the engine's damage gradient (as the hill climb's narrowing does), then search exactly within that. The result is "best within the narrowed pools", not proven optimal.
  3. **Drop "proven best" for engine goals.** Run the Hill Climb (2 s, already in workers), optionally followed by a bounded local search. Label the result "Best found". The design already has this label for unboundable effects.

## Reproducing

- **Desktop:** `SPIKE_BUDGET_S=120 SPIKE_MODES=base,a,b,ab,bc,bcd,abcd dotnet test FFXIGearOptimizer.Tests --filter FullyQualifiedName~WsBoundSpikeRun -- xUnit.Explicit=only` (optionally `SPIKE_CASE=WAR|SAM`, `SPIKE_OUT=<file>`).
- **Browser:** start the `site` preview and open `/spike?modes=base,a,b,ab,bcd&budget=120&auto=1`.
- **Modes:** `base`, or a combination of the letters a, b, c, d.

## Peel and search

The user's idea, tested on the same branch with the same inputs and the same two cases:

1. Run the Hill Climb on the full gear list.
2. Remove every item its set uses from the list. The Hill Climb's `ExcludedItemNames` matches by `Name`, so this removes every augment path of that item too.
3. Repeat for R rounds.
4. The pool for each slot is the items the rounds put there, plus the empty choice. Weapons stay fixed.
5. Run the exact search over those pools with (b) dominance, (c) split pairs and (d) the best round as the seed.

Hard limit: 150 s per run for setup, rounds and search together. Desktop numbers are single-thread, Debug build. "Regular HC" is round 1: one normal Hill Climb on the full list.

| Case | R | Rounds (s) | Pools before → after dominance (body, legs, head, hands, feet, neck, waist, back, ear1/2, ring1/2) | Search nodes | Bound evals | Search (s) | Total (s) | Completed | Regular HC (round 1) | Best round | Peel + search | Difference | Slots changed |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| WAR | 10 | 19.3 | 11→7, 10→5, 11→6, 11→6, 11→8, 11→7, 11→10, 11→9, 20→16, 21→19 | 7.38 M | 7.20 M | 130.4 | 150.0 (stopped) | no | 13,239.37 | 1 | 13,239.37 | 0 (0.00%) | none |
| WAR | 5 | 10.7 | 6→3, 6→3, 6→4, 6→4, 6→4, 6→4, 6→6, 6→5, 11→8, 11→11 | 457.5 k | 439.1 k | 8.3 | 19.0 | yes | 13,239.37 | 1 | 13,239.37 | 0 (0.00%) | none |
| WAR | 3 | 7.5 | 4→3, 4→3, 4→3, 4→4, 4→2, 4→3, 4→4, 4→3, 7→7, 7→7 | 36.5 k | 34.2 k | 0.7 | 8.3 | yes | 13,239.37 | 1 | 13,239.37 | 0 (0.00%) | none |
| SAM | 10 | 16.6 | 11→7, 10→7, 11→5, 11→6, 11→6, 11→10, 11→10, 11→6, 20→15, 20→17 | 8.09 M | 8.02 M | 133.4 | 150.0 (stopped) | no | 7,483.10 | 1 | 7,483.10 | 0 (0.00%) | none |
| SAM | 5 | 9.3 | 6→4, 6→4, 6→2, 6→3, 6→4, 6→5, 6→6, 6→4, 11→11, 11→11 | 467.6 k | 456.1 k | 7.3 | 16.6 | yes | 7,483.10 | 1 | 7,483.10 | 0 (0.00%) | none |
| SAM | 3 | 6.1 | 4→3, 4→3, 4→2, 4→3, 4→2, 4→3, 4→4, 4→3, 7→7, 7→7 | 19.5 k | 18.0 k | 0.3 | 6.5 | yes | 7,483.10 | 1 | 7,483.10 | 0 (0.00%) | none |

- **Slots changed:** the exact set's Regal Ring and Cornelia's Ring are in swapped ring slots compared with round 1. That is the same set, so the table shows "none".
- **Item origin:** every item of every exact result came from round 1.
- **Round damage:** after round 1, each round was lower:
  - WAR: 13,239, 9,944, 8,033, 7,425, 6,618, 6,160, 6,065, 5,529, 5,349, 5,129.
  - SAM: 7,483, 5,960, 5,065, 4,703, 4,118, 3,833, 3,532, 3,351, 3,233, 3,078.
- **Browser:** not measured. The Browser pane was hidden, and in a hidden tab the cooperative Hill Climb's `Task.Delay(1)` yields are throttled: R = 3 for WAR was still in round 1 after about 95 s, and I stopped it. With the pane visible:
  - The Hill Climb rounds use the worker pool.
  - The exact step costs about 36× its desktop time: R = 3 about 25 s (WAR) and 11 s (SAM); R = 5 about 300 s and 260 s. These are estimates from the 0.61 ms browser engine call measured above.
  - This still has to be measured with the pane visible.

**Verdict:**
- **Desktop:** R = 3 and R = 5 finish well inside 2 minutes (R = 3 in under 10 s). R = 10 does not finish in 150 s.
- **Browser:** probably only R = 3 finishes under 2 minutes (an estimate, not measured).
- **Quality:** the exact step did not beat round 1 in any run. In both cases the regular Hill Climb's set is already the best set within the peeled pools, so for these two cases peel-and-search adds proof within those pools but no damage.
