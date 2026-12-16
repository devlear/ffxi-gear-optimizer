# Custom Augmented Items: Design

Piece 3 of the InvDump work (after the All items list, #24, and the InvDump import, #25).

## Intent

Most augmented gear in FFXI is fixed or comes on set paths, and the shipped gear data already has those variants (Path A-D, R15-R30, Sortie +1/+2). A smaller group of gear takes augments the player chooses or rolls:

- **Ambuscade (JSE) capes**: the player picks the dye, thread, sap and resin.
- **Escha random-augment gear**: Herculean, Merlinic, Chironic, Valorous and Odyssean.
- **Alluvion Skirmish gear**: Taeon, Telchine, Helios and Acro.

Today the optimizer only knows the shipped presets for these: 123 cape builds, and almost nothing for Escha and Skirmish gear. So it can't use the copies the player actually owns. Custom items fix that. Each one is a per-character copy of a base item plus that copy's own augment stats, and the optimizer treats it like any other gear.

The user wants custom items made two ways: by the InvDump import, and by hand (create, edit, delete).

## Goals

- A character can hold custom items. Each is a base gear item plus augment stats, with a name. They are saved with the character.
- The InvDump import turns each augmented copy of a customizable-family item into a custom item, shown for review first. That copy is marked Owned, not the plain base item.
- The Gear tab lets the user create, edit and delete custom items.
- The optimizer (page and hill-climb workers), the engine adapter, the item picker and item cards see the active character's custom items like any other gear.

## Non-goals

- Preset builds for Escha or Skirmish gear. That is a separate later piece, mostly for automaton builds; today only Telchine's Enhancing Magic duration matters much.
- Custom items for fixed or path gear. The shipped variants cover them.
- Set bonuses for custom items. None of the customizable families are in sets.
- GearSwap import and the API endpoints. They keep using the shipped gear only.
- Any change to `FFXIGearOptimizer.Engine` or `Engine.Tests`.

## Anti-goals

- A custom item must never change the stats of the shipped base item or its presets.
- Never silently drop an augment the parser can't read. It shows on the item.
- Never mix two engine data builds inside one evaluation or run.

## Approaches

1. **Add custom items to the engine's gear file text at load.** (Picked.) The adapter appends the active character's custom items to the item file text that `GameData.Load` already reads. This happens in the page, and in each worker from the run's start message. There is no engine change. The cost is a `GameData` rebuild whenever the custom item set changes. That measured about 0.3 s on desktop .NET; WASM is slower, but it only happens on a change.
2. **An engine feature for adding items at run time.** An erratum, then a clean-room build, then the app work. It's cleaner and has no rebuilds, but it costs a full extra cycle first.
3. **Map a custom item to its base engine item and add the augments as a stat bonus.** Rejected: the engine has no per-item extra-stats input, so this would also need an engine change.

The user picked approach 1. If the WASM rebuild proves too slow in use, fall back to approach 2.

## Design

### Model (Core)

`CustomItem`, saved in a new `Character.CustomItems` list. Load uses `??= new()`, as `IgnoredItems` does, and needs no schema bump.

- `Id` (Guid).
- `Name`: shown name, unique per character. It must not match any shipped item's Name, Name2 or alias, so the engine's name lookup is unambiguous.
- `BaseItem`: the shipped item's Name2 (or Name if Name2 is empty). Its file and slot come from that item.
- `Augments`: gear stat key → value, using the keys `GearStatReader` reads, such as "STR", "Weapon Skill Damage", "Magic Attack" or "DA".
- `Unread`: augment lines the parser couldn't turn into stats. They're shown on the item and the user can dismiss them.
- `Source`: the raw InvDump augment string it came from, or null if made by hand.

`CustomItems.ToGearItem(custom, baseItem)` gives the shipped base item with Name and Name2 set to `custom.Name`, no aliases, and each augment added to the base value. Base 0 + augment works for a stat the base doesn't have.

Default name for an import: `"<Base Name> (custom N)"`, using the smallest free N for that base, for example "Herculean Boots (custom 1)".

Ownership uses the existing `GearOwnership` by name, so a custom item is Owned/Wanted/Working On like anything else. Deleting a custom item removes its ownership and Ignored entries. Renaming one moves them to the new name.

### Customizable families

These are kept in one list in Core:
- The 22 Ambuscade capes (the list in `EschaOdysseyCapeDataTests`).
- Herculean, Merlinic, Chironic, Valorous and Odyssean armor (5 pieces each).
- Taeon, Telchine, Helios and Acro armor.

Matching is by base item name. The builder may add other Skirmish or Escha random-augment sets after checking BG Wiki, and records each addition in the plan.

### Augment parser (Core, new)

`AugmentParser.Parse(string augments) → (Dictionary<string,double> Stats, List<string> Unread)`.

- Input is the InvDump `augments` field. Lines are split on `;`, and one line can hold several stats separated by spaces or ` /`, as in `Accuracy+20 Attack+20` and `Mag. Acc+20 /Mag. Dmg.+20`.
- It uses its own abbreviation map, covering every stat that appears for the customizable families in the user's file. Examples:

| InvDump text | Gear key |
|---|---|
| `Mag. Acc.` / `Mag. Acc` | Magic Accuracy |
| `"Mag.Atk.Bns."` | Magic Attack |
| `Mag. Dmg.` | Magic Damage |
| `"Dbl.Atk."` | DA |
| `"Triple Atk."` | TA |
| `"Store TP"` | Store TP |
| `Weapon skill damage +N%` | Weapon Skill Damage |
| `Crit.hit rate` | Crit Rate |
| `Damage taken-N%` | DT (negative) |
| `"Fast Cast"` | Fast Cast |
| `Enh. Mag. eff. dur.` | Enhancing Magic Duration |
| `Spell interruption rate down -N%` | SIRD |

  The builder fills in the rest from the file and BG Wiki's augment names.
- `Pet:` lines and any line it can't map go to `Unread`, whole.
- The same stat on two lines adds up (Valorous: `Attack+2` … `Attack+19`).
- ItemDescriptionParser is not reused. It reads game description wording, not augment abbreviations.

### InvDump import changes

- A matched row whose base item is in a customizable family and whose augments are not empty becomes a **custom candidate** instead of an Owned base item.
  - If an existing custom item has the same base and the same `Source` text, that's the match.
  - Otherwise, if one has the same base and the same parsed stats, that's the match.
  - Otherwise it's a new custom item.
- Two identical copies in one file make one custom item.
- The review dialog gets a **"New custom items"** section, ticked by default. Each entry shows the name, base, parsed stat lines and unread lines.
- Matched existing custom items are marked Owned the same way as other items.
- Owned custom items not found in the file go in "No longer in the file", like other Owned items. Hand-made ones also appear there; they start unticked.
- A row with augments that matched a non-family base item, and whose augments are not `Path: X`, `Enhances … effect` or a Sortie `System:` line, is listed under **"Augments not counted"**. This is information only.

### Engine (adapter only)

- `EngineHost` gets `UseCustomItems(IReadOnlyList<GearItem> items)`.
  - It builds a fingerprint from names and stats. When that differs from the current one, it rebuilds `GameData` from a source that appends each item's JSON to its base item's file text (`data/<file>.json`), and clears the `FindItem` cache.
  - An empty list means the shipped data.
- Readers that capture `Data`, such as `EngineHillClimbStats._data` and `WeaponSkillAccess`, must not hold a stale build across a change. The builder checks every reader the exploration found and either re-reads per run or confirms the capture is created after `UseCustomItems`.
- The page calls `UseCustomItems` with the active character's custom items:
  - when the character becomes active,
  - after any custom item change,
  - at the start of each optimizer run.

### Optimizer and workers

- `OptimizationRequest` gets `CustomItems` (materialized `GearItem`s).
- `OptimizationService` adds them to the candidates of their base item's slot, before `GearCandidates.For`. The name-based ownership filter then works unchanged.
- `HillClimbRunContext` carries the same list to workers. `HillClimbWorkerHost.Start` calls `UseCustomItems` before any evaluation of that run.

### UI

- **Gear tab:** a "Custom items" section listing the character's custom items, with New, Edit and Delete.
- **Edit dialog:**
  - Base item picker (any gear item; the family list only drives the import).
  - Name.
  - Stat lines, each a stat key picked from the known keys plus a value, with add and remove.
  - Unread lines shown read-only, each with a dismiss.
  - Delete asks first.
- **All items list:** custom items show as variants of their base item's row, with the same status cycle.
- **Item picker and item cards** (Calculator / Command Center equipment, `ItemCard`): include the active character's custom items. A single "character gear catalog" (shipped gear plus the active character's custom items) is how these lists get them.

