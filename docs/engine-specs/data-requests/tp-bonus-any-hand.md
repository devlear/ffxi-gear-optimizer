# Data request: `data/rebuilt/tp_bonus_any_hand.json`

**For:** spec 01 errata E18 and spec 04 errata P13 (TP Bonus from augmented weapons in any slot).
**Source rule:** BG Wiki only, every entry with the page URL and revision id. Never guess.

## What goes in

Every weapon in the export (`data/weapons.json`, `data/ranged.json`) whose `TP Bonus` value is a **TP Bonus augment** of the kind [TP Bonus] (rev 774982) describes: "Weapons with TP Bonus augments grant their TP Bonus to all Weapon Skills, even those performed with a different weapon." The page names three families:

- Trial of the Magians weapons (example: Ataktos; Thibron is one, [Thibron] rev 760808, "Available Augments: TP Bonus +1000")
- Odyssey weapons (example: Ikenga's Axe)
- Unity weapons (example: Kunimune +1)

Include an item only if its BG Wiki page shows TP Bonus as an augment (or the family page lists it with a TP Bonus augment). A weapon whose TP Bonus is a base stat (Aeneas, Chango, Fomalhaut) does **not** go in. Match the export by `Name2` (one entry per export variant).

## File shape

```json
{
  "source": "BG Wiki",
  "retrieved": "YYYY-MM-DD",
  "gaps": [],
  "items": [
    { "name": "Thibron", "file": "weapons", "family": "magian", "tpBonus": 1000,
      "url": "https://www.bg-wiki.com/ffxi/Thibron", "revid": 760808 }
  ]
}
```

`tpBonus` is the augment value from BG Wiki. If it differs from the export's `TP Bonus`, list the item in `gaps` with both values. The engine uses the export value.
