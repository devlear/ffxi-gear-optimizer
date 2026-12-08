# Spec 08 — Damage spells: expected damage

Functional specification (no code). Given one of 76 damage spells from `data/rebuilt/spell_damage.json`, the caster's stats (spec 01 with spec 02 buffs), the equipped items and their effects (spec 07), the enemy after debuffs (spec 03) and the battle conditions, compute the **expected** damage of one cast on one target, with its parts and a status. Every rule cites a BG Wiki page by its number in §1. Where BG Wiki is silent or contradicts itself, the chosen reading is in §8 and marked **[A#]** or **[C#]** where used.

**Reuse.** Magic accuracy, magic evasion and the resistance-rank multiplier, magic hit rate, resist states and Resistance Rank Reduction (RRR), affinity, day and weather (with obis and Twilight Cape), MAB/MDB, TMDA and Magic Critical Hit II are defined in spec 05 §3.8–§3.15 and §4, with the item side in spec 07 §5. This spec uses them unchanged and states only what differs for spells.

## 1. What it does

1. Picks the spell's **family** (§3.1): `Nuke` (Stone … Thunder VI), `Ja` (the six -ja spells), `Helix` (the eight Helix II spells), `Kaustra`, `Impact`, `Ninjutsu` (eighteen Ichi/Ni/San spells) or `QuickDraw` (six elemental shots).
2. Computes base damage `D` for the family (§3.2–§3.5).
3. Computes magic accuracy and hit rate (§3.6), then enumerates the scenarios (resist state, day proc, weather proc, Magic Critical Hit II proc) and floors after every step of the family's chain (§4).
4. Returns `ExpectedDamage = Σ probability × damage` per target, the parts, warnings and a status (`Ok`, `MissingData`, `Unsupported`).

Out of scope: damage over time (helix ticks, Kaustra's DoT is not modelled either), enfeebling effects, Light Shot and Dark Shot (no damage), Magic Critical Hit I, Rapture, Goetia/Wicce set bonuses, Manifestation, the Consecutive Elemental Damage Penalty, Chasseur's Bottes' bonus to the next spell, and any spell not in the 76 (§8 [A18]).

## 2. Sources

All pages read 2026-12-06 with `api.php?action=query&prop=revisions&rvprop=ids|timestamp|content`. URL = `https://www.bg-wiki.com/ffxi/<Page>` with spaces as `_`. Raw pages are cached in `tools-scratch/spec08/`.

| # | Page | URL | rev | read |
|---|------|-----|-----|------|
| S1 | Magic Damage | https://www.bg-wiki.com/ffxi/Magic_Damage | 777379 | 2026-12-06 |
| S2 | Magic Burst (also the target of "Magic Burst Damage") | https://www.bg-wiki.com/ffxi/Magic_Burst | 769862 | 2026-12-06 |
| S3 | Mag. Burst Bonus (target of "Magic Burst Bonus") | https://www.bg-wiki.com/ffxi/Mag._Burst_Bonus | 588619 | 2026-12-06 |
| S4 | Resist | https://www.bg-wiki.com/ffxi/Resist | 773885 | 2026-12-06 |
| S5 | Magic Accuracy | https://www.bg-wiki.com/ffxi/Magic_Accuracy | 735959 | 2026-12-06 |
| S6 | Magic Hit Rate | https://www.bg-wiki.com/ffxi/Magic_Hit_Rate | 722157 | 2026-12-06 |
| S7 | Magic Critical Hit | https://www.bg-wiki.com/ffxi/Magic_Critical_Hit | 773113 | 2026-12-06 |
| S8 | Category:Elemental Magic | https://www.bg-wiki.com/ffxi/Category:Elemental_Magic | 761157 | 2026-12-06 |
| S9 | Category:Ninjutsu | https://www.bg-wiki.com/ffxi/Category:Ninjutsu | 777033 | 2026-12-06 |
| S10 | Quick Draw | https://www.bg-wiki.com/ffxi/Quick_Draw | 775674 | 2026-12-06 |
| S11 | Category:Helix | https://www.bg-wiki.com/ffxi/Category:Helix | 728349 | 2026-12-06 |
| S12 | Kaustra | https://www.bg-wiki.com/ffxi/Kaustra | 684622 | 2026-12-06 |
| S13 | Impact | https://www.bg-wiki.com/ffxi/Impact | 736763 | 2026-12-06 |
| S14 | Futae | https://www.bg-wiki.com/ffxi/Futae | 752346 | 2026-12-06 |
| S15 | Innin | https://www.bg-wiki.com/ffxi/Innin | 752345 | 2026-12-06 |
| S16 | Ebullience | https://www.bg-wiki.com/ffxi/Ebullience | 744700 | 2026-12-06 |
| S17 | Klimaform | https://www.bg-wiki.com/ffxi/Klimaform | 708211 | 2026-12-06 |
| S18 | Category:Storm | https://www.bg-wiki.com/ffxi/Category:Storm | 565614 | 2026-12-06 |
| S19 | Category:Cumulative Magic | https://www.bg-wiki.com/ffxi/Category:Cumulative_Magic | 693921 | 2026-12-06 |
| S20 | Dark Arts | https://www.bg-wiki.com/ffxi/Dark_Arts | 731273 | 2026-12-06 |
| S21 | Magic Damage (Statistic) | https://www.bg-wiki.com/ffxi/Magic_Damage_(Statistic) | 690021 | 2026-12-06 |
| S22 | Magic Attack Bonus | https://www.bg-wiki.com/ffxi/Magic_Attack_Bonus | 713388 | 2026-12-06 |
| S23 | Fire VI | https://www.bg-wiki.com/ffxi/Fire_VI | 472120 | 2026-12-06 |
| S24 | Stone V | https://www.bg-wiki.com/ffxi/Stone_V | 691585 | 2026-12-06 |
| S25 | Stone VI | https://www.bg-wiki.com/ffxi/Stone_VI | 472117 | 2026-12-06 |
| S26 | Thunder VI | https://www.bg-wiki.com/ffxi/Thunder_VI | 472122 | 2026-12-06 |
| S27 | Thundaja | https://www.bg-wiki.com/ffxi/Thundaja | 649804 | 2026-12-06 |
| S28 | Luminohelix II | https://www.bg-wiki.com/ffxi/Luminohelix_II | 471934 | 2026-12-06 |
| S29 | Noctohelix II | https://www.bg-wiki.com/ffxi/Noctohelix_II | 471933 | 2026-12-06 |
| S30 | Pyrohelix II | https://www.bg-wiki.com/ffxi/Pyrohelix_II | 471930 | 2026-12-06 |
| S31 | Geohelix II | https://www.bg-wiki.com/ffxi/Geohelix_II | 471926 | 2026-12-06 |
| S32 | Raiton: San | https://www.bg-wiki.com/ffxi/Raiton:_San | 776834 | 2026-12-06 |
| S33 | Hyoton: Ni | https://www.bg-wiki.com/ffxi/Hyoton:_Ni | 776844 | 2026-12-06 |
| S34 | Doton: Ichi | https://www.bg-wiki.com/ffxi/Doton:_Ichi | 776835 | 2026-12-06 |

Pages that do not exist on BG Wiki (checked 2026-12-06): "Earth Shot", "Fire Shot" (the shots are documented on S10).

Engine inputs this spec consumes: spec 01 `PlayerStats` (`Int`, `Agi`, `MagicAttackBonus`, `MagicAccuracy`, `MagicAccuracySkill`, `MagicDamage`, `MagicBurstDamage`, `ElementalMagicSkill`, `DarkMagicSkill`, `NinjutsuSkill`), `GearSet` raw keys and `CharacterBuild` (main job); spec 02 `Element`; spec 03 `EnemyStats` (`Int`, `Agi`, `MagicEvasion`, `MagicDefense`, `MagicDamageTakenPercent`); spec 07 `ItemEffectTotals`; `data/rebuilt/spell_damage.json` (data request `specs/data-requests/spell-damage.md`).

## 3. Rules

Notation: integer percents unless stated. `fl` = floor. `clamp(x, a, b) = min(max(x, a), b)`. `dINT = caster.Int − enemy.Int`, `dAGI = caster.Agi − enemy.Agi`.

### 3.1 The spell record and status

Each entry of `spell_damage.json` gives `name`, `element`, `skill`, `family`, `tier`, `aoe`, `magicAccuracyBonus` and the family's coefficients (data request §2). Status:

- `Unsupported` with a reason: spell name not in the catalog (`UnknownSpell`); Quick Draw without an item of `Type` `"Gun"` in Ranged (`QuickDrawNeedsGun`) or without an item of `Type` `"Bullet"` in Ammo (`QuickDrawNeedsBullet`) (S10 "Requires a gun, a bullet, and an elemental card").
- `MissingData` with the field name: any coefficient the computation needs is `null` in the data (for example a band's `m`, a ninjutsu `v`, or Kaustra's `levelFactor`).
- `Ok` otherwise. Only `Ok` carries a non-zero `ExpectedDamage`.

### 3.2 Base damage `D` — Nuke, Ja, Helix, Impact (S1)

S1: "D = mDMG + V + (dINT × M)", where V and M come from the spell's dINT band. The bands begin at dINT 0, 50, 100, 200, 300, 400, 500, 600 (S1's tables, columns "ΔINT: 0-49", "50-100", …). The data stores per band `{from, v, m}`, where `v` is the value at `from`.

