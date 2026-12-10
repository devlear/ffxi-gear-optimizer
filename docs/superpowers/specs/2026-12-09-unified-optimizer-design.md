# One optimizer for the Command Center

Date: 2026-12-09. Status: approved; revised the same day after the spike (see "Revision after the spike").

## Revision after the spike

The spike (`2026-12-09-unified-optimizer-spike.md`) showed an exact search can't prove the best set for engine goals in reasonable time. The optimistic bound is about 2× the real optimum, so the search barely prunes: an estimated 1.5 years for WAR Savage Blade and 1 month for SAM Tachi: Fudo on one desktop core, against a 2-minute limit. A second test showed the regular Hill Climb is already strong. Up to 10 rounds of re-running the Hill Climb without the items earlier rounds used, followed by an exact search over all the rounds' items, never beat the first Hill Climb set in either case.

**The user's decision:** engine goals (WS Damage, Spell Damage, Time to TP) use the **plain Hill Climb**, labelled **"Best found"**. Stat-only runs keep the exact search and its **"Proven best"** label. Where this section and the rest of the document disagree, this section wins:

- **Goal 4** ("an exact search for every goal") now covers stat-only runs only. A run with an engine goal is a Hill Climb run.
- **"The search", items 1–6 and the bound** apply to nothing now. Items 7 (fixed context) and 8 (ignored and locked slots) still apply to both searches.
- **The `PlayerStats` erratum isn't needed.** The Hill Climb evaluates real sets only, and the adapter already computes time to TP (`EngineCalculator.ComputeTp`).
- **Requirements in a Hill Climb run** must be met before anything else, as in the exact search. The Hill Climb compares sets by shortfall on requirements first, then the goals in priority order, using the same `GoalEvaluator`. It doesn't use weights. If it ends without a set that meets every requirement, the result says "No set found that meets: …".
- **Browser:** Hill Climb runs keep using the existing Web Worker pool. Stat-only runs keep their current path.
- **Outcome chips:** "Proven best" (exact search, finished), "Best found" (Hill Climb finished, or an exact search that ended unproven) and "Best found (stopped)" (the user pressed Stop). The Hill Climb has no time limit: it runs until no move improves the set (user decision, 2026-12-10).
- **Removal (step 6)** removes the old Hill Climb *panel* (`OptimizationCommandRow.razor`) and its weighted goal model. The Hill Climb search core and its workers stay, driven by the new goal model.
- **Delivery order (replaces the list below):**
  1. Spike (done).
  2. Catalog and goal model (unchanged), without the erratum.
  3. Engine goals WS Damage and Spell Damage, run by the Hill Climb on the shared goal model (requirements first, then priorities), with workers.
  4. Time to TP as an engine goal, from `ComputeTp`.
  5. One panel.
  6. Remove the old Hill Climb panel and weights.

## Why

The Command Center's Optimize panel has two tabs, **Hill climb** and **Builder**, that both pick gear. Users have to know which to use, and they describe goals differently (weights in one, requirements and priorities in the other). Having to choose is confusing. The user wants one optimizer that:

- meets every hard requirement that is set, then pushes the goals as high as they go, in priority order;
- **guarantees the best set**, and shows a detailed result (as the Builder does today);
- is accurate where accuracy matters:
  - **WS damage** and **Magic Burst** damage: the engine's real damage figure, not a stat estimate;
  - **TP**: the engine's time to reach the target TP;
  - **everything else** (defense, Fast Cast, SIRD, …): quick, exact stat totals.

Longer runs are fine. A run shows the best set found so far and has a Stop button. There is no deadline; correctness beats speed of delivery.

## Goals

1. One Optimize panel, no Hill climb / Builder choice.
2. One goal model: requirements (`AtLeast` / `AtMost`) and prioritized goals (`Maximize` / `Minimize`), as the Builder has today. No weights.
3. New goals the engine computes:
   - **WS damage**: the selected weapon skill at the selected TP, against the selected target.
   - **Spell damage**: the selected spell, with Magic Burst when that switch is on.
   - **Time to TP**: seconds to reach the target TP from 0, in melee, against the selected target. Minimized. The engine already computes it (`MeleeRoundResult.SecondsToTarget`); what's missing is a way to run the melee round on bounded stats (see The search).
   - **Cast time** and **Recast**, as the Hill Climb has them today (`SpellTiming`), so no Hill Climb goal is lost. These are app-side formulas over gear stats and are bounded like stat goals.
4. An exact search for every goal: the result is proven best unless the run is stopped, times out, or uses gear whose effects can't be bounded, and says which.
5. Stat goals stay as fast as the Builder is today.
6. The search can return more than one set, so a later "best X alternatives" panel needs no change to it: it takes a count K (default 1) and keeps the top K sets in the same order as the best; with K > 1 it prunes against the K-th best. Only K = 1 is used in this work.
7. The Hill Climb is removed once the new optimizer covers its goals.

