# Data request: buffs and job traits

**For:** spec `specs/02-buffs.md` (buffs) and spec 01 (player stats; job traits).
**Produce:** `data/rebuilt/buffs.json` and `data/rebuilt/traits.json`, from BG Wiki only (rules in `BRIEF.md`).
**Snapshot date for citations:** 2026-12-01.

## General rules

1. Every entry carries `url` (the BG Wiki page the numbers came from) and `revid` (the page's revision id when you read it: `wgRevisionId` in the page HTML, or `revid` from `api.php?action=parse&prop=revid`). If one entry's numbers come from two pages (e.g. a song's category page and its own page), list both in `sources` (array of `{ "url", "revid" }`) instead of `url`/`revid`.
2. Copy numbers exactly as BG Wiki shows them. Where BG Wiki gives an `n/1024` (or `n/256`) fraction, record the **numerator and denominator**, not the percentage (`{ "num": 320, "den": 1024 }`). Where it gives only a percentage, record `{ "pct": 15 }`. Where it gives a flat number, record the integer.
3. Never fill a gap by guessing or by arithmetic you invented. If BG Wiki has no value, write `null` and add the entry's name and the missing field to the `gaps` array at the top of the file. If two BG Wiki pages disagree, take the more specific page (the spell's or roll's own page over a category page), and add a `conflicts` entry: `{ "entry", "field", "values": [ { "value", "url" } ] }`.
4. Ids are the in-game English name in `PascalCase` with punctuation removed (`"Valor Minuet V"` -> `"ValorMinuetV"`, `"Fighter's Roll"` -> `"FightersRoll"`, `"Indi-Fury"`/`"Geo-Fury"` -> `"Fury"`). The engine's enums use these ids.
5. Stat names are the ones in the table at the end of this file. If you meet a stat that is not in the table, use the BG Wiki link text in PascalCase and list it in `gaps` with the note `"new stat"`.
6. Output UTF-8 JSON, 2-space indent, no comments, no trailing commas.

## File 1: `data/rebuilt/buffs.json`

Top-level shape:

```json
{
  "generated": "2026-12-01",
  "gaps": [],
  "conflicts": [],
  "songs": [ /* Song */ ],
  "rolls": [ /* Roll */ ],
  "geomancy": [ /* GeoSpell */ ],
  "whiteMagic": [ /* Spell: Haste, Haste II, Boost-*, Gain-* */ ],
  "foods": [ /* Food */ ],
  "jobAbilities": [ /* JobAbility */ ],
  "storms": [ /* Storm */ ],
  "songModifiers": { /* Soul Voice, Marcato */ },
  "rollModifiers": { /* Crooked Cards, Phantom Roll+ rule, bust count */ },
  "geoModifiers": { /* Bolster, Blaze of Glory, Ecliptic Attrition, Entrust */ }
}
```

### Songs (`songs[]`) — scope

Every tier of: Minuet (Valor Minuet I–V), March (Advancing, Victory, Honor), Madrigal (Sword, Blade), Prelude (Hunter's, Archer's), Minne (Knight's Minne I–V), Paeon (Army's Paeon I–VI), Ballad (Mage's Ballad I–III), Etude (all 14: Sinewy … Enchanting, Herculean … Bewitching), Mambo (Sheepfoe, Dragonfoe), Carol (Fire … Dark Carol I and II). Sources: the category pages (`https://www.bg-wiki.com/ffxi/Category:Minuet` etc.), each song's own page, and `https://www.bg-wiki.com/ffxi/Bgwiki:SongPotency` (the per-Song+ potency tables that the category pages transclude).

Fields:

| Field | Meaning |
|---|---|
| `id`, `name`, `family` | `family` is one of `Minuet, March, Madrigal, Prelude, Minne, Paeon, Ballad, Etude, Mambo, Carol` |
| `effects[]` | one per stat the song changes: `{ "stat", "capPotency", "unit" }` — `capPotency` is the "Potency Cap" (or "Potency at Cap") column of the category page's "Skill Caps per Spell" table; `unit` is `"flat"`, `"frac1024"` (March haste), `"perTick"` (Paeon HP, Ballad MP) |
| `skillCap` | the "Skill Cap" column as written (string, e.g. `"871~874"`) |
| `songPlusRule` | `"percent10"` (each +1 adds 10% of potency, as written for Minuet/March/Madrigal/Prelude/Minne/Mambo/Carol I) or `"flat1"` (each +1 adds 1, Etude/Paeon/Ballad) or `"nullify1pct"` (Carol II) |
| `songPlusMax` | "The maximum … bonus available from equipment is +N" from the category page |
| `songPlusTable` | from Bgwiki:SongPotency: an array indexed 0..`songPlusMax` of the potency **at skill cap** for that Song+ (per stat if more than one, e.g. Honor March: `{ "Haste": {num,den}, "Attack": 168, ... }`). `null` if the template has no row |
| `meritPerLevel`, `meritMaxLevels` | Bard Group 1 merit, e.g. Minuet `+1` attack per level, 5 levels; `null` for families with no merit |
| `jobPointPerLevel`, `jobPointMaxLevels` | e.g. Minuet `+1` attack per level, 20 levels; `null` if none |
| `etudeSkillTiers` | Etudes only: `[ { "skillMin", "skillMax", "potency" } ]` from the Etude category table |
| `elementResist` | Carols only: element and base resistance (`+80` tier I, `+100` tier II), tier II nullify % |

Example (fill exactly like this):

```json
{
  "id": "ValorMinuetV",
  "name": "Valor Minuet V",
  "family": "Minuet",
  "sources": [
    { "url": "https://www.bg-wiki.com/ffxi/Category:Minuet", "revid": 735344 },
    { "url": "https://www.bg-wiki.com/ffxi/Bgwiki:SongPotency", "revid": 778413 },
    { "url": "https://www.bg-wiki.com/ffxi/Valor_Minuet_V", "revid": 723029 }
  ],
  "skillCap": "871~874",
  "effects": [
    { "stat": "AttackFlat", "capPotency": 124, "unit": "flat" },
    { "stat": "RangedAttackFlat", "capPotency": 124, "unit": "flat" }
  ],
  "songPlusRule": "percent10",
  "songPlusMax": 8,
  "songPlusTable": [124, 136, 148, 161, 173, 186, 198, 210, 223],
  "meritPerLevel": 1, "meritMaxLevels": 5,
  "jobPointPerLevel": 1, "jobPointMaxLevels": 20,
  "etudeSkillTiers": null,
  "elementResist": null
}
```

(These numbers were read from the cited revisions on 2026-12-01; re-read them. Always record the SongPotency table as shown, even where it is not `floor(base × (1 + 0.1n))` — Honor March's table, for example, steps by +12/1024 haste, +16 attack and +4 accuracy per point.)

### Rolls (`rolls[]`) — scope

Every Phantom Roll whose effect is a player stat: Chaos, Samurai, Fighter's, Rogue's, Hunter's, Wizard's, Warlock's, Tactician's, Allies', Ninja, Monk's, Drachen (pet), Evoker's, Puppet (pet), Beast (pet), Magus's, Gallant's, Runeist's, Caster's, Courser's, Blitzer's, Dancer's, Scholar's, Companion's (pet), Choral, Healer's. Record the excluded ones too (Corsair's, Miser's, Avenger's, Naturalist's, Bolter's) with `"excluded": true` and the effect text, so the list is complete (31 rolls). Source: each roll's own page (`https://www.bg-wiki.com/ffxi/Chaos_Roll` …) and `https://www.bg-wiki.com/ffxi/Phantom_Roll`.

Fields:

| Field | Meaning |
|---|---|
| `id`, `name`, `url`, `revid`, `levelObtained` | |
| `stat` | the stat the roll changes (one roll can change two: e.g. Chaos -> `AttackPct` and `RangedAttackPct`; give `stats: [...]`, same values apply to each) |
| `target` | `"player"` or `"pet"` |
| `unit` | `"flat"`, `"pct"` (BG Wiki gives a whole percentage), `"frac1024"` |
| `values` | object with keys `"1"`..`"11"` and `"bust"`; each a number (flat/pct) or `{num,den}` |
| `luckyNumber`, `unluckyNumber` | from the description ("Lucky Number: 4. Unlucky Number: 8.") |
| `rollPlusPerPoint` | the "Roll +1" row |
| `jobBonus` | `{ "job": "DRK", "item": null, "value": ... }` from the "Modifier" and "Bonus" rows (three-letter job code). For Allies', Blitzer's, Caster's, Courser's and Tactician's Rolls the Modifier row names a Corsair equipment piece instead of a job (e.g. Caster's: "Navarch's Culottes +2"): set `job` to `null`, `item` to the name in the Modifier row, and copy the page's "Equipment Modifying Ability" rows into `itemBonusList` (`[ { "item", "effect" } ]`). `null` if the page has no Modifier row (e.g. Avenger's) |
| `bustIsNegative` | true if the BUST row is a penalty to the same stat; `null` if the BUST cell is blank |

Example:

```json
{
  "id": "ChaosRoll",
  "name": "Chaos Roll",
  "url": "https://www.bg-wiki.com/ffxi/Chaos_Roll",
  "revid": 766792,
  "levelObtained": 14,
  "stats": ["AttackPct", "RangedAttackPct"],
  "target": "player",
  "unit": "frac1024",
  "values": {
    "1": { "num": 64, "den": 1024 }, "2": { "num": 80, "den": 1024 },
    "3": { "num": 96, "den": 1024 }, "4": { "num": 256, "den": 1024 },
    "5": { "num": 112, "den": 1024 }, "6": { "num": 128, "den": 1024 },
    "7": { "num": 160, "den": 1024 }, "8": { "num": 32, "den": 1024 },
    "9": { "num": 176, "den": 1024 }, "10": { "num": 192, "den": 1024 },
    "11": { "num": 320, "den": 1024 },
    "bust": { "num": -100, "den": 1024 }
  },
  "luckyNumber": 4,
  "unluckyNumber": 8,
  "rollPlusPerPoint": { "num": 32, "den": 1024 },
  "jobBonus": { "job": "DRK", "value": { "num": 100, "den": 1024 } },
  "bustIsNegative": true
}
```

`rollModifiers` (from `https://www.bg-wiki.com/ffxi/Crooked_Cards` and `https://www.bg-wiki.com/ffxi/Phantom_Roll`): `{ "crookedCardsMultiplier": {"pct": 20}, "crookedCardsAppliesToBust": true, "rollPlusOnlyHighestApplies": true, "levelPenaltyFormula": "<text as written>", "url"/"revid" }`.

### Geomancy (`geomancy[]`) — scope

Every Indi-/Geo- buff that changes a player stat: Acumen, Attunement, Barrier, Fend, Focus, Fury, Haste, Precision, Refresh, Regen, Voidance, and the seven base-stat spells (STR, DEX, VIT, AGI, INT, MND, CHR). Also record the enemy debuffs that change a stat the engine uses against the target (Frailty, Wilt, Torpor, Malaise, Languor, Slip, Vex, Fade, Slow, Gravity, Paralysis, Poison) with `"target": "enemy"` — spec 02 does not apply them, but the enemy spec will. Source: `https://www.bg-wiki.com/ffxi/Category:Geomancy` (the "Spells" table) and each spell's own page (e.g. `https://www.bg-wiki.com/ffxi/Indi-Fury`).

Fields: `id`, `name` (`"Indi-Fury / Geo-Fury"`), `sources`, `target`, `stats` (e.g. `["AttackPct","RangedAttackPct"]`), `unit` (`"flat"`, `"pctTenths"` for values shown as e.g. `+34.7%` — record them as integers in tenths of a percent, `347`, or as `{num,den}` if the spell's own page gives a /1024 fraction), `minPotency` (0 skill), `maxPotency` (900 combined skill), `skillPerTier` (as written; string if it has hover text), `geomancyPlusTable` (the five "Additional Potency from Geomancy+" columns: `{ "3": ..., "5": ..., "6": ..., "7": ..., "10": ... }` keyed by the Geomancy+ value of Eminent Bell, Dunna/Nepote/Bagua Charm, Bagua Charm +1, Bagua Charm +2, Idris), and `perGeomancyPlus` (the per-point step only if a page states it; else `null`).

Example:

```json
{
  "id": "Fury",
  "name": "Indi-Fury / Geo-Fury",
  "sources": [
    { "url": "https://www.bg-wiki.com/ffxi/Category:Geomancy", "revid": 754542 },
    { "url": "https://www.bg-wiki.com/ffxi/Indi-Fury", "revid": 697308 }
  ],
  "target": "player",
  "stats": ["AttackPct", "RangedAttackPct"],
  "unit": "pctTenths",
  "minPotency": 46,
  "maxPotency": 347,
  "skillPerTier": "for +0.1%: 3 (30 per +1%)",
  "geomancyPlusTable": { "3": 81, "5": 135, "6": 162, "7": 189, "10": 270 },
  "perGeomancyPlus": null
}
```

`geoModifiers`: from `https://www.bg-wiki.com/ffxi/Bolster`, `/Blaze_of_Glory`, `/Ecliptic_Attrition`, `/Entrust`: `{ "bolsterMultiplier": 2, "blazeOfGloryPct": 50, "eclipticAttritionPct": 25, "rounding": "<as written>", "entrustIgnoresGeomancyPlus": true, "entrustIgnoresBolster": true, ... }`, each with `url`/`revid`.

### Food (`foods[]`)

`BuffSelection.Food` names a food by item name, so `buffs.json` needs a `foods` array. Scope: every food in BG Wiki's `Category:Food` subcategories whose effects include Attack, Ranged Attack, Accuracy, Ranged Accuracy, Magic Accuracy, Magic Attack Bonus, Defense, Evasion, Magic Evasion, Store TP, a base stat, or HP/MP. At minimum: Grape Daifuku (+1), Rolanberry Daifuku (+1), Sublime Sushi (+1), Red Curry Bun / R. Curry Bun +1, Tropical Crepe and its HQs, Miso Ramen (+1), Squid Sushi (+1), Behemoth Steak (+1), and every other food with an Attack or Accuracy percentage. Source: each food's own page (e.g. `https://www.bg-wiki.com/ffxi/Grape_Daifuku`); use the "Food Effects" box, not the item description, and record any difference between them in `conflicts`.

Fields: `id`, `name` (the item name exactly as BG Wiki titles the page), `url`, `revid`, `flat` (stat -> integer), `percent` (array of `{ "stat", "pct", "cap" }`, `pct` exactly as shown, decimals allowed, `cap` `null` if none), `pet` (same two fields for "Pet:" effects, or `null`), `partySizeVariants` (only for foods whose box lists "Solo / 2-3 Party Members / 4+ Party Members", like Red Curry Bun: `[ { "partySize": "1" | "2-3" | "4+", "flat", "percent" } ]`; the top-level `flat`/`percent` are then the Solo values), and `capNote` (any "Cap: 150@652 Base Attack"-style text, verbatim).

Example (`https://www.bg-wiki.com/ffxi/Grape_Daifuku`, revision 594774):

```json
{
  "id": "GrapeDaifuku",
  "name": "Grape Daifuku",
  "url": "https://www.bg-wiki.com/ffxi/Grape_Daifuku",
  "revid": 594774,
  "flat": { "HP": 20, "STR": 2, "VIT": 3, "MagicAttackBonus": 3 },
  "percent": [
    { "stat": "AccuracyFlat", "pct": 10, "cap": 80 },
    { "stat": "AttackFlat", "pct": 10, "cap": 50 },
    { "stat": "RangedAccuracyFlat", "pct": 10, "cap": 80 },
    { "stat": "RangedAttackFlat", "pct": 10, "cap": 50 }
  ],
  "pet": {
    "flat": { "HP": 20, "STR": 2, "VIT": 3, "MagicAttackBonus": 14 },
    "percent": [
      { "stat": "AccuracyFlat", "pct": 10, "cap": 105 },
      { "stat": "AttackFlat", "pct": 10, "cap": 75 },
      { "stat": "RangedAccuracyFlat", "pct": 10, "cap": 105 },
      { "stat": "RangedAttackFlat", "pct": 10, "cap": 75 }
    ]
  },
  "partySizeVariants": null,
  "capNote": null
}
```

Known conflict to record: Red Curry Bun (`https://www.bg-wiki.com/ffxi/Red_Curry_Bun`, revision 677698) — the item description says "Ranged Attack+23% (Max. 150)"; the Food Effects box says "Ranged Attack +23% (Cap: 75@375 Base Ranged Attack)".

### Job abilities (`jobAbilities[]`)

For each job ability in spec 02 §3.7, record `{ "id", "name", "url", "revid", "job", "levelObtained", "notesVerbatim" (the stat lines of the page's Notes, verbatim), "jobPointEffect" ("Effect of each Rank" text), "jobPointRanks", "meritEffect", "meritRanks" }`. These are a check, not an input: spec 02 gives the numbers, and the implementer compares them with this file.

### White magic and storms

`whiteMagic[]`: Haste (`{num:150,den:1024}`), Haste II (`{num:307,den:1024}`), Boost-STR … Boost-CHR, Gain-STR … Gain-CHR: `{ "id", "name", "url", "revid", "stat", "potencyFormula": "<as written>", "minPotency", "maxPotency", "skillAtCap" }`. Sources: `https://www.bg-wiki.com/ffxi/Haste`, `/Haste_II`, `/Category:Boost_Spell`, `/Category:Gain_Spell`. Also the "Gain Stat +" equipment rows on the Gain category page: `gainPlusGear: [ { "item", "bonus" } ]` (record the bonus as written; spec 02 treats it as out of scope until its unit is confirmed).

`storms[]`: all 16 (Sandstorm … Aurorastorm, and the II versions) from `https://www.bg-wiki.com/ffxi/Category:Storm`: `{ "id", "name", "tier", "element", "stat", "stormsurgeBonus": { "1": 3, "4": 6, "5": 7 } }`, using the table's 1/5, 4/5, 5/5 columns. Do not fill 2/5 and 3/5 (BG Wiki doesn't list them): leave them out and add a `gaps` entry.

## File 2: `data/rebuilt/traits.json`

Scope: every job trait that changes a player stat. Start from `https://www.bg-wiki.com/ffxi/Category:Job_Traits` and include at least: Accuracy Bonus, Attack Bonus, Defense Bonus, Evasion Bonus, Magic Accuracy Bonus, Magic Attack Bonus, Magic Defense Bonus, Magic Evasion Bonus, Double Attack, Triple Attack, Dual Wield, Martial Arts, Store TP, Crit. Atk. Bonus, Crit. Def. Bonus, Critical Hit Rate, Fast Cast, Subtle Blow, Max HP Boost, Max MP Boost, Conserve MP, Conserve TP, Skillchain Bonus, Mag. Burst Bonus, Weapon Skill Damage, WS Damage Boost, Smite, Zanshin, Kick Attacks, Counter, Rapid Shot, Snapshot, Recycle, Dead Aim, True Shot, Fencer, Tactical Parry, Tactical Guard, Shield Mastery, Shield Def. Bonus, Auto Refresh, Auto Regen, Clear Mind, Damage Limit+, Occult Acumen, Inquartata, Tandem Strike, Tandem Blow, Ninja Tool Expertise, Daken, Elemental Celerity, Stormsurge (none of the Resist-* traits; record them as `"excluded": true` with no tiers so the list is complete). For each trait, its own page (e.g. `https://www.bg-wiki.com/ffxi/Attack_Bonus`) gives the tiers and the job/level table.

Fields per trait:

| Field | Meaning |
|---|---|
| `id`, `name`, `url`, `revid` | |
| `stat`, `unit` | stat name (table below); `"flat"`, `"pct"`, or `{num,den}`-style `"frac1024"` |
| `tiers[]` | `{ "tier": 1, "value": 10 }`, the value **of that tier** (not the increment), as the page shows it |
| `grants[]` | one per job that learns it: `{ "job": "WAR", "levels": [ { "tier": 1, "level": 30 }, ... ], "jobPointGift": [ { "tier": 6, "jobPoints": 1200 } ] }` — `level` is main-job level; a tier that BG Wiki marks as gained from Job Point gifts goes in `jobPointGift` with the JP spent; a tier granted via merits goes in `merit: [ { "tier", "meritLevels" } ]` |
| `subJobRule` | text as written if the page says sub jobs grant it differently (e.g. "highest tier available" from the category page applies to all) |
| `notes` | short text only when the page states a cap or a "does not stack with" rule |

Example (from `https://www.bg-wiki.com/ffxi/Attack_Bonus`, revision 643015, read 2026-12-01):

```json
{
  "id": "AttackBonus",
  "name": "Attack Bonus",
  "url": "https://www.bg-wiki.com/ffxi/Attack_Bonus",
  "revid": 643015,
  "stat": "AttackFlat",
  "alsoStats": ["RangedAttackFlat"],
  "unit": "flat",
  "tiers": [
    { "tier": 1, "value": 10 }, { "tier": 2, "value": 22 }, { "tier": 3, "value": 35 },
    { "tier": 4, "value": 48 }, { "tier": 5, "value": 60 }, { "tier": 6, "value": 72 },
    { "tier": 7, "value": 84 }, { "tier": 8, "value": 96 }
  ],
  "grants": [
    { "job": "DRK", "levels": [ { "tier": 1, "level": 10 }, { "tier": 2, "level": 30 }, { "tier": 3, "level": 50 }, { "tier": 4, "level": 70 }, { "tier": 5, "level": 76 }, { "tier": 6, "level": 83 }, { "tier": 7, "level": 91 }, { "tier": 8, "level": 99 } ], "jobPointGift": [] },
    { "job": "DRG", "levels": [ { "tier": 1, "level": 10 }, { "tier": 2, "level": 91 } ], "jobPointGift": [] },
    { "job": "WAR", "levels": [ { "tier": 1, "level": 30 }, { "tier": 2, "level": 65 }, { "tier": 3, "level": 91 } ], "jobPointGift": [] },
    { "job": "BLU", "requiresSetSpells": true,
      "levels": [ { "tier": 1, "level": 38 }, { "tier": 2, "level": 63 }, { "tier": 3, "level": 86 }, { "tier": 4, "level": 99 } ],
      "jobPointGift": [ { "tier": 5, "jobPoints": 100 }, { "tier": 6, "jobPoints": 1200 } ] }
  ],
  "subJobRule": "Stacking a higher and lower tier through sub jobs always just results in the highest trait level available (Category:Job Traits).",
  "notes": "Physical attacks includes both attack and ranged attack."
}
```

The BLU row shows how to record tiers that need set Blue Magic (`*` on the page: `requiresSetSpells: true`) and tiers from job gifts (`**`, "Requires the 100 or 1,200 Blue Mage job gift"). The page does not say which gift gives which tier; the pairing above (V at 100, VI at 1200) is the request author's reading — check it on the Blue Mage job-gift list, and if BG Wiki doesn't settle it, keep it and add a `gaps` entry.

Also record, from `data/job_gifts.json`-style lists on each job's Job Point page if BG Wiki gives them (`https://www.bg-wiki.com/ffxi/Job_Points` and job pages), any gift that raises a trait tier, under that trait's `jobPointGift`.

## Stat names

Use these names (they match spec 01 / 02):

`STR, DEX, VIT, AGI, INT, MND, CHR, HP, MP, HPPct, MPPct, AttackFlat, AttackPct, RangedAttackFlat, RangedAttackPct, AccuracyFlat, RangedAccuracyFlat, DefenseFlat, DefensePct, EvasionFlat, MagicAccuracy, MagicAttackBonus, MagicDefenseBonus, MagicEvasion, MagicHaste (frac1024), JobAbilityHaste (frac1024), GearHaste (frac1024), DoubleAttack, TripleAttack, QuadAttack, CriticalHitRate, CriticalHitDamage, StoreTP, DualWield, MartialArts, SubtleBlow, SubtleBlowII, FastCast, ConserveMP, ConserveTP, SkillchainBonus, MagicBurstBonus, WeaponSkillDamage, Regain, Regen, Refresh, Snapshot, RapidShot, Counter, KickAttacks, ZanshinRate, CritDefense, DamageLimit, PetAttackFlat, PetAccuracyFlat, PetRangedAttackFlat, PetRangedAccuracyFlat, PetMagicAttackBonus, PetMagicAccuracy, PetDefenseFlat, PetEvasionFlat, PetRegen, PetDamageTakenPct, DamageTakenPct, PhysicalDamageTakenPct, MagicDamageTakenPct, EnmityFlat, TPBonus, MaxTPBonusOnWS`.
