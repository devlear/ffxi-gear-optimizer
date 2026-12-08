# Data request — `data/rebuilt/item_effects.json`

Requested by spec 07 (`specs/07-item-effects.md`). The file holds the item effects that the export (`data/*.json`) does not carry as plain stats: hidden and named WS damage bonuses, aftermaths, occasional multi-attack and multi-damage, obis, Twilight Cape, Orpheus's Sash, gorgets and belts, and named-weapon extras. Every value must come from the cited BG Wiki revision (BRIEF source rules). Unknown values are `null` and listed in `gaps`; never guess.

## 1. File shape

One JSON object: `{ "source": "BG Wiki", "retrieved": "2026-12-02", "items": [ ... ] }`. One entry per **export variant** (`Name2`), so `Mandau` and `Mandau R15` are two entries.

```json
{
  "name": "Mandau R15",              // export Name2, exactly
  "dataName": "Mandau",              // export Name
  "file": "weapons",                 // export file without .json
  "url": "https://www.bg-wiki.com/ffxi/Mandau_(Level_119_III)",
  "revid": 674588,                   // revision of the item page
  "family": "relic",                 // relic | mythic | ergon | empyrean | aeonic | prime | named | oat | elemental
  "replacesRawKeys": [],             // raw export keys spec 07 replaces (only "ftp", "Elemental Bonus")
  "effects": [ /* typed effects, §2 */ ],
  "gaps": [],                        // human-readable list of null values and why
  "notes": ""                        // optional, quotes for anything unusual
}
```

Every effect has `kind`, `slots` (export slot names: `Main`, `Sub`, `Ranged`, `Neck`, `Waist`, `Back`), optional `when` (spec 07 §3.12) and optional `source {url, revid}` when the value comes from a page other than the item page (WS page, aftermath page, augments page).

## 2. Effect kinds (spec 07 §3)

| kind | fields |
|---|---|
| `wsDamage` | `ws` [names as in weaponskills.json], `percent`, `augmented` |
| `ftp` | `value`, optional `ws` |
| `stat` | `stat` (spec 07 §8.3 names), exactly one of `value` / `tpFormula {slope, intercept, floor}` / `tpAnchors [[tp, v], ...]` / `perUnit {unit, unitValue, cap, floor}`, `during` (`always` / `weaponSkill` / `autoAttack`), `hand` (`both` / `self`) |
| `occasionalAttacks` | `distribution` {"2": pct, "3": pct, ...}, `hand` (`self` / `offHandOnly`), `weaponSkills` (`never` / `oncePerWeaponSkill`) |
| `occasionalDamage` | `multipliers` {"3": pct} (keys may be "2", "2.5", "3"), `hits` (`firstMainHandSwing` / `allHitsOfWeapon` / `firstHitOfWeaponMainHand` / `firstRangedShot` / `allRangedShots`), `weaponSkills: "never"` |
| `aftermath` | `family`, `ws`, `levels` [{`level`, `minTp`, `maxTp`, `effects` [stat / occasionalAttacks / occasionalDamage, without `slots`]}] |
| `forceDayWeather` | `elements` [Fire, Ice, Wind, Earth, Lightning, Water, Light, Dark] |
| `dayWeatherBonus` | `value` |
| `affinity` | `elements` ("all" or list), `near {yalms, value}`, `far {yalms, value}` |
| `storeTpToMultiAttack` | `tiers` [{`from`, `to`, `stat`}] |
| `restrictTpBonus` | `skills` [combat skill names] |

`when` keys: `ws`, `wsSkills`, `rangedWs`, `skillchain`, `weather`, `inFrontOfTarget`, `criticalHitsOnly` (Karambit).

## 3. Rules for the builder

1. **Hidden WS bonus** (Relic +40, Mythic +30): take it from the WS page's "Equipment Ability Modified" row or the item page description. Ergon (Epeolatry, Idris) have none (Category:Mythic Weapons rev 776722).
2. **R15 augment**: from BGWiki:Ultimate Weapon Augments rev 761208, `augmented: true`, `slots ["Main"]` (or `["Ranged"]`). Only on the `R15` variant. Gambanteinn and Hvergelmir (potency augments) and Burtgang (Enmity) get none.
3. **Aftermath**: on both base and R15 variants, from the item's "(Level 119 III)" page (Prime: IV → "(Level 119 II)", V → "(Level 119 III)") and the family page (Relic Aftermath 609674, Mythic Aftermath 578866, Empyrean Aftermath 766069, Aeonic Aftermath 753746, Prime Aftermath 767933). Include only spec 07 §4 stats; omit Regen, Refresh, Damage taken, Enmity and pet parts. Relic: one level, 1000–3000. Mythic: levels 1000–1999, 2000–2999, 3000–3000. Empyrean: same three bands, triple damage 30/40/50. Aeonic: eight bands (spec 07 §4.4). Prime: one level 1000–3000 with `tpFormula` (Lorg Mor IV: three bands).
4. **Relic first swing**: `occasionalDamage` per spec 07 §4.1 table, both variants.
5. **"(sub)" variants**: copy the main entry's effects unchanged.
6. **Gaps**: Gastraphetes AM1/AM2, mythic magic Lv1 Magic Accuracy, Carnwenhan/Yagrush AM1 and AM2, Tizona AM2, Lorg Mor V, Opashoro below 3000 TP, Blurred Sword +1 and Tenkomaru OA rate, Xoanon Magic Damage scaling. Write `null` and an entry in `gaps`.
7. Quote passages that contradict another page in `notes` (spec 07 §10).

