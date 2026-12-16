# InvDump Import Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** An "Import from InvDump" button on the Gear tab that reads the addon's CSV, matches rows to gear (with Odyssey/Unity/Limbus ranks), and after a review dialog marks found items Owned and removes Owned items missing from the file.

**Architecture:** A parser and a matcher in `FFXIGearOptimizer.Core/Inventory/`, a pure planning step and an apply method on `CharacterState`, then a thin dialog and button in `UI.Shared/Components/Characters/`.

**Tech Stack:** .NET 10, Blazor, MudBlazor, xUnit v3, AwesomeAssertions.

**Spec:** docs/superpowers/specs/2026-12-16-invdump-import-design.md

## Global Constraints

- Never edit `FFXIGearOptimizer.Engine/` or `FFXIGearOptimizer.Engine.Tests/`.
- No code comments in touched classes except formula comments.
- Ownership is stored under the gear item's `Name`, compared case-insensitively.
- Build with `-nodeReuse:false`, then `dotnet build-server shutdown`; leave no dotnet processes running.
- CRLF line endings in existing files.

## Review Focus

1. Quoted CSV fields with commas and `""` inside augments must not shift columns (pinned in Task 1).
2. A ranked row whose rank is below every ranked variant must fall back to the base item, not to nothing (Task 1).
3. Two ranks of a one-rank-owned Limbus piece: owning one by import clears the other (Task 2).
4. Owned names no longer in the gear data must never be offered for removal (Task 2).
5. Cancel in the dialog changes nothing (Task 3, checked in the app).

---

### Task 1: Parser and matcher

**Files:**
- Create: `FFXIGearOptimizer.Core/Inventory/InvDumpFile.cs`, `FFXIGearOptimizer.Core/Inventory/InvDumpMatcher.cs`
- Test: `FFXIGearOptimizer.Tests/Inventory/InvDumpFileTests.cs`, `FFXIGearOptimizer.Tests/Inventory/InvDumpMatcherTests.cs`

**Interfaces:**
- Produces: `record InvDumpRow(string ItemName, string ItemNameLog, int? Rank, string Augments)`; `static IReadOnlyList<InvDumpRow> InvDumpFile.Parse(string csv)` (throws `FormatException` when the header has no `item_name`); `static string? InvDumpFile.CharacterFromFileName(string fileName)` (`inventory_full_(.+)_\d{8}_\d{6}\.csv`, case-insensitive); `class InvDumpMatcher(IEnumerable<GearItem> items)` with `string? Match(InvDumpRow row)` returning the gear item's `Name`.

- [ ] **Step 1: Write the failing tests.** File tests: a row with `"STR+20;Accuracy+20 Attack+20;Weapon skill damage +10%"` and one with `"Enhances ""Fold"" effect"` parse to the right `ItemName` and `Augments` (`Enhances "Fold" effect`); blank rank → null, `23` → 23; missing header → `FormatException`; `CharacterFromFileName("inventory_full_Staesse_20261215_230752.csv") == "Staesse"`, other names → null. Matcher tests over items `Sakpata's Gauntlets`, `... R15/R20/R25/R30`; `Nyame Helm`, `Nyame Helm R20A`, `R20B`, `R25B`; `Crocea Mors` (Name2 `Crocea Mors R25C`), `Crocea Mors R25A`; `Sworn Platemail`, `Sworn Platemail (R30)`; `Coiste Bodhar` (Name2 `Coiste Bodhar R0`); `Samurai's Nodowa +2` (Name2 `Samurai's Nodowa +2 R25`); `Moonshade Earring` with alias `Moonshade Ear.`:
  - `Match_Rank23_PicksR20` → `Sakpata's Gauntlets R20`
  - `Match_RankAndPath_PicksLetter` (24, `Path: B`) → `Nyame Helm R20B`
  - `Match_RankFromName2_ReturnsName` (25, `Path: C`) → `Crocea Mors`
  - `Match_ParenthesisedRank` (30) → `Sworn Platemail (R30)`
  - `Match_RankBelowAllVariants_ReturnsBase` (Sworn Platemail, 21) → `Sworn Platemail`
  - `Match_RankZero` (Coiste Bodhar, 10) → `Coiste Bodhar`
  - `Match_FallsBackToLogName` (`Sam. Nodowa +2` / `samurai's nodowa +2`, 25) → `Samurai's Nodowa +2`
  - `Match_Alias` → `Moonshade Earring`; `Match_NonGear_ReturnsNull` (`Wind Crystal`) → null; `Match_NoRank_ReturnsMatchedName` (`Sakpata's Gauntlets`, null) → `Sakpata's Gauntlets`.
