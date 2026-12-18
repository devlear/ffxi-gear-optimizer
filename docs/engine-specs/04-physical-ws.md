# Spec 04 — Physical weapon skills (expected damage)

**Status:** ready to implement.
**Depends on:** spec 01 (`PlayerStats`, `GearSet`, `ItemCatalog`, incl. §9 errata), spec 02 (buffs are already inside `PlayerStats`), spec 03 (`EnemyStats`), `data/rebuilt/weaponskills.json` (+ `weaponskills.REPORT.md`), `data/rebuilt/ranged_skill_types.json`.
**What it does:** given a player's stats and gear, an enemy after debuffs, a weapon skill and the TP held, computes the **expected** (average) damage of one use of a physical melee or ranged weapon skill, with every part exposed (fTP, hits, hit rate, crit rate, pDIF, per-hit damage), and the expected TP the player gets back.
**Not in scope:** magical and hybrid WSs (status `NotPhysical`), skillchains, Aftermath, enmity, additional effects (Weight, Defense Down …), auto-attack rounds, pets, Blue Magic.

Every rule cites a BG Wiki page by its `S#` row. Where BG Wiki is silent or contradicts itself the chosen reading is in §8 and is marked **[A#]** where used.

## 1. Sources

All pages read **2026-12-02** with `api.php?action=parse&prop=wikitext|revid`. "rev" is the revision id returned. Raw copies are cached in `tools-scratch/spec04/`.

### 1.1 Mechanics

| # | Page | URL | rev |
|---|---|---|---|
| S1 | Weapon Skill Damage | https://www.bg-wiki.com/ffxi/Weapon_Skill_Damage | 766072 |
| S2 | TP Bonus | https://www.bg-wiki.com/ffxi/TP_Bonus | 774982 |
| S3 | PDIF | https://www.bg-wiki.com/ffxi/PDIF | 758336 |
| S4 | Critical Hit Rate | https://www.bg-wiki.com/ffxi/Critical_Hit_Rate | 761045 |
| S5 | Crit. Atk. Bonus | https://www.bg-wiki.com/ffxi/Crit._Atk._Bonus | 766074 |
| S6 | Hit Rate | https://www.bg-wiki.com/ffxi/Hit_Rate | 696882 |
| S7 | Accuracy | https://www.bg-wiki.com/ffxi/Accuracy | 587627 |
| S8 | FSTR | https://www.bg-wiki.com/ffxi/FSTR | 670960 |
| S9 | Damage Limit+ | https://www.bg-wiki.com/ffxi/Damage_Limit%2B | 736540 |
| S10 | Category:Weapon Skills (page "Weapon Skills" redirects here) | https://www.bg-wiki.com/ffxi/Category:Weapon_Skills | 766547 |
| S11 | Sneak Attack | https://www.bg-wiki.com/ffxi/Sneak_Attack | 752259 |
| S12 | Trick Attack | https://www.bg-wiki.com/ffxi/Trick_Attack | 710573 |
| S13 | Tactical Points | https://www.bg-wiki.com/ffxi/Tactical_Points | 781912 |
| S14 | Double Attack | https://www.bg-wiki.com/ffxi/Double_Attack | 778573 |
| S15 | Triple Attack | https://www.bg-wiki.com/ffxi/Triple_Attack | 712391 |
| S16 | Quadruple Attack | https://www.bg-wiki.com/ffxi/Quadruple_Attack | 746690 |
| S17 | Category:Multi-Attack | https://www.bg-wiki.com/ffxi/Category:Multi-Attack | 741281 |
| S18 | Dual Wield | https://www.bg-wiki.com/ffxi/Dual_Wield | 753673 |
| S19 | TP Multiplier (fTP) | https://www.bg-wiki.com/ffxi/TP_Multiplier | 650651 |
| S20 | Base Damage | https://www.bg-wiki.com/ffxi/Base_Damage | 180134 |
| S21 | Weapon Base Damage | https://www.bg-wiki.com/ffxi/Weapon_Base_Damage | 351793 |
| S22 | Physical Damage | https://www.bg-wiki.com/ffxi/Physical_Damage | 35406 |
| S23 | Weapon Rank | https://www.bg-wiki.com/ffxi/Weapon_Rank | 689647 |
| S24 | Category:Elemental Gorgets | https://www.bg-wiki.com/ffxi/Category:Elemental_Gorgets | 781638 |
| S25 | Fotia Gorget | https://www.bg-wiki.com/ffxi/Fotia_Gorget | 670641 |
| S26 | Fotia Belt | https://www.bg-wiki.com/ffxi/Fotia_Belt | 692694 |
| S27 | Level Difference Penalty (page "Level Correction" redirects here) | https://www.bg-wiki.com/ffxi/Level_Difference_Penalty | 758051 |
| S28 | True Shot | https://www.bg-wiki.com/ffxi/True_Shot | 710578 |
| S29 | Distance Correction | https://www.bg-wiki.com/ffxi/Distance_Correction | 696422 |
| S30 | Category:Hand-to-Hand | https://www.bg-wiki.com/ffxi/Category:Hand-to-Hand | 778357 |
| S31 | Sharpshot | https://www.bg-wiki.com/ffxi/Sharpshot | 752265 |
| S32 | Assassin | https://www.bg-wiki.com/ffxi/Assassin | 473616 |
| S33 | Mighty Strikes | https://www.bg-wiki.com/ffxi/Mighty_Strikes | 709512 |
| S34 | Conserve TP | https://www.bg-wiki.com/ffxi/Conserve_TP | 762199 |
| S35 | Store TP | https://www.bg-wiki.com/ffxi/Store_TP | 746863 |
| S36 | Category:FTP Replicating WS | https://www.bg-wiki.com/ffxi/Category:FTP_Replicating_WS | 599806 |
| S37 | Fencer | https://www.bg-wiki.com/ffxi/Fencer | 774904 |
| S38 | Utu Grip | https://www.bg-wiki.com/ffxi/Utu_Grip | 706796 |
| S39 | Ranged Accuracy | https://www.bg-wiki.com/ffxi/Ranged_Accuracy | 587628 |

### 1.2 Weapon skill pages used by the examples and rulings

| # | Page | URL | rev |
|---|---|---|---|
| W1 | Savage Blade | https://www.bg-wiki.com/ffxi/Savage_Blade | 741022 |
| W2 | Upheaval | https://www.bg-wiki.com/ffxi/Upheaval | 741052 |
| W3 | Blade: Shun | https://www.bg-wiki.com/ffxi/Blade:_Shun | 741110 |
| W4 | Rudra's Storm | https://www.bg-wiki.com/ffxi/Rudra%27s_Storm | 776638 |
| W5 | Last Stand | https://www.bg-wiki.com/ffxi/Last_Stand | 741164 |
| W6 | Jishnu's Radiance | https://www.bg-wiki.com/ffxi/Jishnu%27s_Radiance | 741156 |
| W7 | Evisceration | https://www.bg-wiki.com/ffxi/Evisceration | 779951 |
| W8 | Atonement | https://www.bg-wiki.com/ffxi/Atonement | 741075 |
| W9 | Spirits Within | https://www.bg-wiki.com/ffxi/Spirits_Within | 777316 |
| W10 | Starlight | https://www.bg-wiki.com/ffxi/Starlight | 741124 |
| W11 | Onslaught | https://www.bg-wiki.com/ffxi/Onslaught | 701487 |

The revids of W1–W10 equal those recorded in `weaponskills.json` (built 2026-12-01); no page changed since.

**Total pages cited: 50** (S1–S39, W1–W11). Page that does not exist (checked 2026-12-02): "Ranged Attack (Action)".

---

## 2. Inputs

### 2.1 `WeaponSkill` (one entry of `data/rebuilt/weaponskills.json`)

Loaded as-is by `WeaponSkillCatalog` (§7). Fields read by this spec:

| Field | Use |
|---|---|
| `name` | status rulings (§3) and lookups |
| `weaponType` | which weapon must perform it (§3 step 5), melee vs ranged path (§4.6), pDIF cap class |
| `kind` | §3 |
| `ftp` `[f1000, f2000, f3000]` | §4.2 |
| `ftpReplicates` | §4.2 |
| `hits` | §4.6 |
| `wsc` | §4.4 |
| `effects` of type `critRate`, `accuracy`, `attackMultiplier`, `defenseIgnored` | §4.3. Effects of type `other` are ignored. |
| `ranged` | informational only; the path is chosen by `weaponType` **[A35]** |

`notes` and `flags` are not parsed. In particular named-WS damage bonuses written in `notes` ("Kaja Sword / Naegling in the main hand: Savage Blade damage +15%") are **not** applied automatically; the caller passes them as `WsOptions.WeaponSkillPotencyPercent` **[A27]**.

### 2.2 `WsAttacker` — the player as this spec sees it

`WsAttacker.From(PlayerStats stats, GearSet gear)` builds it (spec 01 names in `code`). Tests may construct a `WsAttacker` directly; every worked example lists the values it uses.

| Member | Type | From | Notes |
|---|---|---|---|
| `Str, Dex, Vit, Agi, Int, Mnd, Chr` | int | `stats[STR]` … `stats[CHR]` | buffed (spec 02) |
| `MainWeapon` | `WsWeapon?` | `gear[Main]`: `Skill Type`, `DMG`, `Delay` | null = unarmed (Hand-to-Hand, DMG 0, Delay 0) |
| `OffWeapon` | `WsWeapon?` | `gear[Sub]` **only** if it is an off-hand weapon that counts under spec 01 §5.3 + E8 (a one-handed weapon in Sub, one-handed Main, Dual Wield trait active). Otherwise null. | |
| `RangedWeapon` | `WsWeapon?` | `gear[Ranged]`, skill type from `Skill Type` or `data/rebuilt/ranged_skill_types.json` (spec 01 E9) | |
| `Ammo` | `WsWeapon?` | `gear[Ammo]`: `DMG`, `Delay` (missing key = 0) | |
| `MainHandSkill` | int | `stats[MainHandSkill]` | H2H base damage only (§4.5) |
| `Accuracy`, `AccuracyOffHand`, `RangedAccuracy` | int | same-named stats | |
| `Attack`, `AttackOffHand`, `RangedAttack` | int | same-named stats | |
| `CritRate`, `CritRateOffHand` | int | same-named stats (5% base, gear, merits, gifts, Fencer, buffs; no dDEX) | |
| `RangedCritRate` | int | `stats[CritRate] − Main[Crit Rate]` (raw item value, 0 if none) | Fencer crit stays in: "Also works on Ranged Weapon Skills if you are single wielding" (S37) **[A16]** |
| `CritDamage` | int | `stats[CritDamage]` (already capped at 100, S4/S5) | percent |
| `WeaponSkillDamage` | int | `stats[WeaponSkillDamage]` | percent, first hit only (§4.10) |
| `WeaponSkillAccuracy` | int | `stats[WeaponSkillAccuracy]` (Fotia Gorget/Belt carry 10 each in the data) | all hits of physical WSs (S7) |
| `Pdl` | int | `stats[PDL]` | percent |
| `DamageLimitTrait` | int | `stats[DamageLimitTrait]` | numerator /256 (S9) |
| `TpBonusMelee` | int | `stats[TPBonus] − Ranged[TP Bonus]` | S2: a ranged weapon's TP Bonus applies only to its own WSs **[A26]** |
| `TpBonusRanged` | int | `stats[TPBonus] − Main[TP Bonus]` | S2: "Most TP Bonus weapons function only when using the weapon itself" **[A26]** |
| `DoubleAttack`, `TripleAttack`, `QuadAttack` | int | same-named stats | percent |
| `StoreTp`, `ConserveTp`, `TrueShot` | int | `stats[StoreTP]`, `stats[ConserveTP]`, `stats[TrueShot]` | |
| `TpDelayMain` | decimal | `Uncapped(DelayMain) / (1 − HasteTotal/100)`; for Hand-to-Hand (incl. unarmed) that value **÷ 2** | the delay TP gain uses: after Dual Wield and Martial Arts, before haste (S13). Equals `DelayOffHand` basis when dual wielding (S18). |
| `FtpBonus` | decimal | Σ over counted slots of the raw item key `ftp` (Fotia Gorget 0.09765625 = 25/256, Fotia Belt 0.09765625) | S24, S25, S26 |
| `WscBonus` | map attribute → decimal | Σ over counted slots of the raw item key `WSC` `[attr, pct]` as `pct/100` (Utu Grip `["DEX",10]` → DEX +0.10) | S38 **[A24]** |

`WsWeapon(string SkillType, int Damage, int Delay)`. Weapon class (spec 01 §5.3): **1H** = Dagger, Sword, Axe, Club, Katana; **2H** = Great Sword, Great Axe, Polearm, Staff; **Scythe**; **GK** = Great Katana; **H2H** = Hand-to-Hand; ranged: **Archery**, **Marksmanship**, **Throwing**.

> The data field `Rank` (e.g. `Gleti's Knife R15`, `"Rank": 15`) is the **augment rank**, not the Weapon Rank of S23. It is never read. Weapon Rank is computed (§4.5) **[A23]**.

### 2.3 `EnemyStats` (spec 03)

Read: `Level`, `Defense`, `Evasion`, `Vit`, `Agi` — the post-debuff values.

### 2.4 `tp`

The TP the player holds, an integer **1000 … 3000** (S10: a WS needs "1,000 or more TP"; TP is capped at 3000). Anything else is `ArgumentOutOfRangeException`.

### 2.5 `WsOptions` (all optional; `WsOptions.Default` has every default)

| Member | Type | Default | Meaning |
|---|---|---|---|
| `SneakAttack` | bool | false | Sneak Attack active **and** its activation condition met (S11) |
| `TrickAttack` | bool | false | Trick Attack active and condition met (S12) |
| `ThiefMainJob` | bool | false | THF is the main job (SA/TA base-damage bonus, S11/S12/S20) |
| `Assassin` | bool | false | THF Assassin trait: TA forces a crit (S32) |
| `SneakTrickStatMultiplier` | decimal | 1.0 | multiplier on DEX (SA) / AGI (TA) for the THF bonus; gear/JP variants are the caller's (S11/S12 list 1.1–1.30) **[A17]** |
| `MightyStrikes` | bool | false | every melee hit crits (S33); the caller copies `BuffEffects.AllMeleeHitsCritical` |
| `Sharpshot` | bool | false | ranged hit-rate cap 99 instead of 95 (S6, S31) |
| `AttackerLevel` | int? | null | null = no level correction (zones without it, S27). Otherwise 1…200 and §4.9.2 / §4.7 apply |
| `WeaponSkillPotencyPercent` | decimal | 0 | named-WS damage bonus (S1 "Weapon Skill Potency Bonus"), e.g. 15 for Naegling + Savage Blade; ≥ 0 |

`SneakAttack`/`TrickAttack` with a ranged WS: ignored ("Ranged attacks are unaffected", S11, S12).

---

## 3. Status gate (checked in this order)

1. `null` argument → `ArgumentNullException`. `tp` outside 1000…3000 → `ArgumentOutOfRangeException`. Negative `WeaponSkillPotencyPercent`, `SneakTrickStatMultiplier` ≤ 0, or `AttackerLevel` outside 1…200 → `ArgumentOutOfRangeException`.
2. `name` is **Atonement** or **Spirits Within** → `Unsupported` (ruling: BG Wiki gives them special formulas on enmity/HP, W8/W9). No numbers.
3. `kind == "none"` (Starlight, Moonlight, Myrkr, Dagan) → `NoDamage`, `ExpectedDamage = 0`, no hit groups.
4. `kind` is `magical` or `hybrid` → `NotPhysical`. No numbers.
5. Weapon check → `WeaponMismatch` with a message:
   - `weaponType` Archery/Marksmanship (ranged path): `RangedWeapon` must exist with that skill type, and `Ammo` must exist (W5/W6 "ammunition permitting") **[A36]**.
   - Otherwise (melee path): the main weapon's skill type must equal `weaponType` (unarmed counts as Hand-to-Hand).
6. Missing data → `MissingData` with `MissingFields` listing every one of these that is null: `ftp[0]`, `ftp[1]`, `ftp[2]`, `ftpReplicates`, `hits`, `wsc`, and `effects[<type>].byTp[i]` for each effect of type `critRate`, `accuracy`, `attackMultiplier`, `defenseIgnored`. No numbers. (Ruling: null data reports, never crashes.)
7. Otherwise compute (§4) → `Ok`.

---

## 4. Rules

### 4.1 Effective TP (S2)

`T = min(3000, tp + TpBonus)` with `TpBonus = TpBonusMelee` on the melee path, `TpBonusRanged` on the ranged path. S2: "All sources of TP Bonus are additive", "TP Bonus cannot raise effective TP above 3000 … the excess will be lost."

### 4.2 fTP (S19, S1, S24–S26, S36, S18)

Interpolation (S19), with `f1, f2, f3` = `ftp[0..2]`:

```
fTP(T) = f1 + (T − 1000)/1000 × (f2 − f1)     if T ≤ 2000
       = f2 + (T − 2000)/1000 × (f3 − f2)     if T > 2000
```

S19 writes `dTP` in TP but its own example uses `0.5` for 1500 TP, i.e. the fraction `(T − anchor)/1000`. Exact decimal, no rounding.

- **First hit fTP** `ftpFirst = fTP(T) + FtpBonus`. Gorgets/belts "add 25/256 fTP … to the first hit" (S24); Fotia: "Adds approximately 0.1 fTP (exactly 25/256)" (S25, S26).
- **Other hits** (later WS hits, multi-attack hits, off-hand hits): `ftpOther = ftpFirst` if `ftpReplicates`, else `1.0`. S19: "Hits after the first (be it from double attack, triple attack or WSs that naturally hit more than once), all have an fTP of 1.0"; replicating WSs mirror the first hit's fTP "this includes the boost to fTP from Elemental Gorgets and Belts". S18: "For fTP Replicating WS, the offhand hit(s) will have the same fTP as the mainhand hits. For all other WS, offhand hit(s) have an fTP of 1."

### 4.3 TP-scaled effects

Each effect's `byTp` is interpolated at `T` exactly like fTP (S19: "you can use the same Linear Interpolation … for those weaponskills as well"; S2 lists attack, accuracy and crit as TP-scaled).

| Effect type | Becomes | Applies to |
|---|---|---|
| `critRate` | `wsCrit` (percentage points, decimal) | every hit (S2 "increases Critical Hit Rate of all hits") |
| `accuracy` | `wsAcc = floor(value)` **[A14]** | every hit (S2 "Accuracy of all hits") |
| `attackMultiplier` | `atkMult` (default 1) | every hit's attack, both hands (S3 "Attack Bonuses (ex: Tachi: Gekko)") **[A39]** |
| `defenseIgnored` | `defIgn` (fraction, default 0) | every hit |

A WS with **no** `critRate` effect cannot crit (S4: "Weapon Skills can only critical hit if their descriptions read 'chance to critical hit varies with TP.' or an effect enables them"), except via Sneak Attack, Trick Attack + Assassin, or Mighty Strikes (§4.8).

### 4.4 WSC (S1)

`WSC = floor( Σ attribute × (wsc[attribute] + WscBonus[attribute]) )` over every attribute present in either map. S1: "WSC = floor((A x A%) + (B x B%))". One floor for the whole sum. The same WSC is used for every hit (S1: "every swing … will get a base damage boost from your stats").

### 4.5 Base damage (S1, S8, S20, S21, S23, S30)

Per hit, with that hit's fTP (§4.2):

- **Melee:** `base = floor((D + fSTR + WSC) × fTP)` (S1, S20).
- **Ranged:** `base = floor((D_ranged + D_ammo + fSTR2 + WSC) × fTP)` (S1 "Ranged WS Base Damage", S20 "aD").

Weapon damage `D` and Weapon Rank `R`:

| Weapon | D | R (S23) |
|---|---|---|
| Hand-to-Hand (incl. unarmed, Damage 0) | `Damage + 3 + floor(MainHandSkill × 0.11)` (S30) **[A21]** | `floor((Damage + 3)/9)` |
| any other melee | `Damage` of the hand making the hit (S18: DMG is per hand) | `floor(Damage/9)` |
| ranged | `RangedWeapon.Damage`; ammo adds `Ammo.Damage` | `floor(RangedWeapon.Damage/9)` (ammo excluded, S23) |

**fSTR** (melee, S8) with `ΔSTR = Str − enemy.Vit`:

| ΔSTR | fSTR | fSTR2 (ranged) |
|---|---|---|
| ≥ 12 | (ΔSTR + 4)/4 | (ΔSTR + 4)/2 |
| 6 … 11 | (ΔSTR + 6)/4 | (ΔSTR + 6)/2 |
| 1 … 5 | (ΔSTR + 7)/4 | (ΔSTR + 7)/2 |
| −2 … 0 | (ΔSTR + 8)/4 | (ΔSTR + 8)/2 |
| −7 … −3 | (ΔSTR + 9)/4 | (ΔSTR + 9)/2 |
| −15 … −8 | (ΔSTR + 10)/4 | (ΔSTR + 10)/2 |
| −21 … −16 | (ΔSTR + 12)/4 | (ΔSTR + 12)/2 |
| ≤ −22 | (ΔSTR + 13)/4 | (ΔSTR + 13)/2 |

Kept as an exact fraction, not rounded **[A22]**. Caps (S8): fSTR ∈ [−R, R + 8], with R = 0 → lower cap −1. fSTR2 ∈ [−2R, 2(R + 8)], with R = 0 → −2 and R = 1 → −3. Each hand uses its own weapon's R.

**Sneak / Trick Attack bonus** (THF main only, first main-hand hit only, physical melee WS): add `floor(Dex × SneakTrickStatMultiplier)` (SA) and/or `floor(Agi × SneakTrickStatMultiplier)` (TA) to `base` **after** the fTP floor. S20: "Base Damage = floor((D + fSTR + WSC) × fTP) + Total DEX"; S11: "the DEX is added to base damage after the fTP multiplier is applied"; S12 the same with AGI. Both selected → both added **[A17]**.

### 4.6 The hits (S10, S13–S18)

**Ranged path** (`weaponType` Archery or Marksmanship): exactly `hits` swings, all with the ranged weapon. No off-hand hit, no multi-attack **[A19]**.

**Melee path:**

1. **WS hits:** `hits` main-hand swings. The first is the **first hit**.
2. **Off-hand hit:** +1 swing with the off-hand weapon when `OffWeapon != null` (S18: "While Dual Wielding, all Weapon Skills gain an additional hit from the offhand weapon beyond the listed number of hits"), and also for Hand-to-Hand (the second fist, using the main weapon's numbers) **[A21]**.
3. **Multi-attack** can proc on the first main-hand hit and on the off-hand hit only: "Can proc a maximum of 2 times per Weapon Skill … on each fist for Hand-to-Hand weapons or each weapon when Dual Wielding" (S14, S15); TP rules name "the first hit (and first Off-Hand hit)" (S13). Per proc point, checked in priority order Quadruple > Triple > Double (S16, S17):
   - `P(+3) = q`, `P(+2) = (1 − q)·t`, `P(+1) = (1 − q)(1 − t)·d`, `P(+0) = 1 −` the rest,
   - with `q, t, d = QuadAttack, TripleAttack, DoubleAttack` / 100, each clamped to 0…1.
   - Occasionally-Attacks-X, Follow-up/Virtue procs, Zanshin/Hasso are not modelled (S17: OA procs on WSs only under Mythic AM3) **[A19]**.
   Extra hits from the main proc are main-hand swings; from the off-hand proc, off-hand swings.
4. **8-hit cap** (S14, S15, S17: "maximum number of attacks per round … limited to 8 hits"): swings are admitted in this order until 8: WS hits, off-hand hit, main extras, off-hand extras; the rest are lost **[A20]**.

Expected counts are computed by enumerating the 4 × 4 (main proc, off-hand proc) outcomes with their probabilities. This gives four **hit groups**:

| Group | Swings | fTP | Hand |
|---|---|---|---|
| `MainFirst` | 1 (always) | `ftpFirst` | main |
| `MainOther` | WS hits 2…n + admitted main extras | `ftpOther` | main |
| `OffHandFirst` | the admitted off-hand hit (0 or 1) | `ftpOther` | off (H2H: main numbers) |
| `OffHandOther` | admitted off-hand extras | `ftpOther` | off |

Ranged groups: `RangedFirst` (1, `ftpFirst`) and `RangedOther` (`hits − 1`, `ftpOther`).

Each swing hits or misses independently **[A29]**.

### 4.7 Hit rate (S6, S7, S10, S11, S12, S31, S27)

```
hitRate = clamp( 75 + floor((acc − enemy.Evasion)/2) − 2·dLVL , 20 , cap )      (integer percent)
```

S6: "Hit Rate (%) = 75 + floor((Accuracy − Evasion)/2) − 2×(dLVL)"; "for melee attacks, hit rate cannot fall below 20%". Ranged floor 20 as well **[A30]**. `dLVL` per §4.9.2 (0 without `AttackerLevel`).

| Swing | acc |
|---|---|
| `MainFirst` (melee) | `Accuracy + 100 + WeaponSkillAccuracy + wsAcc` — S10: "The first swing of any physical Weapon Skill receives a substantial (~+100) accuracy bonus, while additional swings receive no bonus" **[A13]** |
| `MainOther` | `Accuracy + WeaponSkillAccuracy + wsAcc` |
| `OffHandFirst`, `OffHandOther` | `AccuracyOffHand + WeaponSkillAccuracy + wsAcc` (H2H: `Accuracy …`) — no +100 **[A13]** |
| ranged | `RangedAccuracy + WeaponSkillAccuracy + wsAcc` — "Ranged weapon skills do not gain this bonus accuracy" (S10) |

`WeaponSkillAccuracy` "applies to all hits on Physical Weapon Skills" (S7).

Caps (S6): 99 for one-handed main-hand weapons and both fists of Hand-to-Hand; 95 for two-handed weapons (2H, Scythe, GK), the off-hand weapon, and ranged; ranged 99 with `Sharpshot` ("bumps Ranged Accuracy cap from 95% to 99%", S31).

**Sneak Attack / Trick Attack** (melee only): `MainFirst` and `OffHandFirst` hit rate = **100** (S11: "guarantees also the next melee swing will hit (100% hit rate)… also applies to the offhand hit … but does not apply to additional attacks (e.g. Triple Attack) or multiple hits of most Weapon Skills"; S12: "guarantees 100% accuracy … also applies to the offhand hit").

### 4.8 Critical hits (S4, S5, S11, S32, S33)

Crit rate per swing, an **integer percent** (S4: "It also only takes whole number values") **[A15]**:

```
melee main:  c = clamp(floor(CritRate        + dDEXbonus + wsCrit), 0, 100)
melee off:   c = clamp(floor(CritRateOffHand + dDEXbonus + wsCrit), 0, 100)   (H2H second fist: CritRate)
ranged:      c = clamp(floor(RangedCritRate  + dAGIbonus + wsCrit), 0, 100)
```

- Only if the WS has a `critRate` effect; otherwise `c = 0` (S4).
- `dDEX = Dex − enemy.Agi` (S4 table): ≤ 6 → 0; 7–13 → 1; 14–19 → 2; 20–29 → 3; 30–39 → 4; 40–50 → dDEX − 35; > 50 → 15 (S4: "no further boost … once dDEX is greater than 50"). Negative dDEX → 0 **[A15]**.
- `dAGI = Agi − enemy.Agi`; `dAGIbonus = floor(max(0, dAGI)/10)` (S4 "+floor(dAGI ÷ 10)%", "no known cap") **[A15]**.
- **Forced crits** (c = 100):
  - Sneak Attack, melee `MainFirst` only, any physical WS (S11: "force the next melee swing to critical hit … apply only to the first hit of physical or hybrid Weapon Skills") **[A17]**.
  - Trick Attack with `Assassin`, `MainFirst` only (S32, S12: "This critical will apply even to Weapon Skills that do not normally Critical Hit").
  - `MightyStrikes`: every melee swing (S33: "All melee hits will critical", "Stacks with any physical Weapon Skill"). Not ranged **[A18]**.

Crit damage factor `cdf = 1 + CritDamage/100` (S4: "Critical Hit Damage = (Base Damage + fSTR) × Critical pDIF × (Sum of Direct Modifiers)"; S5 "Affects melee hits and weaponskills"). Applied to ranged WS crits as well **[A10]**.

### 4.9 pDIF (S3, S9, S27, S28)

#### 4.9.1 Ratio

```
attack'  = floor(attack × atkMult)                         (attack = Attack / AttackOffHand / RangedAttack per swing)  [A14]
defense' = floor(enemy.Defense × (1 − defIgn))                                                                     [A14]
ratio    = attack' / defense'                                (exact; defense' = 0 → treat ratio as +∞ → pDIF = cap)
```

S3: "Ratio = Attacker's Attack / Target's Defense", additional factors "Attack Bonuses … Ignore Defense Traits".

#### 4.9.2 Level correction (only with `AttackerLevel`)

`dLVL = max(0, enemy.Level − AttackerLevel − 1)` **[A12]**.
`cRatio = max(0, ratio − dLVL × 0.05)` melee, `− dLVL × 0.025` ranged (S3). Without `AttackerLevel`: `cRatio = ratio`, `dLVL = 0`.

#### 4.9.3 Caps (S3, S9)

Base caps (S3 table "Pre-Randomizer pDIF Caps by Weapon Type"), keyed by the weapon making the swing:

| Class | Non-crit | Crit (melee) |
|---|---|---|
| 1H | 3.25 | 4.25 |
| H2H, GK | 3.5 | 4.5 **[A6]** |
| 2H (Great Sword, Great Axe, Polearm, Staff) | 3.75 | 4.75 |
| Scythe | 4.0 | 5.0 |
| Archery, Throwing | 3.25 | — |
| Marksmanship | 3.5 | — |

`cap = (baseCap + DamageLimitTrait/256) × (1 + Pdl/100)` for both columns. S9: the trait "provides an increase to the player's pDIF cap as a flat value" and "also applies to all physical and hybrid weapon skills"; S3: PDL sources "are multiplicative with this limit" **[A7] [A8]**.

#### 4.9.4 Melee expected qRatio (S3 "After Ratio and Level Correction (Melee)", "Average Melee pDIF")

For a non-crit swing `w = cRatio`; for a crit swing `w = cRatio + 1` (S3 "If you critical hit: wRatio = (cRatio + 1)"), with the matching cap.

Upper limit (S3 UL table):

| w | UL |
|---|---|
| [0, 0.5) | w + 0.5 |
| [0.5, 0.7) | 1 |
| [0.7, 1.2) | w + 0.3 |
| [1.2, 1.5) | 1.25·w |
| ≥ 1.5 | w + 0.375 |

Lower limit (S3 LL table; for w < 0.38 the uncapped line is used, as the "lowCap%" text requires **[A4]**):

| w | LL |
|---|---|
| [0, 1.25) | w × 1176/1024 − 448/1024 |
| [1.25, 1.51) | 1 |
| [1.51, 2.44) | w × 1176/1024 − 755/1024 |
| ≥ 2.44 | w − 0.375 |

Spike (S3 "sRatio"): `s = clamp((0.5 − |w − 1|) × 1.2, 0, 0.333)`.

Clamped uniform mean `M(a, b, C)` — the expected value of a uniform draw on [a, b] clamped to [0, C] (S3: "If the value is less than zero, set to zero. If … greater than the cap … set to the cap value"):

```
if a = b:   M = clamp(a, 0, C)
else:       width = b − a
            pHigh = clamp((b − C)/width, 0, 1)
            lo = max(a, 0);  hi = min(b, C)
            pMid = (hi − lo)/width  if lo < hi, else 0
            M = pHigh × C + pMid × (lo + hi)/2
```

`Q(w, C) = s × 1 + (1 − s) × M(LL(w), UL(w), C)` **[A2] [A3]**.

Per swing: `Qn = Q(cRatio, capNonCrit)`, `Qc = Q(cRatio + 1, capCrit)`.

Randomizer: melee damage is multiplied by a random 1.00…1.05; "In the average equation it is exactly half … 1.025" (S3). Applied to every melee swing, crit or not **[A32]**.

#### 4.9.5 Ranged expected qRatio (S3 "After Ratio and Level Correction (Ranged)")

| cRatio | UL | LL |
|---|---|---|
| [0, 0.9) | cRatio × 10/9 | cRatio |
| [0.9, 1.1) | 1 | 1 |
| ≥ 1.1 | cRatio | cRatio × 20/19 − 3/19 |

`Qn = M(min(LL, UL), max(LL, UL), capNonCrit)` **[A9]**. No spike, "no secondary random multiplier for ranged damage" (S3).
Crit: `Qc = Qn × 1.25` — "Ranged critical hits are implemented as a +25% multiplier that bypasses the cap" (S3).
True Shot: `ts = 1 + TrueShot/100`, a damage multiplier on every ranged WS swing (S28: "Also applies to Weapon Skills", "Multiplies with … PDIF"). The player is assumed to be at the proper distance; no distance penalty is modelled (S29 gives distances, no numbers) **[A11]**.

### 4.10 Damage multipliers (S1)

- **Weapon Skill Damage** (`WeaponSkillDamage`): `× (1 + WSD/100)` on `MainFirst` / `RangedFirst` only. S1: "Sources known to affect 1st hit Only and are Additive: Job Point Gifts, WSD on gear" **[A28]**.
- **Weapon Skill Potency** (`WeaponSkillPotencyPercent`): `× (1 + pot/100)` on **every** swing. S1: "Sources known to affect All hits and are Multiplicative … Weapon Skill Potency Bonus includes 'Name of Weapon Skill Damage +__%'"; W1: "applies to all hits" **[A27]**.

### 4.11 Expected damage

For each swing in a group:

```
critMix  = (1 − c/100) × Qn + (c/100) × Qc × cdf
landed   = base × critMix × env × wsdFactor × potFactor        env = 1.025 (melee) or ts (ranged)
perSwing = landed × hitRate/100
```

`wsdFactor` is `1 + WSD/100` for `MainFirst`/`RangedFirst`, else 1. Group damage = `ExpectedCount × perSwing`. **ExpectedDamage = Σ groups.** No floors are taken on random quantities **[A1]**.

### 4.12 TP returned (S13, S35, S34)

Per landed swing:

- `MainFirst`, and `OffHandFirst`, and `RangedFirst`: full TP for the delay: `baseTp = floor(g(delay))`, then `tp = baseTp + floor(baseTp × StoreTp/100)` (S13; S35/S13 Store TP formula).
- every other swing: `10 + floor(10 × StoreTp/100)` (S13: "the first hit (and first Off-Hand hit) will grant full TP while each consecutive attack will grant a flat 10 TP"; S10 "10 additional TP for each subsequent hit that lands") **[A31]**.

Delay: melee `TpDelayMain` (both hands: S18 "both weapons are considered to have the same Delay"; H2H already halved, S13); ranged `RangedWeapon.Delay + Ammo.Delay` (S13: "TP gain is based on the sum of the ranged weapon delay and their respective ammo delay").

`g(delay)` (S13):

| delay | g |
|---|---|
| ≤ 180 | 61 + (delay − 180) × 63/360 |
| 181 … 540 | 61 + (delay − 180) × 88/360 |
| 541 … 630 | 149 + (delay − 540) × 20/360 |
| 631 … 720 | 154 + (delay − 630) × 28/360 |
| 721 … 900 | 161 + (delay − 720) × 24/360 |
| > 900 | 173 + (delay − 900) × 28/360 |

Boundaries for a fractional delay: ≤ 180, (180, 540], (540, 630], (630, 720], (720, 900], > 900.

`ExpectedTpReturn = Σ groups ExpectedCount × hitRate/100 × tpPerSwing`.
`ExpectedConserveTp = ConserveTp/100 × 105` — reported separately (S34: a proc "saves a random whole amount of TP between 10 and 200", mean 105) **[A31]**.

---

## 5. Order of operations and rounding

Use `decimal` for every step. Integers are produced only where written:

1. Status gate (§3).
2. `T` (§4.1), integer.
3. `fTP(T)` exact; `ftpFirst`, `ftpOther` (§4.2).
4. Effects at `T` (§4.3): `wsAcc` floored; others exact.
5. `WSC` floored once (§4.4).
6. Per hand: R, D, fSTR / fSTR2 (exact fractions, capped) (§4.5).
7. `base` per group: one floor after × fTP; SA/TA bonus floored and added after (§4.5).
8. Hit groups and expected counts (§4.6), exact.
9. Hit rates (§4.7): `floor((acc − eva)/2)` then clamp — integers.
10. Crit rates (§4.8): sum, floor, clamp — integers.
11. `attack'`, `defense'` floored; ratio, cRatio exact (§4.9.1–2).
12. Caps, `Qn`, `Qc` exact (§4.9.3–5).
13. Damage per swing and totals (§4.10–4.11), no rounding.
14. TP (§4.12): `floor(g)`, Store TP floor; expectations exact.

Tests: integers exact; every other value within **1e-6 relative** of the figure in §6 (figures are printed to 6 decimals unless exact).

---

## 6. Worked examples

Each becomes a test. "Target A/B" are built with spec 03: `EnemyCalculator.Apply(new Enemy(...), DebuffSelection.None)`:

| Enemy | Name, Level, Defense, Evasion, Vit, Agi, Int, Mnd, Chr, MagicEvasion, MagicDefense, MagicDamageTakenPercent |
|---|---|
| **Target A** | "Target A", 135, 1000, 1000, 280, 260, 200, 200, 200, 600, 0, 0 |
| **Target B** | "Target B", 100, 300, 500, 120, 120, 100, 100, 100, 300, 0, 0 |
| **Target B′** | as B but Defense 400 |

`WsOptions.Default` unless stated. Attacker members not listed are 0 / null and unused. WS data is copied from `weaponskills.json`.

### Example 1 — Savage Blade (single-wield, non-replicating, Fotia Gorget, DA, potency)

WS (W1): ftp [4.0, 10.25, 13.75], replicates false, hits 2, wsc STR 0.5 / MND 0.5, no effects.
Attacker (WAR/SAM style, given directly): Main **Naegling** (Sword, Damage 166, Delay 240) [weapons], Sub shield (no off-hand weapon), Neck **Fotia Gorget** [neck] (`ftp` 0.09765625, WS Accuracy 10). Str 330, Dex 250, Mnd 250, Accuracy 1250, Attack 1500, CritRate 20, CritDamage 18, WeaponSkillDamage 45, WeaponSkillAccuracy 10, Pdl 10, DamageLimitTrait 51, TpBonusMelee 1230, DoubleAttack 40, StoreTp 20, TpDelayMain 240, FtpBonus 0.09765625.
Options: `WeaponSkillPotencyPercent = 15` (Naegling, W1). tp **1000**, Target A.

| Step | Working | Value |
|---|---|---|
| T | min(3000, 1000 + 1230) | **2230** |
| fTP(T) | 10.25 + 0.23 × (13.75 − 10.25) | 11.055 |
| ftpFirst / ftpOther | 11.055 + 0.09765625 / not replicating | **11.15265625 / 1** |
| WSC | floor(330×0.5 + 250×0.5) = floor(290) | **290** |
| R, fSTR | floor(166/9) = 18; ΔSTR = 330 − 280 = 50 → (50+4)/4 = 13.5, within [−18, 26] | 18, **13.5** |
| base MainFirst | floor((166 + 13.5 + 290) × 11.15265625) = floor(5236.172109375) | **5236** |
| base MainOther | floor(469.5 × 1) | **469** |
| ratio | 1500/1000 | **1.5** |
| caps | (3.25 + 51/256) × 1.10; (4.25 + 51/256) × 1.10 | **3.794140625; 4.894140625** |
| Qn | w = 1.5: s = (0.5 − 0.5)×1.2 = 0; LL = 1 (1.25 ≤ w < 1.51); UL = 1.875; M = (1 + 1.875)/2 | **1.4375** |
| crit | no `critRate` effect → c = 0 | **0** |
| hit MainFirst | 1250 + 100 + 10 = 1360 → 75 + floor(360/2) = 255 → cap 99 (1H) | **99** |
| hit MainOther | 1260 → 75 + 130 = 205 → 99 | **99** |
| MainFirst landed | 5236 × 1.4375 × 1.025 × 1.45 × 1.15 | 12864.627016 |
| MainFirst perSwing | × 0.99 | **12735.980745** |
| MainOther landed / perSwing | 469 × 1.4375 × 1.025 × 1.15 = 794.698516; × 0.99 | **786.751530** |
| multi-attack | DA 40%: P(+1) = 0.4 | |
| counts | MainFirst 1; MainOther 1 + 0.4 | **1 / 1.4** |
| **ExpectedDamage** | 12735.980745 + 1.4 × 786.751530 | **13837.432888** |
| TP | g(240) = 61 + 60×88/360 = 75.667 → 75; + floor(75×0.20) = 15 → 90; other swings 10 + 2 = 12 | 90 / 12 |
| **ExpectedTpReturn** | 0.99 × 90 + 1.4 × 0.99 × 12 | **105.732** |

### Example 2 — Upheaval (two-handed, spec 01 example (d), multi-attack with QA/TA/DA)

WS (W2): ftp [1.0, 3.5, 6.5], replicates false, hits 4, wsc VIT 0.85.
Attacker = **spec 01 §6 (d)** (WAR/SAM, Chango R15 + Utu Grip, full TP set), mapped by §2.2: Str 279, Dex 235, Vit 279, Accuracy 1039, Attack 1581, CritRate 20, CritDamage 18, WeaponSkillDamage 12, Pdl 13, DamageLimitTrait 51 (WAR Damage Limit+ II at level 80, S9), TpBonusMelee 750, DoubleAttack 46, TripleAttack 2, QuadAttack 3, StoreTp 30, MainWeapon Great Axe Damage 352 Delay 480, TpDelayMain = 408 / (1 − 0.15) = **480**, WscBonus DEX +0.10 (Utu Grip, see note), FtpBonus 0.

> Note: the Utu Grip WSC adds a DEX term to **every** WS (S38 "Adds a 10% DEX Modifier to any WS"). So WSC = floor(279×0.85 + 235×0.10) = floor(237.15 + 23.5) = floor(260.65) = **260**. The figures below use 260.

tp **1500**, Target A.

| Step | Working | Value |
|---|---|---|
| T | min(3000, 1500 + 750) | **2250** |
| ftpFirst / ftpOther | 3.5 + 0.25 × 3.0 = 4.25 / 1 | **4.25 / 1** |
| WSC | floor(237.15 + 23.5) | **260** |
| R, fSTR | floor(352/9) = 39; ΔSTR = 279 − 280 = −1 → (−1+8)/4 | 39, **1.75** |
| base MainFirst | floor((352 + 1.75 + 260) × 4.25) = floor(2608.4375) | **2608** |
| base MainOther | floor(613.75) | **613** |
| ratio | 1581/1000 | **1.581** |
| caps | (3.75 + 51/256) × 1.13; (4.75 + 51/256) × 1.13 | **4.462617188; 5.592617188** |
| Qn | LL = 1.581 × 1176/1024 − 755/1024 = 1.078375; UL = 1.956; s = 0 | **1.5171875** |
| hit MainFirst | 1139 → 75 + floor(139/2) = 144 → cap 95 (2H) | **95** |
| hit MainOther | 1039 → 75 + 19 = 94 | **94** |
| multi-attack | q 0.03, t 0.02, d 0.46: P(+3) = 0.03, P(+2) = 0.97 × 0.02 = 0.0194, P(+1) = 0.97 × 0.98 × 0.46 = 0.437276, P(+0) = 0.513324 | |
| counts | MainOther = 3 + (0.437276 + 2×0.0194 + 3×0.03) = 3.566076 (4 + 3 ≤ 8, no cap) | **1 / 3.566076** |
| MainFirst perSwing | 2608 × 1.5171875 × 1.025 × 1.12 × 0.95 | **4315.313345** |
| MainOther perSwing | 613 × 1.5171875 × 1.025 × 0.94 | **896.089626** |
| **ExpectedDamage** | 4315.313345 + 3.566076 × 896.089626 | **7510.837053** |
| TP | g(480) = 61 + 300×88/360 = 134.333 → 134; + floor(134×0.30) = 40 → 174; others 10 + 3 = 13 | 174 / 13 |
| **ExpectedTpReturn** | 0.95 × 174 + 3.566076 × 0.94 × 13 | **208.877449** |

**Example 2b — the same with level correction.** `AttackerLevel = 119`, Target A level 135: dLVL = max(0, 135 − 119 − 1) = **15**. cRatio = 1.581 − 0.75 = **0.831**. Qn: s = (0.5 − 0.169) × 1.2 = 0.3972 → capped **0.333**; LL = 0.831 × 1176/1024 − 448/1024 = 0.516851563; UL = 1.131; M = 0.823925781; Qn = 0.333 + 0.667 × 0.823925781 = **0.882558496**. Hit MainFirst 144 − 30 = 114 → **95**; MainOther 94 − 30 = **64**. MainFirst perSwing = 2608 × 0.882558496 × 1.025 × 1.12 × 0.95 = **2510.247716**; MainOther perSwing = 613 × 0.882558496 × 1.025 × 0.64 = **354.901483**. **ExpectedDamage = 2510.247716 + 3.566076 × 354.901483 = 3775.853376.** ExpectedTpReturn = 0.95 × 174 + 3.566076 × 0.64 × 13 = **194.969752**.

### Example 3 — Blade: Shun (dual wield, attack varies with TP, fTP replicating; spec 01 example (e))

WS (W3): ftp [1, 1, 1], replicates true, hits 5, wsc DEX 0.85, effect `attackMultiplier` [1.0, 2.0, 3.0].
Attacker = **spec 01 §6 (e)** (NIN/WAR, Heishi Shorinken R15 main, Kunimitsu R30 off): Str 318, Dex 347, Accuracy 1378, AccuracyOffHand 1359, Attack 1251, AttackOffHand 1071, CritRate 18, CritRateOffHand 18, WeaponSkillDamage 10, Pdl 14, DamageLimitTrait 26 (NIN I at 50 and WAR I at 40 ≤ 59; highest = I, S9), TpBonusMelee 500, DoubleAttack 12, StoreTp 57, Main Katana 166/227, Off Katana 163/227, TpDelayMain = 51.075 / (1 − 0.25) = **68.1**.
tp **2000**, Target A.

| Step | Working | Value |
|---|---|---|
| T | 2000 + 500 | **2500** |
| ftpFirst / ftpOther | 1 / replicating → 1 | **1 / 1** |
| atkMult | 2.0 + 0.5 × (3.0 − 2.0) | **2.5** |
| WSC | floor(347 × 0.85) = floor(294.95) | **294** |
| fSTR (both hands, R 18) | ΔSTR = 38 → (38+4)/4 | **10.5** |
| base main / off | floor((166 + 10.5 + 294) × 1) / floor((163 + 10.5 + 294) × 1) | **470 / 467** |
| attack' main / off | floor(1251 × 2.5) = 3127 / floor(1071 × 2.5) = 2677 | |
| ratio main / off | 3.127 / 2.677 | |
| caps (1H, PDL 14, DL 26) | (3.25 + 26/256) × 1.14 | **3.82078125** |
| Qn main | LL = 3.127 − 0.375 = 2.752; UL = 3.502; both under cap | **3.127** |
| Qn off | LL = 2.302; UL = 3.052 | **2.677** |
| crit | no `critRate` effect | **0** |
| hit MainFirst / MainOther | 1478 → 314 → 99 / 1378 → 264 → 99 | **99 / 99** |
| hit off-hand | 1359 → 254 → cap 95 | **95** |
| counts | DA 12% on main and off procs: 5 WS + 1 off + at most 2 extras = 8, no loss. MainFirst 1; MainOther 4 + 0.12; OffHandFirst 1; OffHandOther 0.12 | **1 / 4.12 / 1 / 0.12** |
| MainFirst perSwing | 470 × 3.127 × 1.025 × 1.10 × 0.99 | **1640.504720** |
| MainOther perSwing | 470 × 3.127 × 1.025 × 0.99 | **1491.367927** |
| OffHand perSwing (first and other) | 467 × 2.677 × 1.025 × 0.95 | **1217.342326** |
| **ExpectedDamage** | 1640.504720 + 4.12 × 1491.367927 + 1.12 × 1217.342326 | **9148.363987** |
| TP | g(68.1) = 61 + (68.1 − 180) × 63/360 = 41.4175 → 41; + floor(41 × 0.57) = 23 → 64; others 10 + 5 = 15 | 64 / 15 |
| **ExpectedTpReturn** | 0.99×64 + 4.12×0.99×15 + 0.95×64 + 0.12×0.95×15 | **187.052** |

### Example 4 — Rudra's Storm with Sneak Attack (THF main, dual wield, TA)

WS (W4): ftp [5.0, 10.19, 13.0], replicates false, hits 1, wsc DEX 0.8.
Attacker (given directly): Main **Twashtar R15** (Dagger 128/176), Off **Gleti's Knife R30** (Dagger 144/200) [weapons]. Str 280, Dex 400, Agi 300, Accuracy 1300, AccuracyOffHand 1280, Attack 1350, AttackOffHand 1200, CritRate 15, CritRateOffHand 20, CritDamage 30, WeaponSkillDamage 40, Pdl 0, DamageLimitTrait 26, TpBonusMelee 250, TripleAttack 25, StoreTp 10, TpDelayMain = (176 + 200)/2 × (1 − 0.44) = **105.28**.
Options: `SneakAttack = true`, `ThiefMainJob = true`. tp **1500**, Target A.

| Step | Working | Value |
|---|---|---|
| T | 1500 + 250 | **1750** |
| ftpFirst / ftpOther | 5.0 + 0.75 × 5.19 = 8.8925 / 1 | **8.8925 / 1** |
| WSC | floor(400 × 0.8) | **320** |
| fSTR | ΔSTR 0 → (0+8)/4 = 2 (main R 14, off R 16) | **2** |
| base MainFirst | floor((128 + 2 + 320) × 8.8925) = floor(4001.625) = 4001; + SA floor(400 × 1.0) = 400 | **4401** |
| base MainOther / off | floor(450) / floor((144 + 2 + 320) × 1) | **450 / 466** |
| caps | (3.25 + 26/256) × 1; crit (4.25 + 26/256) | **3.3515625; 4.3515625** |
| Qn main (w 1.35) | s = (0.5 − 0.35) × 1.2 = 0.18; LL = 1; UL = 1.6875; M = 1.34375 → 0.18 + 0.82 × 1.34375 | **1.281875** |
| Qc main (w 2.35) | s = 0; LL = 2.35 × 1176/1024 − 755/1024 = 1.961523438; UL = 2.725 | **2.343261719** |
| Qn off (w 1.2) | s = 0.333; LL = 1.2 × 1176/1024 − 448/1024 = 0.940625; UL = 1.25 × 1.2 = 1.5; M = 1.2203125 → 0.333 + 0.667 × 1.2203125 | **1.146948438** |
| crit | Rudra's Storm has no `critRate` effect → 0, **except** MainFirst forced by Sneak Attack | MainFirst **100**, others **0** |
| hit | MainFirst SA **100**; MainOther 1300 → 225 → **99**; OffHandFirst SA **100**; OffHandOther 1280 → 215 → **95** | |
| MainFirst perSwing | 4401 × (2.343261719 × 1.30) × 1.025 × 1.40 × 1.00 | **19238.332195** |
| MainOther perSwing | 450 × 1.281875 × 1.025 × 0.99 | **585.352195** |
| OffHandFirst / OffHandOther perSwing | 466 × 1.146948438 × 1.025 = 547.839921; × 1.00 / × 0.95 | **547.839921 / 520.447925** |
| counts | TA 25% on each proc point; 1 + 1 + 2 + 2 ≤ 8: MainOther 0.5, OffHandFirst 1, OffHandOther 0.5 | |
| **ExpectedDamage** | 19238.332195 + 0.5 × 585.352195 + 547.839921 + 0.5 × 520.447925 | **20339.072176** |
| TP | g(105.28) = 61 + (105.28 − 180) × 63/360 = 47.924 → 47; + floor(4.7) = 4 → 51; others 10 + 1 = 11 | 51 / 11 |
| **ExpectedTpReturn** | 1.00×51 + 0.5×0.99×11 + 1.00×51 + 0.5×0.95×11 | **112.67** |

Without Sneak Attack (`WsOptions.Default`, same inputs): MainFirst base 4001, crit 0, hit 99 → perSwing 4001 × 1.281875 × 1.025 × 1.40 × 0.99 = **7286.203971**; OffHandFirst hit 95 → 520.447925. **ExpectedDamage = 8359.551956**, ExpectedTpReturn **109.61**.

### Example 5 — Last Stand (ranged, replicating, Fotia Gorget + Belt, True Shot)

WS (W5): ftp [2.0, 3.0, 4.0], replicates true, hits 2, wsc AGI 0.85, weaponType Marksmanship.
Attacker (given directly): Ranged **Fomalhaut R15** (Marksmanship 176/600) [ranged], Ammo **Chrono Bullet** (300/240) [ammo], Fotia Gorget + Fotia Belt. Str 250, Agi 350, RangedAccuracy 1300, RangedAttack 1400, RangedCritRate 10, WeaponSkillDamage 30, WeaponSkillAccuracy 20, Pdl 0, DamageLimitTrait 77 (RNG Damage Limit+ III, S9), TpBonusRanged 750, TrueShot 23, StoreTp 20, FtpBonus 0.1953125.
tp **1300**, Target A.

| Step | Working | Value |
|---|---|---|
| T | 1300 + 750 | **2050** |
| ftpFirst / ftpOther | 3.0 + 0.05 × 1.0 + 0.1953125 = 3.2453125 / replicating | **3.2453125 / 3.2453125** |
| WSC | floor(350 × 0.85) = floor(297.5) | **297** |
| D, R, fSTR2 | 176 + 300 = 476; R = floor(176/9) = 19; ΔSTR = −30 → (−30+13)/2 = −8.5 (lower cap −38) | 476, 19, **−8.5** |
| base (both groups) | floor((476 − 8.5 + 297) × 3.2453125) = floor(2481.041...) | **2481** |
| ratio | 1400/1000 | **1.4** |
| cap | (3.5 + 77/256) × 1 | **3.80078125** |
| Qn | LL = 1.4 × 20/19 − 3/19 = 25/19 = 1.315789474; UL = 1.4; mean | **1.357894737** |
| crit | no `critRate` effect | **0** |
| hit | 1300 + 20 = 1320 → 75 + 160 = 235 → cap 95 | **95** |
| RangedFirst perSwing | 2481 × 1.357894737 × 1.23 × 1.30 × 0.95 | **5117.583510** |
| RangedOther perSwing | 2481 × 1.357894737 × 1.23 × 0.95 | **3936.602700** |
| **ExpectedDamage** | 5117.583510 + 1 × 3936.602700 | **9054.186210** |
| TP | g(600 + 240 = 840) = 161 + 120×24/360 = 169; + floor(169×0.2) = 33 → 202; others 12 | 202 / 12 |
| **ExpectedTpReturn** | 0.95 × 202 + 0.95 × 12 | **203.3** |

### Example 6 — Jishnu's Radiance (ranged crit; missing data)

WS (W6): ftp [1.75, 1.75, 1.75], replicates true, hits 3, wsc DEX 0.8, effect `critRate` byTp **[null, null, null]** (page shows `+?%`).
Attacker (given directly): Ranged **Gandiva R15** (Archery 293/490) [ranged], Ammo **Chrono Arrow** (110/90) [ammo]. Str 240, Dex 330, Agi 360, RangedAccuracy 1350, RangedAttack 1450, RangedCritRate 10, CritDamage 10, WeaponSkillDamage 20, Pdl 0, DamageLimitTrait 77, TpBonusRanged 500, TrueShot 23, StoreTp 20. tp **1000**, Target A.

**(6a) With the data as is:** Status **`MissingData`**, `MissingFields = ["effects[critRate].byTp[0]", "effects[critRate].byTp[1]", "effects[critRate].byTp[2]"]`, no damage.

**(6b) Test-only crit values.** The test builds a copy `ws with { Effects = [critRate byTp (15, 20, 25)] }`. **These three numbers are test fixtures, not BG Wiki values.**

| Step | Working | Value |
|---|---|---|
| T | 1000 + 500 | **1500** |
| fTP | 1.75 (constant), replicating | **1.75 / 1.75** |
| wsCrit | 15 + 0.5 × 5 | 17.5 |
| WSC | floor(330 × 0.8) | **264** |
| D, R, fSTR2 | 293 + 110 = 403; R = 32; ΔSTR = −40 → (−40+13)/2 | 403, 32, **−13.5** |
| base | floor((403 − 13.5 + 264) × 1.75) = floor(1143.625) | **1143** |
| ratio, cap | 1450/1000 = 1.45; (3.25 + 77/256) | 1.45, **3.55078125** |
| Qn | LL = 1.45 × 20/19 − 3/19 = 1.368421053; UL = 1.45 | **1.409210526** |
| Qc | × 1.25 | **1.761513158** |
| crit | dAGI = 100 → +10; floor(10 + 10 + 17.5) = 37 | **37** |
| critMix | 0.63 × 1.409210526 + 0.37 × 1.761513158 × 1.10 | **1.604738487** |
| hit | 1350 → 250 → 95 | **95** |
| RangedFirst perSwing | 1143 × 1.604738487 × 1.23 × 1.20 × 0.95 | **2571.937802** |
| RangedOther perSwing | 1143 × 1.604738487 × 1.23 × 0.95 | **2143.281502** |
| **ExpectedDamage** | 2571.937802 + 2 × 2143.281502 | **6858.500805** |
| TP | g(580) = 149 + 40×20/360 = 151.222 → 151 → + 30 = 181; others 12 | **ExpectedTpReturn 194.75** |

### Example 7 — Evisceration, dual wield (off-hand hits, crits, QA/TA/DA, 8-hit cap)

WS (W7): ftp [1.25, 1.25, 1.25], replicates true, hits 5, wsc DEX 0.5, effect `critRate` [10, 25, 50].
Attacker (given directly): Main **Tauret** (Dagger 125/180), Off **Gleti's Knife R30** (Dagger 144/200). Str 260, Dex 380, Accuracy 1300, AccuracyOffHand 1290, Attack 1300, AttackOffHand 1150, CritRate 15, CritRateOffHand 20, CritDamage 30, WeaponSkillDamage 20, Pdl 5, DamageLimitTrait 26, TpBonusMelee 250, DoubleAttack 10, TripleAttack 30, QuadAttack 5, StoreTp 20, TpDelayMain = (180 + 200)/2 × (1 − 0.35) = **123.5**.
Options: `WeaponSkillPotencyPercent = 50` (Tauret main hand, W7). tp **1000**, Target A.

| Step | Working | Value |
|---|---|---|
| T, fTP | 1250; 1.25 replicating | **1250; 1.25 / 1.25** |
| wsCrit | 10 + 0.25 × 15 | 13.75 |
| WSC | floor(380 × 0.5) | **190** |
| fSTR | ΔSTR −20 → (−20+12)/4 = −2 (R 13 main, 16 off) | **−2** |
| base main / off | floor((125 − 2 + 190) × 1.25) = floor(391.25) / floor((144 − 2 + 190) × 1.25) = floor(415) | **391 / 415** |
| caps | (3.25 + 26/256) × 1.05; crit (4.25 + 26/256) × 1.05 | **3.519140625; 4.569140625** |
| main Qn (w 1.3) / Qc (w 2.3) | s 0.24, LL 1, UL 1.625 → 0.24 + 0.76 × 1.3125 = **1.2375** / LL 1.904101563, UL 2.675 → **2.289550781** | |
| off Qn (w 1.15) / Qc (w 2.15) | s 0.333, LL 0.883203125, UL 1.45 → **1.111123242** / LL 1.731835938, UL 2.525 → **2.128417969** | |
| dDEX | 380 − 260 = 120 → +15 | 15 |
| crit main / off | floor(15 + 15 + 13.75) = 43 / floor(20 + 15 + 13.75) = 48 | **43 / 48** |
| critMix main | 0.57 × 1.2375 + 0.43 × 2.289550781 × 1.30 | **1.985233887** |
| critMix off | 0.52 × 1.111123242 + 0.48 × 2.128417969 × 1.30 | **1.905916902** |
| hit | MainFirst 1400 → 275 → **99**; MainOther 1300 → 225 → **99**; off 1290 → 220 → **95** | |
| multi-attack per proc | q 0.05; t: 0.95 × 0.30 = 0.285; d: 0.95 × 0.70 × 0.10 = 0.0665; P(+0) = 0.5985 | |
| counts with the 8 cap | 5 WS + 1 off = 6, room for 2: main extras = min(e,2); off extras = min(e, room left). MainOther = 4 + 0.0665 + 2×0.285 + 2×0.05 = **4.7365**; OffHandFirst **1**; OffHandOther = 0.5985 × 0.7365 + 0.0665 × 0.4015 = **0.467495** | |
| MainFirst perSwing | 391 × 1.985233887 × 1.025 × 1.20 × 1.50 × 0.99 | **1417.816422** |
| MainOther perSwing | 391 × 1.985233887 × 1.025 × 1.50 × 0.99 | **1181.513685** |
| OffHand perSwing | 415 × 1.905916902 × 1.025 × 1.50 × 0.95 | **1155.289396** |
| **ExpectedDamage** | 1417.816422 + 4.7365 × 1181.513685 + 1.467495 × 1155.289396 | **8709.437402** |
| TP | g(123.5) = 51.1125 → 51 → + 10 = 61; others 12 | 61 / 12 |
| **ExpectedTpReturn** | 0.99×61 + 4.7365×0.99×12 + 0.95×61 + 0.467495×0.95×12 | **179.939063** |

### Example 8 — Hit rate and pDIF at their caps

Example 1's attacker, WS, options and tp, against **Target B** (Defense 300, Evasion 500, Vit 120).

| Step | Working | Value |
|---|---|---|
| fSTR | ΔSTR = 210 → 53.5, capped at R + 8 = 26 | **26** |
| base MainFirst / MainOther | floor((166 + 26 + 290) × 11.15265625) = floor(5375.58) / 482 | **5375 / 482** |
| ratio | 1500/300 | **5** |
| Qn | LL = 5 − 0.375 = 4.625 > cap → every draw capped | **3.794140625** (= cap) |
| hit | 1360 → 75 + 430 = 505 → **99**; 1260 → 455 → **99** | |
| MainFirst perSwing | 5375 × 3.794140625 × 1.025 × 1.45 × 1.15 × 0.99 | **34507.762043** |
| MainOther perSwing | 482 × 3.794140625 × 1.025 × 1.15 × 0.99 | **2134.112758** |
| **ExpectedDamage** | 34507.762043 + 1.4 × 2134.112758 | **37495.519904** |

**8b — partly capped**, against Target B′ (Defense 400): ratio 3.75; LL 3.375, UL 4.125; pHigh = (4.125 − 3.794140625)/0.75 = 0.441145833; pMid = 0.558854167, mid mean 3.5845703125; **Qn = 3.677021383**. MainFirst perSwing **33442.560896**, MainOther **2068.236003**, **ExpectedDamage 36338.091301**.

### Example 9 — Statuses

| Call | Result |
|---|---|
| Atonement (any inputs) | `Unsupported`, no numbers |
| Spirits Within | `Unsupported` |
| Starlight (`kind: none`) | `NoDamage`, ExpectedDamage 0 |
| Aeolian Edge (`kind: magical`) | `NotPhysical` |
| Onslaught (ftp null, W11) | `MissingData`, `MissingFields` = `["ftp[0]", "ftp[1]", "ftp[2]"]` |
| Savage Blade with Chango (Great Axe) in Main | `WeaponMismatch` |
| Last Stand with no Ammo | `WeaponMismatch` |
| any WS with tp 999 or 3001 | `ArgumentOutOfRangeException` |

**Count:** 15 cases (1, 2, 2b, 3, 4, 4-no-SA, 5, 6a, 6b, 7, 8, 8b, and Example 9 as one test per row = 8, of which the exception row is one test with two values). §6 has **12 numeric cases and 8 status cases**.

---

## 7. API surface

Namespace `FFXIGearOptimizer.Engine.WeaponSkills`. All types immutable.

```csharp
public enum WsKind { Physical, Magical, Hybrid, None }
public enum WsEffectType { CritRate, Accuracy, AttackMultiplier, DefenseIgnored, Other }
public sealed record WsEffect(WsEffectType Type, IReadOnlyList<decimal?> ByTp);           // 3 values

public sealed record WeaponSkill(
    string Name, string WeaponType, string Url, int Revid, WsKind Kind, bool Ranged,
    IReadOnlyList<decimal?> Ftp, bool? FtpReplicates, int? Hits,
    IReadOnlyDictionary<string, decimal>? Wsc,            // "STR".."CHR" → fraction; null when the data has null
    IReadOnlyList<WsEffect> Effects, IReadOnlyList<string> Flags, string Notes);

public sealed class WeaponSkillCatalog
{
    public static WeaponSkillCatalog Load(string path);     // data/rebuilt/weaponskills.json
    public WeaponSkill? Find(string name);                  // ordinal, case-insensitive
    public IReadOnlyList<WeaponSkill> All { get; }
}

public sealed record WsWeapon(string SkillType, int Damage, int Delay);

public sealed record WsAttacker
{
    public static WsAttacker From(PlayerStats stats, GearSet gear);   // §2.2
    // init-only members, exactly as §2.2:
    public int Str, Dex, Vit, Agi, Int, Mnd, Chr { get; init; }
    public WsWeapon? MainWeapon, OffWeapon, RangedWeapon, Ammo { get; init; }
    public int MainHandSkill, Accuracy, AccuracyOffHand, RangedAccuracy, Attack, AttackOffHand, RangedAttack { get; init; }
    public int CritRate, CritRateOffHand, RangedCritRate, CritDamage { get; init; }
    public int WeaponSkillDamage, WeaponSkillAccuracy, Pdl, DamageLimitTrait { get; init; }
    public int TpBonusMelee, TpBonusRanged, DoubleAttack, TripleAttack, QuadAttack { get; init; }
    public int StoreTp, ConserveTp, TrueShot { get; init; }
    public decimal TpDelayMain, FtpBonus { get; init; }
    public IReadOnlyDictionary<string, decimal> WscBonus { get; init; }   // default empty
}

public sealed record WsOptions
{
    public static WsOptions Default { get; }
    public bool SneakAttack, TrickAttack, ThiefMainJob, Assassin, MightyStrikes, Sharpshot { get; init; }
    public decimal SneakTrickStatMultiplier { get; init; } = 1.0m;
    public int? AttackerLevel { get; init; }
    public decimal WeaponSkillPotencyPercent { get; init; }
}

public enum WsStatus { Ok, Unsupported, NoDamage, NotPhysical, MissingData, WeaponMismatch }
public enum WsHitGroupKind { MainFirst, MainOther, OffHandFirst, OffHandOther, RangedFirst, RangedOther }

public sealed record WsHitGroup(
    WsHitGroupKind Kind,
    decimal ExpectedCount,          // expected swings in this group
    decimal Ftp,
    int BaseDamage,                 // §4.5 incl. SA/TA bonus
    int HitRate,                    // percent, after caps / SA-TA
    int CritRate,                   // percent
    decimal Ratio,                  // cRatio (after attack multiplier, defense ignored, level correction)
    decimal PdifNonCrit,            // Qn, capped, before the 1.025 randomizer
    decimal PdifCrit,               // Qc (melee) or Qn × 1.25 (ranged), before crit damage
    decimal DamagePerLandedHit,     // §4.11 "landed"
    decimal DamagePerSwing,         // landed × hit rate
    decimal ExpectedDamage);        // ExpectedCount × DamagePerSwing

public sealed record WsResult(
    WsStatus Status,
    string? Message,
    IReadOnlyList<string> MissingFields,      // empty unless MissingData
    int EffectiveTp,                          // 0 unless Ok
    decimal FtpFirstHit, decimal FtpOtherHits,
    int Wsc,
    IReadOnlyList<WsHitGroup> HitGroups,      // groups with ExpectedCount 0 are omitted; empty unless Ok
    decimal ExpectedSwings,
    decimal ExpectedDamage,                   // 0 unless Ok
    decimal ExpectedTpReturn,
    decimal ExpectedConserveTp);

public static class WeaponSkillCalculator
{
    public static WsResult Physical(PlayerStats player, GearSet gear, EnemyStats enemy,
                                    WeaponSkill ws, int tp, WsOptions? options = null);   // = Physical(WsAttacker.From(player, gear), …)
    public static WsResult Physical(WsAttacker attacker, EnemyStats enemy,
                                    WeaponSkill ws, int tp, WsOptions? options = null);
}
```

- Pure functions, no I/O. `options == null` means `WsOptions.Default`.
- The hot path (optimizer) calls `Physical` thousands of times: no LINQ or allocation beyond the result and its group list; `WsAttacker.From` may be cached per gear set by the caller.
- Tests (xUnit, `WeaponSkillCalculatorTests.cs`): every §6 case asserts every bold value of its table plus the group `ExpectedCount`, `BaseDamage`, `HitRate`, `CritRate`, `PdifNonCrit`, `DamagePerSwing`; one `WsAttacker.From` test reproduces the Example 2 and Example 3 attacker values from spec 01 §6 (d) and (e) gear; a catalog test checks all 220 entries load and that every `physical` entry without nulls returns `Ok` for its own weapon type with a neutral attacker.

---

## 8. Assumptions and contradictions

Contradictions between BG Wiki pages are marked **(C)** and quote both passages.

- **[A1] Expected value, no random floors.** S3 gives `avgDMG = floor(floor((DMG+fSTR) × avgPDIF) × (1 + Randomizer%/2))`. The engine floors only deterministic values (WSC, base damage, attack', defense', hit/crit rates, TP) and multiplies expected pDIF without floors. Difference < 1 damage per hit.
- **[A2] Mean of the capped draw.** S3's `avgPDIF` middle term is `((pDIFmax − pDIFmin)/2) + pDIFmin` weighted by `(1 − sRatio − lowCap% − highCap%)`. Read with pDIFmax/pDIFmin as the **capped** bounds (otherwise the formula exceeds the cap). §4.9.4 `M` is the exact clamped-uniform mean; it equals S3's whenever no cap is hit.
- **[A3] Spike weighting.** `Q = s + (1 − s)·M`. S3 subtracts sRatio, lowCap% and highCap% from one total; the two agree whenever s > 0 (0.5 < w < 1.5, where neither cap is reachable).
- **[A4] (C) Lower limit below wRatio 0.38.** S3 LL table: "0 ≤ wRatio < 0.38 | 0"; S3 average section: lowCap% must be found by comparing "to the uncapped lower equation (wRatio)*(1176/1024)-(448/1024) for values below 0.38 wRatio". The engine uses the uncapped line clamped to 0 by `M` (average section).
- **[A5] (C) Upper-limit slope.** S3 UL table: "1.5 ≤ wRatio | wRatio + 0.375"; same page, later: Motenten "used pDIFmax = 1.023 which he got from his updated upper limit equation of pDIF = wRatio + 0.25". The table (wRatio + 0.375, and wRatio + 0.3 in [0.7, 1.2)) is used.
- **[A6] (C) Great Katana cap.** S3: "H2H and Great Katana qRatio caps at 3.5 for non-crits"; S9: "Great Katana non-critical hits start at a pDIF cap of 3.6. A Samurai with the Damage Limit+ II trait will have a new pDIF cap of 3.8". S3 (3.5 / 4.5) is used. **Needs review.**
- **[A7] Damage Limit+ exact.** S9 gives "+26/256 (~0.1)" etc.; S3's table uses the rounded 0.1/0.2/…. The exact /256 value is used.
- **[A8] PDL.** `(base + DL) × (1 + PDL/100)` for crit and non-crit, melee and ranged. S3 says PDL sources "are multiplicative with this limit"; it does not show a crit or ranged example.
- **[A9] Ranged limits cross above cRatio 3.** S3's ranged LL `cRatio×(20/19) − (3/19)` exceeds UL `cRatio` once cRatio > 3. The draw is taken between the smaller and the larger; both are near the caps (3.25/3.5) there.
- **[A10] Ranged crit damage.** S3: ranged crit pDIF = normal × 1.25, "bypasses the cap". Crit Damage (S4/S5) is also applied to ranged WS crits; S5 says only "melee hits and weaponskills". Dead Aim is not applied (S4: "not including weapon skills").
- **[A11] True Shot / distance.** True Shot always applies (player at the proper distance); S29 gives no penalty numbers, so no distance penalty is modelled.
- **[A12] (C) Level correction.** S3: "cRatio = Ratio − (target's level − attacker's level) × 0.05"; S6: "dLVL = Attacked Monster's Level − Attacking Player's Level"; S27: "(85 + 1 − 95) = −9 or a differential of 9" and corrections apply "when an enemy is two levels higher". S27's form (one level of grace) is used for both pDIF and hit rate. S27 also says it "Reduces Attack and physical damage limit … −5% Melee pDIF per level" — the cap reduction has no formula and is not modelled; S3's ratio penalty is. **Needs review.**
- **[A13] First-hit accuracy.** S10 says "~+100"; exactly +100 is used, on the first main-hand swing only (not the off-hand hit, which is an "additional swing").
- **[A14] Floors on TP-scaled effects.** Accuracy from TP floored; attack' = floor(Attack × multiplier); defense' = floor(Defense × (1 − ignored)). BG Wiki states no rounding.
- **[A15] Crit integers.** Total crit rate floored after summing (S4 "only takes whole number values"), clamped 0…100; negative dDEX/dAGI give 0 (S4 tables start at 0).
- **[A16] Ranged crit base.** `CritRate − Main[Crit Rate]`. Spec 01 puts the main weapon's crit in `CritRate`; S4's ranged list (base, gear, merits, buffs, WS, dAGI) has no main-weapon term. Fencer crit stays (S37).
- **[A17] Sneak/Trick Attack.** S11: "This critical will apply only to the first hit of physical or hybrid Weapon Skills that do not normally Critical Hit." Read as: the forced crit applies to the first hit of every physical WS (a crit-by-TP WS's first hit is also forced). The THF stat bonus uses one caller multiplier (S11/S12 list gear at 1.1–1.30 and "+1%" per job point but not how they combine). SA and TA together add both stats.
- **[A18] Mighty Strikes** forces crits on all melee WS swings, including WSs without a crit effect (S33 "Stacks with any physical Weapon Skill"); ranged swings are unaffected.
- **[A19] Multi-attack scope.** Only QA/TA/DA on the first main-hand and off-hand swing; OA (S17: WSs only under Mythic AM3), Virtue/Follow-up, Zanshin/Hasso not modelled; ranged WSs get no multi-attack and no Double/Triple Shot.
- **[A20] 8-hit cap order.** BG Wiki gives the cap, not which swings are lost. Order used: WS hits, off-hand hit, main extras, off-hand extras.
- **[A21] (C) Hand-to-Hand.** S21: "For Hand-to-Hand weapons, the Weapon Damage is the number listed on the weapon +3"; S30: "Base Hand-to-Hand damage is calculated simply by multiplying Hand-to-Hand skill by 0.11 and adding 3 … The Damage and Delay on Hand-to-Hand weapons indicate the amount of Damage and Delay added to the base damage". S30 is used: D = Damage + 3 + floor(MainHandSkill × 0.11) (S30's "every 9 skill points" is read as the 0.11 multiplier, floored). The second fist gives one off-hand swing in WSs, using main-hand numbers and the 99 cap (S14/S15 "each fist"; no BG Wiki page states the WS off-hand fist hit outright). **Needs review;** no §6 example uses H2H.
- **[A22] fSTR not rounded.** S8 calls the table an "approximation" and gives no rounding; exact quarters (halves for fSTR2) are kept until the base-damage floor.
- **[A23] Weapon Rank** is computed from DMG (S23). The item data's `Rank` key is the augment rank (R0…R30) and is ignored.
- **[A24] Gear WSC.** `WSC: [attr, pct]` adds `pct/100` to that attribute's WSC fraction inside the single floor (S38 "Adds a 10% DEX Modifier to any WS (including Ranged)").
- **[A25] Gear fTP.** Only the raw `ftp` key (Fotia Gorget/Belt) is read. Element-matched Elemental Gorgets/Belts are not in the data.
- **[A26] TP Bonus eligibility.** S2: "Equipping Fomalhaut in the ranged slot will grant TP Bonus to Marksmanship Weapon Skills only" and main-hand TP Bonus weapons work only for their own WSs. Spec 01 §4.9 counts Ranged-slot TP Bonus for every WS; this spec subtracts it for melee WSs and subtracts the main weapon's for ranged WSs. Augmented exceptions (Magian/Odyssey/Unity) are not distinguishable in the data and are not modelled. **Spec 01 conflict, needs review.**
- **[A27] WS potency** is a caller option; `notes` are not parsed. It multiplies every swing.
- **[A28] WSD** (gear + gifts) is first-swing only. The "all hits" WSD sources of S1 (DRG trait, Overwhelm, Building Flourish) are not in `PlayerStats` and are not modelled.
- **[A29] Independent swings.** A missed first hit does not cancel later hits (no BG Wiki statement).
- **[A30] Ranged hit-rate floor** 20% (S6 states it for melee only).
- **[A31] TP return.** Store TP also applies to the 10-TP swings; "first hit" full TP is earned only if that swing lands; haste does not change TP delay (S13); Conserve TP mean 105 (uniform 10…200, S34); Fotia's "TP not depleted +1%" is not modelled.
- **[A32] Randomizer** 1.025 applies to every melee swing, crits included (S3 describes it for "final damage"); none for ranged.
- **[A33] Hybrid WSs** return `NotPhysical` although their physical part follows this spec (S1).
- **[A34] Jishnu's Radiance** crit-by-TP is `?` on W6, so it reports `MissingData`; Example 6b uses test fixtures.
- **[A35] Path by weapon type.** `ranged: true` with a melee `weaponType` (Bora Axe, Mistral Axe) uses the melee path with the main weapon. **Needs review.**
- **[A36] Ranged WS needs ammo** for Archery/Marksmanship ("ammunition permitting", W5/W6); without it `WeaponMismatch`.
- **[A37] Off-hand cap class and fSTR** use the off-hand weapon's own class and Weapon Rank.
- **[A38]** Only `critRate`, `accuracy`, `attackMultiplier`, `defenseIgnored` effects are read; `other` effects never block a result.
- **[A39] Attack multiplier** (`atkmod`/TP attack) applies to the off-hand attack too.

### Data notes (for whoever maintains `data/`)

- `weaponskills.json` Blade: Shun `attackMultiplier` [1.0, 2.0, 3.0] comes from W3 "+0% / +100% / +200%", all marked `{{verification}}` on the page.
- Fotia Gorget/Belt are stored with `Weapon Skill Accuracy 10`; S26 says "This is not Weapon Skill Accuracy either … These items affect Magical WS accuracy as well". For physical WSs the effect is the same.

## 9. Errata

Errata override the text above them. Added 2026-12-02 from the first implementation review.

- **P1 (§7 `WsHitGroup.Ratio`, §4.9.1).** When `defense' ≤ 0` the ratio is treated as +∞: `Ratio` reports `decimal.MaxValue`, and `PdifNonCrit`/`PdifCrit` equal their caps (ranged: the cap and the cap × 1.25). Tested.
- **P2 (§3 step 5, ammunition).** `Ammo` must be ammunition for the ranged weapon: item `Type` `Arrow` for a bow (Archery), `Bullet` for a gun and `Bolt` for a crossbow (Marksmanship); otherwise the status is `WeaponMismatch`. Throwing WSs need no ammo check beyond §3.
- **P3 (§4.6, multi-attack on WS).** The §4.6 quote joins two separate BG Wiki bullets; read them as two statements. **[A40]** Multi-attack can proc only on the first main-hand swing and the first off-hand swing (one proc point per hand, at most 2 per WS). BG Wiki states the 2-per-WS maximum and the per-hand chance, not which swing; this is the reading consistent with S13. Behaviour unchanged.
- **P4 (§8, crit-by-TP).** **[A41]** S4 says some crit-by-TP WSs (Blade: Rin) ignore base and gear Critical Hit Rate; the page names no full list, so every crit-by-TP WS uses the full rate. Needs review when Blade: Rin's data is complete.
- **P5 (§6, count).** **Count:** 20 tests: 12 numeric cases (1, 2, 2b, 3, 4, 4-no-SA, 5, 6a, 6b, 7, 8, 8b) and 8 status tests (Example 9, one per row; the TP row is one theory with the values 999 and 3001).
- **P6 (§7, asserting values).** Bold values that are not members of `WsResult`/`WsHitGroup` are asserted through `internal` helpers (InternalsVisibleTo) or through the downstream values that depend on them; the public API is not widened for tests.
- **P7 (§4.3, effects).** At most one effect per type exists per WS. A catalog test asserts that no `weaponskills.json` entry has two effects of the same type.
- **P8 (tests).** These §4 rules each get a hand-computed test: Hand-to-Hand `D = Damage + 3 + floor(MainHandSkill × 0.11)` and `R = floor((Damage + 3)/9)`; the second fist as an off-hand group using main-hand accuracy, attack, crit base and the 99 hit cap, with its own multi-attack proc; the halved H2H TP delay; the `accuracy` effect (`floor(value)` on every hit); `defenseIgnored` (`floor(Defense × (1 − defIgn))`); `defense' ≤ 0` per P1; and an off-hand weapon whose Weapon Rank differs from the main hand's, so the off-hand fSTR cap is checked.
- **P9 (§7 and [A33], physical part of hybrid WSs; revised 2026-12-02 after the spec 05 review).**
  - `Physical(...)` is unchanged: a `kind: hybrid` WS still returns `NotPhysical` there, so a caller never mistakes the physical part for the whole WS.
  - New: `public static WsResult PhysicalPartOfHybrid(...)` on `WeaponSkillCalculator`, with the same parameters as `Physical(...)`. It runs the same status gate except step 4 (it returns `NotPhysical` only for `kind: magical`; a `kind: physical` WS also returns `NotPhysical` here), then computes every §4 rule for the hybrid's physical hits exactly as for a physical WS, and returns status `Ok`.
  - `WsResult` gains two public read-only members, set whenever the status is `Ok` (from either method): `FirstHitRate` (decimal, 0–1), the expected hit rate of the first hit, and `FirstHitBaseTimesPdif` (decimal), the first hit's expected `base × pDIF` (crit-weighted, before WSD). "First hit" is the first main-hand hit for a melee WS and the first ranged hit for a ranged WS (the ranged hybrids Flaming Arrow and Hot Shot).
  - Spec 05 builds its `HybridPhysicalPart` from this result (spec 05 errata).
- **P10 (P2 when the item `Type` is missing).** Most ammo and many Marksmanship weapons in the export have no `Type`. Then: the ammo kind is the last word of its name (`Arrow`, `Bullet`, `Bolt`); an untyped Archery weapon is a bow; an untyped Marksmanship weapon accepts a `Bullet` or a `Bolt`. Ammo whose kind cannot be told this way is `WeaponMismatch`. `PhysicalPartOfHybrid` returns the same `NoDamage`/`Unsupported` statuses as `Physical` for `kind: none` and the Unsupported WSs.

- **P11 (§3 item 6, §8 A34; side-by-side check).** Missing *effect* values no longer block the WS. If `ftp[i]`, `ftpReplicates`, `hits` or `wsc` is null → `MissingData` as before. If only an effect value (`effects[<type>].byTp[i]` of type `critRate`, `accuracy`, `attackMultiplier` or `defenseIgnored`) is null — BG Wiki shows "?" for it, e.g. [Vorpal Blade](https://www.bg-wiki.com/ffxi/Vorpal_Blade) rev 741021 "|100TP=+{{question}}%" — compute with that effect at its neutral value (crit rate +0, accuracy +0, attack ×1.0, defense ignored 0), keep `Status = Ok`, and add warning `UnknownEffect:<field>` for each null field. This also applies to Jishnu's Radiance (which previously returned MissingData).
- **P12 (§4.5 step 2, [A21]; side-by-side check).** Hand-to-Hand gets **no extra off-hand WS hit**: the WS's listed number of hits already includes the second fist (the listed hits after the first alternate to the off-hand fist, using the main weapon's numbers). Replace "and also for Hand-to-Hand (the second fist, using the main weapon's numbers)" accordingly; Dual Wield's extra off-hand hit applies only when `OffWeapon != null`. [A21]'s fist clause is resolved by this. Citations: [Asuran Fists](https://www.bg-wiki.com/ffxi/Asuran_Fists) rev 740989 "Delivers an attack comprised of eight hits"; [Dual Wield](https://www.bg-wiki.com/ffxi/Dual_Wield) rev 753673 "subject to the global limit of 8 hits per attack round" — an eight-hit WS plus a fist hit would exceed it. The H2H weapon damage +3 and base damage + skill × 0.11 rules are unchanged. Update every H2H worked example and test (expected number of WS swings, damage, TP return).
- **P13 (§2.2 `TpBonusMelee`/`TpBonusRanged`, [A26]; spec 01 E18).** Augmented TP Bonus weapons work for every WS ([TP Bonus] rev 774982: "grant their TP Bonus to all Weapon Skills, even those performed with a different weapon"). With `anyHand` = spec 01's `tp_bonus_any_hand.json`: `TpBonusMelee = stats[TPBonus] − (Ranged ∈ anyHand ? 0 : Ranged[TP Bonus])` and `TpBonusRanged = stats[TPBonus] − (Main ∈ anyHand ? 0 : Main[TP Bonus])`. An any-hand Sub's TP Bonus is already in `stats[TPBonus]` (E18), so it counts for melee and ranged WSs. "All sources of TP Bonus are additive" and effective TP stays capped at 3000 (§4.1). This closes [A26]'s "augmented exceptions … not modelled". **Worked check:** Savage Blade, 1000 TP, Main Naegling, Sub Thibron, Moonshade Earring: `TpBonusMelee` = 1250, `T = min(3000, 1000 + 1250)` = **2250** (before E18: 1250).
- **P14 (§7 `WsHitGroup`, §4.9; added 2026-12-15).** Add a last member `bool AttackCapped` to `WsHitGroup`: true when more attack (a higher `cRatio`) cannot raise that group's expected damage, because every pDIF draw is already at its cap. A caller uses it to tell a player that attack buffs and defense-down debuffs no longer help ("If … greater than the cap … set to the cap value", S3). With `a` the lower end of the uniform draw and `C` the cap of §4.9.3:
  - **Melee:** true when the spike is 0 and `LL(cRatio) ≥ capNonCrit` **and** `LL(cRatio + 1) ≥ capCrit` (§4.9.4 LL table). Both are needed: with PDL the crit cap is more than `capNonCrit + 1`, so crits can still grow after non-crits stop.
  - **Ranged:** true when `min(LL, UL) ≥ capNonCrit` (§4.9.5). Ranged crits are `Qn × 1.25`, so they cap with `Qn`.
  - **`defense' ≤ 0`** (P1): true.
  - Groups of the physical part of a hybrid WS (P9) carry it the same way. It changes no damage value.
  - **Worked check** (1H, `DamageLimitTrait` 0): with PDL 0, `capNonCrit` 3.25 and `capCrit` 4.25. `cRatio` **3.625** → LL 3.25 and LL(4.625) 4.25 → **true**; `cRatio` **3.6** → LL 3.225 < 3.25 → **false**. With PDL 10, `capNonCrit` 3.575 and `capCrit` 4.675. `cRatio` **4.0** → LL 3.625 ≥ 3.575, but LL(5.0) 4.625 < 4.675 → **false**; `cRatio` **4.05** → LL(5.05) 4.675 → **true**.
- **P15 (§2.5 `WsOptions`, §4.5, §4.8, §4.10; added 2026-12-17).** Climactic Flourish (DNC). Source **S40** [Climactic Flourish](https://www.bg-wiki.com/ffxi/Climactic_Flourish) rev 752283; gear wording from [Maculele Tiara +3](https://www.bg-wiki.com/ffxi/Maculele_Tiara_%2B3) rev 728782.
  - **Options.** Add two members to `WsOptions`: `bool ClimacticFlourish` (default false; the ability is active) and `decimal ClimacticDamagePercent` (default 0, ≥ 0; the gear bonus, e.g. 31 for Maculele Tiara +3, 20 for Charis Tiara +2). Whether the player may use the ability (DNC main) is the caller's concern, as `ThiefMainJob` is for Sneak Attack.
  - **Forced crit (§4.8).** Melee `MainFirst` only, any physical WS, including one with no `critRate` effect: c = **100**. S40: "Works on the first hit of any [[Weapon Skills]]"; "If stacked with [[Weapon Skills]], only the first hit will be forced to critical". Ranged WSs are unaffected.
  - **No accuracy effect (§4.7).** `MainFirst` keeps its normal hit rate; S40 lists no accuracy bonus (unlike Sneak Attack's S11).
  - **CHR bonus (§4.5).** Add `floor(Chr × 0.5)` to `MainFirst` `base` **after** the fTP floor, the same place as the Sneak Attack DEX bonus. S40: "a base damage bonus equal to 50% of your CHR"; "Bonus damage is added outside of the WSC term".
  - **Gear bonus (§4.10, §4.11).** `MainFirst` `landed` gains one more factor `× (1 + ClimacticDamagePercent/100)`, separate from `cdf`. S40: "Forced hits receive damage +31%." (Maculele Tiara +3); "the bonus is unique from the [[Critical Attack Bonus]] term."
  - **With Sneak Attack.** S40 names Climactic Flourish, Striking Flourish, Ternary Flourish and Sneak Attack and says they "are mutually exclusive, so the four cannot be combined". `ClimacticFlourish` with `SneakAttack` true → `ArgumentException`. S40 does not name Trick Attack, so `ClimacticFlourish` with `TrickAttack` is allowed and both apply.
  - The bonus applies only while `ClimacticFlourish` is true ("Forced hits receive damage", S40).
  - It changes nothing else: other swings, TP return rules and `MightyStrikes` (all hits already crit) are unchanged. For the physical part of a hybrid WS (P9), the forced crit and the CHR bonus apply to `MainFirst`; the gear bonus does not enter `FirstHitBaseTimesPdif` (spec 05 G5 takes it "before WSD and any other multiplier after pDIF"), so the magical part does not get it.
  - **Worked check** (Example 4 inputs, Chr **250**, options `ClimacticFlourish = true`, `ClimacticDamagePercent = 31`, no Sneak Attack, `ThiefMainJob = false`): base MainFirst 4001 + floor(250 × 0.5) = **4126**; MainFirst crit **100**, hit **99**; MainFirst perSwing 4126 × (2.343261719 × 1.30) × 1.025 × 1.40 × 1.31 × 0.99 = **23391.160287**; MainOther **585.352195**; OffHandFirst hit 95 → **520.447925**; OffHandOther **520.447925**. **ExpectedDamage = 23391.160287 + 0.5 × 585.352195 + 520.447925 + 0.5 × 520.447925 = 24464.508272**, ExpectedTpReturn **109.61**. With `ClimacticFlourish` and `SneakAttack` both true → `ArgumentException`; with `TrickAttack` instead, no exception.