```
band  = the last band with from ≤ dINT
D     = fl(mDMG + extra + band.v + (dINT − band.from) × band.m)        dINT ≥ 0
D     = max(0, fl(mDMG + extra + bands[0].v + dINT × bands[0].m))     dINT < 0  [A1], warning NegativeDInt
```

- `mDMG` = `PlayerStats.MagicDamage` (S21: Magic Damage "adds directly to the base damage" of spells).
- `extra` = `Conditions.ExtraMagicDamage` + (Ebullience active ? `Conditions.EbullienceMagicDamage` : 0) + (Helix ? `Conditions.HelixBaseDamageBonus` : 0) [A12].
- Past the last band, the last band's `m` is 0 in S1's tables (for example Fire VI "3112" from dINT 600), so D stops growing [A2].
- Impact has one band: S13 `base=939`, `multiplier=2.335`; no dINT cap [A2].
- S1 on negative dINT: "reduced M values apply. With a negative dINT, calculated value for D will be lower than V, potentially even 0." The reduced values are not given [A1].

Example values (S1): Stone VI bands 950/7, 1300/6, 1600/5, 2100/4, 2500/3, 2800/2, 3000/1, 3100/0; Fire VI 1130/5.5, 1405/5.7, 1690/4.7, 2160/3.7, 2530/2.85, 2815/1.97, 3012/1, 3112/0; Thundaja 1000/4, 1200/3.75, 1387/3.75, 1762/2.9, 2052/2, 2252/1, 2352/0; Helix II 75/2, 175/1, 225/0.

### 3.3 Base damage `D` — Kaustra (S12)

S12: "floor(floor(0.067*Lv)*(37+floor(0.67*dINT)))"; "0.067*Lv is floored to one decimal digit"; "dINT is caster's INT vs. target INT and caps at 300"; with Ebullience the +40 job-point magic damage "is applied with the '37+floor(0.67*dINT)' term".

```
L  = fl(0.067 × 99 × 10) / 10 = 6.6
D  = max(0, fl(L × (37 + extraK + fl(0.67 × min(dINT, 300)))))
extraK = (Ebullience ? EbullienceMagicDamage : 0) + ExtraMagicDamage
```

- `PlayerStats.MagicDamage` is **not** added [A3]. dINT > 300 gives warning `KaustraDIntCapped`.
- Kaustra is Dark Magic (skill `DarkMagicSkill`) and Black Magic (Ebullience applies).

### 3.4 Base damage `D` — Ninjutsu (S9)

S9: "D = V + mDMG + (dINT × M)", one band for all dINT:

| Tier | V | M | Skill range for the potency bonus |
|---|---|---|---|
| Ichi | 28 | 0.5 | 50–250 |
| Ni | 69 | 1 | 125–325 |
| San | 134 | 1.5 | 275–475 |

```
D = max(0, fl(V + mDMG + extra + dINT × M))            extra = ExtraMagicDamage + (Futae ? FutaeMagicDamage : 0)
```

- S14: Futae job points "Increase the magic damage by 5" (per level) → caller input `FutaeMagicDamage`.
- Negative dINT uses the same M (S9 gives one M); D ≥ 0 [A1].
- Hyoton: Ni's page says `base=68`; the category says 69 [C2]. The data holds the category values.

**Ninjutsu Skill Potency Bonus** (S9, "NIN main Only"): `SkillPotency = (100 + (clamp(skill, min, max) − min) × 0.5) / 100`, so 1.0 at the minimum and 2.0 at the maximum. When the main job is not NIN, `SkillPotency = 1` [A13]. In integer form: `(200 + clamp(skill, min, max) − min) / 200`.

### 3.5 Base damage `D` — Quick Draw (S10)

S10: "damage = int{ [ (Gun_DMG + Bullet_DMG)*2 + QuickDraw_Damage_Stat] * (1 + DeathPenaltyBonus) + Magic_Damage_Stat } * Magic_Damage_Multipliers".