## 4. Items to cover (227 entries)

All names below exist in `data/*.json` (checked 2026-12-02). Page titles are BG Wiki titles.

### 4.1 Relic — 28 (`weapons`, `ranged`)

Base and R15 of each: Amanomurakumo, Apocalypse, Bravura, Claustrum, Excalibur, Gungnir, Guttler, Kikoku, Mandau, Mjollnir, Ragnarok, Spharai (Main); Annihilator, Yoichinoyumi (Ranged). Page `<Name> (Level 119 III)`.

Data note: base `Mandau` carries `"TA Damage%": 10`, which BG Wiki lists as an R15 augment (S17) — report to the export owner; do not copy.

### 4.2 Mythic — 40

Base and R15: Aymur, Burtgang, Carnwenhan, Conqueror, Glanzfaust, Kenkonken, Kogarasumaru, Laevateinn, Liberator, Murgleis, Nagi, Nirvana, Ryunohige, Terpsichore, Tizona, Tupsimati, Vajra, Yagrush (Main); Death Penalty, Gastraphetes (Ranged).

### 4.3 Ergon — 4

Base and R15: Epeolatry, Idris.

### 4.4 Empyrean — 36

Base and R15: Almace, Caladbolg, Farsha, Gambanteinn, Hvergelmir, Kannagi, Masamune, Redemption, Rhongomiant, Twashtar, Ukonvasara, Verethragna (Main); Armageddon, Gandiva (Ranged). Plus `(sub)` copies: Almace (sub), Almace R15 (sub), Farsha (sub), Farsha R15 (sub), Kannagi (sub), Kannagi R15 (sub), Twashtar (sub), Twashtar R15 (sub).

### 4.5 Aeonic — 28

Base and R15: Aeneas, Anguta, Chango, Dojikiri Yasutsuna, Godhands, Heishi Shorinken, Khatvanga, Lionheart, Sequence, Tishtrya, Tri-edge, Trishula (Main); Fail-not, Fomalhaut (Ranged; page titles "Fail-Not", "Fomalhaut"; add `restrictTpBonus`).

### 4.6 Prime — 28

IV and V: Caliburnus, Dokoku, Foenaria, Gae Buide, Helheim, Kusanagi-no-Tsurugi, Laphria, Lorg Mor, Mpu Gandring, Opashoro, Spalirisos, Varga Purnikawa (Main); Earp, Pinaka (Ranged). Export `Name2` of Lorg Mor is misspelled `Long Mor IV` / `Long Mor V`: use the export spelling in `name`, the correct page title in `url`.

### 4.7 Named and Ambuscade weapons — 29

Naegling, Karambit, Maxentius, Tauret, Dolichenus, Drepanum, Gokotai, Hachimonji, Lycurgos, Nandaka, Shining One, Xoanon, Ullr; Kaja Axe, Kaja Bow, Kaja Chopper, Kaja Claymore, Kaja Katana, Kaja Knife, Kaja Knuckles, Kaja Lance, Kaja Rod, Kaja Scythe, Kaja Staff, Kaja Sword, Kaja Tachi; Ultio Grip (`shields`, slot Sub); Dervish Sword, Foreshock Sword. Values: spec 07 §4.6.

### 4.8 Occasional attacks — 5

Blurred Sword +1 (no OA key in export, rate gap), Blurred Knife +1 (export has `OA2: 45` but rev 428163 gives no rate — no effect entry; `notes` only), Demersal Degen +1 and Demersal Degen +1 R15 (export `OA2: 45` matches "Demers. Degen +1" rev 757743 — no effect entry needed; `notes` only), Tenkomaru (rate gap, `when inFrontOfTarget`).

### 4.9 Elemental — 29