### Calls settled after the builder check (designer's calls; the user can overrule)

- **Base item.** A custom item's base is the family piece's plain entry: the shipped item whose Name2 equals its Name, with the game export's base stats. Herculean's Accuracy+10 and Attack+10 are base stats in the export, so they stay.
  - Merlinic Dastanas and Merlinic Crackows ship only as "(Occult Acumen)" presets. The plan adds plain base entries for them through gear_overrides.json and GearStatEnricher.
  - A data test checks that every family piece has a plain entry equal to the export base.
  - The import's family-row base is always that plain entry, never a preset.
- **A copy that matches a preset exactly.** If a cape's (or any family piece's) parsed stats equal a shipped preset's stats exactly, the import marks that preset Owned and makes no custom item. Otherwise it makes a custom item.
  - Presets already marked Owned and not matched follow the normal "No longer in the file" rule.
- **Saved gear sets.** Renaming a custom item also renames it in the character's saved sets.
  - Deleting one leaves the old name in saved sets, where it shows as an unknown item, the same as a removed shipped item. The delete confirmation says how many saved sets use it.
  - Loading a saved set resolves names through the character gear catalog.
- **Pet-only copies** (Taeon, Helios, pet-augmented Herculean). They still become custom items, with their `Pet:` lines unread. That captures the real copy for later automaton work, and `Source` keeps the text, so a future parser can re-read it.
- **No active character (session mode).** There are no custom items. The Gear tab section needs a character, and `UseCustomItems` gets an empty list.

## Left to the builder

- Exact class and file names, the dialog layout, the fingerprint method, and which UI lists switch to the character gear catalog beyond the ones named above.
- The full abbreviation map, and any family additions (recorded in the plan).
- Timing the WASM rebuild in the app. If it's over about 3 s, say so before continuing.