## Non-goals

- The "best X alternatives" panel itself (a follow-up).
- **Weighted blends.** The user accepted losing the Hill Climb's weights (for example "Attack 3, Accuracy 1"): goals are requirements plus a priority order only.
- The desktop app's layout beyond what the shared components give it.

## Anti-goals

- A "best" label on a set that isn't proven best. If any part of the search can't prove its bound, the result says "best found", never "best".
- A UI that freezes during a long run.
- Any edit to `FFXIGearOptimizer.Engine/` or `FFXIGearOptimizer.Engine.Tests/`. Engine gaps become spec errata (see Constraints).

## How the two optimizers work today

- **Hill climb** (`OptimizationService`, `HillClimbEvaluatorCore`, `EngineHillClimbStats`, UI `OptimizationCommandRow.razor`): weighted goals with optional floors; presets Tanky, Damage, WS Damage, Nuke. It evaluates each candidate set with the engine (`EngineCalculator`), so it can score WS damage, spell damage and cast/recast time. In the browser, large batches run in Web Workers (`WorkerPoolHillClimbEvaluator`, `FFXIGearOptimizer.UI.Wasm.Worker`). Local search: no guarantee. `CandidateNarrower` drops dominated items first.
- **Builder** (`GearBuilderService`, `CandidatePools`, `BranchAndBoundSearch`, `GoalEvaluator`, UI `GearBuilderPanel.razor`): requirements plus lexicographic priorities over 24 additive stats (`BuilderStatCatalog`, healing and defense leaning), with set bonuses (`BuilderSetBonuses`). Exact branch-and-bound over per-slot candidate pools; phase A finds a feasible set, phase B optimizes. Multithreaded on desktop; in the browser it runs cooperatively on the page's thread. Result view: proven/stopped, requirements met, per-goal values, changed slots, Apply.
- No TP goal exists today. The engine already computes a melee round (`MeleeRoundCalculator`).

## Approaches considered

- **A. Extend the Builder's exact search to engine goals (chosen).** One search for everything. Engine goals are bounded with optimistic stats so the search can still prove it found the best. Most work; the bounds are the risk.
- **B. One panel, two engines behind it.** Stat goals to the Builder, damage and TP to the Hill Climb. Fastest, but damage and TP results aren't guaranteed and requirements are only penalties. Rejected: the user wants the guarantee.
- **C. B first, then A.** Rejected: it adds work (wiring the Hill Climb into the new panel and teaching it TP) that A throws away, and there's no delivery pressure.

The user picked **A**.

## Design

### Goal model

`StatGoal` stays as it is. The catalog (`BuilderStatCatalog`) grows from 24 stats to **every stat the gear data has**, plus a few combined goals (see "The full stat catalog" below). Stats both optimizers had keep one name each.

Three **engine goals** join the catalog: `WS Damage`, `Spell Damage`, `Time to TP`. They are only offered when their inputs are set (a weapon skill; a spell; a target TP), and only one of these three can be in a run. The engine-computed totals in the catalog (Total Accuracy, Total Magic Accuracy) can sit beside it, for example "WS Damage, with Total Accuracy at least 1,200". Engine goals can be `Maximize` / `Minimize` (Time to TP is `Minimize`) or requirements (for example "Time to TP at most 6 s" with "Physical Reduction at least 50" as the goal).

### The full stat catalog

The user wants nothing missing: recast reduction, magic accuracy, cure potency, resistances and the rest. So the catalog is built from the data, not a hand-picked list.

**Rule.** Every numeric stat key that appears on an item in the gear files (`ammo`, `back`, `body`, `earrings`, `feet`, `grip`, `hands`, `head`, `legs`, `neck`, `ranged`, `rings`, `shields`, `waist`, `weapons`) is a selectable goal. Today that is **288 keys**. Excluded: item facts that aren't stats (`DMG`, `Delay`, `Level`, `Item Level`, `IconId`, `MainHandOnly`, `SubHandOnly`). A test reads the gear files and fails if a stat key has no catalog entry, so new data can't silently go missing.

Each entry says how items combine (sum, or the largest single value as proc chances do today with `StatAggregation.Max`), its default cap where the game has one, and its group in the UI. Groups, with examples from the data:

- **Attributes**: STR, DEX, VIT, AGI, INT, MND, CHR, HP, MP, HP%, MP%.
- **Melee**: Accuracy, Attack, Gear Haste, Store TP, Dual Wield, DA, TA, QA, Crit Rate, Crit Damage, Subtle Blow, Subtle Blow II, Zanshin, Counter, Martial Arts, Kick Attacks, Double Damage%, Regain.
- **Ranged**: Ranged Accuracy, Ranged Attack, Snapshot, Rapid Shot, Double/Triple Shot, Barrage, True Shot, Recycle.
- **Weapon skills**: Weapon Skill Damage, Weapon Skill Accuracy, TP Bonus, PDL, Skillchain Bonus, Elemental WS Damage%.
- **Magic offense**: Magic Accuracy, Magic Accuracy Skill, Magic Attack, Magic Damage, Magic Burst Damage, Magic Burst Damage II, Magic Burst Accuracy, Elemental Bonus (and per element), Occult Acumen, Ninjutsu Magic Attack, Drain and Aspir Potency%.
- **Casting**: Fast Cast, Quick Cast%, the spell-family casting time reductions (Cure, Elemental, Song, Utsusemi, Healing, Enhancing, Enfeebling, Dark, Blue, Stoneskin Spellcasting Time%), the recast reductions (Elemental, Blue, Healing, Ninjutsu Recast% and Song / Ninjutsu Recast (s)), Conserve MP, SIRD.
- **Healing and support**: Cure Potency, Cure Potency II, Cure Potency Received, Cure MP Conversion, Divine Benison, Waltz Potency, Regen, Regen Potency, Regen Duration, Refresh, Enhancing Magic Duration, Phalanx Received, All Songs.
- **Defense**: Defense, Evasion, Magic Evasion, Magic Defense, DT, PDT, MDT, BDT, PDT2, MDT2, Shield Block Rate, Parrying Rate, the absorb/annul chances, Enmity.
- **Resistances**: Fire, Ice, Wind, Earth, Lightning, Water, Light and Dark Resist; Resist All Status and each status (Silence, Charm, Gravity, Amnesia, Stun, Petrify, Bind, Sleep, Paralyze, Slow, Poison).
- **Skills**: every combat, magic and instrument skill.
- **Pet**: every Pet, Automaton, Avatar and Blood Pact stat (61 keys).
- **Job-specific**: the rest (Treasure Hunter, Phantom Roll, Daken, Sneak/Trick Attack Bonus, Fencer, Hasso+ JA Haste, Futae Bonus and so on).

**Combined goals**, for what players actually aim at:

- **Physical Reduction** (DT + PDT + PDT2) and **Magic Reduction** (DT + MDT + MDT2), as the Builder has today, with the game's caps.
- **Cast time** and **Recast** (the Hill Climb's `SpellTiming` goals) for the selected spell: these fold Fast Cast, the spell family's casting time reduction, Gear Haste and the recast reductions into seconds, so "recast timer reduction" is a goal in seconds, not just a list of percentages.
- **Total Magic Accuracy** and **Total Accuracy**, the figures the Stats panel shows, which include skill and the governing attribute, not just the gear stat. These come from the engine, so they are engine goals bounded like the damage goals (below).

**What a goal's value means.** A stat goal's value is the same total the Stats panel shows for that stat, where the panel shows it: the gear sum plus the character's base for this run (jobs, traits, merits, buffs), with that base computed once from the engine at the start of the run because nothing but gear changes during a run. Stats the panel doesn't show are the gear sum.

### The search

The existing branch-and-bound stays the core. For a run with only stat goals nothing changes.

For a run with an engine goal:

1. **Weapons first.** The weapon slots (main, sub, ranged, ammo) change delay, skill type and weapon damage in ways an additive bound can't capture. The search enumerates weapon combinations at the top of the tree (after locks and the weapon skill's allowed weapons cut them down), and runs the rest of the search under each.
2. **Dominance pruning.** For each slot, drop an item when another item in that slot is at least as good on every stat the engine goal reads and every goal and requirement in the run, and has no item effect or set the dropped item has. This is exact for stats the engine's formulas never punish more of (to be confirmed per formula in the spike, below).
3. **Optimistic bound.** At a node, the bound for the engine goal is the engine's formula evaluated on the chosen items' stats plus, for each stat, the best that every remaining slot could add (or the largest single value, for stats that take the max), plus the best set bonus still reachable (as `BuilderSetBonuses` does today). The adapter builds the engine's public input records (`WsAttacker` for WS damage, `SpellCaster` for spells) from those stats and calls the formula. The branch is cut when the bound can't beat the best set so far.
4. **Leaves** are scored with the real engine call on the real set, exactly as the result view and the stats panel compute it.
5. **Item effects** (procs, "occasionally attacks twice", latents) that aren't plain stats are included in the bound by taking each remaining slot's best effect contribution. When the adapter can't bound an effect safely, the item **stays in the search** (the user's choice), the run's result is labelled "Best found", and a warning names the items that blocked the proof.
6. **Requirements on an engine goal** (for example "Time to TP at most 6 s"): the optimistic bound can only prove a branch *can't* meet the requirement; whether a set meets it is decided at the leaf with the real engine call. If phase A ends without a set that meets it and without proving none exists (stopped or timed out), the result says "No set found that meets: …" rather than "impossible".
7. **Fixed context.** Everything that isn't gear (jobs, levels, merits, party buffs, debuffs, target, weapon skill, TP, spell, Magic Burst) is read once when the run starts and doesn't change during it. Changing them while a run is going has no effect on that run.
8. **Ignore Main/Sub and Ignore Ranged** keep the currently equipped items in those slots, so those slots aren't enumerated. Locked slots aren't enumerated either.

