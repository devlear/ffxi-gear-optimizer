# Spec 03 — Enemy stats after debuffs

Functional specification (no code). Given an enemy's base stats and a typed selection of debuffs, compute the enemy's stats as the damage engine should see them. Every rule cites a BG Wiki page; where BG Wiki is silent the chosen reading is listed in section 8 and marked **[A#]** where used.

## 1. Sources

All pages read 2026-12-01. "rev" is the MediaWiki revision id returned by `api.php?action=parse&prop=wikitext|revid`.

| # | Page | URL | rev |
|---|------|-----|-----|
| S1 | Defense Down | https://www.bg-wiki.com/ffxi/Defense_Down | 728145 |
| S2 | Dia | https://www.bg-wiki.com/ffxi/Dia | 734750 |
| S3 | Dia II | https://www.bg-wiki.com/ffxi/Dia_II | 734751 |
| S4 | Dia III | https://www.bg-wiki.com/ffxi/Dia_III | 734752 |
| S5 | Box Step | https://www.bg-wiki.com/ffxi/Box_Step | 764439 |
| S6 | Armor Break | https://www.bg-wiki.com/ffxi/Armor_Break | 729462 |
| S7 | Full Break | https://www.bg-wiki.com/ffxi/Full_Break | 740977 |
| S8 | Evasion Down | https://www.bg-wiki.com/ffxi/Evasion_Down | 705102 |
| S9 | Distract | https://www.bg-wiki.com/ffxi/Distract | 704739 |
| S10 | Distract II | https://www.bg-wiki.com/ffxi/Distract_II | 704738 |
| S11 | Distract III | https://www.bg-wiki.com/ffxi/Distract_III | 763601 |
| S12 | Feint | https://www.bg-wiki.com/ffxi/Feint | 707957 |
| S13 | Magic Evasion Down | https://www.bg-wiki.com/ffxi/Magic_Evasion_Down | 668533 |
| S14 | Frazzle | https://www.bg-wiki.com/ffxi/Frazzle | 704740 |
| S15 | Frazzle II | https://www.bg-wiki.com/ffxi/Frazzle_II | 704741 |
| S16 | Frazzle III | https://www.bg-wiki.com/ffxi/Frazzle_III | 757321 |
| S17 | Magic Defense Down | https://www.bg-wiki.com/ffxi/Magic_Defense_Down | 733978 |
| S18 | Category:Geomancy (page "Geomancy" redirects here) | https://www.bg-wiki.com/ffxi/Category:Geomancy | 754542 |
| S19 | Indi-Frailty | https://www.bg-wiki.com/ffxi/Indi-Frailty | 697307 |
| S20 | Geo-Frailty | https://www.bg-wiki.com/ffxi/Geo-Frailty | 697313 |
| S21 | Indi-Torpor | https://www.bg-wiki.com/ffxi/Indi-Torpor | 584873 |
| S22 | Geo-Torpor | https://www.bg-wiki.com/ffxi/Geo-Torpor | 584946 |
| S23 | Indi-Malaise | https://www.bg-wiki.com/ffxi/Indi-Malaise | 697306 |
| S24 | Geo-Malaise | https://www.bg-wiki.com/ffxi/Geo-Malaise | 697314 |
| S25 | Indi-Languor | https://www.bg-wiki.com/ffxi/Indi-Languor | 584895 |
| S26 | Geo-Languor | https://www.bg-wiki.com/ffxi/Geo-Languor | 754558 |
| S27 | Bolster | https://www.bg-wiki.com/ffxi/Bolster | 679518 |
| S28 | Blaze of Glory | https://www.bg-wiki.com/ffxi/Blaze_of_Glory | 677492 |
| S29 | Entrust | https://www.bg-wiki.com/ffxi/Entrust | 677949 |
| S30 | Category:Enfeebling Magic | https://www.bg-wiki.com/ffxi/Category:Enfeebling_Magic | 761194 |
| S31 | Defense | https://www.bg-wiki.com/ffxi/Defense | 776968 |
| S32 | Evasion | https://www.bg-wiki.com/ffxi/Evasion | 638214 |
| S33 | Tomahawk (Ability) | https://www.bg-wiki.com/ffxi/Tomahawk_(Ability) | 763723 |
| S34 | Angon (Ability) | https://www.bg-wiki.com/ffxi/Angon_(Ability) | 764241 |
| S35 | Daze (pages "Sluggish Daze" and "Lethargic Daze" redirect here) | https://www.bg-wiki.com/ffxi/Daze | 690606 |
| S36 | Magic Defense Bonus | https://www.bg-wiki.com/ffxi/Magic_Defense_Bonus | 713294 |

Pages that do not exist on BG Wiki (checked 2026-12-01): "Light Shot" (its defense effect is documented on S2–S4), "Swooping Frenzy" (documented on S1 and S17), "Corsair Shot".

## 2. Inputs

### 2.1 `Enemy`

| Field | Meaning | Changed by this spec? |
|---|---|---|
| `Name` | Display name | no |
| `Level` | Enemy level | no |
| `Defense` | Physical defense (S31) | yes (section 3.1) |
| `Evasion` | Physical evasion (S32) | yes (3.2) |
| `Vit`, `Agi`, `Int`, `Mnd`, `Chr` | Base stats | no (see exclusions, 3.6) |
| `MagicEvasion` | Magic evasion | yes (3.3) |
| `MagicDefense` | Magic Defense Bonus (MDB), the stat Malaise lowers (S23/S24). 0 for an ordinary enemy: "Enemies do not seem to have inherent Magic Defense Bonus unless they're an NM or obtained MDB from a trait" (S36) | yes (3.4) |
| `MagicDamageTakenPercent` | Magic damage taken % | no (3.6) |

All inputs are integers. Negative `Defense`, `Evasion` or `MagicEvasion` is invalid input (`ArgumentOutOfRangeException`). `MagicDefense` may be negative but not below −50 (5.4). `Level` must be ≥ 1.

### 2.2 `DebuffSelection`

A typed, immutable description of what is on the enemy. It has one slot per non-stacking "family" (section 4), so a selection cannot express two effects that BG Wiki says cannot coexist. Members are listed in section 7.

## 3. Debuffs and their effects

Percentages below are fractions of the enemy's **base** value (section 5). Point values are flat subtractions.

### 3.1 Defense

#### 3.1.1 Dia family (S2, S3, S4)

| Spell | Defense down | Exact fraction |
|---|---|---|
| Dia | 10.16% | 104/1024 |
| Dia II | 15.23% | 156/1024 |
| Dia III | 20.31% | 208/1024 |

- Only one Dia/Bio-line effect exists at a time (Dia II overwrites Dia; Dia III overwrites Dia and Dia II), so the selection holds at most one Dia tier.
- **Enfeebling potency does not change Dia's defense down.** S30: "The defense reduction effect of the Dia spell line is not affected by this bonus, only the DoT effect." Saboteur and job points change Dia's *duration* only (S30, "Dia Duration" formula). The engine therefore has no potency inputs for Dia.
- Bio is **not** a defense debuff: Bio overwrites Dia (S2) but Bio itself lowers attack, which is out of scope. A selection does not model Bio; the user picks a Dia tier only if Dia is actually on the target.

#### 3.1.2 Corsair Light Shot on Dia (S2, S3, S4)

"After Dia has been applied to the enemy, Corsairs can use the Quick Draw job ability Light Shot to enhance the Defense Down Effect by an additional +2.73% (28/1024) ... (Caps after one shot)". Identical text on all three Dia pages.

- Light Shot adds **28/1024** to the Dia defense down, once. Further shots add nothing.
- It only has an effect when a Dia tier is selected. With no Dia, Light Shot contributes 0 **[A3]**.
- Light Shot's other effect (sleep) does not change a stat and is out of scope.

#### 3.1.3 Box Step — Sluggish Daze (S5, S35)

- Each Box Step adds a level of Sluggish Daze, up to **10** levels with Dancer main job, up to **5** with Dancer support job (S5, S35). Presto advances the next step by five levels (S35); only the resulting level matters here.
- S5: "Lowers defense by 5% for the first level and 2% for each level after." S35 gives the same as `-1% - [2% * (StepLvl + 1)]`, max -23%.
- Defense down at level `n` (1 ≤ n ≤ 10): `1% + 2% × (n + 1)` = `5% + 2% × (n − 1)`. Level 0 = 0%. Level 5 = 13%. Level 10 = 23%.
- The selection stores the Sluggish Daze level (0–10). The engine does not enforce the 5-level sub-job limit; it is the caller's job to offer 0–5 for a /DNC **[A4]**.

#### 3.1.4 Geomancy Frailty — Indi-Frailty / Geo-Frailty (S18, S19, S20)

| Skill / item | Defense down |
|---|---|
| 0 combined skill | 2.7% |
| 900 combined skill (max) | 14.8% |
| + Eminent Bell | +8.1% |
| + Dunna / Nepote Bell / Bagua Charm | +13.5% |
| + Bagua Charm +1 | +16.2% |
| + Bagua Charm +2 | +18.9% |
| + Idris | +27% |

Indi- and Geo- versions have identical potency (S18: "The potency of each variant is identical"). Geomancy+ items do not stack: only the highest applies (S18), so the selection holds one item. Enhancements are in 3.5.

#### 3.1.5 Defense Down family (S1, S6, S7)

Only one may be active at a time (S1). Values are the "Potency" column on S1 unless another page is cited.

| Source | Kind | Defense down |
|---|---|---|
| Armor Break | WS | 25% (S1, S6) |
| Full Break | WS | 12.5% (S1, S7) |
| Shell Crusher | WS | 25% |
| Tachi: Ageha | WS | 25% |
| Metatron Torment | WS | 18.75% |
| Garland of Bliss | WS | 12.5% |
| Angon | JA (DRG) | 20%, plus 1% per Angon merit level while wearing Wyrm Finger Gauntlets +2 / Pteroslaver Finger Gauntlets (any +), max 25% (S34). Caller supplies `AngonMeritBonus` 0–5 (default 0) **[A6]** |
| Jump under Spirit Surge | JA (DRG) | 20% |
| Acid Bolt | Ammo | 12.5% |
| Gashing Bolt | Ammo | 12.5% |
| Abrasion Bolt | Ammo | 20.5% |
| Tourbillion | Blue Magic | 33% |
| Bilgestorm | Blue Magic | 25% |
| Tenebral Crush | Blue Magic | 20% |
| Sweeping Gouge | Blue Magic | 15% |
| Benthic Typhoon | Blue Magic | 10% |
| Enervation | Blue Magic | 10% |
| Frightful Roar | Blue Magic | 10% |
| Seedspray | Blue Magic | 8% |
| Corrosive Ooze | Blue Magic | 5% |
| Gungnir (weapon proc) | Weapon | 17.5% |
| Nitric Baselard (proc) | Weapon | 18.75% |
| Oxidant Baselard (proc) | Weapon | 12.5% |
| Swooping Frenzy (Tulfaire) | BST pet | 25% |
| Rhinowrecker (Horn Beetle) | BST pet | 25% |
| Sweeping Gouge (Raaz) | BST pet | 25% |
| Tortoise Stomp (Adamantoise) | BST pet | 25% |
| Corrosive Ooze (Slug) | BST pet | 33% |
| Armor Shatterer | PUP pet | 15% |
| Custom | — | caller-supplied percentage, 0–100% |

### 3.2 Evasion

#### 3.2.1 Evasion Down family (S8–S12, S7)

"Effects do no stack with each other. E.g. Shield Break and Distract." (S8). One slot.

| Source | Evasion down (points) |
|---|---|
| Distract | caller-supplied potency; at most **35** listed (S9) |
| Distract II | caller-supplied; at most **50** listed (S10) |
| Distract III | caller-supplied; at most **130** "before enfeebling potency equipment" (S11) |
| Feint | 150 at application, degrading by 10 per tick to 50 (S12); caller-supplied, default 150 |
| Shield Break | 40 |
| Full Break | 20 (S7, S8) |
| Randgrith | 32 |
| Pyrrhic Kleos | 10 |
| Infrasonics (Blue Magic) | 20 |
| Infrasonics (BST lizard) | 40 |
| Hi-Freq. Field (BST beetle) | 40 |
| Knockout (PUP) | 50 |
| Diamond Storm (SMN) | 25 |
| Custom | caller-supplied |

Distract potency depends on caster Enfeebling skill, dMND, Saboteur and enfeebling-effect gear (S9–S11, S30). For reference, BG Wiki gives:

- Distract III: `Potency = floor((6/21) × (Enfeebling Skill − 190)) + floor(dMND/5)`, with `floor(dMND/5)` limited to 0..10 (S11).
- General enfeebling potency: `floor( floor(Base Potency × Saboteur + dStat Modifier) × Enfeebling Magic Effect+ Gear )` (S30).

The engine does **not** compute caster potency (it has no caster here). It takes the final potency as an integer the caller supplies; if not supplied it uses the listed maximum for the tier (35 / 50 / 130) **[A7]**. It does not clamp a supplied value to the listed maximum, because Saboteur and gear can exceed it (S11, S30) **[A8]**.

#### 3.2.2 Geomancy Torpor (S18, S21, S22)

Base potency 1 (0 skill) to 50 (900 skill) evasion. Geomancy+: Eminent Bell +15, Dunna / Nepote Bell / Bagua Charm +25, Bagua Charm +1 +30, Bagua Charm +2 +35, Idris +50. (The +1/+2 charm values come from the S18 table; S21/S22 do not list them.) "Geomancy is a unique effect which stacks with other forms of Evasion Down." (S8)

#### 3.2.3 Quickstep — Lethargic Daze (S35, S8)

- Evasion down = `4 × (level + 1)` for level 1–10; level 0 = 0. Level 1 = 8, level 5 = 24, level 10 = **44** (S35 max). Same /DNC limit of 5 levels as Box Step **[A4]**.
- S8: "Lethargic Daze from Quickstep reduces evasion, but is not considered the Evasion Down Effect. Therefore stacks with this effect." Assumed to stack with Torpor too **[A17]**.

### 3.3 Magic evasion

#### 3.3.1 Frazzle family (S14, S15, S16)

| Spell | Listed maximum |
|---|---|
| Frazzle | 35 |
| Frazzle II | 50 |
| Frazzle III | 130 (`floor((6/21) × (Skill − 205)) + floor(dMND/5)`, dMND term 0..10) |

Same input rule as Distract **[A7]** **[A8]**. Frazzle tiers overwrite each other: one slot **[A9]**.

#### 3.3.2 Geomancy Languor (S18, S25, S26)

Base 1 to 50; Geomancy+ +15 / +25 / +30 / +35 / +50 (same item order as Torpor). S25/S26 mark these values with `{{question}}`; S18 lists them without a flag. Stacks with Frazzle **[A10]**.

#### 3.3.3 Stutter Step — Weakened Daze (S35)

Magic evasion down = `3 × level`, level 0–10; level 10 = **30** (S35 max). Stacks with Frazzle and Languor **[A17]** (S35: a monster "can be inflicted with multiple different Step Dazes simultaneously").

### 3.4 Magic defense (Magic Defense Bonus)

#### 3.4.1 Magic Defense Down family (S17)

"Magic Defense Down effect from Weapon Skills, Blue Magic and Jug Pets do not stack, only one effect will apply." One slot.

| Source | Kind | MDB down |
|---|---|---|
| Tearing Gust | Blue Magic | 30 |
| Benthic Typhoon | Blue Magic | 10 |
| Acrid Stream | Blue Magic | 10 |
| Enervation | Blue Magic | 8 |
| Shattersoul | WS | 10 |
| Vidohunir | WS | 10 |
| Swooping Frenzy (Tulfaire) | BST pet | 25 |
| Pestilent Plume (Acuex) | BST pet | 25 |
| Custom | — | caller-supplied |

Tartarus Torpor appears on S17 with no potency; excluded (3.6).

#### 3.4.2 Geomancy Malaise (S18, S23, S24)

Base 3 (0 skill) to 15 (900 skill) MDB. Geomancy+: Eminent Bell +9, Dunna / Nepote Bell / Bagua Charm +15, Bagua Charm +1 +18, Bagua Charm +2 +21, Idris +30. "Magic Defense Down and Geo-Malaise stack together additively." (S17)

### 3.5 Geomancy potency: base, Geomancy+, Bolster, Blaze of Glory, Entrust

Applies to Frailty, Torpor, Languor and Malaise alike.

1. **Base potency** — the value from the caster's combined Geomancy + Handbell skill, between the spell's 0-skill and 900-skill values. Caller-supplied; defaults to the 900-skill value **[A11]**. Must lie inside that range, else `ArgumentOutOfRangeException`.
2. **Geomancy+** — add the item's value from the table for that spell (one item only; S18).
3. **Enhancement** (exactly one of):
   - `None` — potency = base + item.
   - `Bolster` — "Doubles the potency of all Geomancy effects ... including the effect of Geomancy+ equipment." (S27). Potency = 2 × (base + item). Applies to Indi and to a Geo cast while Bolster was active (S27); the caller only selects Bolster if it applies to that bubble.
   - `BlazeOfGlory` — "Luopan Potency +50% (rounded down), including the effect of Geomancy+ equipment." (S28). Potency = floor(1.5 × (base + item)), floored in the spell's unit: whole points for Torpor/Languor/Malaise, **0.1%** for Frailty **[A12]**. Valid only for a Geo- (luopan) cast; with an Indi- source it is `ArgumentException` **[A13]**. Bolster and Blaze of Glory do not stack (S27, S28) — the type allows only one.
   - `Entrust` — Indi spell placed on another party member: "will not factor in Geomancy+ equipment from the caster" (S29); "Entrusted Spells DO NOT get the potency increase" from Bolster (S27). Potency = base; any selected item is ignored.
4. Geomancy+ items snapshot at cast time (S18); the selection simply states what was used.

Maximum reachable (Idris + Bolster): Frailty 83.6%, Torpor 200, Languor 200, Malaise 90.

### 3.6 Excluded, and why

| Excluded | Reason |
|---|---|
| Bio / Bio II / Bio III | Lowers attack, not an input stat; overwrites Dia (the caller then selects no Dia). |
| Light Shot's sleep | Not a stat. |
| Full Break attack / accuracy down; Indi/Geo-Wilt, Fade, Slip, Vex | Lower enemy attack/accuracy/MAB/magic accuracy, not inputs here. |
| Tomahawk | "has no bearing on elemental resistance, meva" (S33); lowers special damage resistances, not a stat here. Belongs to a damage-taken spec. |
| Elemental DoTs (Burn, Choke, Frost, Shock, Rasp, Drown) | Do lower INT/VIT/AGI/MND/DEX/STR, but no page read gives potency; rarely used against endgame targets. VIT/AGI/INT/MND/CHR pass through unchanged. |
| Anything lowering Magic Damage Taken % | No commonly used player debuff found; passes through. |
| Immunobreak | Lowers resistance rank to a status, not magic evasion stat (S30). |
| Vitriol | "Medicine (Self)" — affects the user, not the enemy (S1). |
| Monster-inflicted effects (S1 "Monster Infliction") | They debuff players, not enemies. |
| Lunar Cry | S8 gives "-1~-31" with no rule for the value; use Custom. |
| Ecliptic Attrition, Widened Compass | Mentioned on S28 only as interactions; no potency rule read. Out of scope. |
| Tartarus Torpor | No potency on S17. |
| Feather Step (Bewildered Daze) | Lowers critical hit evasion (S35), not an input stat here. |
| Distract/Frazzle caster-side formula | Engine has no caster; caller supplies potency (3.2.1). |

## 4. Stacking

| Stat | Families that stack additively | Inside a family |
|---|---|---|
| Defense | Dia (+Light Shot), Box Step, one Defense Down, Frailty (S1: "Dia, Box Step, Defense Down, and Geo-Frailty all stack together additively") | Dia: one tier, higher tier overwrites lower (S2–S4). Defense Down: only one (S1). Frailty: one **[A5]**. Box Step: one level counter 0–10. |
| Evasion | one Evasion Down, Torpor (S8), Lethargic Daze (S8) | Evasion Down: only one (S8). Torpor: one **[A5]**. Lethargic Daze: one level counter 0–10. |
| Magic evasion | Frazzle, Languor **[A10]**, Weakened Daze **[A17]** | Frazzle: one tier **[A9]**. Languor: one **[A5]**. Weakened Daze: one level counter 0–10. |
| Magic defense | one Magic Defense Down, Malaise (S17: "stack together additively") | MDD: only one (S17). Malaise: one **[A5]**. |

Notes:

- Dia vs Frailty: both apply (S1). Box Step with Dia: both apply (S1, S6).
- Armor Break vs Full Break vs Angon etc.: same family; the selection holds one. Which one wins in game (S6: Full Break can overwrite Armor Break; Armor Break cannot overwrite Full Break) is a timing matter; the caller states what is actually on the target.
- Swooping Frenzy lowers both defense (Defense Down family) and MDB (MDD family); the caller selects it in each slot it affects. Full Break likewise sits in both the Defense Down and Evasion Down families. Selecting it in one slot does **not** auto-fill the other **[A14]**.
- Indi- and Geo- versions of the same spell (e.g. Indi-Frailty and Geo-Frailty on the same target) are treated as one effect: the selection has one slot per spell **[A5]**.

## 5. Order of operations, rounding and floors

All arithmetic is exact (decimal), no binary floating point. Integers are produced only at the final step for each stat.

### 5.1 Defense (S1)

S1: "Defense = Base_Defense * (1 - (Dia + Box Step + Defense Down + Frailty)) >= 1".

1. `D = dia + lightShot + boxStep + defenseDown + frailty`, each as a fraction (Dia and Light Shot in exact 1024ths; others as decimal percent / 100). Additive, not multiplicative.
2. `raw = Defense × (1 − D)`.
3. `Defense' = max(1, floor(raw))` **[A1]** (floor) — the minimum of 1 is from S1.
4. If base `Defense` is 0, result is 0 (nothing to reduce; the minimum of 1 applies to a reduction, it does not raise a stat) **[A2]**.

### 5.2 Evasion

`Evasion' = max(0, Evasion − evasionDown − torpor − lethargicDaze)`. Flat points, additive. No floor stated by BG Wiki; 0 chosen **[A15]**.

### 5.3 Magic evasion

`MagicEvasion' = max(0, MagicEvasion − frazzle − languor − weakenedDaze)` **[A15]**.

### 5.4 Magic defense

S17: "Enemy magic defense cannot be lowered below 50."

- `reduction = mdd + malaise` (additive, S17).
- `MagicDefense' = max(−50, MagicDefense − reduction)`, i.e. magic defense expressed as `100 + MDB` never drops below 50.
- Reading chosen in **[A16]**.

### 5.5 Pass-through

`Name`, `Level`, `Vit`, `Agi`, `Int`, `Mnd`, `Chr`, `MagicDamageTakenPercent` copy unchanged.

## 6. Worked examples

Each becomes a test with these exact numbers.

### Example 1 — Dia III + Light Shot

Enemy Defense 1000. Dia III, Light Shot.
- D = 208/1024 + 28/1024 = 236/1024 = 0.23046875
- raw = 1000 × 0.76953125 = 769.53125
- **Defense' = 769**. `DefenseDownTotal` = 0.23046875.

### Example 2 — Dia II + Box Step ×5 + Armor Break

Enemy Defense 1200. Dia II, Sluggish Daze level 5, Armor Break.
- Box Step 5 = 5% + 2% × 4 = 13%
- D = 156/1024 + 0.13 + 0.25 = 0.15234375 + 0.38 = 0.53234375
- raw = 1200 × 0.46765625 = 561.1875
- **Defense' = 561**.

### Example 3 — everything stacked, clamped to 1

Enemy Defense 500. Dia III + Light Shot, Sluggish Daze 10, Tourbillion (33%), Geo-Frailty base 14.8% + Idris (27%) with Bolster.
- Frailty = 2 × (14.8 + 27) = 83.6%
- Box Step 10 = 5 + 2 × 9 = 23%
- D = 0.23046875 + 0.23 + 0.33 + 0.836 = 1.62646875
- raw = 500 × (1 − 1.62646875) = −313.234375
- **Defense' = 1** (S1 minimum). `DefenseDownTotal` = 1.62646875 (reported unclamped).

### Example 4 — Frailty with Blaze of Glory + Dia III

Enemy Defense 1000. Dia III (no Light Shot). Geo-Frailty base 14.8% + Bagua Charm +2 (18.9%), Blaze of Glory.
- base + item = 33.7%; × 1.5 = 50.55% → floored to 0.1% → 50.5%
- D = 0.203125 + 0.505 = 0.708125
- raw = 1000 × 0.291875 = 291.875
- **Defense' = 291**.

### Example 5 — Evasion: Distract III + Bolstered Torpor

Enemy Evasion 1200. Distract III potency 130 (default). Geo-Torpor base 50 + Idris (50), Bolster → 200.
- Evasion' = 1200 − 130 − 200 = **870**.

### Example 6 — Evasion clamped to 0: Feint + Torpor

Enemy Evasion 300. Feint (default 150). Indi-Torpor base 50 + Idris, Bolster → 200.
- 300 − 150 − 200 = −50 → **Evasion' = 0**.

### Example 7 — Magic evasion: Frazzle III + Languor with Blaze of Glory

Enemy MagicEvasion 800. Frazzle III potency 130. Geo-Languor base 50 + Bagua Charm +2 (35), Blaze of Glory.
- Languor = floor(1.5 × 85) = floor(127.5) = 127
- MagicEvasion' = 800 − 130 − 127 = **543**.

### Example 8 — Magic defense floor at 50, and Entrust

(a) Enemy MagicDefense 0 (ordinary enemy, S36). Geo-Malaise base 15 + Idris (30) = 45, no enhancement. Swooping Frenzy (25).
- 0 − 70 = −70 → floor → **MagicDefense' = −50**. `MagicDefenseDownTotal` = 70.

(b) Enemy MagicDefense 30 (NM). Indi-Malaise base 15, no item, no enhancement. No MDD.
- 30 − 15 = **15**.

(c) Enemy MagicDefense 20. Indi-Malaise base 15, item Idris selected, Entrust; Tearing Gust (30).
- Entrust ignores the item → Malaise 15. 20 − 15 − 30 = **−25**.

### Example 9 — Light Shot without Dia, pass-through

Enemy Defense 800, VIT 250, Light Shot only.
- D = 0 → **Defense' = 800**; VIT' = 250.

### Example 10 — Angon with merits + Dia III

Enemy Defense 900. Dia III, Angon with `AngonMeritBonus` 5.
- Angon = 20% + 5% = 25%. D = 0.203125 + 0.25 = 0.453125
- raw = 900 × 0.546875 = 492.1875 → **Defense' = 492**.

### Example 11 — Step Dazes stacking

(a) Enemy Evasion 400. Distract II (default 50), Lethargic Daze level 10 (4 × 11 = 44), Indi-Torpor base 50 with Entrust (item ignored) = 50.
- 400 − 50 − 44 − 50 = **256**.

(b) Enemy MagicEvasion 600. Frazzle II (default 50), Weakened Daze level 10 (3 × 10 = 30), Geo-Languor base 40 + Dunna (25) = 65, no enhancement.
- 600 − 50 − 30 − 65 = **455**.

## 7. API surface

Namespace `FFXIGearOptimizer.Engine.Enemies` (suggested).

### 7.1 `public sealed record Enemy(string Name, int Level, int Defense, int Evasion, int Vit, int Agi, int Int, int Mnd, int Chr, int MagicEvasion, int MagicDefense, int MagicDamageTakenPercent)`

Exactly this signature. Validation happens in `EnemyCalculator.Apply` (section 2.1).

### 7.2 Supporting enums and records

- `enum DiaTier { None, Dia, DiaII, DiaIII }`
- `enum DefenseDownEffect { None, ArmorBreak, FullBreak, ShellCrusher, TachiAgeha, MetatronTorment, GarlandOfBliss, Angon, SpiritSurgeJump, AcidBolt, GashingBolt, AbrasionBolt, Tourbillion, Bilgestorm, TenebralCrush, SweepingGouge, BenthicTyphoon, Enervation, FrightfulRoar, Seedspray, CorrosiveOoze, Gungnir, NitricBaselard, OxidantBaselard, SwoopingFrenzy, Rhinowrecker, SweepingGougeRaaz, TortoiseStomp, CorrosiveOozeSlug, ArmorShatterer, Custom }` — values from 3.1.5.
- `enum EvasionDownEffect { None, Distract, DistractII, DistractIII, Feint, ShieldBreak, FullBreak, Randgrith, PyrrhicKleos, Infrasonics, InfrasonicsLizard, HiFreqFieldBeetle, Knockout, DiamondStorm, Custom }`
- `enum FrazzleTier { None, Frazzle, FrazzleII, FrazzleIII }`
- `enum MagicDefenseDownEffect { None, TearingGust, BenthicTyphoon, AcridStream, Enervation, Shattersoul, Vidohunir, SwoopingFrenzy, PestilentPlume, Custom }`
- `enum GeomancyPlusItem { None, EminentBell, Dunna, NepoteBell, BaguaCharm, BaguaCharmPlus1, BaguaCharmPlus2, Idris }` (Dunna, Nepote Bell, Bagua Charm share one value).
- `enum GeomancyEnhancement { None, Bolster, BlazeOfGlory, Entrust }`
- `enum GeomancySource { Indicolure, Geocolure }`
- `public sealed record GeomancyDebuff(GeomancySource Source, decimal? BasePotency = null, GeomancyPlusItem Item = GeomancyPlusItem.None, GeomancyEnhancement Enhancement = GeomancyEnhancement.None)` — `BasePotency` null means the 900-skill value. For Frailty it is a percentage (e.g. 14.8); for the others, whole points (a fractional value is `ArgumentException`).

### 7.3 `public sealed class DebuffSelection`

Immutable; built with `init` properties (or `with`-style copies). All default to "nothing".

| Member | Type | Default | Rule |
|---|---|---|---|
| `public static DebuffSelection None` | `DebuffSelection` | all defaults | |
| `Dia` | `DiaTier` | `None` | 3.1.1 |
| `LightShot` | `bool` | `false` | 3.1.2; no effect without Dia |
| `SluggishDazeLevel` | `int` | 0 | 0–10, else `ArgumentOutOfRangeException` |
| `DefenseDown` | `DefenseDownEffect` | `None` | 3.1.5 |
| `DefenseDownCustomPercent` | `decimal?` | null | required (0–100) iff `DefenseDown == Custom`; otherwise must be null |
| `AngonMeritBonus` | `int` | 0 | 0–5; must be 0 unless `DefenseDown == Angon`; Angon = 20 + this (%) |
| `Frailty` | `GeomancyDebuff?` | null | 3.1.4, 3.5 |
| `EvasionDown` | `EvasionDownEffect` | `None` | 3.2.1 |
| `EvasionDownPotency` | `int?` | null | for Distract I–III and Feint: optional override (≥ 0), default per 3.2.1; required for `Custom`; must be null for fixed-value effects |
| `Torpor` | `GeomancyDebuff?` | null | 3.2.2 |
| `LethargicDazeLevel` | `int` | 0 | Quickstep, 0–10 (3.2.3) |
| `WeakenedDazeLevel` | `int` | 0 | Stutter Step, 0–10 (3.3.3) |
| `Frazzle` | `FrazzleTier` | `None` | 3.3.1 |
| `FrazzlePotency` | `int?` | null | optional override (≥ 0); default 35/50/130; must be null when `Frazzle == None` |
| `Languor` | `GeomancyDebuff?` | null | 3.3.2 |
| `MagicDefenseDown` | `MagicDefenseDownEffect` | `None` | 3.4.1 |
| `MagicDefenseDownCustom` | `int?` | null | required (≥ 0) iff `Custom` |
| `Malaise` | `GeomancyDebuff?` | null | 3.4.2 |

Validation runs in `EnemyCalculator.Apply` and throws `ArgumentException` / `ArgumentOutOfRangeException` naming the member.

### 7.4 `public sealed class EnemyStats`

Read-only properties:

- `Name`, `Level`, `Defense`, `Evasion`, `Vit`, `Agi`, `Int`, `Mnd`, `Chr`, `MagicEvasion`, `MagicDefense`, `MagicDamageTakenPercent` (`int`, `string` for Name) — the post-debuff values.
- `DefenseDownTotal` (`decimal`, fraction, unclamped, e.g. 0.23046875).
- `EvasionDownTotal`, `MagicEvasionDownTotal`, `MagicDefenseDownTotal` (`int`, unclamped points).
- `Base` (`Enemy`) — the input.

### 7.5 `public static class EnemyCalculator`

`public static EnemyStats Apply(Enemy enemy, DebuffSelection debuffs)` — validates (2.1, 7.3), computes 3.5 then section 5, returns new `EnemyStats`. `null` arguments throw `ArgumentNullException`. Pure; no I/O.

## 8. Assumptions

- **[A1]** Defense rounding: BG Wiki gives the formula but no rounding; result is floored.
- **[A2]** Minimum 1 defense applies only to reduced defense; base 0 stays 0.
- **[A3]** Light Shot with no Dia contributes nothing (BG Wiki only describes it "after Dia has been applied").
- **[A4]** /DNC 5-level limit on Box Step is the caller's concern; engine accepts 0–10.
- **[A5]** Indi- and Geo- versions of one spell, or two GEOs casting it, do not stack; one slot per spell. BG Wiki doesn't say.
- **[A6]** Angon: S1 lists "-20~25%"; S34 explains it (20% base, +1% per merit level with relic hands, max 25%). The engine takes the merit bonus (0–5) as caller input, default 0, since it cannot see gear or merits here.
- **[A7]** Distract/Frazzle potency is caller-supplied; default is the tier's listed maximum.
- **[A8]** Caller-supplied Distract/Frazzle potency is not clamped to the listed caps, since Saboteur/gear can exceed them.
- **[A9]** Frazzle tiers overwrite each other (pages mark overwrite rules `{{question}}`); one slot.
- **[A10]** Languor stacks with Frazzle, by analogy with S8's statement that Geomancy evasion down stacks with other Evasion Down; S13 (stub) is silent.
- **[A11]** Base geomancy potency is caller-supplied; skill-to-tier conversion is not modelled (S18 tiers per skill are approximate and floored per its footnote).
- **[A12]** Blaze of Glory "rounded down" means floor to whole points, and to 0.1% for Frailty (the unit BG Wiki lists).
- **[A13]** Blaze of Glory with an Indicolure is invalid (S28: "Luopan Potency").
- **[A14]** Multi-stat effects (Full Break, Swooping Frenzy) are selected per slot, not auto-propagated.
- **[A15]** Evasion and magic evasion floor at 0; BG Wiki states no minimum.
- **[A16]** "Enemy magic defense cannot be lowered below 50" (S17) is read as magic defense = 100 + MDB ≥ 50, i.e. MDB ≥ −50. Reason: S36 says ordinary enemies have 0 MDB, so a literal MDB floor of 50 would make every MDB debuff useless on them, contradicting S17's stacking notes. **Flag for review:** S17 does not say "100 + MDB"; its source is an FFXIAH forum post that was not read.
- **[A17]** Step Dazes stack with Geomancy and with each other (S35: "multiple different Step Dazes simultaneously"); BG Wiki states Lethargic Daze stacks with Evasion Down (S8) but says nothing about Weakened Daze vs Frazzle or Daze vs Geomancy.

## 9. Errata (2026-12-02)

These override anything above that disagrees with them.

| # | Section | Correction | BG Wiki |
|---|---|---|---|
| N1 | §3.5, §7.2 | `Entrust` is valid only with an Indicolure source ("Allows the next Indicolure spell to be cast on a party member"); with a Geocolure source it is `ArgumentException`. | [Entrust] rev 677949 |
| N2 | §7.3 | Every caller-supplied point potency (`EvasionDownPotency`, `FrazzlePotency`, `MagicDefenseDownCustom`, Torpor/Languor/Malaise `BasePotency`) must be in **0–9999**, else `ArgumentOutOfRangeException`. Sums are accumulated so they can never overflow, and a result is never above its base value. | — |
| N3 | §6 | §6 has **14** cases (1–7, 8a–c, 9, 10, 11a–b). | — |
| N4 | §3, §8 A16 | **Magic defense floor confirmed** (owner review 2026-12-02). Base magic defense is 100 for normal enemies; notorious monsters can be higher. Magic defense (`100 + MDB`) is never lowered below 50, which is the reading [A16] already uses. The "Flag for review" on [A16] is closed. No code change. | — |
