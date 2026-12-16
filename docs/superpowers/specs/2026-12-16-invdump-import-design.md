# InvDump import on the Gear tab

Approved in conversation on 2026-12-16. Piece 2 of the InvDump order: All items list (done, PR #24), then this import, then custom augmented items.

## Intent

The Windower `invdump` addon writes `inventory_full_<Character>_<yyyyMMdd_HHmmss>.csv`, one row per item in every bag (inventory, safes, storage, locker, satchel, sack, case, wardrobes 1-8). The user wants a button on the Gear tab that reads that file and brings the character's Owned marks in line with what they actually hold, so the optimizer's inventory filter matches the game without clicking chips by hand. GearSwap scan only adds; this import is the authoritative one and can also remove.

## File format

Header: `container_id,container_name,slot,item_id,item_name,item_name_log,count,status,rank,augments,extdata`. Fields can be quoted with `""` escapes (augments such as `"Enhances ""Fold"" effect"` or `"INT+20;Mag. Acc+20 /Mag. Dmg.+20"`). `rank` is blank or an integer. `augments` holds `Path: A` for Odyssey/Unity pieces, free augment text otherwise.

## Behaviour

1. **Button** "Import from InvDump" next to "Scan from GearSwap". It opens a file picker for a `.csv` (browser and desktop, read locally).
2. **Matching a row** to a gear item:
   - Look up `item_name`, then `item_name_log`, case-insensitively, against every gear item's `Name`, `Name2` and `Aliases`; the result is the item's `Name` (the name ownership is stored under).
   - When the row has a rank, pick among that base item's ranked variants (names ending ` R<n>`, ` R<n><A-D>` or ` (R<n>)`, in `Name` or `Name2`) the highest rank at or below the row's rank whose letter, if it has one, equals the row's path letter (`Path: X` in augments). Ties at one rank prefer the variant with the matching letter. No candidate at or below the rank: the base item. Examples from the user's file: Sakpata's Gauntlets rank 23 → R20; Nyame Helm rank 24 path B → R20B; Crocea Mors rank 25 path C → the item named R25C; Sworn Platemail rank 30 → `Sworn Platemail (R30)`; Sworn Gauntlets rank 21 → base; Coiste Bodhar rank 10 → R0.
   - Augment text is otherwise ignored (piece 3). Rows that match no gear item (crystals, vouchers) are ignored.
3. **Review dialog** before anything is saved:
   - The character name from the file name, with a warning when it differs from the selected character.
   - "Will be marked Owned (N)": matched items not already Owned, with their current status (Untracked, Wanted, Working On).
   - "No longer in the file (M)": items the character has Owned that exist in the gear data and were not matched. Each has a checkbox, ticked by default. The dialog notes that gear on Storage Slips or on another character is not in the dump.
   - Owned items whose name is no longer in the gear data are not listed and not touched.
   - Apply and Cancel. Nothing changes on Cancel.
4. **Apply**: matched items become Owned; ticked items are removed from ownership; the one-rank-owned rule (Limbus) still holds, so owning one rank clears another Owned rank of the same piece. Save, refresh the set panels and the All items list, and show "Imported: N marked Owned, M removed."
5. **Errors**: a file without the `item_name` header column shows an error and changes nothing.

## Non-goals

The job gifts file, augment stats, Storage Slip contents, item counts, and which bag an item is in.

## Approaches

- **Core parser and matcher, review dialog in UI.Shared (chosen).** Testable without bUnit; the dialog is thin.
- Reuse the GearSwap scan path (add-only). Rejected: the user chose removal with review.
- Silent sync without review. Rejected: slipped and mule gear would be removed without warning.

## Left to the builder

Class and file names, the dialog's look (follow `WantedListDialog`), the max file size (a few MB is plenty: the sample is 937 rows).