`Time to TP` needs the melee round on optimistic stats, but `MeleeRoundCalculator.Compute` takes `PlayerStats`, whose constructor is internal. That needs an engine spec erratum (a public way to run the melee round on given stat values, or an equivalent input record), fixed in the clean room before TP mode is built. No erratum is filed yet: drafting it is part of step 2, so the clean agent can work while steps 2 and 3 are built.

### Running in the browser

Engine evaluations cost about 0.2 ms on desktop and roughly 10× that in the browser, so engine runs can't stay on the page's thread. The search's top-level tasks (weapon combinations, then first-pool choices, as `MakeTasks` splits them today) go to the existing Web Worker pool, which already boots Core and Data. Workers report their best set and node counts; the page merges them, shares the best bound back so workers prune with it, and shows progress every 250 ms as now. Stat-only runs keep today's cooperative path. Desktop runs the same search, engine goals included, on the thread pool.

Sharing the bound across workers makes node counts vary from run to run, but **the chosen set must not**: ties are broken by the existing full order (shortfall, objectives, empty slots, then item names), so every run on the same inputs returns the same set. Tests assert the set, not node counts.

### The panel

One **Optimize** tab replaces Hill climb and Builder (Party & buffs stays). Its layout follows today's Builder panel:

```
Presets: [Tanky] [TP] [WS Damage] [Nuke] [WHM Cure] [WHM Idle] [WHM Enhancing] [Clear]
[ ] Show active only   [x] Ignore Main/Sub   [x] Ignore Ranged          [ Optimize ]
Goals: (catalog list, each with Off / At least / At most / Maximize / Minimize, value, priority)
Engine goal: WS Damage  (uses Weapon skill: Savage Blade, TP 1000, Target: Apex Bat)
```

While running: best set so far, its goal values, nodes checked, time, and Stop. Result: today's Builder result view, with the engine goal shown like any other goal, and an outcome chip of "Proven best", "Best found" or "Best found (stopped)".

Presets: the Builder's three WHM presets stay. The Hill Climb's become requirement-and-priority presets: Tanky (PDT and MDT at least 50, then HP), TP (minimize Time to TP), WS Damage (maximize WS Damage), Nuke (maximize Spell Damage with Magic Burst). Exact preset contents are the builder's call, stated in the plan.

### Removal

When the new panel covers every Hill Climb goal and its tests pass, the Hill Climb goes: `OptimizationService` and `HillClimb*`, `OptimizationCommandRow.razor`, the worker evaluator's hill-climb protocol, and their tests. The Web Worker pool stays, carrying search tasks.

## Constraints

- Engine is clean room: never edit `FFXIGearOptimizer.Engine/` or `FFXIGearOptimizer.Engine.Tests/`. The `Time to TP` bound needs an erratum to `docs/engine-specs/` that a clean agent implements first.
- App code reaches the engine only through `FFXIGearOptimizer.Core/Engine/`; anything the engine can't take becomes an `EngineWarning` shown in the UI.
- One branch and pull request per change; no direct pushes to main.
- Strip comments (except formula ones) in every class touched.

## Delivery order

1. **Spike (throwaway).** Measure node counts and run times for WS damage on two real jobs with the bound above, in the browser. Check that each formula used is non-decreasing in every stat it reads (or find the ones that aren't). **Threshold (the user's): a typical WS damage run in the browser must prove the best set within about 2 minutes.** If it doesn't, tighten the bound and the pruning and measure again before step 3; if that can't get under 2 minutes, stop and bring the numbers back to the user before building further.
2. **Catalog and goal model**: the full stat catalog (every gear stat, the combined goals, Cast time and Recast) with its coverage test, and the presets, on the Builder; still two tabs. Draft the `Time to TP` engine erratum.
3. **Engine goals: WS Damage and Spell Damage** in the exact search, with workers.
4. **Engine erratum, then Time to TP.**
5. **One panel**: replace the two tabs.
6. **Remove the Hill Climb.**

Each step is its own PR.

## Left to the builder

- Exact preset contents and default caps for new catalog stats.
- How workers share the best bound (message per improvement or periodic).
- Time budget defaults for engine runs (today's Builder: unlimited in the UI with Stop).
