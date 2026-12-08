# Data request — `data/rebuilt/spell_damage.json`

Requested by spec 08 (`specs/08-spells.md`). The file holds the damage coefficients of 76 spells. Every value must come from the cited BG Wiki revision (BRIEF source rules). Where BG Wiki gives no number, write `null` and say why in `notes`; never guess. Also write `data/rebuilt/spell_damage.REPORT.md` (§5).

## 1. File shape

One JSON object:

```json
{ "source": "BG Wiki", "retrieved": "YYYY-MM-DD", "spells": [ /* 76 entries, §2 */ ] }
```

## 2. Entry

```json
{
  "name": "Fire VI",                     // exact spell name as on BG Wiki
  "url": "https://www.bg-wiki.com/ffxi/Fire_VI",
  "revid": 472120,                       // revision of the spell page
  "element": "Fire",                     // Fire | Ice | Wind | Earth | Thunder | Water | Light | Dark
  "skill": "Elemental",                  // Elemental | Dark | Ninjutsu | None (Quick Draw)
  "magicType": "Black",                  // Black | Ninjutsu | Ability (Quick Draw)
  "family": "nuke",                      // nuke | ja | helix | kaustra | impact | ninjutsu | quickDraw
  "tier": 6,                             // 1-6 for nukes; 2 for Helix II; 1/2/3 for Ichi/Ni/San; 0 otherwise
  "aoe": false,                          // true only for the -ja spells
  "magicAccuracyBonus": 0,               // spell's own MAcc bonus from its page notes (Stone V: 25)
  "dInt": [                              // family nuke, ja, helix, impact; else null
    { "from": 0,   "v": 1130, "m": 5.5 },
    { "from": 50,  "v": 1405, "m": 5.7 },
    { "from": 100, "v": 1690, "m": 4.7 },
    { "from": 200, "v": 2160, "m": 3.7 },
    { "from": 300, "v": 2530, "m": 2.85 },
    { "from": 400, "v": 2815, "m": 1.97 },
    { "from": 500, "v": 3012, "m": 1 },
    { "from": 600, "v": 3112, "m": 0 }
  ],
  "coefficientSource": { "url": "https://www.bg-wiki.com/ffxi/Magic_Damage", "revid": 777379 },
  "ninjutsu": null,                      // family ninjutsu: { "v": 134, "m": 1.5, "skillMin": 275, "skillMax": 475 }
  "kaustra": null,                       // family kaustra: { "levelFactor": 0.067, "constant": 37, "dIntFactor": 0.67, "dIntCap": 300 }
  "quickDraw": null,                     // family quickDraw: { "gearMultiplier": 2 }
  "helix": null,                         // family helix: { "forcesDayWeather": true }
  "notes": ""                            // quotes for anything unusual; every null explained here
}
```

Rules:

- `dInt` bands: one object per column of the Magic Damage tables ("ΔINT: 0-49", "50-100", "100-199", …). `from` = the column's first dINT, `v` = the V value at `from`, `m` = the M value of that column. The last band has `m` 0 where the table shows a flat value. A blank cell is `null` (with a note); do not carry a neighbour's value. Impact: one band `{from: 0, v: 939, m: 2.335}` from its own page (`coefficientSource` = Impact).
- `coefficientSource` names the page the bands came from (normally Magic Damage). If the spell page's banded fields (`base0`, `base50`, `multiplier049`, …) differ from Magic Damage, use Magic Damage and quote both in `notes`. The old single `base`/`multiplier` fields are not used; quote them in `notes` when they differ.
- Ninjutsu `v`, `m`, `skillMin`, `skillMax` come from Category:Ninjutsu's tables; if the spell page's `base`/`multiplier` differs (Hyoton: Ni shows 68), keep the category value and quote the page in `notes`.
- Helix II: all eight use the "Helix II Spells" table of Magic Damage. A cell marked `{{Verification}}` keeps its number and gets a note.
- Quick Draw shots have no page of their own ("Earth Shot" and "Fire Shot" do not exist): `url`/`revid` = the Quick Draw page.
- `element` uses BG Wiki's word "Thunder"; the engine maps it to `Lightning`.

## 3. The 76 spells

| Family | Spells | Count |
|---|---|---|
| nuke | Stone, Stone II … Stone VI; Water … Water VI; Aero … Aero VI; Fire … Fire VI; Blizzard … Blizzard VI; Thunder … Thunder VI | 36 |
| ja | Stoneja, Waterja, Aeroja, Firaja, Blizzaja, Thundaja | 6 |
| helix | Geohelix II, Hydrohelix II, Anemohelix II, Pyrohelix II, Cryohelix II, Ionohelix II, Luminohelix II, Noctohelix II | 8 |
| kaustra | Kaustra | 1 |
| impact | Impact | 1 |
| ninjutsu | Doton, Suiton, Huton, Katon, Hyoton, Raiton: Ichi, Ni, San | 18 |
| quickDraw | Earth Shot, Water Shot, Wind Shot, Fire Shot, Ice Shot, Thunder Shot | 6 |

## 4. Small examples

```json
{ "name": "Raiton: San", "url": "https://www.bg-wiki.com/ffxi/Raiton:_San", "revid": 776834,
  "element": "Thunder", "skill": "Ninjutsu", "magicType": "Ninjutsu", "family": "ninjutsu", "tier": 3,
  "aoe": false, "magicAccuracyBonus": 0, "dInt": null, "coefficientSource": { "url": "https://www.bg-wiki.com/ffxi/Category:Ninjutsu", "revid": 777033 },
  "ninjutsu": { "v": 134, "m": 1.5, "skillMin": 275, "skillMax": 475 },
  "kaustra": null, "quickDraw": null, "helix": null, "notes": "" }
```

```json
{ "name": "Fire Shot", "url": "https://www.bg-wiki.com/ffxi/Quick_Draw", "revid": 775674,
  "element": "Fire", "skill": "None", "magicType": "Ability", "family": "quickDraw", "tier": 0,
  "aoe": false, "magicAccuracyBonus": 0, "dInt": null, "coefficientSource": { "url": "https://www.bg-wiki.com/ffxi/Quick_Draw", "revid": 775674 },
  "ninjutsu": null, "kaustra": null, "quickDraw": { "gearMultiplier": 2 }, "helix": null,
  "notes": "No page 'Fire Shot' on BG Wiki; damage formula from Quick Draw." }
```

A band with no number on BG Wiki: `{ "from": 200, "v": null, "m": null }` and a note such as `"Magic Damage table cell blank for dINT 200+ (rev 777379)"`.

## 5. Report

`data/rebuilt/spell_damage.REPORT.md`: the pages read with revision ids and dates; the count per family (must total 76); every `null` with its reason; every place where a spell page and Magic Damage / Category:Ninjutsu disagree, with both values quoted; and how the engine-side checks below were run.

Checks the builder should run before delivering: 76 entries, unique names; every banded spell has `from` values strictly increasing starting at 0; at each band boundary the previous band's value `v + (from' − from) × m` is within 1 of the next band's `v` (for example Thundaja 1200 + 50 × 3.75 = 1387.5 against 1387); report any larger gap; Fire VI, Stone V, Stone VI, Thundaja and the Helix II rows match spec 08 §3.2's values.
