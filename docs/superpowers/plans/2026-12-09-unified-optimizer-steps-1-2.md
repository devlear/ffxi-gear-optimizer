# Unified Optimizer, Steps 1–2 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Prove that an exact WS-damage search fits the 2-minute browser budget (step 1, throwaway spike), then grow the Builder's goal catalog to every gear stat, with combined goals, an engine-computed base, the Tanky preset and the engine erratum the damage goals need (step 2, one PR).

**Architecture:** The spike is a throwaway page on its own branch. It runs a branch-and-bound over real candidate pools and bounds each node by evaluating the engine on the chosen items plus a synthetic "optimistic" item. It writes a report. Step 2 stays inside the Builder:
- The catalog becomes a data-complete table.
- `GoalEvaluator` learns derived goals: monotone functions of several summed components.
- A new adapter class supplies each run's base from the engine.

**Tech Stack:** .NET 10, C# 13, Blazor WASM, MudBlazor, xUnit v3, AwesomeAssertions.

**Spec:** `docs/superpowers/specs/2026-12-09-unified-optimizer-design.md`

## Finding that changes the spec's order (ruling)

The engine's `Item` constructor is internal (`FFXIGearOptimizer.Engine/Item.cs:14`), and so is `PlayerStats`'s. The app therefore can't get exact derived stats for an optimistic stat set: Attack from STR and skill, Accuracy from DEX, caps, multipliers. That blocks all three engine goals, not only Time to TP. Copying those formulas into the app would break the clean-room rule.

**Ruling:**
- The erratum drafted in Task 6 asks for one public entry point that serves WS damage, spell damage and Time to TP alike.
- The clean agent implements it **before step 3**, not before step 4.
- The spike may use reflection to build the synthetic item, because it is throwaway.

**Cost if wrong:** step 3 waits on the clean agent. The cost is time only; nothing gets rebuilt.

## Update after the spike (2026-12-09)

- Task 1 is done. The spike failed the gate.
- The user's decision is to use the plain Hill Climb for engine goals; see the spec's "Revision after the spike".
- **Task 6 (the erratum) is dropped:** nothing needs it now.
- Tasks 2–5 and 7 are unchanged, and step 2 starts from `feature/unified-optimizer`.
- The ruling above about the erratum no longer applies.

## Global Constraints

