# Custom Augmented Items Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A character can own custom augmented items. Each one is made by the InvDump import or by hand on the Gear tab. The optimizer, the workers, the engine adapter and the gear UI treat them like shipped gear.

**Architecture:**
- A `CustomItem` (base item name plus augment stats) is saved on `Character`.
- `CustomItems.ToGearItem` turns it into a `GearItem`.
- `EngineHost.UseCustomItems` rebuilds `GameData` with those items appended to the item file text.
- Optimization requests and the hill-climb run context carry the custom items, so candidates and workers see them.

**Tech Stack:** .NET 10, C# 13, Blazor (UI.Shared), MudBlazor, xUnit v3, AwesomeAssertions.

**Spec:** `docs/superpowers/specs/2026-12-16-custom-items-design.md`

## Global Constraints

- Never edit `FFXIGearOptimizer.Engine/` or `FFXIGearOptimizer.Engine.Tests/`. Engine access goes only through `FFXIGearOptimizer.Core/Engine/`.
- Strip code comments in classes you touch, except formula comments.
- Build with `-nodeReuse:false`, then run `dotnet build-server shutdown`. Leave no dotnet processes running.
- Commits end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`. Never use `git stash`.
- Custom item names are unique per character, compared case-insensitively. They must not equal any shipped item's Name, Name2 or alias.
- Default import name: `"<Base Name> (custom N)"`, using the smallest free N for that base.
- Stat keys are the gear keys `GearStatReader` reads ("STR", "Magic Accuracy", "Magic Attack", "Magic Damage", "DA", "TA", "Store TP", "Weapon Skill Damage", "Crit Rate", "DT", "Fast Cast", "Enhancing Magic Duration", "SIRD", ...).
- A custom item never changes the shipped base item or presets. Augments the parser can't read are kept in `Unread`, never dropped.
- No evaluation mixes two `GameData` builds.

## Review Focus

1. **A custom item named like a shipped item** (a typed name equal to "Herculean Boots"): saving is refused with a message. Test in Task 3.
2. **Editing a custom item while a character's sets reference it:** rename updates saved sets and ownership; delete leaves saved-set names and removes ownership. Test in Task 3.
3. **Re-importing the same file after the user hand-edited an imported custom item:** matched by `Source`, no duplicate created. Test in Task 4.
4. **The engine host after `UseCustomItems` is called twice with the same list:** no rebuild (BuildCount unchanged). With an empty list after a non-empty one, shipped data only; `FindItem` of a removed name returns null. Test in Task 5.
5. **A worker that ran a previous run with different custom items:** the new run's evaluations use the new set. Test in Task 6.

---

### Task 1: Plain base entries for the customizable families

**Files:**
- Create: `FFXIGearOptimizer.Core/Gear/CustomizableFamilies.cs`
- Modify: `FFXIGearOptimizer.Data/data/gear_overrides.json`, plus the gear files the enricher writes (`hands.json`, `feet.json`)
- Test: `FFXIGearOptimizer.Tests/Gear/Import/CustomizableFamilyDataTests.cs`

**Interfaces:**
- Produces:
  - `static class CustomizableFamilies { static bool Contains(string baseName); static IReadOnlyList<string> Pieces { get; } }`.
  - `Pieces` lists every family piece name:
    - The 22 Ambuscade capes (copy the list from `EschaOdysseyCapeDataTests.Capes`).
    - Herculean Helm/Vest/Gloves/Trousers/Boots.
    - Merlinic Hood/Jubbah/Dastanas/Shalwar/Crackows.
    - Chironic Hat/Doublet/Gloves/Hose/Slippers.
    - Valorous Mask/Mail/Mitts/Hose/Greaves.
    - Odyssean Helm/Chestplate/Gauntlets/Cuisses/Greaves.
    - Taeon Chapeau/Tabard/Gloves/Tights/Boots.
    - Telchine Cap/Chasuble/Gloves/Braconi/Pigaches.
    - Helios Band/Jacket/Gloves/Spats/Boots.
    - Acro Helm/Surcoat/Gauntlets/Breeches/Leggings.
  - Every piece has a shipped entry whose Name2 (or Name) equals the piece name, with the game export's base stats.

- [ ] **Step 1: Write the failing data test**
  `EveryFamilyPiece_HasPlainEntryEqualToExportBase`.
  - For each piece in `CustomizableFamilies.Pieces`, find the shipped item with `Name2 == piece` (case-insensitive), or `Name == piece` with an empty Name2.
  - Assert it exists.
  - Assert every stat key in its export description equals the item's value. Use the export reader the way `AugmentVariantDataTests` does: `ExportItemReader` plus `ItemDescriptionParser`.
  - Use the `[Trait("Category","Data")]` and `WebApplicationFactory` pattern from `AugmentVariantDataTests`.
- [ ] **Step 2: Run it.**
  Run: `dotnet test FFXIGearOptimizer.Tests --filter "FullyQualifiedName~CustomizableFamilyDataTests" -nodeReuse:false`
  Expected: FAIL. Merlinic Dastanas and Merlinic Crackows are missing; there may be others.
- [ ] **Step 3: Add the missing plain entries** to `gear_overrides.json`, using the `"Slot"`/`"Jobs"` creation form with the export's stats. Run `tools/GearStatEnricher` the same way earlier commits did (see its README or `git log -- tools/GearStatEnricher`). Fix any other piece the test reports in the same way.
- [ ] **Step 4: Run the test again.** Expected: PASS. Then run the whole `Category=Data` group. Expected: PASS.
- [ ] **Step 5: Commit** `feat(gear): plain base entries for customizable augment families`.

### Task 2: CustomItem model and augment parser

**Files:**
- Create: `FFXIGearOptimizer.Core/Gear/Custom/CustomItem.cs`, `CustomItems.cs`, `AugmentParser.cs`
- Modify: `FFXIGearOptimizer.Core/Player/Model/Character.cs`, `FFXIGearOptimizer.Core/Player/CharacterState.cs` (the LoadAsync `??=` line)
- Test: `FFXIGearOptimizer.Tests/Gear/Custom/AugmentParserTests.cs`, `CustomItemsTests.cs`

**Interfaces:**
- Produces:
  - `class CustomItem { Guid Id; string Name; string BaseItem; Dictionary<string,double> Augments; List<string> Unread; string? Source; }`. All properties use `{ get; set; }`, with `new()` defaults.
  - `Character.CustomItems : List<CustomItem>`.
  - `static class CustomItems`:
    - `GearItem ToGearItem(CustomItem custom, GearItem baseItem)`
    - `GearItem? FindBase(IEnumerable<GearItem> shipped, string baseItem)`: the plain entry (Name2 == baseItem, or Name == baseItem with empty Name2).
    - `string NextName(Character c, string baseName)`
    - `bool StatsEqual(IReadOnlyDictionary<string,double> a, IReadOnlyDictionary<string,double> b)`
    - `IReadOnlyDictionary<string,double> StatsOf(GearItem item)`: every numeric stat via the JSON form, as in the tests' `Get`.
  - `static class AugmentParser { static (Dictionary<string,double> Stats, List<string> Unread) Parse(string augments); }`

- [ ] **Step 1: Write the failing parser tests.** These are the real strings from the user's file:
  - `"STR+20;Accuracy+20 Attack+20;Weapon skill damage +10%"` → STR 20, Accuracy 20, Attack 20, Weapon Skill Damage 10. Unread is empty.
  - `"INT+20;Mag. Acc+20 /Mag. Dmg.+20;INT+10;\"Mag.Atk.Bns.\"+10"` → INT 30, Magic Accuracy 20, Magic Damage 20, Magic Attack 10.
  - `"DEX+20;Accuracy+20 Attack+20;\"Dbl.Atk.\"+10;Damage taken-5%"` → DEX 20, Accuracy 20, Attack 20, DA 10, DT -5.
  - `"Attack+2;Weapon skill damage +4%;\"Treasure Hunter\"+1;Accuracy+19 Attack+19;Mag. Acc.+7 \"Mag.Atk.Bns.\"+7"` → Attack 21, Weapon Skill Damage 4, Treasure Hunter 1, Accuracy 19, Magic Accuracy 7, Magic Attack 7.
  - `"\"Fast Cast\"+6;MND+2;\"Mag.Atk.Bns.\"+15"` → Fast Cast 6, MND 2, Magic Attack 15.
  - `"Attack+21;Spell interruption rate down -11%;MND+8"` → Attack 21, SIRD -11, MND 8.
  - `"Enh. Mag. eff. dur. +10"` → Enhancing Magic Duration 10.
  - `"Pet: Accuracy+21 Pet: Rng. Acc.+21;Pet: \"Dbl. Atk.\"+4;Pet: Damage taken -3%"` → Stats is empty. Unread has those 3 lines verbatim.
  - `"STR+8;DEX+9;\"Dbl.Atk.\"+3;\"Triple Atk.\"+2"` → STR 8, DEX 9, DA 3, TA 2.
  - `""` → both empty.
  - `"Foo Bar+3"` → Unread is `["Foo Bar+3"]`.
  - Check every stat key the parser can produce against what `GearStatReader` reads. Typed keys are in `GearStatReader.Typed`; any other key lives in AdditionalData, using the name the gear files use (for example "Treasure Hunter", "Fast Cast"). Find those names with a grep of `FFXIGearOptimizer.Data/data/*.json`.
- [ ] **Step 2: Write the failing `CustomItemsTests`:**
  - `ToGearItem_AddsAugmentsToBase`: Herculean Boots plain (Accuracy 10) plus {Accuracy 10, DA 1, Store TP 7, INT 10} gives Accuracy 20, DA 1, Store TP 7. INT is base + 10. Name and Name2 equal the custom name, and Aliases is empty.
  - `ToGearItem_DoesNotChangeBase`: the base item's Accuracy is still 10 afterwards.
  - `NextName_SmallestFree`: existing "Herculean Boots (custom 1)" and "(custom 3)" → "Herculean Boots (custom 2)".
  - `FindBase_PicksPlainEntry_NotPreset`: from both Herculean Boots entries, returns the one whose Name2 is "Herculean Boots", not "Herculean Boots QA".
- [ ] **Step 3: Run the tests.** Expected: FAIL, because the types don't exist.
- [ ] **Step 4: Implement.**
  - **Parser:**
    - Split lines on `;`.
    - Within a line, find each `<label><sign><number>[%]` token with a regex over the line.
    - Map each label (trimmed, quotes removed, case-insensitive) through one abbreviation dictionary.
    - A whole line goes to Unread if it starts with `Pet:`, or if any token in it is unmapped.
    - Note `Damage taken-5%` and `Spell interruption rate down -11%`: the sign is part of the value.
  - **ToGearItem:** serialize the base to a JsonObject, add each augment (0 if the key is absent), set Name/Name2/Aliases, and deserialize. This keeps typed and AdditionalData keys correct.
  - **Character:** add `CustomItems`, and add `c.CustomItems ??= new()` in LoadAsync next to `IgnoredItems`.
- [ ] **Step 5: Run the tests.** Expected: PASS.
- [ ] **Step 6: Commit** `feat(gear): custom item model and InvDump augment parser`.

### Task 3: Custom item edits in CharacterState

**Files:**
- Modify: `FFXIGearOptimizer.Core/Player/CharacterState.cs`
- Read `FFXIGearOptimizer.Core/GearSets/Saved/SavedGearSet.cs` and `SavedGearSetRepository.cs` for the saved-set rename.
- Test: `FFXIGearOptimizer.Tests/Player/CustomItemEditTests.cs`

**Interfaces:**
- Consumes: Task 2 types.
- Produces (static, like `ApplyInvDumpImport`):
  - `CustomItemValidation CharacterState.ValidateCustomItem(Character c, CustomItem item, IReadOnlySet<string> shippedNames)`. It returns `Ok`, `NameEmpty`, `NameTaken` or `NameIsShipped`. Keep it as a record with a message.
  - `void SaveCustomItem(Character c, CustomItem item)`: adds or replaces by Id. On rename, it moves ownership and Ignored entries to the new name.
  - `void DeleteCustomItem(Character c, Guid id)`: removes the item and its ownership and Ignored entries.
  - The saved-set rename goes through `SavedGearSetRepository` in the UI task (Task 8), since sets are stored separately. Task 3 provides `static int SavedGearSet.RenameItem(IEnumerable<SavedGearSet> sets, string from, string to)`, which returns the number of slots changed, and `static int SavedGearSet.CountUses(IEnumerable<SavedGearSet> sets, string name)`.

- [ ] **Step 1: Write the failing tests:**
  - `Validate_RejectsShippedName` ("herculean boots" → NameIsShipped).
  - `Validate_RejectsDuplicateName` (another item has the same name → NameTaken; the same Id renamed to itself → Ok).
  - `Validate_RejectsEmpty`.
  - `Save_Rename_MovesOwnershipAndIgnored`: Owned "A" plus Ignored "A", renamed to "B" → Owned "B" and Ignored "B", with no "A".
  - `Delete_RemovesOwnershipAndIgnored`.
  - `RenameItem_UpdatesSavedSetSlots` (2 sets, 1 uses it → returns 1).
  - `CountUses`.
- [ ] **Step 2: Run.** Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run.** Expected: PASS.
- [ ] **Step 5: Commit** `feat(gear): create, rename and delete custom items`.

### Task 4: Import makes custom items

**Files:**
- Modify: `FFXIGearOptimizer.Core/Inventory/InvDumpImport.cs`, `FFXIGearOptimizer.Core/Player/CharacterState.cs` (`ApplyInvDumpImport`)
- Test: `FFXIGearOptimizer.Tests/Inventory/InvDumpImportTests.cs` (add tests)

**Interfaces:**
- Consumes: `InvDumpRow`, `InvDumpMatcher.Match`, and Tasks 1-3.
- Produces:
  - `record InvDumpNewCustom(CustomItem Item)`.
  - `record InvDumpUncounted(string ItemName, string Augments)`.
  - `InvDumpImportPlan` gains `IReadOnlyList<InvDumpNewCustom> NewCustom` and `IReadOnlyList<InvDumpUncounted> Uncounted`. `IsEmpty` also requires `NewCustom` to be empty. Uncounted is information only and doesn't affect `IsEmpty`.
  - A new overload `InvDumpImport.Plan(Character character, IEnumerable<(InvDumpRow Row, string Matched)> matched, IReadOnlyList<GearItem> shipped, IReadOnlySet<string> knownItemNames)`. Keep the old overload, or move callers over.
  - `ApplyInvDumpImport(character, toOwn, toRemove, newCustom, setDefinitions)`: adds each ticked new custom item and marks it Owned.
- Rules (from the spec):
  1. A family row with non-empty augments resolves in this order:
     - an existing custom item with the same base and `Source` (ordinal) → that name goes to ToOwn;
     - an existing custom item with the same base and `StatsEqual` stats;
     - a shipped preset of that base whose stats (`StatsOf`) equal the computed custom stats → that preset goes to ToOwn;
     - otherwise a new custom item (deduplicated within the file by base + Source).
     The plain base is never added to ToOwn from that row.
  2. A non-family row with augments that are not `^Path: [A-D]$`, not matching `Enhances ".*" effect`, and not starting with `System:` goes to Uncounted when it matched an item.
  3. Missing also includes Owned custom items not resolved from the file. The dialog starts hand-made ones (`Source == null`) unticked.

- [ ] **Step 1: Write the failing tests:**
  - `FamilyRow_BecomesNewCustom_NotBaseOwned` (the Herculean Boots row from the file).
  - `SameSource_MatchesExistingCustom_EvenAfterStatEdit`: the existing custom item's stats differ but its Source is equal → it goes to ToOwn, and NewCustom is empty.
  - `PresetExactMatch_OwnsPreset`: build a cape row whose augments equal a preset, for example "Rosmerta's Cape (TP)" (DEX 20, Accuracy 30 → `"DEX+20;Accuracy+20 Attack+20;Accuracy+10;\"Dbl.Atk.\"+10;Damage taken-5%"`). Check the preset's stats against the base plus these, and adjust the string so they match.
  - `TwoIdenticalCopies_OneCustom`.
  - `PathRow_NotUncounted`, `EnhancesRow_NotUncounted`, `NonFamilyStatRow_IsUncounted` (Samnuha Tights).
  - `Apply_AddsTickedCustomItemsOwned`.
- [ ] **Step 2: Run.** Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the Inventory tests. Expected: PASS, including the existing 25.
- [ ] **Step 5: Commit** `feat(gear): InvDump import makes custom items`.

### Task 5: Engine host takes custom items

**Files:**
- Modify: `FFXIGearOptimizer.Core/Engine/EngineHost.cs`, plus each reader that captures `Data`: `EngineHillClimbStats.cs:58`, `WeaponSkills/Services/WeaponSkillAccess.cs:24`, `WeaponSkillService.cs`, `EngineCalculator.cs`
- Test: `FFXIGearOptimizer.Tests/EngineAdapter/EngineHostCustomItemsTests.cs`

**Interfaces:**
- Produces:
  - `void EngineHost.UseCustomItems(IReadOnlyList<GearItem> items)`.
  - Each item's JSON (serialized with the gear JSON options) is appended to the file holding its base, found via `Data.Items.Find(baseName)?.SourceFile` on the shipped build. Because a custom item's Name2 is its own name, pass the base name alongside: the signature is `UseCustomItems(IReadOnlyList<(GearItem Item, string BaseItem)> items)`.
  - The fingerprint is an ordinal string of each name plus its serialized JSON. An unchanged fingerprint means no rebuild. On a rebuild, replace `_loaded` (keep the buff tables) and clear `_items`.
  - Reads already in progress keep the `Loaded` they started with. Callers make sure no run is in progress (the page calls it before a run starts).

- [ ] **Step 1: Write the failing tests** using `TestStaticData.Real()`:
  - `CustomItem_IsFoundByName_WithItsStats`: Herculean Boots (custom 1) with DA 1 → `FindItem(name, GearSlot.Feet)` is non-null, and its stats include DA. Read it through `MapGear` and the engine's stat path that an existing EngineHost test uses.
  - `SameList_DoesNotRebuild` (BuildCount is unchanged).
  - `EmptyList_RestoresShipped` (`FindItem` → null).
  - `Rebuild_ClearsMissCache`: FindItem before the add → null; after the add → found.
- [ ] **Step 2: Run.** Expected: FAIL.
- [ ] **Step 3: Implement.** Audit every reader listed in Files:
  - A reader that captures `Data` in a constructor of a singleton must read `Host.Data` per call or per run.
  - Per-run objects created after `UseCustomItems` may capture.
  - Record which is which in the commit message.
- [ ] **Step 4: Run** the EngineAdapter tests. Expected: PASS.
- [ ] **Step 5: Commit** `feat(engine-adapter): rebuild engine data with a character's custom items`.

### Task 6: Optimizer and workers

**Files:**
- Modify:
  - `Core/Mechanics/Models/OptimizationModels.cs` (`OptimizationRequest`)
  - `Core/Mechanics/Services/OptimizationService.cs` (~213-244)
  - `HillClimbRunContext.cs`
  - `HillClimbWorkerHost.cs`
  - `HillClimbWire.cs` (only if serialization needs it)
- Test: `FFXIGearOptimizer.Tests/Mechanics/CustomItemOptimizationTests.cs`, plus `HillClimbWireTests` (add a case)

**Interfaces:**
- Consumes: `CustomItems.ToGearItem`, `EngineHost.UseCustomItems`.
- Produces:
  - `OptimizationRequest.CustomItems : List<CustomGearEntry>? = null`, where `record CustomGearEntry(GearItem Item, string BaseItem, string Slot)` and Slot is the gear slot key of the base ("feet", "back", ...).
  - `OptimizationService` calls `EngineHost.UseCustomItems` at the start of a run, then appends each entry's Item to that slot's list before `GearCandidates.For`. Ring and earring bases go in both slots, as the shipped rings do.
  - `HillClimbRunContext` carries the request, so the worker host calls `UseCustomItems(request.CustomItems ?? [])` in `Start`, before storing the context.

- [ ] **Step 1: Write the failing tests:**
  - `CustomItem_IsCandidate_AndIncludedFilterKeepsIt`: request with IncludedItemNames = [custom name] → the candidate list for feet contains it.
  - `Optimizer_PicksBetterCustomItem`: a custom Herculean Boots with a large WSD augment, WS goal → the result's feet is the custom item.
  - `Wire_StartMessage_RoundTripsCustomItems`.
  - `WorkerHost_SecondRunWithDifferentCustomItems_UsesNewSet`: start run 1 with custom A, then run 2 with custom B → `FindItem(B)` is non-null and `FindItem(A)` is null.
- [ ] **Step 2: Run.** Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the Mechanics and HillClimb tests. Expected: PASS.
- [ ] **Step 5: Commit** `feat(optimizer): custom items as candidates, in the page and the workers`.

### Task 7: Character gear catalog in the gear UI

**Files:**
- Create: `FFXIGearOptimizer.UI.Shared/Services/CharacterGearCatalog.cs` (scoped service)
- Modify:
  - `CharacterGearTab.razor` (177, 277)
  - `AllItemsList.razor`
  - `CommandCenter/EquipmentGrid.razor:210`
  - `CommandCenter/ItemCard.razor:237`
  - `Equipment/GearBrowser.razor:188`
  - `Equipment/EquipmentList.razor:125`
  - `Components/Builder/GearBuilderPanel.razor`: fill `CustomItems` in the request and call `UseCustomItems` when the active character changes.
  - Saved-set load: resolve names through the catalog.
  - DI registration in UI.Shared.
- Test: `FFXIGearOptimizer.Tests/UI/CharacterGearCatalogTests.cs`

**Interfaces:**
- Produces:
  - `CharacterGearCatalog`:
    - `Task<IReadOnlyList<GearItem>> AllAsync()`: shipped gear plus the active character's custom items.
    - `Task<IReadOnlyList<GearItem>> BySlotAsync(string slot)`.
    - `Task<IReadOnlyList<CustomGearEntry>> CustomEntriesAsync()`.
    - `event Action? Changed`, raised on a custom item save or delete, or an active-character change.
  - `AllItemsIndex.Build` must put a custom item in its base item's row. Pass base names, or add a `Func<GearItem,string?> baseOf` parameter, and keep current callers working.

- [ ] **Step 1: Write the failing tests:**
  - `All_IncludesActiveCharactersCustomItems`.
  - `All_NoCharacter_ShippedOnly`.
  - `AllItemsIndex_CustomItem_InBaseRow`.
- [ ] **Step 2: Run.** Expected: FAIL.
- [ ] **Step 3: Implement**, and switch the listed UI call sites to the catalog.
- [ ] **Step 4: Run** the full app test suite. Expected: PASS.
- [ ] **Step 5: Commit** `feat(gear): character gear catalog with custom items in the gear UI`.

### Task 8: Gear tab custom item editor and import dialog sections, then an app check

**Files:**
- Create: `UI.Shared/Components/Characters/CustomItemsSection.razor`, `CustomItemDialog.razor`
- Modify: `CharacterGearTab.razor`, `InvDumpImportDialog.razor`

**Interfaces:**
- Consumes: Tasks 2-7.
- **Gear tab:** a "Custom items" section, shown only with an active character. It has a table (name, base, augment summary, unread count), New, Edit and Delete.
- **Dialog:**
  - Base item autocomplete over shipped gear.
  - Name, defaulting to `NextName`.
  - Stat lines: a key select over the known stat keys plus a numeric value, with add and remove.
  - Unread lines, each with a dismiss.
  - Validation messages from `ValidateCustomItem`.
- **Delete:** confirm text `Delete "<name>"? It is used in N saved sets.` (omit the second sentence when N = 0).
- **Save:** on a rename, also call `SavedGearSet.RenameItem` through the repository, then save.
- **Import dialog:**
  - "New custom items" section with checkboxes (ticked), each showing name, base, stat lines and unread lines.
  - "Augments not counted" list (information only).
  - Hand-made custom items in "No longer in the file" start unticked.
  - On Apply, the result passes the ticked new custom items through to `ApplyInvDumpImport`.

- [ ] **Step 1: Build.**
  Run: `dotnet build -nodeReuse:false`
  Expected: 0 errors.
- [ ] **Step 2: App check** on the "site" preview (`.claude/launch.json` in the main checkout; add a temporary config for this worktree's path as last time, and remove it afterwards). Seed a character, then:
  - Import the user's full InvDump file. Expect:
    - "New custom items" lists the family copies: both Rosmerta's Capes, three Sucellos's, Herculean Boots, Merlinic Hood, Chironic Hose, Taeon pieces, and so on.
    - The pet-only pieces show unread lines.
    - "Augments not counted" lists Samnuha Tights, Malevolence, and similar.
  - Apply.
  - Time the engine rebuild in the browser (`performance.now()` around the first optimizer run after the import, or a log line). Report the number. Over 3 s means stop and tell the user.
  - Edit a custom item: rename it, change a value, dismiss an unread line.
  - Run the optimizer with "Limit gear to character's inventory" on. Confirm a custom cape or Herculean piece can be picked and its card shows the augmented stats.
  - Delete a custom item.
  - Re-import the same file. Expect "Already up to date", except for the deleted item, which comes back as new.
  - Take screenshots (import review, editor, optimizer result) and send them to the user.
- [ ] **Step 3: Full test suite.**
  Run: `dotnet test -nodeReuse:false`
  Expected: all pass. The known flaky `Compute_AllocatesOnlyTheResult` may need a rerun.
- [ ] **Step 4: Commit** `feat(gear): custom items section, editor and import review`.