Obis (`waist`): Hachirin-no-Obi, Karin Obi, Hyorin Obi, Furin Obi, Dorin Obi, Rairin Obi, Suirin Obi, Korin Obi, Anrin Obi. Twilight Cape (`back`). Orpheus's Sash (`waist`, `replacesRawKeys ["Elemental Bonus"]`). Fotia Gorget (`neck`), Fotia Belt (`waist`), both `replacesRawKeys ["ftp"]`. Gorgets (`neck`): Flame, Snow, Breeze, Soil, Thunder, Aqua, Light, Shadow. Belts (`waist`): Flame, Snow, Breeze, Soil, Thunder, Aqua, Light, Shadow.

### 4.10 Not included

Daurdabla, Marsyas, Loughnashade, Gjallarhorn (instruments), Aegis, Ochain, Srivatsa (shields): no damage aftermath ("Shields and Instruments lack any Aftermath effects", Aftermath rev 776717). Kraken Club: export `OA2`…`OA8` already match rev 731136. Zodiac Ring: elemental magic spells only (rev 729365).

## 5. Filled examples

### 5.1 Naegling (Naegling rev 766319; Savage Blade rev 741022)

```json
{
  "name": "Naegling",
  "dataName": "Naegling",
  "file": "weapons",
  "url": "https://www.bg-wiki.com/ffxi/Naegling",
  "revid": 766319,
  "family": "named",
  "replacesRawKeys": [],
  "effects": [
    {
      "kind": "wsDamage",
      "slots": ["Main"],
      "ws": ["Savage Blade"],
      "percent": 15,
      "augmented": false
    },
    {
      "kind": "stat",
      "slots": ["Main"],
      "stat": "AttackPct",
      "perUnit": { "unit": "buffCount", "unitValue": 1, "cap": null, "floor": false },
      "during": "weaponSkill",
      "hand": "both",
      "when": { "rangedWs": false }
    }
  ],
  "gaps": [],
  "notes": "Page: \"Savage Blade\" damage +15%; \"Attack +1% per buff effect\" during weapon skills, \"Does not apply to Ranged Weapon Skills\"; the Savage Blade boost \"applies to all hits\". Both effects are main hand only."
}
```

### 5.2 Nagi R15 (Nagi (Level 119 III) rev 582716; augments rev 761208; Mythic Aftermath rev 578866)

```json
{
  "name": "Nagi R15",
  "dataName": "Nagi",
  "file": "weapons",
  "url": "https://www.bg-wiki.com/ffxi/Nagi_(Level_119_III)",
  "revid": 582716,
  "family": "mythic",
  "replacesRawKeys": [],
  "effects": [
    {
      "kind": "wsDamage",
      "slots": ["Main"],
      "ws": ["Blade: Kamu"],
      "percent": 30,
      "augmented": false
    },
    {
      "kind": "wsDamage",
      "slots": ["Main"],
      "ws": ["Blade: Kamu"],
      "percent": 15,
      "augmented": true,
      "source": { "url": "https://www.bg-wiki.com/ffxi/BGWiki:Ultimate_Weapon_Augments", "revid": 761208 }
    },
    {
      "kind": "aftermath",
      "slots": ["Main"],
      "family": "mythic",
      "ws": "Blade: Kamu",
      "source": { "url": "https://www.bg-wiki.com/ffxi/Mythic_Aftermath", "revid": 578866 },
      "levels": [
        { "level": 1, "minTp": 1000, "maxTp": 1999, "effects": [
          { "kind": "stat", "stat": "Accuracy", "tpFormula": { "slope": 0.02, "intercept": 10, "floor": true }, "during": "always", "hand": "both" } ] },
        { "level": 2, "minTp": 2000, "maxTp": 2999, "effects": [
          { "kind": "stat", "stat": "Attack", "tpFormula": { "slope": 0.06, "intercept": -80, "floor": true }, "during": "always", "hand": "both" } ] },
        { "level": 3, "minTp": 3000, "maxTp": 3000, "effects": [
          { "kind": "occasionalAttacks", "distribution": { "2": 40, "3": 20 }, "hand": "self", "weaponSkills": "oncePerWeaponSkill" } ] }
      ]
    }
  ],
  "gaps": [],
  "notes": "Page: \"Blade: Kamu\" damage +30%, am1=floor(TP/50+10) Accuracy, am2=floor(TP*0.06-80) Attack. Augments page (Main Hand): Blade: Kamu damage +15%; total +49.5%. Lv3 per Mythic Aftermath: \"40% 2x / 20% 3x\"."
}
```

## 6. Checks the builder must pass

- Every `name` exists as a `Name2` in the stated export file; every `ws` exists in `data/rebuilt/weaponskills.json`.
- Every entry has `url` and `revid`; every effect value is a number or `null` with a matching `gaps` line.
- Aftermath levels cover their TP range without overlap.
- Entry count 227 (spec 07 §4 lists the families; Blurred Knife +1 and both Demersal Degen +1 entries have empty `effects`).