- Never edit `FFXIGearOptimizer.Engine/` or `FFXIGearOptimizer.Engine.Tests/`. Engine gaps become an erratum in `docs/engine-specs/`.
- App code reaches the engine only through `FFXIGearOptimizer.Core/Engine/`. Anything the engine can't take becomes an `EngineWarning`.
- Strip code comments in every class you touch, except formula comments.
- Build with `-nodeReuse:false`, then run `dotnet build-server shutdown`. Leave no dotnet processes running, and never kill Visual Studio.
- Every commit ends with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- One branch and PR per step. No pushes without the user's OK, and no direct pushes to main.
- Spike threshold (the user's): a typical WS damage run in the browser must prove the best set within about **2 minutes**. If it doesn't, tighten and re-measure. If it still doesn't, stop and report the numbers to the user.
- Catalog rule:
  - Every numeric key on an item in `ammo back body earrings feet grip hands head legs neck ranged rings shields waist weapons` (`FFXIGearOptimizer.Data/data/*.json`) is a goal.
  - Excluded keys: `DMG`, `Delay`, `Level`, `Item Level`, `IconId`, `MainHandOnly`, `SubHandOnly`, plus `Rank` and `ftp`. The last two are my call: they are item facts, not stats.
- Value rule: a stat goal's value equals the Stats panel total where the panel shows that stat. That is the gear sum plus a base computed once from the engine at run start. Elsewhere it is the gear sum.
- Only one engine goal (WS Damage, Spell Damage or Time to TP) per run. That gate arrives in step 3; this plan adds none of them.

## Review Focus

1. **A saved or preset goal using an existing stat ID** (for example `"Magic Defense Bonus"`, `"Resist Silence"`, `"HP"`) must still load and score as before. Test: Task 2, `Catalog_KeepsEveryExistingId`.
2. **A key that appears in two spellings** (`Pet Accuracy` and `Pet:Accuracy`) must count once per item and never twice. Test: Task 2, `PetKeys_BothSpellings_OneEntry_NoDoubleCount`.
3. **The engine base must not double-count with a user's `BaseAdjustment`.** SIRD keeps merits in `BaseAdjustment` and gets no engine base. Test: Task 4, `Sird_GetsNoEngineBase`.
4. **A derived goal set to the "wrong" kind** (Maximize Cast Time) must be rejected with a clear message, not searched with an invalid bound. Test: Task 3, `DerivedGoal_WrongDirection_Throws`.
5. **No spell selected while Cast Time or Recast is a goal**: the request is rejected with a message naming the goal. It is never silently scored 0. Test: Task 3, `CastTime_WithoutSpell_Throws`.

---

## Step 1: Spike (throwaway)

### Task 1: WS-damage bound spike and report

**Branch:** `spike/ws-bound` from `feature/unified-optimizer`. Never PR'd. Only the report file is copied back to `feature/unified-optimizer`.

**Files:**
- Create (spike branch only): `FFXIGearOptimizer.UI.Shared/Pages/Spike.razor` (route `/spike`)
- Create (spike branch only): `FFXIGearOptimizer.Core/Spike/WsBoundSpike.cs`
- Create (kept): `docs/superpowers/specs/2026-12-09-unified-optimizer-spike.md`

**Interfaces:**
- Consumes:
  - `CandidatePools` (builder pools per slot for a job)
  - `EngineCalculator.CreateSetup`, `ComputePlayer`, `CreateEnemy`, `ComputeWs`
  - `EngineMapping.MapGear`
- Produces: the report only. No code survives.

- [ ] **Step 1: Prototype the search in `WsBoundSpike`**

  - **Pools:**
    - Builder candidate pools for the job, with weapons, grip, sub, ranged and ammo fixed.
    - Within a slot, drop an item another item dominates: at least as much of every key the WS reads, and no item effect or set membership the dropped one has.
  - **Order:** depth-first over the pools, best-first within a pool. Order items by the engine damage of `fixed weapons + that item alone`.
  - **Node bound:**
    1. For each gear key, sum over the remaining pools the largest value any item there has. For proc or max stats, take the largest single value instead.
    2. Put those sums on one synthetic engine `Item`, built by reflection over the internal constructor (spike only), in the first empty remaining slot.
    3. Call the engine's WS damage on chosen items + synthetic item.
    4. Cut the branch when the result is not above the best leaf so far.
  - **Leaf:** the real `ComputeWs` on the real set.
  - **Unboundable effects:** items with item effects the synthetic item can't carry stay in. Count them and list them in the report.

- [ ] **Step 2: Monotonicity probe**

  - Take the best set found.
  - For each gear key any pool item has, add +1 … +50 of that key on the synthetic item, in steps of 1.
  - Assert that damage never decreases. List every key where it does, with the size of the drop.

- [ ] **Step 3: Spike page**

  - `/spike` runs two cases on the page thread and prints:
    - nodes, leaves and bound evaluations
    - ms per bound evaluation
    - total time
    - best damage and set
    - probe violations
  - The cases (substitute the nearest existing names if one is missing, and say so in the report):
    - **WAR/SAM 99, ML 0:** Naegling, Blurred Shield +1, Savage Blade at 1000 TP.
    - **SAM/WAR 99, ML 0:** Masamune, Utu Grip, Tachi: Fudo at 1000 TP.
  - Target: one enemy from `enemies.json` with Defense between 1,000 and 1,300. Name it in the report.
  - Also show a Hill Climb run on the same inputs as a sanity floor: the spike's best must be ≥ the Hill Climb's damage.

- [ ] **Step 4: Measure in the browser**

  - Start the preview (`.claude/launch.json`, config `site`, port 5230) and open `/spike`.
  - Record the printed numbers for both cases.
  - Record `navigator.hardwareConcurrency` and the single-thread time. The step-3 worker estimate is single-thread time ÷ (cores − 1). Label it an estimate.

- [ ] **Step 5: Gate**

  - **Pass:** the single-thread time, or the worker estimate, is ≤ 120 s for both cases, and the best set is proven (search completed).
  - **Fail:** first try these, re-measuring after each:
    - (a) best-first ordering by bound;
    - (b) a per-slot dominance pass on the keys the WS actually reads (its WSC attributes, attack, accuracy, WSD, crit, multi-attack, PDL, TP Bonus).
  - **Still failing:** stop. Write the report and bring the numbers to the user before step 2 proceeds.

- [ ] **Step 6: Write the report and commit it to `feature/unified-optimizer`**

  The report `docs/superpowers/specs/2026-12-09-unified-optimizer-spike.md` covers:
  - Inputs.
  - Numbers per case, before and after each tightening.
  - Probe violations, and for each one the fix it implies: drop that key from dominance, or bound it differently.
  - The unboundable items found.
  - The verdict against the 2-minute threshold.

  Then delete the spike branch. Commit message: `docs: spike report for the WS damage bound`

---

## Step 2: Catalog, goal model, Tanky preset, erratum draft

**Branch:** `feature/optimizer-catalog` from `feature/unified-optimizer`, after the spike passes. One PR into `main`, holding the design doc, the spike report, this plan and the step 2 code.

### Task 2: The full stat catalog

**Files:**
- Modify: `FFXIGearOptimizer.Core/Builder/BuilderStatCatalog.cs` (helpers, groups, `All`, `Get`)
- Create: `FFXIGearOptimizer.Core/Builder/BuilderStatCatalog.Entries.cs` (the table: one `partial` part per group)
- Modify: `FFXIGearOptimizer.Tests/Builder/BuilderStatCatalogTests.cs`
- Create: `FFXIGearOptimizer.Tests/Builder/BuilderStatCatalogCoverageTests.cs`

**Interfaces:**
- Produces:
  - **Group constants** on `BuilderStatCatalog`: `Attributes`, `Melee`, `Ranged`, `WeaponSkills = "Weapon skills"`, `MagicOffense = "Magic offense"`, `Casting = "Casting"`, `Healing = "Healing and support"`, `Defense`, `Resistances`, `Skills`, `Pet`, `JobSpecific = "Job-specific"`.
    - `Enhancing` folds into `Healing`, `Resists` into `Resistances`, and `ProcDefense` into `Defense`.
    - The old constant names are removed. Callers use the new ones.
  - **`BuilderStatCatalog.ExcludedKeys`:** `IReadOnlySet<string>` holding `DMG, Delay, Level, Item Level, IconId, MainHandOnly, SubHandOnly, Rank, ftp`.
  - **Every existing ID keeps its ID, source keys, sign, cap and aggregation.** The exceptions are Physical and Magic Reduction, which change in Task 3.

- [ ] **Step 1: Write the coverage test**

  ```csharp
  [Fact]
  public void EveryGearStatKey_HasACatalogEntry()
  {
      var keys = GearFileKeys(); // numeric, non-bool values of every item in the 15 gear files (utf-8 with BOM)
      var covered = BuilderStatCatalog.All.SelectMany(s => s.SourceKeys).ToHashSet(StringComparer.OrdinalIgnoreCase);
      keys.Where(k => !covered.Contains(k) && !BuilderStatCatalog.ExcludedKeys.Contains(k))
          .Should().BeEmpty();
  }
  ```

  Locate the data folder the way the existing data tests do (search `FFXIGearOptimizer.Tests` for `"data"` path helpers and reuse one).

- [ ] **Step 2: Write the shape tests**

  - `Catalog_KeepsEveryExistingId`: the current test's `expected` list plus the 11 proc-defense IDs. All present, with unchanged `SourceKeys` except the two reductions.
  - `Catalog_IdsUnique_AndEveryEntryHasAGroup`: unique IDs; `Category` is one of the 12 group constants.
  - `PetKeys_BothSpellings_OneEntry_NoDoubleCount`:
    - `Get("Pet Accuracy").SourceKeys` is exactly `["Pet Accuracy", "Pet:Accuracy"]`.
    - No item in the gear files has both spellings of the same pet stat. The two spellings mean the same stat, so an item with both would be counted twice. If an item does have both, the test fails and names it, so the data gets fixed. Summing the keys is safe only while this holds.
  - `Catalog_DefaultCaps`: replace the "all others null" assertion with an explicit cap table. The values are my call, from the game's known caps:

    | Stat | Cap |
    |---|---|
    | Physical Reduction | 50 |
    | Magic Reduction | 50 |
    | Cure Potency | 50 |
    | Cure Potency II | 30 |
    | Fast Cast | 80 |
    | SIRD | 256 |
    | Gear Haste | 256 |
    | Quick Cast% | 10 |
    | Weapon Skill Accuracy | none |
    | Treasure Hunter | none |

    Every other entry is null.

- [ ] **Step 3: Run the tests; they fail**

  Run: `dotnet test FFXIGearOptimizer.Tests -nodeReuse:false --filter "FullyQualifiedName~BuilderStatCatalog"`

  Expected: the coverage test fails, listing the roughly 250 uncovered keys.

- [ ] **Step 4: Fill `BuilderStatCatalog.Entries.cs` until coverage passes**

  - **IDs:** a key's own name is its ID, except where an existing ID already covers it.
  - **`Pet X` / `Pet:X` pairs:** one entry with ID `Pet X` and both keys.
  - **DT, PDT, MDT, BDT, PDT2, MDT2:** separate entries with sign −1 and display name `"<key> (reduction)"`, in Defense.
  - **Absorb and annul chances:** keep `StatAggregation.Max`.
  - **`Occ. Resist Status Ailments`:** goes in Resistances.
  - **Groups:** as the spec lists them. Any remaining key goes to Job-specific.

- [ ] **Step 5: Run the full test project; all pass**

  Run: `dotnet test FFXIGearOptimizer.Tests -nodeReuse:false`

  Expected: PASS. The UI's existing grouping (`GroupBy(r => r.Def.Category)`) still compiles.

- [ ] **Step 6: Commit**

  `feat(builder): catalog covers every gear stat`

### Task 3: Derived goals (reductions with II, Cast Time, Recast)

**Files:**
- Modify: `FFXIGearOptimizer.Core/Builder/BuilderStatCatalog.cs` (definition record)
- Modify: `FFXIGearOptimizer.Core/Builder/GoalEvaluator.cs`
- Modify: `FFXIGearOptimizer.Core/Builder/BranchAndBoundSearch.cs` (covering-bound rows)
- Modify: `FFXIGearOptimizer.Core/Builder/CandidatePools.cs` (choice vectors)
- Modify: `FFXIGearOptimizer.Core/Builder/BuilderModels.cs` (`BuilderRequest`)
- Modify: `FFXIGearOptimizer.Core/Builder/GearBuilderService.cs`
- Test: `FFXIGearOptimizer.Tests/Builder/DerivedGoalTests.cs`, plus extending `GearBuilderBruteForceTests.cs`

**Interfaces:**
- Consumes: `SpellTiming.CastTime(stats, spell, buffs)`, `SpellTiming.Recast(stats, spell)`, `SpellTiming.AllCastTimeKeys`, `SpellTiming.AllRecastKeys`.
- Produces:
  - **The derived definition:**

    ```csharp
    public sealed record DerivedStat(IReadOnlyList<DerivedComponent> Components,
        Func<IReadOnlyDictionary<string, double>, DerivedContext, double> Value, bool LowerIsBetter);
    public sealed record DerivedComponent(string Key, int Direction); // +1: more of the key helps the goal
    public sealed record DerivedContext(Spell? Spell, BuffState? Buffs);
    ```

    - `BuilderStatDefinition` gains `DerivedStat? Derived = null`.
    - A derived entry's `SourceKeys` are its component keys, so coverage still holds.
  - **`BuilderRequest` gains:**
    - `Spell? Spell = null`
    - `BuffState? Buffs = null`
    - `IReadOnlyDictionary<string, double>? StatBase = null` (filled by Task 4)
  - **Catalog IDs:**
    - `Physical Reduction` = `min(DT + PDT, 50) + PDT2`, as reductions, with no other cap.
    - `Magic Reduction` = `min(DT + MDT, 50) + MDT2`.
    - `Cast Time` (`SpellTiming.CastTimeGoal`) and `Recast` (`SpellTiming.RecastGoal`), in seconds, `LowerIsBetter`. They live in Casting.

  **Ruling:** the spec says "DT + PDT + PDT2 with the game's caps". The game's 50% cap covers DT and PDT only; PDT II stacks past it. So the formula is `min(DT+PDT,50)+PDT2`. **Cost if wrong:** one formula.

- [ ] **Step 1: Write the failing tests in `DerivedGoalTests`**

  - `PhysicalReduction_CapsDtPdt_ThenAddsPdt2`: items with DT −30, PDT −30, PDT2 −10 give a raw value of 60.
  - `CastTime_MatchesSpellTiming`: for Cure IV, FC 50, and `Cure Spellcasting Time%` −20 in the data's sign, the goal raw equals `SpellTiming.CastTime` of the same totals.
  - `Recast_MatchesSpellTiming`: same idea, with `Healing Magic Recast%`.
  - `DerivedGoal_WrongDirection_Throws`: `new StatGoal("Cast Time", StatGoalKind.Maximize)` throws `ArgumentException` with a message containing `"Cast Time can only be minimized or capped with At most"`. Physical Reduction with `Minimize` or `AtMost` throws the mirror message: `"can only be maximized or required with At least"`.
  - `CastTime_WithoutSpell_Throws`: a Cast Time goal with `Spell = null` throws `ArgumentException` containing `"Cast Time needs a selected spell"`.

- [ ] **Step 2: Extend the brute-force test**

  In `GearBuilderBruteForceTests`, add cases with Cast Time Minimize and Physical Reduction AtLeast 50, using PDT2 items. The search result must equal brute force, as the existing cases assert.

- [ ] **Step 3: Run; they fail**

  Run: `dotnet test FFXIGearOptimizer.Tests -nodeReuse:false --filter "FullyQualifiedName~DerivedGoal|FullyQualifiedName~BruteForce"`

- [ ] **Step 4: Implement**

  - **Vector layout:** the raw vector gets one slot per derived component, appended after the plain goals. A choice's vector holds `Direction × item value` for each component.
  - **Optimistic bound:**
    - The search's optimistic bound stays per vector entry.
    - `GoalEvaluator` turns the vector into goal values by evaluating each derived `Value` on its component totals (direction undone) plus the run base for those keys.
    - Every component moves the value in the goal's good direction, so evaluating it on the optimistic entries bounds it.
  - **Covering bound:**
    - The covering bound in `BranchAndBoundSearch` assumes each objective term is 1-Lipschitz in its raw entry. Derived goals break that.
    - Give derived goals no covering-bound row, and treat their term as unbounded for empty-slot ties.
    - The cost is weaker tie pruning only; correctness holds.
  - **Display:** `StatTotal` for a derived goal reports the derived value as `Raw` and `Scored`.

- [ ] **Step 5: Run the full test project; all pass**

  This includes `GearBuilderPerformanceTests`, which must stay within its current limits.

- [ ] **Step 6: Commit**

  `feat(builder): derived goals for reductions, cast time and recast`

### Task 4: Run base from the engine

**Files:**
- Create: `FFXIGearOptimizer.Core/Engine/BuilderStatBase.cs`
- Modify: `FFXIGearOptimizer.Core/Builder/GoalEvaluator.cs` (`BaseVector` adds `StatBase`)
- Modify: `FFXIGearOptimizer.UI.Shared/Components/Builder/GearBuilderPanel.razor` (pass `StatBase`, `Spell`, `Buffs`)
- Test: `FFXIGearOptimizer.Tests/Engine/BuilderStatBaseTests.cs`

**Interfaces:**
- Consumes:
  - `EngineCalculator.CreateSetup`, `ComputePlayer` (with an empty gear set)
  - `EngineStatNames.Translate(id)`
  - `EngineCalculator.TimingStats(player, emptyGear)` for derived components
- Produces:
  - `public static IReadOnlyDictionary<string, double> BuilderStatBase.Compute(EngineCalculator calculator, EnginePlayerSetup setup)`. Keys are catalog IDs and derived component keys; values are in the stat's unit.
  - **Which stats get a base:** stats whose translation is `EngineStatSource.Stat`, minus `BuilderStatBase.GearOnly`.
  - **`GearOnly`:** stats whose panel value is not "gear sum + empty-set value", because another key feeds them or they multiply. At least: `Accuracy, Attack, Ranged Accuracy, Ranged Attack, Magic Accuracy, Evasion, Defense, HP, MP, SIRD`.
  - The Task 4 test finds the full list; it isn't a guess.

- [ ] **Step 1: Write the failing tests**

  - `Base_PlusGearSum_EqualsEngineTotal`:
    - Use a WHM/SCH 99 and a WAR/SAM 99, each with 3 fixed real sets (pick items with many stats).
    - For every catalog stat with a base: `base + Σ GearStatReader.Contribution == engine stat of the full set`, within 1e-6.
    - A stat that fails goes into `GearOnly` and the test passes. This is how the list is built.
  - `Sird_GetsNoEngineBase`: `Compute(...)` has no `"SIRD"` key. `BuilderPresets` still give SIRD `BaseAdjustment` 25.
  - `GearOnlyStats_GetNoBase`: none of the `GearOnly` IDs appear in the result.

- [ ] **Step 2: Run; they fail. Implement `BuilderStatBase`, and add `StatBase` to `BaseVector`**

  Apply the goal's sign, so the reductions get no base from the engine: they are `NegatedStat`, and they stay gear-only as the Builder has them today.

- [ ] **Step 3: Wire the panel**

  When Build starts, `GearBuilderPanel` computes the base from the current character, buffs and job. It passes it, together with the selected spell and buffs from the Command Center, in `BuilderRequest`.

- [ ] **Step 4: Run all tests, then check in the preview**

  - Build a set with `Maximize STR` and confirm the result's STR equals the Stats panel's STR after Apply.
  - Take a before/after screenshot of the result view and send it to the user.

- [ ] **Step 5: Commit**

  `feat(builder): goal values include the character's base from the engine`

### Task 5: Panel findability and the Tanky preset

**Files:**
- Modify: `FFXIGearOptimizer.Core/Builder/BuilderPresets.cs`
- Modify: `FFXIGearOptimizer.UI.Shared/Components/Builder/GearBuilderPanel.razor`
- Test: `FFXIGearOptimizer.Tests/Builder/BuilderPresetsTests.cs`

**Interfaces:**
- Produces: the preset `"Tanky"`:
  - `Physical Reduction AtLeast 50`
  - `Magic Reduction AtLeast 50`
  - `HP Maximize Priority 1`

**Ruling:** the TP, WS Damage and Nuke presets need engine goals. They land in steps 3 and 4, not here. **Cost if wrong:** none; their goals don't exist yet.

- [ ] **Step 1: Write the failing test**

  `Presets_IncludeTanky`: `BuilderPresets.All["Tanky"]` equals the three goals above, and every preset goal's ID exists in the catalog.

- [ ] **Step 2: Implement the preset**

- [ ] **Step 3: Make 280+ rows usable in the panel**

  - **Filter:** a text filter above the goal list (`MudTextField`, placeholder `Find a stat`). It matches ID or group, case-insensitive.
  - **Groups:** each group is a collapsible `MudExpansionPanel`, collapsed by default except groups with an active goal.
  - **Cast Time and Recast:** shown disabled, with the hint `Select a spell in the Command Center`, when no spell is selected.

- [ ] **Step 4: Run tests, then check the panel in the preview**

  Filter `recast` and confirm that only recast rows show. Send before/after screenshots.

- [ ] **Step 5: Commit**

  `feat(builder): Tanky preset, stat filter and grouped goal list`

### Task 6: Draft the engine erratum

**Files:**
- Modify: `docs/engine-specs/01-player-stats.md`, section `## 9. Errata (2026-12-02)` (append; don't rename the section)

- [ ] **Step 1: Write erratum E-next**

  Find the last `E<n>` in that section and use n+1.

  **Need:** a public way to compute `PlayerStats` for a build and gear set plus extra raw gear stats, as if worn on one more piece. Proposed shape:

  ```
  StatCalculator.Compute(CharacterBuild build, GearSet gear, BuffSelection buffs,
                         ItemEffectTotals itemEffects, IReadOnlyDictionary<string, double> extraGearStats)
  ```

  - The keys of `extraGearStats` use the gear files' key names.
  - Every derived stat, cap and multiplier treats them exactly as it treats a worn item's stats.
  - An unknown key is ignored and listed in a returned or out warning list.

  **Why:** the app's optimizer bounds WS damage (spec 04), spell damage (spec 08) and the melee round's time to TP (spec 06) by evaluating the engine on optimistic stats. `Item` and `PlayerStats` have internal constructors, so it can't today.

  **Tests the clean agent adds:**
  - (a) An empty dictionary gives the same sheet as today.
  - (b) `{"STR": 10}` gives the same sheet as wearing a real item with only STR +10, in an empty slot.
  - (c) The same check for `{"Gear Haste": 500}`, which must hit the haste cap.

- [ ] **Step 2: Commit**

  `docs(engine-specs): erratum for computing stats with extra gear stats`

  The clean agent picks it up after this PR merges. That is outside this plan, and step 3 waits on it.

### Task 7: Finish step 2

- [ ] **Step 1: Run the full suites**

  ```powershell
  dotnet test FFXIGearOptimizer.Tests -nodeReuse:false
  dotnet test FFXIGearOptimizer.Engine.Tests -nodeReuse:false
  dotnet build-server shutdown
  ```

  Expected: both pass. Engine tests are unchanged at 827.

- [ ] **Step 2: Ask the user before pushing**

  Then open one PR to `main`, titled `Optimizer step 2: every gear stat as a goal`. The body ends with `🤖 Generated with [Claude Code](https://claude.com/claude-code)`.