- [ ] **Step 2: Run** `dotnet test FFXIGearOptimizer.Tests --filter "FullyQualifiedName~Inventory"`. Expected: build fails (types missing).
- [ ] **Step 3: Implement.** Parser: a small RFC-4180 field splitter (quotes, `""`), columns found by header name. Matcher: one lookup of `Name`, `Name2`, `Aliases` → `Name`; a ranked index keyed by base name (lower-case), built from `Name` and `Name2` with `^(.*?) (?:\(R(\d+)\)|R(\d+)([A-D])?)$`, entry `(rank, letter, Name)`. Base of a matched item = the regex base of its `Name` if ranked, else its `Name`. Selection rule exactly as the spec, section 2.
- [ ] **Step 4: Run** the same filter. Expected: all pass.
- [ ] **Step 5: Commit** `feat(gear): read InvDump files and match rows to gear`.

### Task 2: Import plan and apply

**Files:**
- Create: `FFXIGearOptimizer.Core/Inventory/InvDumpImport.cs`
- Modify: `FFXIGearOptimizer.Core/Player/CharacterState.cs`
- Test: `FFXIGearOptimizer.Tests/Inventory/InvDumpImportTests.cs`, `FFXIGearOptimizer.Tests/CharacterStateTests.cs`

**Interfaces:**
- Consumes: `InvDumpMatcher.Match`.
- Produces: `record InvDumpImportPlan(IReadOnlyList<(string Name, GearOwnershipStatus? Current)> ToOwn, IReadOnlyList<string> Missing)`; `static InvDumpImportPlan InvDumpImport.Plan(Character character, IEnumerable<string> matchedNames, IReadOnlySet<string> knownItemNames)`; `void CharacterState.ApplyInvDumpImport(Character character, IEnumerable<string> toOwn, IEnumerable<string> toRemove, IReadOnlyList<GearSetDefinition> setDefinitions)`.

- [ ] **Step 1: Write the failing tests.** Plan: a found Untracked item and a found Wanted item are in `ToOwn` with their current status; a found Owned item is in neither list; an Owned item not found and known is in `Missing`; an Owned item not found and not known is in neither; duplicates in the matched names appear once. Apply: `ToOwn` names end Owned (Wanted entries updated, not duplicated); `toRemove` names are removed; with a one-rank set def whose piece has variants `X` and `X (R30)`, owning `X (R30)` by import removes an Owned `X`.
- [ ] **Step 2: Run** `dotnet test FFXIGearOptimizer.Tests --filter "FullyQualifiedName~InvDump|FullyQualifiedName~CharacterStateTests"`. Expected: build fails.
- [ ] **Step 3: Implement** both, reusing `OneRankPiece` for the rank rule.
- [ ] **Step 4: Run** the same filter. Expected: all pass.
- [ ] **Step 5: Commit** `feat(gear): plan and apply an InvDump import`.

### Task 3: Button and review dialog

**Files:**
- Create: `FFXIGearOptimizer.UI.Shared/Components/Characters/InvDumpImportDialog.razor`
- Modify: `FFXIGearOptimizer.UI.Shared/Components/Characters/CharacterGearTab.razor`

**Interfaces:**
- Consumes: Tasks 1 and 2.
- Produces: the dialog takes `InvDumpImportPlan Plan`, `string? FileCharacter`, `string CharacterName`, and closes with `DialogResult.Ok(IReadOnlyList<string> toRemove)` or cancels.

- [ ] **Step 1:** Button "Import from InvDump" (`label` wrapping a hidden `InputFile accept=".csv"`), read with `OpenReadStream(5 * 1024 * 1024)`; parse, match against `GearService.GetAllEquipment()`, build the plan, show the dialog; on Ok apply, save, refresh `_allItems`, and show the spec's message; a `FormatException` or read error shows `_scanError` and changes nothing. A file with nothing to own and nothing missing shows "Already up to date" without the dialog.
- [ ] **Step 2:** Build the solution (`dotnet build -nodeReuse:false`). Expected: 0 errors.
- [ ] **Step 3:** In the app with the user's file: dialog shows Staesse, the counts, and ticked missing items; Cancel changes nothing; Apply marks Sakpata's Gauntlets R20 and Nyame Helm R20B Owned; screenshots.
- [ ] **Step 4: Commit** `feat(gear): Import from InvDump button with review`.
