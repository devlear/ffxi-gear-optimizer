# Spec 05 — Magical and hybrid weapon skills: expected damage

Functional specification (no code). Given a weapon skill (WS) from `data/rebuilt/weaponskills.json`, the player's stats (spec 01 with spec 02 buffs), the enemy's stats after debuffs (spec 03) and the battle conditions (TP, day, weather), compute the **expected** damage of one use of a **magical** WS, or of the magical part of a **hybrid** WS. Every rule cites a BG Wiki page; where BG Wiki is silent or contradicts itself, the chosen reading is in §8 and is marked **[A#]** where used.

The physical part of a hybrid WS (hit rate, pDIF, criticals, every hit after the first) belongs to spec 04 (`04-physical-ws.md`, written in parallel). This spec only takes that part's result as an input and says how the two parts combine (§3.17).

## 1. Sources

All pages read 2026-12-02 with `api.php?action=parse&prop=wikitext|revid`. "rev" is the revision id returned. Raw pages are cached in `tools-scratch/spec05/`.

| # | Page | URL | rev |
|---|------|-----|-----|
| S1 | Weapon Skill Damage | https://www.bg-wiki.com/ffxi/Weapon_Skill_Damage | 766072 |
| S2 | Magic Damage | https://www.bg-wiki.com/ffxi/Magic_Damage | 777379 |
| S3 | Magic Attack Bonus | https://www.bg-wiki.com/ffxi/Magic_Attack_Bonus | 713388 |
| S4 | Magic Defense Bonus | https://www.bg-wiki.com/ffxi/Magic_Defense_Bonus | 713294 |
| S5 | Magic Accuracy | https://www.bg-wiki.com/ffxi/Magic_Accuracy | 735959 |
| S6 | Magic Evasion | https://www.bg-wiki.com/ffxi/Magic_Evasion | 692236 |
| S7 | Magic Hit Rate | https://www.bg-wiki.com/ffxi/Magic_Hit_Rate | 722157 |
| S8 | Resist | https://www.bg-wiki.com/ffxi/Resist | 773885 |
| S9 | Magic Affinity (page "Elemental Affinity" redirects here) | https://www.bg-wiki.com/ffxi/Magic_Affinity | 654973 |
| S10 | Hachirin-no-Obi | https://www.bg-wiki.com/ffxi/Hachirin-no-Obi | 767461 |
| S11 | Category:Elemental Obi (page "Elemental Obis" redirects here) | https://www.bg-wiki.com/ffxi/Category:Elemental_Obi | 781640 |
| S12 | Karin Obi | https://www.bg-wiki.com/ffxi/Karin_Obi | 637174 |
| S13 | Days of the Week (page "Day" redirects here) | https://www.bg-wiki.com/ffxi/Days_of_the_Week | 781580 |
| S14 | Weather | https://www.bg-wiki.com/ffxi/Weather | 781565 |
| S15 | Category:Elements (page "Element" redirects here) | https://www.bg-wiki.com/ffxi/Category:Elements | 580338 |
| S16 | Magic Damage (Statistic) | https://www.bg-wiki.com/ffxi/Magic_Damage_(Statistic) | 690021 |
| S17 | Magic Burst | https://www.bg-wiki.com/ffxi/Magic_Burst | 769862 |
| S18 | TP Bonus | https://www.bg-wiki.com/ffxi/TP_Bonus | 774982 |
| S19 | TP Multiplier | https://www.bg-wiki.com/ffxi/TP_Multiplier | 650651 |
| S20 | Orpheus's Sash | https://www.bg-wiki.com/ffxi/Orpheus%27s_Sash | 678545 |
| S21 | Item Level | https://www.bg-wiki.com/ffxi/Item_Level | 675843 |
| S22 | Magic Critical Hit | https://www.bg-wiki.com/ffxi/Magic_Critical_Hit | 773113 |
| S23 | WS Damage Boost | https://www.bg-wiki.com/ffxi/WS_Damage_Boost | 588040 |
| S24 | Category:Elemental Gorgets | https://www.bg-wiki.com/ffxi/Category:Elemental_Gorgets | 781638 |
| S25 | Category:Elemental Belts | https://www.bg-wiki.com/ffxi/Category:Elemental_Belts | 781637 |
| S26 | Iridescence | https://www.bg-wiki.com/ffxi/Iridescence | 781500 |
| S27 | Category:Elemental Staves | https://www.bg-wiki.com/ffxi/Category:Elemental_Staves | 781639 |
| S28 | Category:Elemental Weapon Skill | https://www.bg-wiki.com/ffxi/Category:Elemental_Weapon_Skill | 766548 |
| S29 | Category:Hybrid Weapon Skill | https://www.bg-wiki.com/ffxi/Category:Hybrid_Weapon_Skill | 766544 |
| S30 | Magic Accuracy Skill | https://www.bg-wiki.com/ffxi/Magic_Accuracy_Skill | 699073 |
| S31 | Level Difference Penalty | https://www.bg-wiki.com/ffxi/Level_Difference_Penalty | 758051 |
| S32 | Leaden Salute | https://www.bg-wiki.com/ffxi/Leaden_Salute | 741167 |
| S33 | Aeolian Edge | https://www.bg-wiki.com/ffxi/Aeolian_Edge | 741007 |
| S34 | Sanguine Blade | https://www.bg-wiki.com/ffxi/Sanguine_Blade | 741024 |
| S35 | Seraph Blade | https://www.bg-wiki.com/ffxi/Seraph_Blade | 740982 |
| S36 | Wildfire | https://www.bg-wiki.com/ffxi/Wildfire | 741165 |
| S37 | Trueflight | https://www.bg-wiki.com/ffxi/Trueflight | 741166 |
| S38 | Starburst | https://www.bg-wiki.com/ffxi/Starburst | 743607 |
| S39 | Sunburst | https://www.bg-wiki.com/ffxi/Sunburst | 743608 |
| S40 | Tachi: Jinpu | https://www.bg-wiki.com/ffxi/Tachi:_Jinpu | 574842 |
| S41 | Blade: Teki | https://www.bg-wiki.com/ffxi/Blade:_Teki | 574822 |

Pages that do not exist on BG Wiki (checked 2026-12-02): "Day and Weather" (documented in S2 §Day & Weather, S11, S13, S14), "Hybrid Weapon Skills" (see S1 and S29), "Elemental Staff" (see S27).

Engine inputs this spec consumes: spec 01 (incl. §9 errata) `PlayerStats`, `GearSet`, `Item` raw keys; spec 02 `Element`, `StormBuff`; spec 03 `EnemyStats` (incl. `MagicDefense` = MDB and `MagicEvasion`, both after debuffs); `data/rebuilt/weaponskills.json` and its REPORT.

## 2. Inputs

### 2.1 The weapon skill (`weaponskills.json`)

Fields read: `name`, `kind` (`magical` / `hybrid`), `ranged`, `ftp` [1000, 2000, 3000 TP], `wsc`, `element`, `magical.dstat` (`playerAttribute`, `monsterAttribute`, `coefficient`, `offset`, `cap`, `text`), `magical.baseFromWeaponLevel`. The data has 38 magical and 9 hybrid entries (REPORT, "Counts").

- `element` strings map to spec 02's `Element`: `Fire, Ice, Wind, Earth, Water, Light, Dark` by name, and `"Thunder"` → `Element.Lightning` **[A19]**.
- **dSTAT meaning.** Every magical `dstat.text` in the file has the form `(pX − mY) × c` or `(pX − mY)/2 + 8`. The structured fields must therefore be read as **`dSTAT = c × (pX − mY) + offset`** (offset added after scaling). The data request's wording "`(player − monster + offset) × coefficient`" would turn `(pINT−mINT)/2 + 8` into `d/2 + 4`, which disagrees with every page (e.g. S33 `dstat=(pINT-mINT)/2 + 8`). See §8 [C6].
- `baseFromWeaponLevel`: the REPORT left it null except Starburst/Sunburst (false). Ruling: **null means "use the general weapon-level formula" (§3.4)**; `false` (Starburst, Sunburst) means the level + 2 formula (§3.4.2).

### 2.2 `WsCaster` — the player side

All integers. Built from spec 01/02 by `WsCaster.From(...)` (§6.4), or given directly by tests.

| Field | Meaning | Source (via `From`) |
|---|---|---|
| `Str … Chr` | final attributes | `PlayerStats[STR…CHR]` |
| `MagicAttackBonus` | MAB | `PlayerStats[MagicAttackBonus]` (S3: MAB "affects all forms of magic damage, including … elemental weapon skills") |
| `MagicAccuracy` | magic accuracy from gear, traits, gifts, JP, merits, buffs | `PlayerStats[MagicAccuracy]` (spec 01 §4.5, skill excluded) |
| `MagicAccuracySkill` | main weapon's Magic Accuracy Skill | `PlayerStats[MagicAccuracySkill]` (S30: 1:1, main hand only) |
| `WeaponTypeSkill` | combat skill of the hand that performs the WS | `RangedSkill` if `ws.ranged`, else `MainHandSkill` **[A5]** |
| `MagicDamage` | "Magic Damage" stat | `PlayerStats[MagicDamage]` (S16) |
| `WeaponSkillDamage` | WSD % | `PlayerStats[WeaponSkillDamage]` (gear + JP gifts; S1 "Sources … Additive") |
| `TpBonus` | TP Bonus that applies to **this** WS | §3.2.1 |
| `FtpBonus` | flat fTP added by gear | sum of item key `ftp` over counted slots (Fotia Gorget, Fotia Belt: 0.09765625 = 25/256 each) **[A12]** |
| `AffinityPercent[Element]` | elemental affinity % per element | §3.7 |
| `ObiElements` | elements whose day/weather procs are forced | §3.11.3 |
| `TwilightCape` | Twilight Cape in Back | item name |
| `MagicCritRateII` | % chance of Magic Critical Hit II | sum of item key `Magic Crit Rate II` over counted slots, capped at 100 **[A13]** |
| `WeaponLevel` | `int?`, item level of the weapon that performs the WS | caller-supplied (data has no item level) **[A1]** |
| `HasElementalWsDamageGear` | any counted slot has key `Elemental WS Damage%` | flag only, for a warning **[A15]** |

"Counted slots" is spec 01 §5.3 (with §9 E8).

### 2.3 Enemy

Spec 03 `EnemyStats` (post-debuff): `Int`, `Mnd`, `Agi`, `MagicEvasion`, `MagicDefense` (MDB, already ≥ −50), `MagicDamageTakenPercent`. Nothing else.

### 2.4 `WsConditions`

| Field | Type | Default | Meaning |
|---|---|---|---|
| `Day` | `Element?` | null | current Vana'diel day's element (S13); null = ignore day |
| `Weather` | `WeatherCondition?` | null | area weather: `(Element Element, bool Double)` (S14); null = no elemental weather |
| `Storm` | `Element?` | null | a SCH storm on the player; overrides `Weather` as **single** weather of that element (S14: "storm spells are similar to single weather … always take precedence over the area's weather"). Callers pass `BuffSelection.Storm?.Element` |
| `ResistanceRankPercent` | `int` | 100 | enemy's resistance rank for the WS's element, one of 150, 130, 115, 100, 85, 70, 60, 50, 40, 30, 25, 20, 15, 10, 5 (S8) |
| `RandomElement` | `Element?` | null | Starburst/Sunburst only: `Light` or `Dark` to fix the element; null = expected value over both (§3.6) |
| `BluntDamageTakenPercent` | `int` | 0 | Starburst/Sunburst only: the enemy's Blunt damage taken %, used instead of magic damage taken (S38/S39) |
| `WsDamageBoostPercent` | `int` | 0 | DRG trait WS Damage Boost / Overwhelm / Building Flourish, one combined multiplier (S1, S23) **[A23]** |
| `WsPotencyPercent` | `int` | 0 | "*Name of WS* damage +x%" from an item (e.g. S32: Death Penalty Lv99 Leaden Salute damage +30%) **[A23]** |
| `AugmentedWsPotencyPercent` | `int` | 0 | augmented "*WS*: DMG +x%" (S1) **[A23]** |

### 2.5 TP

`tp`: the player's TP at use, integer 1000–3000. Outside → `ArgumentOutOfRangeException`.

### 2.6 `HybridPhysicalPart` (hybrid only, from spec 04)

| Field | Meaning |
|---|---|
| `ExpectedDamage` (decimal) | spec 04's expected physical damage of the whole WS (all hits, incl. its own WSD and potency terms) |
| `FirstHitRate` (decimal 0–1) | probability that the first hit lands |
| `FirstHitBaseTimesPdif` (decimal ≥ 0) | expected `Base Damage × pDIF` of the first hit **given it lands** (criticals included), **before** WSD and any other multiplier after pDIF |

Spec 04 must expose these three numbers; if it names them differently, the caller maps them.

## 3. Rules

### 3.1 Eligibility and status

Checked in this order; the first that fails sets the status, `ExpectedDamage` = 0 and no breakdown:

1. `Magical()` with `kind ≠ magical`, or `Hybrid()` with `kind ≠ hybrid` → `Unsupported` ("kind").
2. Any `ftp` value null → `Unsupported` ("ftp"). This excludes Energy Drain, Energy Steal, Atonement, Spirits Within (REPORT, "Entries with nulls") **[A25]**.
3. `element` null and the WS is not Starburst/Sunburst → `Unsupported` ("element") (Atonement).
4. `Magical()` for a WS other than Starburst/Sunburst with `WeaponLevel` null → `MissingData` ("WeaponLevel") **[A1]**.

Warnings (status stays `Ok`): `DStatCapUnknown` (dSTAT applied with a null cap, §3.5), `HybridDStatIgnored` (§3.17), `ElementalWsDamageIgnored` (§2.2).

### 3.2 Effective TP and fTP

#### 3.2.1 TP Bonus that applies

S18: "TP Bonus cannot raise effective TP above 3000"; armor/accessory TP Bonus "appl[ies] to all Weapon Skills"; a weapon's TP Bonus applies "only when using the weapon itself to perform the Weapon Skill", e.g. Fomalhaut in the ranged slot "will grant TP Bonus to Marksmanship Weapon Skills only".

Spec 01 §4.9 sums Main weapon + every non-weapon slot (it counts Ranged and Ammo as non-weapon) + Fencer. So:

```
TpBonus(ws) = PlayerStats[TPBonus] − (ws.ranged ? Main[TP Bonus] : Ranged[TP Bonus])
```

where `X[TP Bonus]` is that slot item's raw key (0 if empty or absent). Fencer's part is kept as spec 01 computed it **[A17]**. Augmented TP Bonus weapons (S18 exception) cannot be told apart in the data (spec 01 A15) and follow the same rule.

#### 3.2.2 fTP

```
effTP = min(3000, tp + TpBonus(ws))
fTP(effTP) = f1 + (effTP − 1000)/1000 × (f2 − f1)        for effTP ≤ 2000
           = f2 + (effTP − 2000)/1000 × (f3 − f2)        for effTP > 2000
fTP' = fTP(effTP) + FtpBonus
```

`[f1, f2, f3]` = `ws.ftp`. Interpolation is S19 ("Equation: ƒTP(PreviousAnchor) + dTP × (ƒTP(NextAnchor) − ƒTP(PreviousAnchor))", with dTP as a fraction of 1000). Exact decimal, no rounding. Constant-fTP WSs have three equal values, so the formula returns that value. `FtpBonus`: S24/S25 "add 25/256 fTP … to the first hit"; the Fotia items match every WS **[A12]**.

### 3.3 WSC

S1: "WSC = floor((A x A%) + (B x B%))". With `ws.wsc` = {attribute → fraction}: `WSC = floor(Σ attribute × fraction)`, attributes from `WsCaster`. Empty `wsc` → 0.

### 3.4 Weapon base value `B`

#### 3.4.1 General formula (S1, "Calculating Magical Weapon Skill Damage")

```
WeaponLevel ≥ 100:  B = 152 + floor((WeaponLevel − 99) × 2.45)
WeaponLevel < 100:  B = 5 + floor((WeaponLevel − 1) × 1.5)
```

S1 writes `Level` in the second line; it is read as the weapon's level **[A2]** (both lines give 152 at 99). `WeaponLevel` is the item level of the Ranged weapon for a ranged WS, else of the Main weapon **[A1]**. Valid range 1–119 (S21: "Item Levels have been capped at 119"), else `ArgumentOutOfRangeException`. At 119: `152 + floor(49.0) = 201`.

#### 3.4.2 Starburst and Sunburst (S38, S39)

"have a base damage of your level + 2 … doesn't use your weapon's item level": `B = 99 + 2 = 101` (player level is always 99, spec 01). `WeaponLevel` is ignored.

### 3.5 dSTAT

```
d     = caster[playerAttribute] − enemy[monsterAttribute]
dSTAT = floor(coefficient × d) + offset
dSTAT = min(dSTAT, cap)                       when cap is not null
```

- `magical.dstat` null (S35 "dstat=0", and the 18 others listed in the REPORT) → `dSTAT = 0`.
- `cap` null (Leaden Salute, Trueflight, Sanguine Blade, Garland of Bliss, Omniscience, Vidohunir: pages show `?` or `N/A`) → no cap, warning `DStatCapUnknown` **[A4]**.
- No lower bound: a negative dSTAT lowers damage (S2 notes, for spells: "With a negative dINT, calculated value for D will be lower than V, potentially even 0") **[A3]**.
- Floor after the multiplication: S1 "Every step is floored before moving onto the step below."

### 3.6 Element

The WS's element (§2.1). Starburst and Sunburst: "The element will be Light or Dark picked at random" (S38, S39). If `RandomElement` is set (Light or Dark; any other value → `ArgumentException`) it is used; otherwise the expected damage is the average of the Light and Dark results, each with probability 1/2 **[A16]**. Every element-dependent term (affinity, day/weather, obi) is evaluated per element. `RandomElement` set for any other WS → `ArgumentException`.

### 3.7 Base magical WS damage `D0`

S1:

```
D0 = floor((B + WSC) × fTP') + dSTAT + MagicDamage
D0 = max(0, D0)                                         [A3]
```

S38/S39 give the same shape for Starburst/Sunburst: `floor((Level + 2 + floor(Stat Modifier)) × fTP) + dSTAT + Magic Damage`.

### 3.8 Affinity

S1 term `Affinity`; S2: "Elemental Magic Attack Bonus from gear is additive with this term … equipping Pixie Hairpin +1 (28%) and Archon Ring (5%) would make this term = 1.33 for dark damage."

```
AffinityPercent[e] = Σ counted slots ( item["<e> Elemental Bonus"] + item["Elemental Bonus"] )
Affinity = 1 + AffinityPercent[element] / 100
```

- Item keys in the data: `Fire/Earth/Wind/Thunder/Light/Dark Elemental Bonus` (Thunder → Lightning) and the all-element `Elemental Bonus` (Orpheus's Sash 15, Akademos 2).
- Orpheus's Sash: S20 "Elemental Affinity +1~15 … ≤1.93' = +15". The data stores 15 (the maximum); the engine uses the data value **[A21]**.
- Magian-staff "Affinity +n" (S2: 1.1 … 1.35; S9: "(X+1)×5%") is not in the data; no item key exists for it **[A21]**.

### 3.9 Staff

S2: matching NQ/HQ elemental staff 1.10/1.15, Iridal 1.10, Chatoyant 1.15, ascendant/opposed 0.90/0.85, all other weapons 1.0. **No elemental staff, Iridal Staff or Chatoyant Staff is in `data/weapons.json`**, so `Staff = 1.0` always. The step is kept in the order (§4) so that adding staves later only changes this term **[A21]**.

### 3.10 Magic accuracy and hit rate

#### 3.10.1 Magic accuracy **[A5]**

```
MAcc = MagicAccuracy + MagicAccuracySkill + WeaponTypeSkill + dStatMAcc(caster.Int − enemy.Int) + 100
```

- Skill, Magic Accuracy Skill and gear are S5's components ("Total relevant magic skill … 1 Skill = 1 Magic Accuracy", "Magic Accuracy Skill from mainhand weapon only", "Magic Accuracy from equipment, Job Abilities"). BG Wiki does not say which skill is "relevant" for a WS; the WS's own combat skill is used.
- `+100`: S28 "The first swing of any physical Weapon Skill receives a substantial (~+100) accuracy bonus; … it is assumed that Elemental Weapon Skills receive a similar Magic Accuracy bonus."
- `dStatMAcc(d)`: S5 table "dSTAT's effect on Magic Accuracy" with INT as the stat (S5: "INT in the case of Black Magic"):

| d | dStatMAcc |
|---|---|
| d ≤ −70 | −30 |
| −70 < d < −30 | −20 + trunc((d + 30) / 4) |
| −30 ≤ d < −10 | −10 + trunc((d + 10) / 2) |
| −10 ≤ d ≤ 10 | d |
| 10 < d ≤ 30 | 10 + trunc((d − 10) / 2) |
| 30 < d < 70 | 20 + trunc((d − 30) / 4) |
| d ≥ 70 | 30 |

`trunc` rounds toward zero **[A5]**. Checks: −100 → −30; −50 → −25; −30 → −20; 20 → 15; 60 → 27.

Not included: day/weather/obi magic accuracy (S10 "increased by an unknown amount"; S13, S14 give no number), level correction (S31 "−4 Magic Accuracy per level (estimated) {{Information Needed}}"), "Weapon Skill Accuracy" gear **[A5]**.

#### 3.10.2 Enemy elemental magic evasion

S8: resistance ranks "are a multiplier to the monster's **base** Magic Evasion stat":

| Rank % | 150 | 130 | 115 | 100 | 85 | 70 | 60 | 50 | 40 | 30 | 25 | 20 | 15 | 10 | 5 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| MEVA multiplier | 0.95 | 0.96019 | 0.98 | 1 | 1.023 | 1.049 | 1.0905 | 1.126 | 1.2075 | 1.3475 | 1.70065 | 2.141 | 2.65 | 5 | 10 |

`MEva = floor(enemy.MagicEvasion × multiplier)` **[A7]**. (Spec 03's `MagicEvasion` already has the debuffs subtracted; S8 says rank multiplies the base value, so applying it after debuffs is also **[A7]**.)

#### 3.10.3 Hit rate (S7)

```
dMAcc = MAcc − MEva
dMAcc < 0:  hit% = 50 + floor(dMAcc / 2)
dMAcc ≥ 0:  hit% = 50 + dMAcc
hit% = clamp(hit%, 5, 95);   p = hit% / 100
```

S7: "Magic Hit Rate, like normal hit rate, is capped at 95%." The lower bound 5% is **[A6]**. S28: "Magical Weapon Skills never miss, but are subject to magical resist states."

### 3.11 Resist states and resistance rank

#### 3.11.1 Resist states (S8)

| State | Factor | Probability |
|---|---|---|
| unresisted | 1 | p |
| 1/2 | 1/2 | p(1 − p) |
| 1/4 | 1/4 | p(1 − p)² |
| 1/8 | 1/8 | (1 − p)³ |

S8: "1/1 Magic Hit Rate; 1/2 Magic Hit Rate×(1−Magic Hit Rate); 1/4 …×(1−…)^2; 1/8 (1−Magic Hit Rate)^3". The four probabilities sum to 1.

#### 3.11.2 Resistance Rank Reduction (RRR)

- Rank ≤ 50 (50, 40, 30, 25, 20, 15, 10): `RRR = 1/2` on every state. S2: "When a monster's resistance rank to an element is 50% or lower, an additional forced resist of 1/2 = 50% is added onto the previous resist, calculated multiplicatively"; S8 chart: 15%–50% "Guaranteed 1/2 Resist", "with 1/4, 1/8 and 1/16 resist states also possible".
- Rank 10: additionally `p = 0.05` regardless of MAcc (S8: "At rank 10% your hit rate is floored to 5%"; chart: "Hit Rate Capped at 5%") **[A8]**.
- Rank 5: one state only, factor 1/16 with probability 1 (S8: "all magic effects are forced to be resist level 4"); the Resist and RRR steps become ×1/16 then ×1 **[A8]**.
- Otherwise `RRR = 1`.

### 3.12 Day and weather

#### 3.12.1 Element relations (S15)

"Each of the first six elements above are 'ascendant' to the next element": Fire → Ice → Wind → Earth → Lightning → Water → Fire. "Light and Darkness are considered opposed to one another." A day or weather of element X **penalizes** the WS element E when X is ascendant to E (X → E in the loop) or X and E are Light/Dark. Example from S11: Water weather penalizes Fire.

#### 3.12.2 Terms

Effective weather: `Storm` if set (single, its element), else `Weather`.

| Source | Matches E | Penalizes E | Proc probability without obi |
|---|---|---|---|
| Day | +10 | −10 | **1/5** (S13 "approximately a 1/5 chance") **[A9]** |
| Single weather | +10 | −10 | **1/3** (S14 "approximately a 1/3 chance") |
| Double weather | +25 | −25 | 1/3 |
| Twilight Cape | +5 when the matching day **or** the matching weather procs, never twice (S2) | never a penalty (S11) | follows those procs |

Values from S2 §Day & Weather (also S11, S14). Day and weather procs are independent **[A9]**. A day or weather that neither matches nor penalizes contributes 0 and has no proc.

#### 3.12.3 Obis (S10, S11)

S11: "Each obi forces the day/weather elemental bonus or penalty of one particular element … to occur 100% of the time". A proc of a day/weather of element X is **forced** (probability 1) when the Waist item is the obi of element X or Hachirin-no-Obi (all elements; S10 "Gain full benefit of day and weather bonuses … equivalent negative bonuses during opposing day/weather").

| Obi (S11 table) | Element |
|---|---|
| Karin Obi | Fire |
| Hyorin Obi | Ice |
| Furin Obi | Wind |
| Dorin Obi | Earth |
| Rairin Obi | Lightning |
| Suirin Obi | Water |
| Korin Obi | Light |
| Anrin Obi | Dark |
| Hachirin-no-Obi | all eight |

S11's worked case confirms per-element forcing: a fire action on Firesday in double water weather with Karin Obi has "~66% chance to increase damage by 10%" and "~33% chance to reduce damage by -15%" (the Water penalty is not forced by Karin); with Hachirin, "100% chance to reduce damage by -15%".

#### 3.12.4 Factor

For each combination of procs: `DW% = dayTerm + weatherTerm + twilightTerm` (integers), `DayWeather = min(1.40, 1 + DW%/100)` (S2: "The Day & Weather factor cannot exceed 1.4"). Expected damage enumerates the combinations with their probabilities (§4).

Not modelled: Iridescence (S26; only Iridal/Chatoyant Staff, not in data), Sorcerer's Tonban and Zodiac Ring (S2: "Elemental Magic only").

### 3.13 MAB / MDB

S2: `cMAB = 1 + MAB/100`, `tMDB = 1 + max(−0.5, MDB/100)`, term `cMAB ÷ tMDB`. Spec 03 already floors MDB at −50, which S2 confirms ("max(-0.5, …)", "the target's MDB is always floored at 0.5"). Computed as one multiplication `× (100 + MAB) / (100 + MDB)` (S1 writes "(MAB ÷ MDB)" as one step). S4: MDB "affects all magic damage, including … elemental weapon skills".

### 3.14 TMDA

S2: TMDA = 1 + magic damage taken. `× (100 + enemy.MagicDamageTakenPercent) / 100`. Starburst/Sunburst use `BluntDamageTakenPercent` instead (S38: "will use the monster's Blunt Damage Taken % instead of Magic Damage Taken % for the TMDA term").

### 3.15 Magic Critical Hit II

S1: "Magic Critical Hit II Factor is 1.0 without a crit II proc and 1.25 when crit II procs"; S22: applies to "Magic Weapon Skills". Probability `MagicCritRateII / 100`, independent of the other events **[A13]**.

### 3.16 WSD and potency terms

S1 order after TMDA: `× Magic Critical Hit II × WSD × Potency Multipliers × WSD Boost JT × Weapon Skill Potency Bonus × Augmented Weapon Skill Potency Bonus`.

- `WSD = 1 + WeaponSkillDamage/100`. S1: WSD "applied to all of a magic weapon skill". All additive sources (gear, JP gifts) are in `WeaponSkillDamage`.
- `Potency Multipliers` (S2: Ebullience, Rapture, Klimaform …) are spell abilities; none applies to a WS here → 1.0.
- `WSD Boost JT = 1 + WsDamageBoostPercent/100`; S1: "Dragoon's WSD boost job trait / Overwhelm / Building Flourish" are "Multiplicative". See §8 [C7] about `traits.json`.
- `WS Potency = 1 + WsPotencyPercent/100`; `Augmented = 1 + AugmentedWsPotencyPercent/100` (S1: "calculated separately and not additive with non-augmented bonuses").

### 3.17 Not applied to weapon skills

- **Magic Burst and Magic Burst Bonus**: S1's magical WS formula has no MB or MBB term, unlike S2's spell formula; S17 mentions WSs only as what opens or ends a burst window. Not applied.
- **MTDR** (S2, area spells): not in S1's WS formula; Aeolian Edge and Cyclone are computed for one target **[A11]**.
- **Consecutive Elemental Damage Penalty** (S2): "applied to any elemental magic"; not a WS.
- Sanguine Blade's HP drain (S34) and Energy Drain/Steal: not damage; out of scope.

### 3.18 Hybrid weapon skills

S1 and S29: "Base damage for these weaponskills is calculated exactly the same as for Physical Weapon Skills. However, the overall damage is calculated as if the first hit … is duplicated, and the duplicate hit is magical":

```
Damage = (Base Damage × pDIF) + (Base Damage × pDIF × "Magic Damage Modifiers")
```

The physical part (all hits, with `ftp`, `wsc`, pDIF, crits, WSD) is **the physical part per spec 04**. This spec adds the magical duplicate:

1. `D0 = floor(FirstHitBaseTimesPdif)` **[A14]**.
2. Apply §4 steps 2–14 to `D0` (affinity, staff, resist, RRR, day/weather, MAB/MDB, TMDA, MCrit II, WSD, potencies). WSD is included: S1 "Most sources only apply to the first swing … including the additional magic effect for hybrid weapon skills".
3. No `B`, WSC, fTP, dSTAT or Magic Damage stat on the magical part: the formula has none. Blade: Teki is the only hybrid with a `dstat` in the data (S41 `(pINT-mINT)/2 + 8`, cap 32); it is ignored with warning `HybridDStatIgnored` **[A14]**, §8 [C5].
4. The magical part needs the first hit to land: `MagicalPart = FirstHitRate × E[chain(D0)]` **[A14]**.
5. `ExpectedDamage = HybridPhysicalPart.ExpectedDamage + MagicalPart`.

Magic accuracy for the magical part uses §3.10 unchanged.

## 4. Order of operations, rounding, expected value

All factors are applied as exact integer or rational arithmetic; after **every** multiplication the product is floored (S1: "Every multiplication/division in the next step is floored after"; S2: "After each multiplication step, the product is floored"). Integer forms make this exact:

| Step | Operation (x integer) | Source |
|---|---|---|
| 1 | `x = D0` (§3.7; hybrid §3.18) | S1 |
| 2 | Affinity: `x = floor(x × (100 + AffinityPercent) / 100)` | S1, S2 |
| 3 | Staff: `x = floor(x × 100 / 100)` (always 1.0, §3.9) | S1 |
| 4 | Resist: `x = floor(x × r)`, r ∈ {1, 1/2, 1/4, 1/8} (rank 5: 1/16) | S1, S8 |
| 5 | RRR: `x = floor(x × rrr)`, rrr ∈ {1, 1/2} | S1, S2 |
| 6 | Day & weather: `x = floor(x × min(140, 100 + DW%) / 100)` | S1, S2 |
| 7 | MAB/MDB: `x = floor(x × (100 + MAB) / (100 + MDB))` | S1, S2 |
| 8 | TMDA: `x = floor(x × (100 + MDT%) / 100)` | S1, S2 |
| 9 | MCrit II: `x = floor(x × 5/4)` or unchanged | S1 |
| 10 | WSD: `x = floor(x × (100 + WSD) / 100)` | S1 |
| 11 | Potency multipliers: 1.0 (no-op) | S1 |
| 12 | WSD Boost JT: `x = floor(x × (100 + boost) / 100)` | S1 |
| 13 | WS Potency: `x = floor(x × (100 + pot) / 100)` | S1 |
| 14 | Augmented WS Potency: `x = floor(x × (100 + aug) / 100)` | S1 |

S1's order (Affinity before Staff) is used; S2 puts Staff first, see §8 [C1]. With Staff fixed at 1.0 the difference has no effect today.

**Expected value.** A *scenario* is one combination of: element (Starburst/Sunburst only), day proc, weather proc, resist state, MCrit II proc. Its probability is the product of the independent probabilities (§3.6, §3.11, §3.12, §3.15). `E = Σ probability × damage(scenario)`, with each scenario's damage computed by the floor chain above. Probabilities are exact rationals (p is a whole percent, 1/5, 1/3, 1/2, k/100); `ExpectedDamage` is returned as `decimal`. Tests compare with tolerance 1e-6 (1/3 is not exact in decimal); the per-scenario integer damages are exact.

`ExpectedDamage` is not rounded. No damage cap is applied (none found on the pages read) **[A20]**.

## 5. Worked examples

Each becomes a test with these exact numbers. Player values are given directly as `WsCaster` fields; the items named are from `data/*.json` and explain where a raw-key value comes from. Enemies are `EnemyStats` with the fields listed (others irrelevant). Unless stated: no day/weather effect, rank 100, MCrit II 0, Staff 1.0, boost/potencies 0. Each table column is labelled with the §4 step whose result it shows ("after resist" = step 4, "RRR" = step 5, "D&W" = step 6, "MAB/MDB" = step 7, "TMDA" = step 8, "MCrit" = step 9, "WSD" = step 10, "Potency" = step 13); a step without a column leaves x unchanged in that example. "Prob" is the whole scenario's probability (in Example 6 it includes the 1/2 element factor). Every number in §5 was recomputed with exact fractions by `tools-scratch/spec05/verify_examples.py` (382 values, all equal).

### Example 1 — Leaden Salute, TP over the cap, potency bonus

COR. Death Penalty (Ranged; raw `Magic Damage` 217), `WeaponLevel` 119 (caller). Pixie Hairpin +1 (`Dark Elemental Bonus` 28), Archon Ring (5), Orpheus's Sash (`Elemental Bonus` 15). Caster: AGI 380, INT 230, MAB 210, MagicAccuracy 280, MagicAccuracySkill 250, WeaponTypeSkill (RangedSkill) 480, MagicDamage 217, WSD 40, TpBonus 250. TP 2800. `WsPotencyPercent` 30 (S32 Death Penalty Lv99). Enemy: INT 260, MagicEvasion 1050, MDB 0, MDT 0. Day Firesday (no relation to Dark).

- effTP = min(3000, 3050) = 3000 → fTP = 10.0
- B = 152 + floor(20 × 2.45) = 201; WSC = floor(380 × 1.0) = 380
- floor(581 × 10.0) = 5810; dSTAT = floor(2 × (380 − 260)) = 240, cap null → warning `DStatCapUnknown`
- D0 = 5810 + 240 + 217 = **6267**
- dINT = −30 → dStatMAcc −20; MAcc = 280 + 250 + 480 − 20 + 100 = 1090; MEva 1050; dMAcc +40 → p = 0.90
- Affinity 148: floor(6267 × 1.48) = 9275

| Resist | Prob | after resist | MAB/MDB (×310/100) | WSD ×1.40 | Potency ×1.30 |
|---|---|---|---|---|---|
| 1 | 0.9 | 9275 | 28752 | 40252 | **52327** |
| 1/2 | 0.09 | 4637 | 14374 | 20123 | **26159** |
| 1/4 | 0.009 | 2318 | 7185 | 10059 | **13076** |
| 1/8 | 0.001 | 1159 | 3592 | 5028 | **6536** |

**ExpectedDamage = 49572.83** (= 4957283/100). Status Ok, warnings [DStatCapUnknown].

### Example 2 — Aeolian Edge, interpolated fTP, dSTAT cap, day proc without obi

Tauret (Main; `Magic Damage` 217), `WeaponLevel` 119. Orpheus's Sash (15). Caster: DEX 320, INT 290, MAB 180, MagicAccuracy 300, MagicAccuracySkill 250, WeaponTypeSkill (MainHandSkill) 470, MagicDamage 217, WSD 30, TpBonus 0. TP 1500. Enemy: INT 230, MagicEvasion 1000, MDB 10, MDT 0. Day **Windsday**, no weather, no obi.

- fTP = 2.0 + 0.5 × (3.0 − 2.0) = 2.5
- WSC = floor(320 × 0.4 + 290 × 0.4) = floor(244.0) = 244
- floor((201 + 244) × 2.5) = floor(1112.5) = 1112
- dSTAT = floor(0.5 × 60) + 8 = 38 → cap 32
- D0 = 1112 + 32 + 217 = **1361**; Affinity 115 → 1565
- dINT +60 → dStatMAcc 20 + trunc(30/4) = 27; MAcc = 300 + 250 + 470 + 27 + 100 = 1147; dMAcc +147 → p = 0.95 (cap)
- Day matches Wind: +10 with probability 1/5; MAB/MDB ×280/110

| Day | Resist | Prob | D&W | MAB/MDB | WSD ×1.30 |
|---|---|---|---|---|---|
| +10 | 1 | 19/100 | 1721 | 4380 | **5694** |
| +10 | 1/2 | 19/2000 | 860 | 2189 | **2845** |
| +10 | 1/4 | 19/40000 | 430 | 1094 | **1422** |
| +10 | 1/8 | 1/40000 | 214 | 544 | **707** |
| 0 | 1 | 19/25 | 1565 | 3983 | **5177** |
| 0 | 1/2 | 19/500 | 782 | 1990 | **2587** |
| 0 | 1/4 | 19/10000 | 391 | 995 | **1293** |
| 0 | 1/8 | 1/10000 | 195 | 496 | **644** |

(After resist: 1565, 782, 391, 195.) **ExpectedDamage = 5144.927725** (= 205797109/40000).

### Example 3 — Sanguine Blade, opposed double weather without obi

Naegling (Main; `Magic Damage` 217), `WeaponLevel` 119. Pixie Hairpin +1 (28) + Archon Ring (5) = 33. Caster: STR 330, MND 300, INT 260, MAB 120, MagicAccuracy 250, MagicAccuracySkill 250, WeaponTypeSkill 460, MagicDamage 217, WSD 20. TP 1000 (fTP is constant 2.75). Enemy: INT 250, MagicEvasion 1100, MDB 0, MDT 0. Day Watersday (no relation to Dark). Weather **double Light** (opposed to Dark), no obi.

- WSC = floor(300 × 0.5 + 330 × 0.3) = floor(249.0) = 249; floor(450 × 2.75) = floor(1237.5) = 1237
- dSTAT = floor(2 × 10) = 20, cap null → warning
- D0 = 1237 + 20 + 217 = **1474**; Affinity 133 → floor(1960.42) = 1960
- dINT +10 → 10; MAcc = 250 + 250 + 460 + 10 + 100 = 1070; dMAcc −30 → 50 + floor(−15) = 35 → p = 0.35
- Weather penalty −25 with probability 1/3; MAB/MDB ×220/100

| Weather | Resist | Prob | D&W | MAB/MDB | WSD ×1.20 |
|---|---|---|---|---|---|
| −25 | 1 | 7/60 | 1470 | 3234 | **3880** |
| −25 | 1/2 | 91/1200 | 735 | 1617 | **1940** |
| −25 | 1/4 | 1183/24000 | 367 | 807 | **968** |
| −25 | 1/8 | 2197/24000 | 183 | 402 | **482** |
| 0 | 1 | 7/30 | 1960 | 4312 | **5174** |
| 0 | 1/2 | 91/600 | 980 | 2156 | **2587** |
| 0 | 1/4 | 1183/12000 | 490 | 1078 | **1293** |
| 0 | 1/8 | 2197/12000 | 245 | 539 | **646** |

**ExpectedDamage = 2536.989166…** (= 3044387/1200). Warnings [DStatCapUnknown].

### Example 4 — Seraph Blade, weapon level below 100, forced day with Korin Obi, MDB down, MDT up, Magic Crit II

A level-75 sword (caller `WeaponLevel` 75; no Magic Damage). Weatherspoon Ring +1 (`Light Elemental Bonus` 11), Korin Obi (Waist), Sroda Tathlum (`Magic Crit Rate II` 10). Caster: STR 250, MND 220, INT 200, MAB 100, MagicAccuracy 150, MagicAccuracySkill 0, WeaponTypeSkill 400, MagicDamage 0, WSD 10, TpBonus 0, MagicCritRateII 10. TP 2000. Enemy: INT 150, MagicEvasion 600, MDB **−20** (after spec 03 debuffs), MDT **+25**. Day **Lightsday**, no weather.

- fTP = 2.625; B = 5 + floor(74 × 1.5) = 116; WSC = floor(100 + 88) = 188
- dSTAT: data null (S35 "dstat=0") → 0
- D0 = floor(304 × 2.625) + 0 + 0 = **798**; Affinity 111 → 885
- dINT +50 → 20 + trunc(20/4) = 25; MAcc = 150 + 0 + 400 + 25 + 100 = 675; dMAcc +75 → p = 0.95
- Day matches Light, Korin Obi forces it: +10 with probability 1. MAB/MDB ×200/80; TMDA ×125/100

| MCrit II | Resist | Prob | D&W | MAB/MDB | TMDA | MCrit ×5/4 | WSD ×1.10 |
|---|---|---|---|---|---|---|---|
| yes | 1 | 19/200 | 973 | 2432 | 3040 | 3800 | **4180** |
| yes | 1/2 | 19/4000 | 486 | 1215 | 1518 | 1897 | **2086** |
| yes | 1/4 | 19/80000 | 243 | 607 | 758 | 947 | **1041** |
| yes | 1/8 | 1/80000 | 121 | 302 | 377 | 471 | **518** |
| no | 1 | 171/200 | 973 | 2432 | 3040 | 3040 | **3344** |
| no | 1/2 | 171/4000 | 486 | 1215 | 1518 | 1518 | **1669** |
| no | 1/4 | 171/80000 | 243 | 607 | 758 | 758 | **833** |
| no | 1/8 | 9/80000 | 121 | 302 | 377 | 377 | **414** |

(After resist: 885, 442, 221, 110.) **ExpectedDamage = 3339.559075** (= 133582363/40000).

### Example 5 — Wildfire, resistance rank 50% (forced 1/2 and MEVA multiplier)

Armageddon (Ranged; `Magic Damage` 217), `WeaponLevel` 119. Caster: AGI 400, INT 220, MAB 150, MagicAccuracy 200, MagicAccuracySkill 228, WeaponTypeSkill 490, MagicDamage 217, WSD 25. TP 1000 (constant fTP 5.5). Enemy: INT 200, MagicEvasion 900, MDB 0, MDT 0. `ResistanceRankPercent` 50.

- WSC = floor(400 × 0.6) = 240; floor(441 × 5.5) = floor(2425.5) = 2425
- dSTAT = 2 × 200 = 400 ≤ cap 1276
- D0 = 2425 + 400 + 217 = **3042**; Affinity 0 → 3042
- MEva = floor(900 × 1.126) = floor(1013.4) = 1013; dINT +20 → 15; MAcc = 200 + 228 + 490 + 15 + 100 = 1033; dMAcc +20 → p = 0.70
- RRR = 1/2 on every state; MAB/MDB ×250/100

| Resist | Prob | after resist | RRR | MAB/MDB | WSD ×1.25 |
|---|---|---|---|---|---|
| 1 | 7/10 | 3042 | 1521 | 3802 | **4752** |
| 1/2 | 21/100 | 1521 | 760 | 1900 | **2375** |
| 1/4 | 63/1000 | 760 | 380 | 950 | **1187** |
| 1/8 | 27/1000 | 380 | 190 | 475 | **593** |

**ExpectedDamage = 3915.942** (= 1957971/500).

### Example 6 — Starburst, random Light/Dark, level + 2 base, Blunt DT

Staff, no `WeaponLevel` needed. Weatherspoon Ring +1 (Light 11) and Archon Ring (Dark 5). Caster: STR 200, MND 180, INT 200, MAB 50, MagicAccuracy 100, MagicAccuracySkill 0, WeaponTypeSkill 400, MagicDamage 0, WSD 0. TP 2500. Enemy: INT 180, MagicEvasion 650, MDB 0, MDT **+25** (not used). `BluntDamageTakenPercent` 0. `RandomElement` null. Day Firesday.

- fTP = 3.27 + 0.5 × (5.54 − 3.27) = 4.405
- B = 101; WSC = floor(80 + 72) = 152; floor(253 × 4.405) = floor(1114.465) = 1114
- dSTAT = floor(0.5 × 20) + 8 = 18 ≤ 32
- D0 = 1114 + 18 + 0 = **1132**
- dINT +20 → 15; MAcc = 100 + 0 + 400 + 15 + 100 = 615; dMAcc −35 → 50 + floor(−17.5) = 32 → p = 0.32
- TMDA ×100/100 (Blunt DT 0, not the enemy's MDT +25); MAB/MDB ×150/100

| Element | Resist | Prob | Affinity | after resist | MAB/MDB = final |
|---|---|---|---|---|---|
| Light | 1 | 4/25 | 1256 | 1256 | **1884** |
| Light | 1/2 | 68/625 | 1256 | 628 | **942** |
| Light | 1/4 | 1156/15625 | 1256 | 314 | **471** |
| Light | 1/8 | 4913/31250 | 1256 | 157 | **235** |
| Dark | 1 | 4/25 | 1188 | 1188 | **1782** |
| Dark | 1/2 | 68/625 | 1188 | 594 | **891** |
| Dark | 1/4 | 1156/15625 | 1188 | 297 | **445** |
| Dark | 1/8 | 4913/31250 | 1188 | 148 | **222** |

**ExpectedDamage = 925.607456** (= 28925233/31250). With `RandomElement = Light` only the Light rows apply, each with twice the probability shown: **ExpectedDamage = 951.443648** (= 14866307/15625). With `RandomElement = Dark`: **899.771264** (= 14058926/15625). The null case is their average.

### Example 7 — Tachi: Jinpu (hybrid) with Furin Obi in matching weather

Physical part from spec 04 (given): `ExpectedDamage` 5234.75, `FirstHitRate` 0.97, `FirstHitBaseTimesPdif` 2412.6. Furin Obi (Waist). Caster: INT 150, MAB 40, MagicAccuracy 120, MagicAccuracySkill 228 (Masamune), WeaponTypeSkill 470, WSD 35. Enemy: INT 250, MagicEvasion 900, MDB 0, MDT 0. Day **Windsday**, weather **single Wind**.

- D0 = floor(2412.6) = **2412**; no dSTAT in data, no warning; Affinity 0 → 2412
- dINT −100 → −30; MAcc = 120 + 228 + 470 − 30 + 100 = 888; dMAcc −12 → 50 + floor(−6) = 44 → p = 0.44
- Furin Obi forces both Wind procs: DW = +10 + 10 = +20, probability 1. MAB/MDB ×140/100

| Resist | Prob | after resist | D&W ×1.20 | MAB/MDB | WSD ×1.35 |
|---|---|---|---|---|---|
| 1 | 11/25 | 2412 | 2894 | 4051 | **5468** |
| 1/2 | 154/625 | 1206 | 1447 | 2025 | **2733** |
| 1/4 | 2156/15625 | 603 | 723 | 1012 | **1366** |
| 1/8 | 2744/15625 | 301 | 361 | 505 | **681** |

- E[chain] = 3387.41184; MagicalPart = 0.97 × 3387.41184 = **3285.7894848**
- **ExpectedDamage = 5234.75 + 3285.7894848 = 8520.5394848**

### Example 8 — Blade: Teki (hybrid), double weather without obi, rank 130%, dSTAT ignored

Physical part (given): `ExpectedDamage` 1820, `FirstHitRate` 0.9, `FirstHitBaseTimesPdif` 1650.9. Caster: INT 210, MAB 70, MagicAccuracy 200, MagicAccuracySkill 242 (Heishi Shorinken), WeaponTypeSkill 480, WSD 10. Enemy: INT 200, MagicEvasion 1100, MDB 0, MDT 0. Weather **double Water**, no obi. `ResistanceRankPercent` 130.

- D0 = **1650**; warning `HybridDStatIgnored`
- MEva = floor(1100 × 0.96019) = floor(1056.209) = 1056; dINT +10 → 10; MAcc = 200 + 242 + 480 + 10 + 100 = 1032; dMAcc −24 → 50 − 12 = 38 → p = 0.38
- Weather +25 with probability 1/3; MAB/MDB ×170/100

| Weather | Resist | Prob | after resist | D&W | MAB/MDB | WSD ×1.10 |
|---|---|---|---|---|---|---|
| +25 | 1 | 19/150 | 1650 | 2062 | 3505 | **3855** |
| +25 | 1/2 | 589/7500 | 825 | 1031 | 1752 | **1927** |
| +25 | 1/4 | 18259/375000 | 412 | 515 | 875 | **962** |
| +25 | 1/8 | 29791/375000 | 206 | 257 | 436 | **479** |
| 0 | 1 | 19/75 | 1650 | 1650 | 2805 | **3085** |
| 0 | 1/2 | 589/3750 | 825 | 825 | 1402 | **1542** |
| 0 | 1/4 | 18259/187500 | 412 | 412 | 700 | **770** |
| 0 | 1/8 | 29791/187500 | 206 | 206 | 350 | **385** |

- E[chain] = 706654427/375000 = 1884.411805…; MagicalPart = 0.9 × that = **1695.9706248**
- **ExpectedDamage = 1820 + 1695.9706248 = 3515.9706248**

### Example 9 — fTP details (unit tests of §3.2)

(a) Trueflight, TP 2250, TpBonus 0: 6.4921875 + 0.25 × (9.671875 − 6.4921875) = **7.287109375**.
(b) Aeolian Edge, TP 1500, Fotia Gorget + Fotia Belt (`ftp` 0.09765625 each): 2.5 + 0.1953125 = **2.6953125**.
(c) Sanguine Blade, TP 2999: **2.75** (constant).

### Example 10 — day/weather factor (unit tests of §3.12; Fire WS unless stated)

(a) Firesday, double Water weather, Karin Obi: day +10 forced; Water −25 not forced → {**1.10** p 2/3, **0.85** p 1/3} (matches S11's worked case).
(b) Same with Hachirin-no-Obi: {**0.85** p 1}.
(c) Same with no obi: day 1/5, weather 1/3 → {0.85 p 1/15, 1.10 p 2/15, 0.75 p 4/15, 1.00 p 8/15}.
(d) Light WS, Lightsday, double Light weather, Hachirin-no-Obi, Twilight Cape: 1 + 0.10 + 0.25 + 0.05 = **1.40** (at the cap) p 1.
(e) Fire WS, Firestorm (`Storm` = Fire) in double Water area weather, no obi: weather is single Fire → {1.10 p 1/3, 1.00 p 2/3}.

### Example 11 — status

(a) Energy Drain (`ftp` null) → `Unsupported`, reason "ftp", ExpectedDamage 0.
(b) Leaden Salute with `WeaponLevel` null → `MissingData`, reason "WeaponLevel".
(c) Savage Blade (physical) to `Magical()` → `Unsupported`, reason "kind".
(d) Sunburst with `WeaponLevel` null → `Ok` (not needed).

### Example 12 — TP Bonus attribution (`WsCaster.From`, §3.2.1)

Main Naegling (no TP Bonus), Ranged Fomalhaut (`TP Bonus` 500), Moonshade Earring (250); no Fencer. Spec 01 `TPBonus` = 0 + 500 + 250 = 750.
(a) Leaden Salute (ranged): 750 − Main 0 = **750**. TP 2400 → effTP 3000.
(b) Seraph Blade (melee): 750 − Ranged 500 = **250**. TP 2400 → effTP 2650.

### Example 13 — magic accuracy pieces (unit tests of §3.10)

`dStatMAcc`: −100 → −30; −50 → −25; −30 → −20; −11 → −10; 10 → 10; 20 → 15; 60 → 27; 70 → 30.
Hit rate: dMAcc −25 → 37%; −35 → 32%; −200 → 5% (floor); +60 → 95% (cap).

## 6. API surface

Namespace `FFXIGearOptimizer.Engine.WeaponSkills` (suggested). All types immutable.

### 6.1 Weapon-skill data

The record loaded from `weaponskills.json` is shared with spec 04. If spec 04 defines it, use that; otherwise:

```text
public sealed class WeaponSkillCatalog { public static WeaponSkillCatalog Load(string path); public WeaponSkill? Find(string name); }
public sealed record WeaponSkill(string Name, string WeaponType, WsKind Kind, bool Ranged,
    decimal?[] Ftp, bool? FtpReplicates, int? Hits, IReadOnlyDictionary<BaseStat, decimal> Wsc,
    Element? Element, MagicalWsData? Magical, IReadOnlyList<string> Flags, string Url, int Revid);
public enum WsKind { Physical, Magical, Hybrid, None }
public sealed record MagicalWsData(WsDStat? DStat, bool? BaseFromWeaponLevel);
public sealed record WsDStat(BaseStat PlayerAttribute, BaseStat MonsterAttribute, decimal Coefficient, int Offset, int? Cap, string Text);
```

`BaseStat` and `Element` are spec 02's enums. `"Thunder"` loads as `Element.Lightning`.

### 6.2 Inputs

```text
public sealed record WsCaster(int Str, int Dex, int Vit, int Agi, int Int, int Mnd, int Chr,
    int MagicAttackBonus, int MagicAccuracy, int MagicAccuracySkill, int WeaponTypeSkill,
    int MagicDamage, int WeaponSkillDamage, int TpBonus, decimal FtpBonus,
    IReadOnlyDictionary<Element, int> AffinityPercent, IReadOnlySet<Element> ObiElements, bool TwilightCape,
    int MagicCritRateII, int? WeaponLevel, bool HasElementalWsDamageGear)
{
    public static WsCaster From(PlayerStats stats, GearSet gear, WeaponSkill ws, int? weaponLevel);   // §2.2, §3.2.1
}
public sealed record WeatherCondition(Element Element, bool Double);
public sealed record WsConditions
{
    public static WsConditions None { get; }
    public Element? Day { get; init; }
    public WeatherCondition? Weather { get; init; }
    public Element? Storm { get; init; }
    public int ResistanceRankPercent { get; init; } = 100;
    public Element? RandomElement { get; init; }
    public int BluntDamageTakenPercent { get; init; }
    public int WsDamageBoostPercent { get; init; }
    public int WsPotencyPercent { get; init; }
    public int AugmentedWsPotencyPercent { get; init; }
}
public sealed record HybridPhysicalPart(decimal ExpectedDamage, decimal FirstHitRate, decimal FirstHitBaseTimesPdif);
```

Missing dictionary keys in `AffinityPercent` mean 0.

### 6.3 Calculator and result

```text
public static class WeaponSkillCalculator
{
    public static WsDamageResult Magical(WeaponSkill ws, WsCaster caster, EnemyStats enemy, int tp, WsConditions conditions);
    public static WsDamageResult Hybrid(WeaponSkill ws, WsCaster caster, EnemyStats enemy, WsConditions conditions, HybridPhysicalPart physical);
}
public enum WsStatus { Ok, Unsupported, MissingData }
public enum WsWarning { DStatCapUnknown, HybridDStatIgnored, ElementalWsDamageIgnored }
public sealed record WsDamageResult(WsStatus Status, string? Reason, decimal ExpectedDamage,
    decimal PhysicalPart, decimal MagicalPart, IReadOnlyList<WsWarning> Warnings, MagicalWsBreakdown? Breakdown);
public sealed record MagicalWsBreakdown(int EffectiveTp, decimal Ftp, int BaseValue, int Wsc, int DStat,
    int MagicDamage, int D0, int MagicAccuracy, int MagicEvasion, decimal HitRate, IReadOnlyList<WsScenario> Scenarios);
public sealed record WsScenario(Element Element, int DayWeatherPercent, decimal ResistFactor, bool MagicCritII,
    decimal Probability, int Damage);
```

- `Magical`: `PhysicalPart` = 0, `MagicalPart` = `ExpectedDamage`. `Hybrid`: `PhysicalPart` = `physical.ExpectedDamage`, `MagicalPart` per §3.18; in its breakdown `EffectiveTp`, `Ftp`, `BaseValue`, `Wsc`, `DStat`, `MagicDamage` are 0 and `Scenarios[i].Damage` is before the `FirstHitRate` factor.
- `DayWeatherPercent` is the capped DW% (e.g. 40 at the cap, −25 for a penalty). `ResistFactor` is the combined Resist × RRR factor (e.g. 0.25 for a 1/2 state at rank 50).
- `Scenarios` lists every scenario with probability > 0, in the order element (Light before Dark), day proc (yes before no), weather proc (yes before no), resist state (1 → 1/8), MCrit II (yes before no). Probabilities sum to 1.
- Validation → `ArgumentNullException` for nulls; `ArgumentOutOfRangeException` for `tp` outside 1000–3000, `WeaponLevel` outside 1–119, `ResistanceRankPercent` not in the S8 list, any percent input below 0 or above 1000, `MagicCritRateII` outside 0–100, `FirstHitRate` outside 0–1, negative `FirstHitBaseTimesPdif` or `ExpectedDamage`; `ArgumentException` for `RandomElement` misuse (§3.6).
- Pure; no I/O; `From` reads only the `GearSet` items' raw keys and names.

### 6.4 `WsCaster.From` rules

1. Attributes, MAB, MagicAccuracy, MagicAccuracySkill, MagicDamage, WeaponSkillDamage from `PlayerStats` (spec 01 names in §2.2).
2. `WeaponTypeSkill` = `RangedSkill` if `ws.Ranged`, else `MainHandSkill`.
3. `TpBonus` per §3.2.1.
4. `FtpBonus`, `AffinityPercent`, `MagicCritRateII`, `HasElementalWsDamageGear`: sums of the raw keys `ftp`, `<Element> Elemental Bonus` + `Elemental Bonus`, `Magic Crit Rate II`, presence of `Elemental WS Damage%`, over counted slots.
5. `ObiElements` from the Waist item's name (§3.12.3); `TwilightCape` = Back item name "Twilight Cape".
6. `WeaponLevel` = the argument.

Tests (xUnit, `*Tests.cs`): one test per §5 example asserting every bold number and, for Examples 1–8, every scenario's probability and damage; plus the validation cases in §6.3.

## 7. Data gaps found (for follow-up data requests)

| Gap | Effect here |
|---|---|
| No item level on any weapon in `data/weapons.json` / `ranged.json` (S21 gives item levels per equipment family, not per item) | `WeaponLevel` is a caller input; `MissingData` without it. A data request "weapon item levels" would remove this. |
| Ngqoqwanb (S2: 15% Ice affinity) has no `Ice Elemental Bonus`; Marin Staff (S2: 10% Wind) has none; Ossa Grip, Chimera Hairpin, Kaikias' Cape, Weatherspoon Ring (non +1) affinities absent or items absent | Their affinity counts as 0. |
| No Magian "Affinity" staves, elemental staves, Iridal/Chatoyant Staff | Staff term 1.0, no Iridescence. |
| Weapon-skill potency ("*WS* damage +x%") is only in `weaponskills.json` notes text, not on items | Caller-supplied `WsPotencyPercent`. |
| Enemy resistance ranks and Blunt damage taken are not in spec 03 `Enemy` | Caller inputs in `WsConditions`. |

## 8. Assumptions and contradictions

### 8.1 Assumptions

- **[A1]** `WeaponLevel` is caller-supplied (no item level in data). The weapon is the Ranged item for a ranged WS, else the Main weapon; S1 says only "WeaponLevel".
- **[A2]** S1's `Level` in the `< 100` formula is the weapon's level (the two formulas meet at 152 for 99).
- **[A3]** dSTAT has no lower bound; `D0` is floored at 0. BG Wiki states neither.
- **[A4]** A null dSTAT cap (page `?`/`N/A`) means no cap, with a warning. The true caps are unknown.
- **[A5]** Magic accuracy for a WS = gear/trait/buff MAcc + main-weapon Magic Accuracy Skill + the WS hand's combat skill (1:1) + dINT term (S5 table, INT as for black magic, truncation toward zero) + 100 (S28's "assumed … similar Magic Accuracy bonus"). Not included: day/weather/obi MAcc (no value on BG Wiki), level correction (S31 "estimated", "Information Needed"), "Weapon Skill Accuracy" gear (only an HTML comment on S28 suggests it). **Needs review**: BG Wiki does not say which skill counts for a WS.
- **[A6]** Magic hit rate has a 5% floor (S7 gives only the 95% cap).
- **[A7]** Elemental MEva = floor(post-debuff `MagicEvasion` × rank multiplier).
- **[A8]** Rank 10: p fixed at 0.05 plus RRR 1/2. Rank 5: single state 1/16. (S8 marks the 10/5 multipliers `{{verification}}`.)
- **[A9]** Day proc 1/5 (S13) and weather proc 1/3 (S14), independent. See [C2].
- **[A10]** A storm replaces area weather entirely (S14 "take precedence").
- **[A11]** One target; MTDR not applied to AoE WSs.
- **[A12]** Fotia Gorget/Belt `ftp` (+25/256 each) is added to a magical WS's fTP. S24/S25 list magical WSs (Burning Blade, Garland of Bliss) among matching WSs, but S1's magical section does not mention gorgets. **Needs review.**
- **[A13]** MCrit II from the raw key `Magic Crit Rate II` (spec 01 ignores it), capped at 100, independent of resists.
- **[A14]** Hybrid magical part: needs the first hit to land; starts from `floor(E[Base × pDIF | hit])`, i.e. the floor chain is applied to the expected first-hit value, not averaged over pDIF outcomes (spec 04 does not expose a pDIF distribution); no dSTAT, WSC, fTP or Magic Damage stat on it. **Needs review** (BG Wiki gives only the one-line formula).
- **[A15]** `Elemental WS Damage%` (Crocea Mors R25C, 100) appears on no page read; ignored with a warning.
- **[A16]** Starburst/Sunburst element is Light or Dark with probability 1/2 each unless the caller fixes it (ruling given with the task; S38 says "picked at random").
- **[A17]** TP Bonus from the weapon that does not perform the WS is removed (S18); Fencer's TP Bonus stays as spec 01 computes it for every WS, including ranged WSs (no page read says otherwise). Spec 04 should use the same rule.
- **[A18]** Spec 03 [A16] (MDB floor −50) is confirmed by S2 ("max(-0.5, …)", "the target's MDB is always floored at 0.5").
- **[A19]** Data `"Thunder"` = spec 02 `Element.Lightning` (S15 lists "Lightning"; S11 uses `{{thunder}}`).
- **[A20]** No damage cap applied.
- **[A21]** Affinity only from item keys; Orpheus's Sash uses the data's 15 (its distance-dependent minimum is 1); Staff always 1.0.
- **[A22]** BLM element-potency merits (S2 "+2 MAB for the matching element per merit") are not applied: the note is about spells, and spec 01 has no such merit.
- **[A23]** WSD Boost (DRG trait/Overwhelm/Building Flourish), WS potency and augmented potency are caller-supplied percentages.
- **[A24]** Gyudon food WSD (S1) is not modelled: spec 02 foods have no WSD stat.
- **[A25]** Energy Drain, Energy Steal, Atonement, Spirits Within are `Unsupported` (no fTP; Atonement no element).
- **[A26]** Expected value is over the discrete scenarios of §4, with floors applied per scenario.

### 8.2 Contradictions between sources

- **[C1] Order of Staff and Affinity.** S1: "Base Magical WS Damage × Affinity × Staff × Resist …". S2: "D × MTDR × Staff × Affinity × Resist …". This spec follows S1 (the WS page). No effect while Staff is 1.0.
- **[C2] Day proc rate.** S13: "has approximately a 1/5 chance of being boosted by 10%". S11: obis force the day/weather bonus "to occur 100% of the time instead of at their base proc rate of ~33%". S14 agrees with ~1/3 for weather. Chosen: day 1/5, weather 1/3.
- **[C3] Magic Burst multiplier on S2** (not used here): "2-stage Skillchain: MB = 1.35" vs "MB = 1.25 + (0.1 × X)" (1.45 for X = 2) vs its Example 3 "1.3 for 2-stage SC". Irrelevant to WSs (§3.17) but should be fixed before a spell spec uses S2.
- **[C4] Hybrid fTP sign.** S40/S41 write `100TP=+0.5`, `200TP=+1.5`/`+1.375`, `300TP=+2.5`/`+2.25` with a leading "+", unexplained; S1/S29 say hybrid base damage is "calculated exactly the same as for Physical Weapon Skills". The data stores plain numbers (REPORT); spec 04 owns their use.
- **[C5] Blade: Teki dSTAT.** S41: `dstat=(pINT-mINT)/2 + 8`, `cap=32`. S1/S29 hybrid formula: `(Base × pDIF) + (Base × pDIF × Magic Damage Modifiers)`, no dSTAT. Chosen: ignore with warning.
- **[C6] dSTAT field meaning.** Data request `specs/data-requests/weaponskills.md` §3: "`(player playerAttribute - monster monsterAttribute + offset) × coefficient`". Pages (e.g. S33 "(pINT-mINT)/2 + 8") put the offset after the scaling, and the built data (offset 8, coefficient 0.5) only matches the pages under `coefficient × d + offset`. This spec uses the page meaning. **Resolved 2026-12-02:** the data request's §3 sentence now reads `coefficient × (player playerAttribute - monster monsterAttribute) + offset`; the built data needed no change.
- **[C7] WS Damage Boost trait.** `data/rebuilt/traits.json` entry `WSDamageBoost` has `"stat": "WeaponSkillDamage"` (additive WSD). S1: the DRG trait is among sources that "affect All hits and are Multiplicative with Flooring Between Steps", and its magical formula has a separate "WSD Boost JT" factor. Spec 01 §4.8 `WeaponSkillDamage = G[...] + Gift(WSD)` has no trait term, but if spec 01's generic trait handling (§5.2) adds trait values to their `stat`, the trait would be counted additively. **Spec 01 must keep WS Damage Boost out of `WeaponSkillDamage`;** this spec takes it through `WsDamageBoostPercent`.
- **[C8] "Affinity" scales.** S9: staff "Elemental Affinity: Magic Damage +X" gives "(X+1)*5%". S20: Orpheus's Sash "Affinity +1 = 1.01x". S2 lists Orpheus as "1-15% elemental affinity". The data stores percentages (`Elemental Bonus` 15), matching S2/S20; the S9 scale is only for Magian staves, which are not in the data.
- **[C9] TP Bonus by slot.** Spec 01 §4.9 counts Ranged-slot TP Bonus for every WS; S18 says a ranged weapon's TP Bonus applies only to that weapon's WSs. Resolved by §3.2.1 for this spec; spec 01's `TPBonus` output remains the unattributed sum.

## 9. Errata

Errata override the text above them. Added 2026-12-02 from the first implementation review.

- **G1 (§6.3, percent inputs).** The 0–1000 range applies to these inputs by name: `WsDamageBoostPercent`, `WeaponSkillPotencyPercent`, `AugmentedWeaponSkillPotencyPercent`, `WeaponSkillDamage`, and the affinity percentages. `BluntDamageTakenPercent` is signed, range −100…1000: Starburst/Sunburst (S38, rev 743607) use "Blunt Damage Taken %" in place of magic damage taken, which is signed and not range-checked; a negative value is an enemy that takes less blunt damage. Out-of-range values throw `ArgumentOutOfRangeException` as before. Tests: a negative `BluntDamageTakenPercent` is accepted and lowers the damage; −101 throws.
- **G2 (§2.6 and §6.3, where the hybrid physical part comes from).** Spec 04 erratum P9 adds `WeaponSkillCalculator.PhysicalPartOfHybrid(...)`. Add `public static HybridPhysicalPart From(WsResult physical)` on `HybridPhysicalPart`: it takes `ExpectedDamage`, `FirstHitRate` and `FirstHitBaseTimesPdif` from a spec 04 result with status `Ok`, and throws `ArgumentException` for any other status. `Hybrid(...)` keeps its `HybridPhysicalPart` parameter. Test: a hybrid WS computed end to end from a `WsAttacker` (spec 04 result → `From` → `Hybrid`) equals `Hybrid(...)` called with the same three numbers by hand.
- **G3 (§3.3, gear WSC).** Gear that adds a WS stat modifier applies to magical WSs too. Utu Grip (rev 706796): "Adds a 10% DEX Modifier to any WS (including Ranged)". Magical WSC = the WS's own WSC + `WscBonus`, read the same way as spec 04 [A24]. Add an init-only `WsCaster.WscBonus` (constructor unchanged), filled by `WsCaster.From` from the gear exactly as `WsAttacker.From` fills spec 04's. Test: a magical WS with a WSC gear item gives a higher WSC term than without it, with the value worked by hand.
- **G5 (§2.6, exact meaning of `FirstHitBaseTimesPdif`).** It is the value spec 04 P9 computes: the first hit's expected `base × pDIF` given it lands, with the crit term including Crit Damage as in spec 04 §4.11, and without the 1.025 randomizer, True Shot, WSD or potency. **[A27]** BG Wiki's hybrid formula (S1, S29) does not say whether Crit Damage belongs in the magical part's base; this reading needs review. It only matters when the first hit can crit (Sneak Attack, Mighty Strikes).
- **G6 (§3.1, data the spec did not cover).** A WS whose `wsc` is null returns `MissingData` with field `wsc`. A `dstat` on an enemy stat `EnemyStats` does not carry (STR, DEX) returns `Unsupported` with reason `dstat`. An unknown `wsc` key in `weaponskills.json` is a data error: loading throws `InvalidDataException` (every key in today's data is valid). Input names: G1's `WeaponSkillPotencyPercent`/`AugmentedWeaponSkillPotencyPercent` are the §6.2 inputs `WsPotencyPercent`/`AugmentedWsPotencyPercent`. No range check is added for TP Bonus, magic attack or magic damage taken (review Minor 10, parked: they come from spec 01/03 outputs, not caller percentages).
- **G4 (code structure).** The spec 01 §5.3 + E8 rule for whether the Sub slot counts appears in more than one place. Keep one shared helper that `WsAttacker.From` and `WsCaster.From` both use; behaviour unchanged.

- **G7 (§6 API; side-by-side check).** `WsDamageResult` gains `decimal ExpectedTpReturn`. A magical WS returns TP as one landed first hit ([Tactical Points](https://www.bg-wiki.com/ffxi/Tactical_Points) rev 781912: "during a Weapon Skill the first hit … will grant full TP"): spec 04's TP-return rule for one hit (base TP from the main weapon's delay × (100 + Store TP) / 100, with spec 04's rounding), times the magical hit rate. A hybrid WS returns the physical part's TP return (spec 04, which already covers its first hit) and nothing more for the magical part.
- **G8 (refines G7).** For a ranged magical WS (Archery or Marksmanship skill, e.g. Leaden Salute, Wildfire, Trueflight), the TP return uses the ranged TP delay (ranged weapon + ammo, as spec 04 does for ranged WS hits), not the main weapon's. When the caster's TP delay is 0 (no weapon for that path), the TP return is 0.