```
D = fl(((GunDMG + BulletDMG) × 2 + QD) × (100 + QDpct) / 100 + mDMG)
QD    = G[Quick Draw Damage] + Conditions.QuickDrawJobPointDamage (0–40)
QDpct = G[Quick Draw Damage%]            (Death Penalty: 60)
```

- `GunDMG` = Ranged item `DMG`, `BulletDMG` = Ammo item `DMG`. S10: QD damage from "Quick Draw Effect Job Points category (up to +40)" and gear "such as Laksa. Tricorne +3 (+20) and Laksa. Bottes +3 (+20)".
- `mDMG` = `PlayerStats.MagicDamage` (Death Penalty's 217 is in it).

### 3.6 Magic accuracy (difference from spec 05 §3.10.1)

Spec 05's formula, with these changes (S5):

| Family | Skill term | dSTAT term (spec 05 table) | Extra terms |
|---|---|---|---|
| Nuke, Ja, Helix, Impact | `ElementalMagicSkill` | `dStatMAcc(dINT)` (S5 "INT in the case of Black Magic") | spell `magicAccuracyBonus` (Stone V: S24 "+25 Magic Accuracy bonus") |
| Kaustra | `DarkMagicSkill` | `dStatMAcc(dINT)` | |
| Ninjutsu | `NinjutsuSkill` | none (S5 "Ninjutsu accuracy is not affected by any dSTAT") | |
| QuickDraw | none (S10 "Marksmanship Skill does not affect Quick Draw accuracy") | `dStatMAcc(dAGI)` (S5 "AGI in the case of Quick Draw") | `G[Quick Draw Magic Accuracy]` |

```
MAcc = MagicAccuracy + MagicAccuracySkill + skillTerm + dSTAT + extraTerms
     + (Klimaform applies ? 15 : 0)                               S17 "Klimaform gives Magic Accuracy +15"  [A8]
     + (MagicBurst ? G[Magic Burst Accuracy] : 0)                 [A5]
     + Conditions.ExtraMagicAccuracy
```

- No `+100` (that is spec 05's WS bonus). No Magic Burst +100 [A5], [C5].
- MEva, hit rate (5–95%), resist states, RRR and rank 5/10 rules: spec 05 §3.10.2–§3.11 unchanged, using the spell element's rank (`Conditions.ResistanceRankPercent`, which during a burst is the rank after the skillchain lowered it, S4 [A4]).

### 3.7 Magic burst (S2, S3, S4)

When `Conditions.MagicBurstSteps` is set (an integer ≥ 2, the number of weapon skills in the skillchain):

```
MB%  = 135 + 10 × (steps − 2) + RankBonus(rank)
MBB% = 100 + PlayerStats.MagicBurstDamage
```

| rank % | 150 | 130 | 115 | 100 | 85 | 70 | 60 | 50 | other |
|---|---|---|---|---|---|---|---|---|---|
| RankBonus | 150 | 115 | 85 | 60 | 50 | 40 | 15 | 5 | 0 |

- S4: the rank bonus "is additive with the normal damage bonus that magic bursts give: +35% with +10% for each additional skillchain step"; S2 repeats the table. S1 disagrees [C1].
- `PlayerStats.MagicBurstDamage` already holds `min(gear MBD I, 40) + MBD II + trait + gifts + JP` (spec 01 §4.11; S2 "caps at +40%", the trait, JP, gifts and MBD II "are separate from and exceed/are not subject to" the cap). Spec 07 erratum I4 adds Aeonic `MagicBurstBonus` to the uncapped part. Nothing is capped again here.
- Quick Draw never bursts (S2: "any monster-targeted spell as well as elemental Blood Pacts and Wyvern breaths") [A16]. A burst on Quick Draw throws `ArgumentException`.

### 3.8 Day and weather (difference from spec 05 §3.12)

- **Helix** forces the day and weather procs of every element (S11 "Helices will receive the day/weather damage bonus or penalty 100% of the time even without an Elemental Obi"; S1 "Elemental Obis and Helix spells force weather, day, and Iridescence procs") [A11].
- **Storm** acts as single weather of its element and replaces area weather (S18 "Storm spells override environmental weather effects"; its worked cases give +10% for a storm). Storm II is single weather too [C4].
- Everything else as spec 05 §3.12 (proc 1/5 day, 1/3 weather, obis per element, Twilight Cape, cap 140).

### 3.9 MTDR (S1)

Only for `aoe` spells (the -ja spells): `T = Conditions.Targets`.

| T | MTDR |
|---|---|
| 1 | 1 |
| 2–9 | 0.9 − 0.05 T |
| ≥ 10 | 0.4 |

S1: "For Area of Effect spells with one target, MTDR = 1.0"; "MTDR = 0.9 - 0.05T"; "10 or more targets. MTDR = 0.4". For a single-target spell MTDR = 1 whatever `Targets` is [A17]. `ExpectedDamage` is per target [A20].

### 3.10 Family terms

| Term | Applies to | Value | Source |
|---|---|---|---|
| Ebullience | Nuke, Ja, Helix, Kaustra, Impact, when `Conditions.Ebullience` | `(120 + G[Ebullience Bonus]) / 100` (Arbatel Bonnet +3: 21 → 1.41) | S16 "Gives a 20% damage bonus to your next Black Magic"; S1 "Ebullience: 1.2 (up to 1.41 with SCH Empyrean head)" [A9] |
| Klimaform | Nuke, Ja, Helix, Kaustra, Impact, when `Conditions.Klimaform` and the effective weather element (storm, else area weather) equals the spell element | `(100 + G[Klimaform Damage%]) / 100` and MAcc +15 (§3.6) | S17 "Increases magic damage of spells cast with matching weather by 25% … in a separate term" (Arbatel Loafers +3) [A8] |
| Cumulative Magic | all families, element equal to `Conditions.CumulativeElement` | `(100 + CumulativeMagicPercent) / 100`, percent 0–25 in steps of 5 | S19 "+5%, +10%, etc."; "caps at 25%"; "Other fire damage … will also receive this damage boost" [A19] |
| Helix merits | Helix | `(100 + 2 × HelixMerits) / 100`, merits 0–5 | S11 "each merit increases helix damage by 2% for a total of 10%" |
| Skill Potency | Ninjutsu, NIN main | §3.4 | S9 |
| Futae | Ninjutsu, when `Conditions.Futae` | `(150 + G[Futae Bonus]) / 100` (Hattori Tekko +3: 28 → 1.78) | S9 "Futae … 1.5x damage"; S14 "Futae +28" [A14] |
| Innin | Ninjutsu | `(100 + InninPercent) / 100`, percent 0 or 10–30 | S15 "approximately +30% Ninjutsu damage … decay to ±10"; "separate from all other multipliers" [A15] |
| Ninjutsu Damage% | Ninjutsu | `(100 + G[Ninjutsu Damage%]) / 100` | S9 "a separate multiplier than Magic Attack Bonus" [A23] |
| Ninjutsu Magic Attack | Ninjutsu | added to MAB: `MAB' = MAB + G[Ninjutsu Magic Attack]` | S9 "similar to (and stacking with) Magic Attack Bonus" [A22] |
| Extra potency | all | `(100 + ExtraPotencyPercent) / 100` | S1 "Other potency multipliers are applied individually" |

`G[key]` = sum of the raw key over spec 01's counted slots (as spec 05 §6.4 step 4).

### 3.11 Not applied

Staff is 1.0 (spec 05 §3.9). Magic Critical Hit II does not apply to Quick Draw [A16]. TMDA does not apply to Quick Draw (S10 "Most forms of Damage Taken -% are ignored by Quick Draw") [A16].

## 4. Order of operations, rounding, expected value

Every multiplication is floored before the next (S1 "After each multiplication step, the product is floored"; S10 "flooring after each step"). Integer forms make this exact.

**Spells** (Nuke, Ja, Helix, Kaustra, Impact, Ninjutsu). S1: "D × MTDR × Staff × Affinity × Resist × RRR × MB × MBB × Day&Weather × MAB/MDB × TMDA × Potency"; S9 for ninjutsu: "D × Staff × Affinity × SDT × Resist × MB × MBB × D&W × MAB/MDB × MDT × Misc".

| Step | Operation (x integer) |
|---|---|
| 1 | `x = D` |
| 2 | MTDR: `x = fl(x × MTDR)` (aoe only) |
| 3 | Staff: ×1 |
| 4 | Affinity: `x = fl(x × (100 + Aff) / 100)`; `Aff` = spec 05 §3.8 sum + spec 07 `AffinityPercent` + `Conditions.ExtraAffinityPercent` |
| 5 | Resist: `x = fl(x × r)` |
| 6 | RRR: `x = fl(x × rrr)` |
| 7 | MB: `x = fl(x × MB% / 100)` (burst only) |
| 8 | MBB: `x = fl(x × MBB% / 100)` (burst only) |
| 9 | Day & weather: `x = fl(x × min(140, 100 + DW%) / 100)` |
| 10 | MAB/MDB: `x = fl(x × (100 + MAB') / (100 + MDB))`; `MAB' = MagicAttackBonus + ExtraMagicAttackBonus` (+ Ninjutsu Magic Attack for ninjutsu) |
| 11 | TMDA: `x = fl(x × (100 + MDT%) / 100)` |
| 12 | MCrit II: `x = fl(x × 5 / 4)` when it procs [A6] |
| 13+ | Potencies, each floored, in this order [A7]: spells — Ebullience, Klimaform, Cumulative, Helix merits, Extra; ninjutsu — Skill Potency, Futae, Innin, Ninjutsu Damage%, Cumulative, Extra |

**Quick Draw** (S10 order "resist, Staff Bonus, Day & Weather, MAB/MDB, Affinity"): 1 `x = D`; 2 Resist; 3 RRR [A16]; 4 Staff ×1; 5 Day & weather; 6 MAB/MDB; 7 Affinity; 8 Cumulative; 9 Extra potency.

**Expected value.** A scenario is one combination of day proc, weather proc, MCrit II proc and resist state, with independent probabilities (spec 05 §4). `ExpectedDamage = Σ p × damage`, returned as `decimal`, not rounded; per-scenario damages are exact integers. Tests compare `ExpectedDamage` with tolerance 1e-6.

## 5. Inputs and outputs

### 5.1 `SpellCaster`

Built by `SpellCaster.From(PlayerStats, GearSet, CharacterBuild, ItemEffectTotals?)`:

| Field | From |
|---|---|
| `Int`, `Agi`, `MagicAttackBonus`, `MagicAccuracy`, `MagicAccuracySkill`, `MagicDamage`, `MagicBurstDamage`, `ElementalMagicSkill`, `DarkMagicSkill`, `NinjutsuSkill` | `PlayerStats` (spec 01) |
| `AffinityPercent[e]`, `ObiElements`, `TwilightCape`, `MagicCritRateII` | as spec 05 §6.4 step 4–5 (spec 07 totals replace Orpheus's raw key, spec 07 §5) |
| `MagicBurstAccuracy`, `EbullienceBonus`, `KlimaformDamagePercent`, `FutaeBonus`, `NinjutsuMagicAttack`, `NinjutsuDamagePercent`, `QuickDrawDamage`, `QuickDrawDamagePercent`, `QuickDrawMagicAccuracy` | `G[Magic Burst Accuracy]`, `G[Ebullience Bonus]`, `G[Klimaform Damage%]`, `G[Futae Bonus]`, `G[Ninjutsu Magic Attack]`, `G[Ninjutsu Damage%]`, `G[Quick Draw Damage]`, `G[Quick Draw Damage%]`, `G[Quick Draw Magic Accuracy]` |
| `GunDamage`, `BulletDamage` | Ranged `DMG` if `Type` "Gun", Ammo `DMG` if `Type` "Bullet", else null |
| `NinMain` | `build.MainJob == Job.Nin` |

### 5.2 `SpellConditions`

`Day`, `Weather` (`WeatherCondition`), `Storm`, `ResistanceRankPercent` (default 100, spec 05 list), `MagicBurstSteps` (`int?`, ≥ 2), `Targets` (≥ 1, default 1), `Ebullience`, `EbullienceMagicDamage` (0–40), `Klimaform`, `Futae`, `FutaeMagicDamage` (≥ 0), `InninPercent` (0 or 10–30), `CumulativeElement` (`Element?`), `CumulativeMagicPercent` (0–25, multiple of 5), `HelixMerits` (0–5), `HelixBaseDamageBonus` (≥ 0), `QuickDrawJobPointDamage` (0–40), `ExtraMagicAttackBonus`, `ExtraMagicAccuracy`, `ExtraMagicDamage`, `ExtraAffinityPercent`, `ExtraPotencyPercent` (0–1000). Out-of-range values throw `ArgumentOutOfRangeException`.

### 5.3 Output

`SpellResult(Status, Reason, ExpectedDamage, Warnings, Breakdown)`; `Breakdown` = `D`, `MagicAccuracy`, `MagicEvasion`, `HitRate` (decimal), `MagicBurstPercent?`, `MagicBurstBonusPercent?`, `Mtdr`, and the `Scenarios` (DW%, combined resist factor, MCrit II, probability, damage) in spec 05 §6.3 order. Warnings: `NegativeDInt`, `KaustraDIntCapped`.

## 6. Worked examples

Every number below was recomputed with exact fractions by `tools-scratch/spec08/ex08.py` (47 asserted values, all equal; the per-scenario tables are printed by the same script). Caster values are given as `SpellCaster` fields; enemies give only the fields used. Unless stated: rank 100, no day/weather relation, MCrit II 0, affinity 0, MDB 0, MDT 0, one target, no burst. Resist-state columns are factors 1, 1/2, 1/4, 1/8 with probabilities p, p(1−p), p(1−p)², (1−p)³.

### Example 1 — Fire VI

BLM. INT 420, MagicDamage 340, MagicAccuracy 320, MagicAccuracySkill 255, ElementalMagicSkill 470, MAB 260, Affinity 15 (Orpheus's Sash at melee range). Enemy INT 270, MagicEvasion 1050, MDB 25.

- dINT 150 → band 100: D = fl(340 + 1690 + 50 × 4.7) = **2265**.
- MAcc = 320 + 255 + 470 + 30 = **1075**; MEva 1050; hit 50 + 25 = **75%**.
- Chain (unresisted): 2265 → Affinity 2604 → MAB/MDB fl(2604 × 360/125) = 7499.

| state | 1 | 1/2 | 1/4 | 1/8 |
|---|---|---|---|---|
| damage | 7499 | 3749 | 1874 | 936 |
| probability | 3/4 | 3/16 | 3/64 | 1/64 |

**ExpectedDamage = 205749/32 = 6429.65625.**

### Example 2 — Stone V magic burst, Hachirin-no-Obi on Earthsday

INT 400, MagicDamage 300, MagicAccuracy 400, MagicAccuracySkill 255, ElementalMagicSkill 470, MagicBurstAccuracy 15, MAB 250, Affinity 20, MagicBurstDamage 63, ObiElements all eight. Enemy INT 170, MagicEvasion 1200, Earth rank 115 after a 2-step skillchain lowered it. Day Earthsday, burst steps 2.

- dINT 230 → band 200: D = 300 + 1600 + 30 × 3 = **1990**.
- MAcc = 400 + 255 + 470 + 30 + 25 (Stone V) + 15 (burst gear) = **1195**; MEva fl(1200 × 0.98) = **1176**; hit **69%**.
- MB% = 135 + 0 + 85 = **220**; MBB% = **163**; DW +10 forced.
- Chain (unresisted): 1990 → Aff 2388 → MB 5253 → MBB 8562 → D&W 9418 → MAB 32963.

| state | 1 | 1/2 | 1/4 | 1/8 |
|---|---|---|---|---|
| damage | 32963 | 16478 | 8239 | 4105 |
| probability | 0.69 | 0.2139 | 0.066309 | 0.029791 |

**ExpectedDamage = 13468863053/500000 = 26937.726106.**

### Example 3 — Thundaja on three targets (S1 Example Calculation 2)

INT 180, MagicDamage 0, MagicAccuracy 300, MagicAccuracySkill 0, ElementalMagicSkill 424, MAB 110, Affinity 35, Rairin Obi. Enemy INT 100, MagicEvasion 720, MDB 25. Single Lightning weather. Targets 3.

- dINT 80 → band 50: D = 1200 + 30 × 3.75 = **1312** (S1: "1312 (floored)").
- MAcc 300 + 0 + 424 + 30 = **754**; hit 50 + 34 = **84%**.
- Chain (unresisted): MTDR 0.75 → 984 → Aff 1328 → D&W 1460 → MAB/MDB **2452**, equal to S1 ("1460 * 1.68 = 2452 per target").

| state | 1 | 1/2 | 1/4 | 1/8 |
|---|---|---|---|---|
| damage | 2452 | 1226 | 613 | 305 |
| probability | 21/25 | 84/625 | 336/15625 | 64/15625 |

**ExpectedDamage (per target) = 34982588/15625 = 2238.885632.**

### Example 4 — Luminohelix II: Aurorastorm on Lightsday, Ebullience, Klimaform, merits, MCrit II

SCH. INT 380, MagicDamage 341, MagicAccuracy 420, MagicAccuracySkill 255, ElementalMagicSkill 449, MAB 220, Affinity 26, EbullienceBonus 21, KlimaformDamagePercent 25, MagicCritRateII 10. Enemy INT 260, MagicEvasion 1150. Lightsday, Storm Light, Ebullience, Klimaform, HelixMerits 5, EbullienceMagicDamage 0, HelixBaseDamageBonus 0.

- dINT 120 → band 100 (`m` 0): D = 341 + 225 = **566**.
- MAcc 420 + 255 + 449 + 30 + 15 (Klimaform) = **1169**; hit **69%**.
- Helix forces both procs: DW = 10 + 10 = **+20** with probability 1.
- Chain (unresisted, crit): 566 → Aff 713 → D&W 855 → MAB 2736 → MCrit 3420 → Ebullience 4822 → Klimaform 6027 → merits **6629**.

| state | 1 | 1/2 | 1/4 | 1/8 |
|---|---|---|---|---|
| MCrit II (p × 0.1) | 6629 | 3307 | 1647 | 819 |
| no crit (p × 0.9) | 5303 | 2647 | 1320 | 655 |

**ExpectedDamage = 44405725617/10000000 = 4440.5725617.**

### Example 5 — Kaustra with Ebullience

SCH. INT 400, MagicAccuracy 380, MagicAccuracySkill 255, DarkMagicSkill 450, MAB 250, Dark affinity 48 (Pixie Hairpin +1 28, Archon Ring 5, Orpheus's Sash 15), EbullienceBonus 21. Enemy INT 50, MagicEvasion 1000, MDB 10, MDT −10. Ebullience, EbullienceMagicDamage 40.

- dINT 350 → 300 (warning `KaustraDIntCapped`); fl(0.67 × 300) = 201; D = fl(6.6 × (37 + 40 + 201)) = fl(1834.8) = **1834**.
- MAcc 380 + 255 + 450 + 30 = **1115**; hit 50 + 115 → **95%**.
- Chain (unresisted): 1834 → Aff 2714 → MAB/MDB 8635 → TMDA 7771 → Ebullience **10957**.

| state | 1 | 1/2 | 1/4 | 1/8 |
|---|---|---|---|---|
| damage | 10957 | 5477 | 2736 | 1367 |
| probability | 19/20 | 19/400 | 19/8000 | 1/8000 |

**ExpectedDamage = 85407811/8000 = 10675.976375.**

### Example 6 — Impact in double Dark weather, no obi

INT 380, MagicDamage 248, MagicAccuracy 400, MagicAccuracySkill 255, ElementalMagicSkill 470, MAB 240, Dark affinity 33. Enemy INT 280, MagicEvasion 1180, MDB 30. Weather Dark double.

- dINT 100: D = fl(248 + 939 + 100 × 2.335) = fl(1420.5) = **1420**.
- MAcc 400 + 255 + 470 + 30 = **1155**; dMAcc −25 → 50 + fl(−12.5) = **37%**.
- DW +25 with probability 1/3, else 0.

| state | 1 | 1/2 | 1/4 | 1/8 |
|---|---|---|---|---|
| DW +25 (× 1/3) | 6172 | 3086 | 1543 | 771 |
| DW 0 (× 2/3) | 4937 | 2468 | 1234 | 617 |

**ExpectedDamage = 4448659909/1500000 = 2965.773272666…**

### Example 7 — Raiton: San with Futae

NIN main. INT 230, MagicDamage 217, MagicAccuracy 280, MagicAccuracySkill 248, NinjutsuSkill 519, MAB 100, NinjutsuMagicAttack 43, FutaeBonus 28, NinjutsuDamagePercent 25. Enemy INT 170, MagicEvasion 1040. Futae, FutaeMagicDamage 0.

- D = fl(134 + 217 + 60 × 1.5) = **441**.
- Skill 519 → clamp 475 → potency 400/200 = **2.0**. Futae (150 + 28)/100 = **1.78**.
- MAcc 280 + 248 + 519 = **1047** (no dSTAT); hit 50 + 7 = **57%**.
- Chain (unresisted): 441 → MAB fl(441 × 243/100) = 1071 → skill 2142 → Futae 3812 → Ninjutsu Damage% **4765**.

| state | 1 | 1/2 | 1/4 | 1/8 |
|---|---|---|---|---|
| damage | 4765 | 2376 | 1187 | 591 |
| probability | 0.57 | 0.2451 | 0.105393 | 0.079507 |

**ExpectedDamage = 54226527/15625 = 3470.497728.**

### Example 8 — Hyoton: Ni with Innin, negative dINT

NIN main. INT 150, MagicDamage 100, MagicAccuracy 400, MagicAccuracySkill 0, NinjutsuSkill 300, MAB 80, NinjutsuMagicAttack 18. Enemy INT 170, MagicEvasion 700, MDB 10, MDT +10. InninPercent 30.

- dINT −20: D = 69 + 100 − 20 = **149** (no warning: ninjutsu has one M, [A1]).
- Skill 300 → potency (200 + 175)/200 = **1.875**.
- MAcc 400 + 0 + 300 = **700**; hit **50%**.
- Chain (unresisted): 149 → MAB fl(149 × 198/110) = 268 → TMDA 294 → skill 551 → Innin **716**.

| state | 1 | 1/2 | 1/4 | 1/8 |
|---|---|---|---|---|
| damage | 716 | 354 | 175 | 84 |
| probability | 1/2 | 1/4 | 1/8 | 1/8 |

**ExpectedDamage = 3831/8 = 478.875.**

### Example 9 — Fire Shot on Firesday

COR. Ranged Death Penalty R15 (`Type` Gun, DMG 107, Magic Damage 217, Quick Draw Damage% 60, Quick Draw Magic Accuracy 60), Ammo Living Bullet (`Type` Bullet, DMG 245). Laksamana's Tricorne +3 and Bottes +3 (Quick Draw Damage 20 and Quick Draw Magic Accuracy 20 each). AGI 350, MagicDamage 217, MagicAccuracy 400, MagicAccuracySkill 0, MAB 150, Fire affinity 15. QuickDrawJobPointDamage 40. Enemy AGI 300, MagicEvasion 500, MDB 20. Day Firesday, no obi.

- D = fl(((107 + 245) × 2 + 40 + 40) × 1.6 + 217) = fl(1254.4 + 217) = **1471**.
- MAcc 400 + 0 + 100 (QD MAcc) + dStatMAcc(50) 25 = **525**; hit **75%**.
- Chain (unresisted, day proc): 1471 → D&W 1618 → MAB/MDB fl(1618 × 250/120) = 3370 → Affinity **3875**.

| state | 1 | 1/2 | 1/4 | 1/8 |
|---|---|---|---|---|
| day proc +10 (× 1/5) | 3875 | 1935 | 964 | 480 |
| no proc (× 4/5) | 3523 | 1760 | 878 | 438 |

**ExpectedDamage = 61611/20 = 3080.55.**

### Example 10 — resist floor (Fire VI of Example 1 at rank 50)

Example 1's caster; enemy MagicEvasion 1800, Fire rank 50.

- MEva fl(1800 × 1.126) = **2026**; dMAcc −951 → hit floored to **5%**.
- RRR 1/2 on every state, so the combined factors are 1/2, 1/4, 1/8, 1/16.

| combined factor | 1/2 | 1/4 | 1/8 | 1/16 |
|---|---|---|---|---|
| damage | 3749 | 1874 | 936 | 466 |
| probability | 1/20 | 19/400 | 361/8000 | 6859/8000 |

**ExpectedDamage = 574591/800 = 718.23875.**

### Example 11 — base damage edges (unit tests of §3.2–§3.4, §3.7, §3.9)

| Spell | dINT | mDMG | D | warning |
|---|---|---|---|---|
| Stone VI | −30 | 0 | 950 − 210 = **740** | NegativeDInt |
| Stone VI | −200 | 0 | **0** (floored at 0) | NegativeDInt |
| Stone VI | −30 | 300 | **1040** | NegativeDInt |
| Stone VI | 650 | 0 | **3100** (past the last band) | |
| Fire VI | 700 | 0 | **3112** | |
| Fire VI | 49 | 0 | fl(1399.5) = **1399** | |
| Fire VI | 50 | 0 | **1405** | |
| Stone | 300 | 0 | **160** | |
| Impact | −40 | 0 | fl(845.6) = **845** | NegativeDInt |
| Kaustra | −20 | 0 | fl(6.6 × (37 − 14)) = **151** | |
| Kaustra | 0 | 0 | fl(244.2) = **244** | |

MB% for (steps, rank): (2, 100) **195**; (3, 100) **205**; (2, 50) **140**; (4, 40) **155**; (2, 150) **285**. MTDR for T = 1, 2, 3, 9, 10, 15: **1, 0.8, 0.75, 0.45, 0.4, 0.4**. Ichi skill potency at skill 40, 150, 300: **1.0, 1.5, 2.0**.

### Example 12 — Magic Burst Damage at and above the gear cap

The same build with gear MBD I of **40** and of **52** gives the same `MagicBurstDamage` and the same damage, because spec 01 caps term I at 40.

- **12a. Stone II, 3-step burst, Ebullience.** MBD I gear 40 or 52 → min 40, + MBD II 5 + trait 13 = MagicBurstDamage **58**. INT 300, MagicDamage 200, MagicAccuracy 400, MagicAccuracySkill 255, ElementalMagicSkill 449, MAB 200, EbullienceBonus 21; enemy INT 200, MagicEvasion 1000; rank 100. D = 200 + 350 = **550**; MB% **205**; hit **95%**. Unresisted chain: 550 → MB 1127 → MBB 1780 → MAB 5340 → Ebullience **7529**. States: 7529 / 3760 / 1869 / 926. **ExpectedDamage = 58685637/8000 = 7335.704625** for both gear totals.
- **12b. Doton: Ichi, 2-step burst, Futae.** NIN main; MBD I gear 40 or 52 → 40, + 14 uncapped = MagicBurstDamage **54**. INT 240, MagicDamage 217, MagicAccuracy 300, MagicAccuracySkill 248, NinjutsuSkill 500, MAB 100, NinjutsuMagicAttack 43, FutaeBonus 28, NinjutsuDamagePercent 25; enemy INT 200, MagicEvasion 1000. D = 28 + 217 + 20 = **265**; MB% **195**; potency 2.0 (skill clamped to 250). Unresisted chain: 265 → MB 516 → MBB 794 → MAB 1929 → skill 3858 → Futae 6867 → Ninjutsu Damage% **8583**. States: 8583 / 4267 / 2126 / 1058. **ExpectedDamage = 4180857/500 = 8361.714** for both.

### Example 13 — status

- A spell entry whose band `m` is `null` (test data) → `MissingData`, reason `dInt[2].m`, `ExpectedDamage` 0.
- Fire Shot with an empty Ammo slot → `Unsupported`, `QuickDrawNeedsBullet`. With a bow (`Type` not "Gun") in Ranged → `QuickDrawNeedsGun`.
- `"Firaga V"` → `Unsupported`, `UnknownSpell`.

## 7. Public API

Namespace `FFXIGearOptimizer.Engine.Spells` (suggested). Names in this block are required.

```text
public enum SpellFamily { Nuke, Ja, Helix, Kaustra, Impact, Ninjutsu, QuickDraw }
public enum SpellSkill { Elemental, Dark, Ninjutsu, None }
public sealed record DIntBand(int From, decimal? V, decimal? M);
public sealed record NinjutsuCoefficients(int? V, decimal? M, int? SkillMin, int? SkillMax);
public sealed record Spell(string Name, Element Element, SpellSkill Skill, SpellFamily Family, int Tier, bool Aoe,
    int MagicAccuracyBonus, IReadOnlyList<DIntBand>? DIntBands, NinjutsuCoefficients? Ninjutsu,
    KaustraCoefficients? Kaustra, int? QuickDrawGearMultiplier, string Url, int Revid);
public sealed record KaustraCoefficients(decimal? LevelFactor, int? Constant, decimal? DIntFactor, int? DIntCap);

public sealed class SpellCatalog
{
    public static SpellCatalog Load(string spellDamageJsonPath);   // "Thunder" → Element.Lightning
    public Spell? Find(string name);
    public IReadOnlyList<Spell> All { get; }
}

public sealed record SpellCaster(/* §5.1 fields */)
{
    public static SpellCaster From(PlayerStats stats, GearSet gear, CharacterBuild build,
                                   ItemEffectTotals? effects = null);
}
public sealed record SpellConditions { /* §5.2, init-only, defaults as listed */ public static SpellConditions None { get; } }

public enum SpellStatus { Ok, MissingData, Unsupported }
public enum SpellWarning { NegativeDInt, KaustraDIntCapped }
public sealed record SpellScenario(int DayWeatherPercent, decimal ResistFactor, bool MagicCritII, decimal Probability, int Damage);
public sealed record SpellBreakdown(int D, int MagicAccuracy, int MagicEvasion, decimal HitRate,
    int? MagicBurstPercent, int? MagicBurstBonusPercent, decimal Mtdr, IReadOnlyList<SpellScenario> Scenarios);
public sealed record SpellResult(SpellStatus Status, string? Reason, decimal ExpectedDamage,
    IReadOnlyList<SpellWarning> Warnings, SpellBreakdown? Breakdown);

public static class SpellCalculator
{
    public static SpellResult Compute(Spell spell, SpellCaster caster, EnemyStats enemy, SpellConditions conditions);
    public static decimal ExpectedDamage(Spell spell, SpellCaster caster, EnemyStats enemy, SpellConditions conditions);
}
```

- `ExpectedDamage(...)` is the optimizer's hot path: it returns the same number as `Compute(...).ExpectedDamage` (0 for a non-`Ok` status) and allocates nothing (scenarios are enumerated in loops over at most 2 × 2 × 2 × 4 cases; no LINQ, closures or lists).
- `Compute` allocates only the result, its breakdown and the scenario list.
- `SpellCaster.From` with non-`None` totals and `gear.Data.ItemEffects == null` throws `InvalidOperationException` (spec 07 I6).
- Nulls → `ArgumentNullException`. `MagicBurstSteps` set for Quick Draw, or `Futae`/`InninPercent` set for a spell that is not ninjutsu, → `ArgumentException`.

**Tests** (xUnit, `SpellCalculatorTests.cs`): one test per §6 example asserting every bold value and every scenario damage and probability; Example 12 asserts equality of the 40 and 52 cases; a `SpellCatalog` test that the file has exactly 76 entries with the family counts 36/6/8/1/1/18/6; `ExpectedDamage` equals `Compute(...).ExpectedDamage` for every example; a zero-allocation test for `ExpectedDamage` (`GC.GetAllocatedBytesForCurrentThread` before and after a warmed call).

## 8. Assumptions and contradictions

### 8.1 Assumptions

| # | Assumption |
|---|---|
| A1 | dINT < 0 for banded spells: use band 0's `v` and `m` (D = V0 + dINT × M0), floor at 0, warning `NegativeDInt`. S1 says "reduced M values apply" without numbers. Ninjutsu and Impact have one M and use it unchanged. |
| A2 | Past the last band D does not grow (last band `m` = 0 in S1). Impact has no dINT cap. |
| A3 | Kaustra adds no Magic Damage stat (S12's formula has none); Ebullience JP and `ExtraMagicDamage` go into the 37 term; `L` = 6.6 at level 99. |
| A4 | The rank used for MEva, RRR and the MB bonus is the caller's rank during the burst (already lowered by the skillchain). |
| A5 | Magic Burst gives no magic accuracy beyond the gear key `Magic Burst Accuracy` (S2's +100 is "speculated" and marked for verification). |
| A6 | MCrit II (S7: applies to "damage spells") goes after TMDA, as in spec 05, independent of other events; probability `MagicCritRateII / 100`. |
| A7 | Potency multipliers are floored one at a time in the §4 order; BG Wiki gives no order between them. |
| A8 | Klimaform needs the effective weather element to equal the spell element; no proc is needed for its damage term or its +15 MAcc. Applied to Black Magic families only. |
| A9 | Ebullience applies to Nuke, Ja, Helix, Kaustra and Impact (all Black Magic); `Ebullience Bonus` adds percentage points to 20. |
| A10 | A storm is single weather and replaces area weather (spec 05 [A10]). |
| A11 | Helix forces day and weather procs of every element, bonus or penalty. |
| A12 | Dark Arts' helix bonus is the caller input `HelixBaseDamageBonus`, added to D. |
| A13 | Ninjutsu skill potency needs NIN main; skill is clamped to the tier's range. |
| A14 | `Futae Bonus` adds percentage points to Futae's 50%. |
| A15 | Innin's damage bonus is a caller percent (0 or 10–30); the caller asserts the player is behind the target. |
| A16 | Quick Draw: RRR right after Resist; no TMDA, MB or MCrit II; MAcc has no skill term. |
| A17 | MTDR applies only to the -ja spells; `Targets` is ignored for single-target spells. |
| A18 | Not modelled (no data or out of scope): Staff (1.0), Magic Critical Hit I, Zodiac Ring, Sorcerer's Tonban, Rapture, Goetia/Wicce, Manifestation, Consecutive Elemental Damage Penalty, Chasseur's Bottes next-spell bonus, Ancient Magic II and Innin burst merits, level correction. |
| A19 | Cumulative Magic is a caller input applied to every family whose element matches. |
| A20 | `ExpectedDamage` is per target; the caller multiplies by targets for an area total. |
| A21 | Elemental MEva for ninjutsu and Quick Draw uses the same rank multiplier as other magic (S4 does not exclude them). |
| A22 | `Ninjutsu Magic Attack` is added to MAB in the MAB/MDB step. |
| A23 | `Ninjutsu Damage%` is one separate multiplier. |
| A24 | Ninjutsu Group 1 merits (S9: Magic Affinity +2 per merit) are passed as `ExtraAffinityPercent`; spec 01 has no such merit. |

### 8.2 Contradictions

| # | Contradiction | Chosen |
|---|---|---|
| C1 | S1: "2-stage Skillchain: MB = 1.35", also "MB = 1.25 + (0.1 × X)" and its example "1.3 for 2-stage SC". S2/S4: +35% + 10% per extra step, plus the rank bonus table. | S2/S4 (spec 05 [C3] found the same S1 text). |
| C2 | Hyoton: Ni page `base=68`; Category:Ninjutsu Ni V = 69. | Category value 69 (one table for all Ni spells). |
| C3 | S11: level 99 Dark Arts gives "a 24 base damage bonus"; S20: "(Job level/5)-3 damage … +16 at level 99". | Caller input `HelixBaseDamageBonus`, default 0. |
| C4 | S18: "Scholar Storm II spells function as double weather in the same manner as Storm I spells", while Storm I is single weather in its own examples. | Single weather. |
| C5 | S2: magic burst MAcc "speculated to be +100"; S4: a burst on negative-status spells gives "+50". | Neither; gear only [A5]. |
| C6 | Stone V page: old fields `base=626`, `multiplier=2.3` next to `base0=650`, `multiplier049=6`. | S1's banded table (agrees with `base0`/`multiplier049`). |

## 9. Errata

Added after the implementation review (reports/task14-review.md). Each line amends the section it names.

- **S1 (§7, §3.1).** The public API also has by-name overloads: `SpellCalculator.Compute(GameData game, string spellName, SpellCaster caster, EnemyStats enemy, SpellConditions conditions)` and `ExpectedDamage(GameData game, string spellName, …)` with the same remaining parameters as the record-based overloads. An unknown name returns `Unsupported` with reason `UnknownSpell`. When `GameData` has no `spell_damage.json`, they return `MissingData` with reason `spell_damage.json`.
- **S2 (§5.2).** Input ranges, rejected with `ArgumentOutOfRangeException`: every `Extra*Percent` and `ExtraMagicAttackBonus` ≥ −100; `ExtraMagicAccuracy` and `ExtraMagicDamage` between −1000 and 1000; `MagicBurstSteps` null or 2–10; `Targets` ≥ 1 for every spell. Damage casts to `int` use checked arithmetic.
- **S3 (§3.2).** Both banded lines are floored at 0: `D = max(0, …)` for every dINT, as for Kaustra and ninjutsu. The `NegativeDInt` warning is unchanged.
- **S4 (§5.1, spec 07).** A spell cast is resolved in the caller's `EffectContext`: the caller passes the `ItemEffectTotals` it resolved (typically `EffectContext.Default` with the current weather and target distance). `null` means "resolve obis, Orpheus's Sash and Twilight Cape by item name"; `ItemEffectTotals.None` means "no item effects". Document this on `SpellCaster.From`.
- **S5 (code structure, spec 05 §3.10–§3.11).** The rank-based magic evasion floor, the rank 10 and rank 5 rules, RRR and the four resist states are one internal helper shared by `SpellCalculator` and `WeaponSkillCalculator.Magical`. No result changes.
- **S6 (§3.6).** The spell's own `magicAccuracyBonus` applies to every family (it is 0 in the data outside Nuke, Ja, Helix and Impact).
- **S7 (§3.6, spec 01 E15).** Nuke, Ja, Helix and Impact add `ElementalMagicAccuracyMerit` (25 for a capped main BLM) to magic accuracy.
- **S8 (§3.4, §3.6, §5.1, spec 01 E16–E17).** Ninjutsu: `D = V + mDMG + NinjutsuMagicDamageJp + dINT × M` (the JP term is 40 for a capped main NIN). Ninjutsu magic accuracy adds `NinjutsuMagicAccuracyMerit` (25), and `NinjutsuMagicAttack` includes the +20 merit from spec 01. Re-derive and re-test Example 7 (Raiton: San) and Example 8 (Hyoton: Ni) with these terms; state the new expected numbers in the test names' comments.
- **S9 (refines S7).** The BLM elemental magic accuracy merit applies to a spell whose data `skill` is `Elemental`, and to no other. If Impact's data skill is not `Elemental`, Impact does not get it.
