# Spec 06 — Melee auto-attack round and TP gain (expected values)

Functional specification (no code). Given a player's stats (spec 01, with buffs from spec 02), the enemy's stats after debuffs (spec 03), the equipped weapons and the buff effects, compute the **expected** result of one melee auto-attack round: delay and seconds per round, expected swings and landed hits per hand, expected damage per hit and per round, TP per hit and per round, and rounds and seconds to reach a TP target. Every rule cites a BG Wiki page; where BG Wiki is silent or contradicts itself the chosen reading is listed in section 8 and marked **[M#]** where used.

This spec does not depend on spec 04 (physical weapon skills). It defines its own melee pDIF, crit and hit-rate rules for auto-attacks.

Out of scope: ranged auto-attack (`/ra`), pets, enmity, weapon skills, level correction ([M2]), and the damage extras listed in [M16].

## 1. Sources

All pages read 2026-12-02 through `api.php?action=parse&prop=wikitext|revid`. "rev" is the returned revision id.

| # | Page | URL | rev |
|---|------|-----|-----|
| S1 | Delay | https://www.bg-wiki.com/ffxi/Delay | 655617 |
| S2 | Attack Speed | https://www.bg-wiki.com/ffxi/Attack_Speed | 782546 |
| S3 | Dual Wield | https://www.bg-wiki.com/ffxi/Dual_Wield | 753673 |
| S4 | Martial Arts | https://www.bg-wiki.com/ffxi/Martial_Arts | 733372 |
| S5 | Double Attack | https://www.bg-wiki.com/ffxi/Double_Attack | 778573 |
| S6 | Triple Attack | https://www.bg-wiki.com/ffxi/Triple_Attack | 712391 |
| S7 | Quadruple Attack | https://www.bg-wiki.com/ffxi/Quadruple_Attack | 746690 |
| S8 | Occasionally Attacks X Times (page "Occasionally Attacks Twice" redirects here; "Occasionally Attacks" does not exist) | https://www.bg-wiki.com/ffxi/Occasionally_Attacks_X_Times | 741582 |
| S9 | Category:Multi-Attack (page "Multi-Attack" redirects here) | https://www.bg-wiki.com/ffxi/Category:Multi-Attack | 741281 |
| S10 | Kick Attacks | https://www.bg-wiki.com/ffxi/Kick_Attacks | 722342 |
| S11 | Daken | https://www.bg-wiki.com/ffxi/Daken | 764521 |
| S12 | Zanshin | https://www.bg-wiki.com/ffxi/Zanshin | 775984 |
| S13 | Store TP | https://www.bg-wiki.com/ffxi/Store_TP | 746863 |
| S14 | Tactical Points | https://www.bg-wiki.com/ffxi/Tactical_Points | 781912 |
| S15 | PDIF | https://www.bg-wiki.com/ffxi/PDIF | 758336 |
| S16 | Critical Hit Rate | https://www.bg-wiki.com/ffxi/Critical_Hit_Rate | 761045 |
| S17 | Hit Rate | https://www.bg-wiki.com/ffxi/Hit_Rate | 696882 |
| S18 | Accuracy | https://www.bg-wiki.com/ffxi/Accuracy | 587627 |
| S19 | FSTR | https://www.bg-wiki.com/ffxi/FSTR | 670960 |
| S20 | Base Damage | https://www.bg-wiki.com/ffxi/Base_Damage | 180134 |
| S21 | Weapon Base Damage | https://www.bg-wiki.com/ffxi/Weapon_Base_Damage | 351793 |
| S22 | Weapon Rank | https://www.bg-wiki.com/ffxi/Weapon_Rank | 689647 |
| S23 | Category:Hand-to-Hand | https://www.bg-wiki.com/ffxi/Category:Hand-to-Hand | 778357 |
| S24 | Crit. Atk. Bonus (page "Critical Attack Bonus" redirects here) | https://www.bg-wiki.com/ffxi/Crit._Atk._Bonus | 766074 |
| S25 | Damage Limit+ (page "Physical Damage Limit" redirects here) | https://www.bg-wiki.com/ffxi/Damage_Limit%2B | 736540 |
| S26 | Blitzer's Roll | https://www.bg-wiki.com/ffxi/Blitzer%27s_Roll | 766788 |
| S27 | Mighty Strikes | https://www.bg-wiki.com/ffxi/Mighty_Strikes | 709512 |
| S28 | Hasso | https://www.bg-wiki.com/ffxi/Hasso | 752340 |
| S29 | Footwork | https://www.bg-wiki.com/ffxi/Footwork | 752301 |
| S30 | Category:Shurikens (page "Shurikens" redirects here) | https://www.bg-wiki.com/ffxi/Category:Shurikens | 613419 |
| S31 | Level Difference Penalty | https://www.bg-wiki.com/ffxi/Level_Difference_Penalty | 758051 |
| S32 | Anch. Gaiters +3 (page "Anchorite's Gaiters +3" redirects here) | https://www.bg-wiki.com/ffxi/Anch._Gaiters_%2B3 | 738694 |

Raw page caches: `tools-scratch/spec06/*.json`.

## 2. Inputs

### 2.1 From spec 01 (`PlayerStats`, already including spec 02 buffs)

`STR, DEX, AGI, Accuracy, AccuracyOffHand, Attack, AttackOffHand, RangedAccuracy, RangedAttack, MainHandSkill, HandToHandSkill, HasteTotal, DualWield, DelayOffHand, StoreTP, DoubleAttack, TripleAttack, QuadAttack, CritRate, CritRateOffHand, CritDamage, PDL, DamageLimitTrait, Zanshin, KickAttacks, Daken`, plus the two new stats of 2.4.

- `HasteTotal` is the sum of the three capped haste categories (spec 01 §4.6 and §9 E7), at most 93.75.
- `DelayOffHand > 0` is the signal that the player is dual wielding (spec 01 §4.6: it is `DelayMain` when dual wielding, otherwise 0).
- `CritDamage` is already capped at 100 (spec 01 §4.8; S24 "Caps at +100%").
- `PDL` is a percent (e.g. 13 = +13%). `DamageLimitTrait` is the numerator over 256 (26, 51, 77, 102, 128; S25).

### 2.2 From the gear (`MeleeLoadout`)

| Field | Source |
|---|---|
| `MainJob` | `CharacterBuild.MainJob` (Hasso-Zanshin needs SAM main, 3.7) |
| `Main` | Main item, or null (unarmed) |
| `Sub` | Sub item, used only when the player is dual wielding (2.1) |
| `Ammo` | Ammo item, used only for Daken (3.8) |

From each weapon item: `DMG`, `Delay`, `Skill Type`, and the `OA2` … `OA8` keys (percent chance of attacking that many times, 3.4). Missing OA keys are 0.

**Weapon class** from `Main`'s `Skill Type` (spec 01 §5.3; S15 caps table; S17 hit caps):

| Class | Skill types | pDIF cap non-crit / crit (S15) | Hit cap (S17) |
|---|---|---|---|
| `OneHanded` | Dagger, Sword, Axe, Club, Katana | 3.25 / 4.25 | 99 main hand, 95 off hand |
| `HandToHand` | Hand-to-Hand, or Main empty | 3.5 / 4.5 | 99 both fists |
| `GreatKatana` | Great Katana | 3.5 / 4.5 | 95 |
| `TwoHanded` | Great Sword, Great Axe, Polearm, Staff | 3.75 / 4.75 | 95 |
| `Scythe` | Scythe | 4.0 / 5.0 | 95 |

A Main with a ranged-only or unknown skill type is `ArgumentException`.

### 2.3 From spec 02 (`BuffEffects`)

| Field | Use |
|---|---|
| `MeleeDelayReductionPct` | Blitzer's Roll delay reduction `b` (already capped at 15; S26 "capped at -15%") |
| `AllMeleeHitsCritical` | Mighty Strikes: crit rate 100% on every melee hit (S27 "All melee hits will critical"), not on Daken [M12] |
| `HassoRequiresTwoHanded` | true when Hasso is selected; with SAM main and a two-handed class (`TwoHanded`, `GreatKatana`, `Scythe`) it enables Hasso-Zanshin (3.7) |

Haste is **not** read here: it is already in `PlayerStats.HasteTotal`.

### 2.4 Two stats this spec adds to spec 01

These are additive requirements on spec 01 (new `Stat` members, nothing else changes):

| Stat | Value | Why |
|---|---|---|
| `MartialArts` | `maReduce + G[Martial Arts]` (spec 01 §4.6 terms) when Main is hand-to-hand or empty, else 0 | The hand-to-hand delay is needed before haste for TP (3.1, 3.6); spec 01 only exposes it after haste. |
| `KickAttacksDamage` | `G[Kick Attacks DMG]` | Kick base damage bonus (3.5). On BG Wiki the item text reads `"Kick Attacks" attack +120` (S32), and S10 says this wording is a base-damage boost: "On some pieces of equipment, the base damage boost is listed as 'Increases Kick Attacks attack.'" [M10b] |

### 2.5 `MeleeOptions`

| Member | Default | Rule |
|---|---|---|
| `TargetTP` | 1000 | 0 < value ≤ 3000, else `ArgumentOutOfRangeException` |
| `StartTP` | 0 | 0 ≤ value; if ≥ `TargetTP`, rounds and seconds to target are 0 |
| `DelayPerSecond` | 60 | > 0. S1: "Base Delay ÷ 58.6-60.4 Delay per Second … often rounded to 60" [M14] |

### 2.6 Enemy (`EnemyStats`, spec 03)

`Defense`, `Evasion`, `Vit`, `Agi`. `Defense` must be ≥ 1 (else `ArgumentOutOfRangeException`; the ratio is undefined).

## 3. Rules

Notation: percentages written as numbers (e.g. `DA = 46` means 46%). `p(x) = min(max(x, 0), 100) / 100` turns a percent stat into a probability.

### 3.1 Delay

Let `gh = HasteTotal / 100`, `dw = DualWield / 100`, `b = MeleeDelayReductionPct / 100`, `ma = MartialArts`.

| Case | `BaseDelay` (no reduction) | `ReducedDelay` (DW / MA) | `TpDelay` (per hit, 3.6) | `RoundDelayRaw` |
|---|---|---|---|---|
| One weapon (one- or two-handed) | `D_main` | `D_main` | `D_main × (1 − b)` | `D_main × (1 − b) × (1 − gh)` |
| Dual wield | `D_main + D_sub` | `(D_main + D_sub) × (1 − dw)` | `ReducedDelay / 2 × (1 − b)` | `ReducedDelay × (1 − b) × (1 − gh)` |
| Hand-to-hand / unarmed | `480 + D_main` (`D_main` = 0 unarmed) | `480 + D_main − ma` | `ReducedDelay × (1 − b) / 2` | `ReducedDelay × (1 − b) × (1 − gh)` |

- `RoundDelay = max(RoundDelayRaw, 0.2 × BaseDelay)` — the 80% delay-reduction limit. S2: "there is a general 80% Delay reduction cap … All types of Delay Reduction fall under this cap, from Sword Strap to Martial Arts to Dual Wield"; "you need to determine your % delay by multiplying all your Delay reductions together". S3: "(1 - Dual Wield %) × (1 - Haste %) ≥ 0.2". S26: Blitzer "still contributes to the 80% Delay reduction cap". For H2H, S2: "The 80% Delay reduction cap still applies to your (Base Delay + Weapon Delay)" [M4].
- Dual wield: S3 "(Delay1 + Delay2) × (1 - Dual Wield %) ÷ 2 = New Delay per Hand", "Reduces the combined delay … increasing the frequency of attack rounds". The round is the combined delay: S14's example "317.8/2 delay (2x227 delay Katana with 30% dual wield) … attack rounds of ~5.3 seconds" (317.8 / 60 = 5.297).
- Hand-to-hand: S2 "(480 (Base Delay) + xx (+Weapon Delay) − xx (MA Delay Reduction)) × (1024 − … haste) ÷ 1024". S14: "For Hand to Hand, the TP gain of each fist is calculated using a delay equal to ½ of the total delay".
- Haste enters as `(1 − HasteTotal/100)`, which equals S2's `(1024 − gear − magic − JA) / 1024`.
- Blitzer multiplies as its own factor: S26 "It does not appear to be a part of any other delay reduction term" [M13].
- `SecondsPerRound = RoundDelay / DelayPerSecond`.
- `DelayReduction = 1 − RoundDelay / BaseDelay` (at most 0.80); `DelayReductionUncapped = 1 − RoundDelayRaw / BaseDelay`. `AtDelayCap = RoundDelayRaw < 0.2 × BaseDelay`.
- Relation to spec 01 (for cross-checking only): with `b = 0`, spec 01's `DelayMain` equals `RoundDelay` for one weapon and hand-to-hand, and `RoundDelay / 2` when dual wielding (spec 01 reports delay per hand). This spec uses `RoundDelay` for time.

### 3.2 Swing slots

A round has one or two **slots**, each of which makes 1 to 8 swings (3.4):

| Case | Slots |
|---|---|
| One weapon | `Main` |
| Dual wield | `Main` (main weapon), `OffHand` (sub weapon) — S3, S5 "Has a chance to proc on … each weapon when Dual Wielding" |
| Hand-to-hand | `Main` (first fist), `OffHand` (second fist) — S5 "Has a chance to proc on each fist"; S23 "Jobs with inherent (or subjob-equipped) skill will naturally attack with both hands, whereas jobs with no inherent skill will only attack with only one hand" |

For hand-to-hand the second fist exists only if `HandToHandSkill > 0` [M17]. Both fists use the main-hand `Accuracy`, `Attack`, `CritRate` and hit cap 99 [M7].

Extra attacks: **Kick Attacks** (hand-to-hand only, 3.5), **Zanshin** (one weapon only, 3.7), **Daken** (shuriken in Ammo, 3.8).

### 3.3 Hit rate (S17)

`HitRate(acc, cap) = min(cap, max(20, 75 + floor((acc − Evasion) / 2)))`, an integer percent.

- S17: "Hit Rate (%) = 75 + floor( (Accuracy - Evasion)÷2 ) - 2×(dLVL)"; "The dLVL term only applies in areas with level correction" ([M2]: dLVL = 0); "for melee attacks, hit rate cannot fall below 20%"; reference "Hit rate can only be integer values".
- Caps (S17): 99 for one-handed main hand and for both fists of hand-to-hand; 95 for one-handed off hand and for two-handed weapons. Two-handed includes Great Katana and Scythe [M7].
- `acc` = `Accuracy` for the main hand and both fists, `AccuracyOffHand` for a dual-wield off hand. The same rate applies to every swing of a slot [M7].

### 3.4 Attacks per round: multi-attack

For each slot, with `q = p(QuadAttack)`, `t = p(TripleAttack)`, `d = p(DoubleAttack)` and the slot weapon's OA table `o_k = OAk / 100` (k = 2…8):

```
P(4) = q
P(3) = (1 − q) × t
P(2) = (1 − q) × (1 − t) × d
r    = (1 − q) × (1 − t) × (1 − d)
P(k) += r × o_k                    for k = 2 … 8
P(1) += r × (1 − Σ o_k)
```

- Order QA → TA → DA → OA: S9 "Each potential proc is checked in sequentially descending order … Once a higher order multi-attack proc triggers, that weapon will not be allowed to have a lower order check"; S9 table orders Quadruple (+3), Triple (+2), Double (+1), Occasionally Attacks X Times (+1~7), then Hasso/Zanshin. S7: QA "takes priority over Triple Attack, Double Attack, and Occasionally Attacks X Times". S8: OA "processed after Quadruple Attack, Triple Attack, and Double Attack checks".
- QA, TA and DA are player-wide rates that apply to each slot (S5, S6, S7 "can proc on either hand"). OA applies only to the weapon that has it (S8 "only applies to the weapon on which the statistic is present"). For hand-to-hand both fists use the Main weapon's OA [M8].
- `OAk` is read as the chance of attacking exactly k times when the OA check is reached [M8]. `Σ o_k > 1` is `ArgumentException`.
- Virtue-stone / follow-up weapons (S9 order 1) are out of scope [M16].
- The distribution before the cap is exposed as `MainSwingDistribution` / `OffHandSwingDistribution` (index 1…8).

**8-attack limit.** S9: "the maximum number of attacks per round, from Dual Wielding and multi-attack, are limited to 8 hits." For each joint outcome `(nMain, nOff, kick ∈ {0,1})` with its probability:

```
keptMain = min(nMain, 8)
keptOff  = min(nOff, 8 − keptMain)
keptKick = min(kick, 8 − keptMain − keptOff)
```

`ExpectedSwings` per slot is the probability-weighted sum of the kept counts. Swings are dropped from the off hand first, then the kick [M9]. Zanshin and Daken are not counted against the limit [M9, M12].

### 3.5 Kick Attacks (S10, S29)

- Only with hand-to-hand (S10 "This trait only activates when using Hand-to-Hand weapons"). One check per round with chance `k = p(KickAttacks)` [M10].
- Kick base damage `D_kick = 3 + floor(MainHandSkill × 0.11) + KickAttacksDamage`. S10: "Kick Attack damage is equal to base Hand-to-Hand damage. The damage can only be improved by wearing specific pieces of armor"; "fSTR does apply to kick attacks (R0 weapon if you don't have kick damage modifying gear on)". Kick weapon rank = `floor((3 + KickAttacksDamage) / 9)` [M10].
- Hit rate, `Attack` and crit rate as the main hand; pDIF class `HandToHand`; TP per hit as a fist (3.6) [M10].
- Footwork's damage and attack bonuses (S29) are not modelled [M10].

### 3.6 TP per hit (S14, S13)

`TpBaseRaw(D)` with `D = TpDelay` (3.1):

| `D` | `TpBaseRaw` |
|---|---|
| ≤ 180 | `61 + (D − 180) × 63 / 360` |
| 180 < D ≤ 540 | `61 + (D − 180) × 88 / 360` |
| 540 < D ≤ 630 | `149 + (D − 540) × 20 / 360` |
| 630 < D ≤ 720 | `154 + (D − 630) × 28 / 360` |
| 720 < D ≤ 900 | `161 + (D − 720) × 24 / 360` |
| > 900 | `173 + (D − 900) × 28 / 360` |

- S14 lists the rows as "≤180, 181~540, 541~630, 631~720, 721~900, >901". The function is continuous at every boundary (61, 149, 154, 161, 173), so the half-open reading above gives the same value as any other reading for fractional delays.
- `TpBase = floor(TpBaseRaw)`; `TpPerHit = max(0, floor(TpBase × (100 + StoreTP) / 100))`. S14: "The TP value is floored after these calculations, and then floored again after additional modification like Store TP". S13: "TP/hit = floor( Base TP/hit × (100 + Store TP Total) ÷ 100 )". (S14's other form `floor[Base TP] + floor[Base TP × (Store TP/100)]` gives the same integer because `TpBase` is an integer.) Compute `TpBase × (100 + StoreTP)` before dividing by 100.
- `TpDelay` includes Dual Wield, Martial Arts and Blitzer but **not** haste: S14 "Unlike 'Haste', the aforementioned factors lower the actual delay of the weapon(s) and the TP gain per hit … is reduced"; S26 "reduces TP per hit, unlike Haste"; S28 Hasso haste "does not affect the amount of TP gained per hit". `TpDelay` is never floored by the 80% limit: S3 "Dual Wield in excess of the 80% global delay reduction cap will further reduce TP gain per hit".
- Every landed swing of a round (main, off hand, fists, extra multi-attack swings, kicks, Zanshin) gives `TpPerHit`. S14: "During a Multi-Attack proc the TP return of each hit is identical for each consecutive hit". A miss gives 0 (S14 "Players gain TP if they hit a mob for more than 0 damage") [M15]. Daken TP is in 3.8.

### 3.7 Zanshin (S12, S28, S9)

Eligible only with one weapon (not dual wield, not hand-to-hand, not unarmed) and `Zanshin > 0` [M11]. S12: "Zanshin will be able to activate on single-swing attack rounds"; "Zanshin does not work with hand-to-hand or dual wield, but works with single wield"; "Zanshin on equipment or other bonuses functions without needing the trait".

Let `z = p(Zanshin)` (S12 "Caps at 100% proc rate"), `h = HitRate(Accuracy) / 100` of the main hand, `P1 = P_main(1)` (no multi-attack proc, 3.4).

| Situation | Chance of one Zanshin swing |
|---|---|
| No Hasso-Zanshin | `P1 × (1 − h) × z` |
| Hasso-Zanshin (SAM main, Hasso selected, two-handed class) | `P1 × [ (1 − h) × min(1, 1.25 z) + h × z / 4 ]` |

- Miss trigger: S12 "Missed melee attack" (shadows, Guard and Counter are enemy actions and out of scope).
- Hasso: S12 "With Hasso, Zanshin appears to proc at 125% of the normal rate"; "Hasso allows Zanshin to proc as an additional attack, even when the first hit lands … Max additional attack rate is 25% with Zanshin +100 … (total normal Zanshin Rate)÷4". S28 "Only works for SAM main job"; "Is the last priority in the multi-hit check order". S9: Hasso/Zanshin is order 6, after OA. So the landed-hit extra attack can only happen in a round with no multi-attack proc (`P1`) [M11].
- Zanshin swing accuracy: `Accuracy + 34` (S12 "Zanshin hits receive a 34 Accuracy bonus"), same cap as the main hand. Damage, crit and TP as a main-hand hit [M11].

### 3.8 Daken (S11, S30, S15, S19)

Eligible when `Daken > 0` and Ammo is a shuriken, i.e. its name is listed on S30 (Juji, Manji, Fuma, Nokizaru, Koga, Iga, Date, Hachiya, Happo, Happo +1, Roppo, Roppo +1, Sasuke, Sasuke +1, Seki, Suppa, Togakushi Shuriken). S11: "When equipped with a shuriken, occasionally throws the shuriken when autoattacking"; "Daken+ equipment stacks additively and has no known cap".

- One check per round with chance `p(Daken)`, outside the 8-attack limit [M12].
- Hit rate: `min(95, max(20, 75 + floor((RangedAccuracy + 100 − Evasion) / 2)))`. S11 "Daken procs receive a ranged accuracy bonus of approximately +100"; S17 caps ranged attacks at 95% [M12].
- Damage per landed throw (ranged rules of S15, fSTR2 of S19):
  - `D = shuriken DMG`, `rank = floor(D / 9)` (S22), `base = floor(D + fSTR2)` (4.2).
  - `r = RangedAttack / Defense`. Upper limit `UL_r`: `r × 10/9` if r < 0.9; `1` if 0.9 ≤ r < 1.1; `r` if r ≥ 1.1. Lower limit `LL_r`: `r` if r < 0.9; `1` if 0.9 ≤ r < 1.1; `r × 20/19 − 3/19` if r ≥ 1.1 (S15 "After Ratio and Level Correction (Ranged)").
  - Cap `C_r = (3.25 + DamageLimitTrait/256) × (1 + PDL/100)` (S15 "Archery and Throwing qRatio is capped at 3.25"; S15 DL table includes "Archery & Throwing") [M5].
  - `E_r = EClamp(LL_r, UL_r, C_r)` (4.3). No 1.00–1.05 randomizer (S15 "there is no secondary random multiplier for ranged damage").
  - Crit: `c_D = p(CritRate + floor(max(0, AGI − enemy Agi) / 10))` (S16 ranged: "Crit Rate = +floor( dAGI÷10 )%") [M12]. A crit multiplies pDIF by 1.25 after the cap (S15 "Critical ranged pDIF = Normal Ranged pDIF × 1.25", "bypasses the cap"). `CritDamage` does not apply (S24 "Affects melee hits and weaponskills").
  - `DamagePerHit = base × E_r × (1 + 0.25 c_D)`.
- TP per landed throw: `TpPerHit` of 3.6 with `TpDelay` = the shuriken's `Delay` (no reduction). S11 "Gives TP as if you threw your equipped shuriken (based on its delay)" [M12, M19].

### 3.9 Critical hit rate (S16, S27)

For a melee hit: `c = p(CritRate + dDexBonus)` (main hand, fists, kicks, Zanshin) or `p(CritRateOffHand + dDexBonus)` (dual-wield off hand). With `AllMeleeHitsCritical`, `c = 1`.

`dDEX = DEX − enemy Agi`. S16 table:

| dDEX | Bonus |
|---|---|
| ≤ 6 (including negative) | 0 |
| 7–13 | 1 |
| 14–19 | 2 |
| 20–29 | 3 |
| 30–39 | 4 |
| 40–50 | dDEX − 35 |
| > 50 | 15 |

S16: "no further boost to critical hit rate once dDEX is greater than 50"; spec 01 `CritRate` already includes the 5% base, gear, merits and Fencer.

### 3.10 Melee damage per hit (S15, S19–S25)

For each hit kind with weapon damage `D`, rank, attack `atk` and crit chance `c`:

1. **Weapon damage `D`** (S20 "For normal attack: Base Damage = D + (aD) + fSTR"):
   - weapon: item `DMG`;
   - hand-to-hand fist: `DMG + 3 + floor(MainHandSkill × 0.11)` (unarmed `DMG` = 0). S23: "Base Hand-to-Hand damage is calculated simply by multiplying Hand-to-Hand skill by 0.11 and adding 3"; "The Damage and Delay on Hand-to-Hand weapons indicate the amount of Damage and Delay added" [M4b];
   - kick: 3.5.
2. **Weapon rank** (S22): `floor(DMG / 9)`; hand-to-hand `floor((DMG + 3) / 9)` (S22, S21 "For Hand-to-Hand weapons, the Weapon Damage is the number listed on the weapon +3"); kick per 3.5.
3. **fSTR** (S19), `ΔSTR = STR − enemy Vit` (full STR for every hand [M3]):

   | ΔSTR | fSTR |
   |---|---|
   | ≥ 12 | (ΔSTR + 4) / 4 |
   | 6 … 11 | (ΔSTR + 6) / 4 |
   | 1 … 5 | (ΔSTR + 7) / 4 |
   | −2 … 0 | (ΔSTR + 8) / 4 |
   | −7 … −3 | (ΔSTR + 9) / 4 |
   | −15 … −8 | (ΔSTR + 10) / 4 |
   | −21 … −16 | (ΔSTR + 12) / 4 |
   | ≤ −22 | (ΔSTR + 13) / 4 |

   then clamp to `[−rank, rank + 8]`, with lower bound −1 for rank 0 (S19 "The lower cap of fSTR is - Weapon Rank. Exception: Rank 0 weapons have a lower cap of -1"; "The upper cap of fSTR is (Weapon Rank+8)"). Values are exact quarters, not floored [M3]. `ΔSTR` is an integer (STR and Vit are integers).
   **fSTR2** (Daken): the same table with `/ 2` instead of `/ 4`, clamped to `[−2 × rank, (rank + 8) × 2]`, lower bound −2 for rank 0 and −3 for rank 1 (S19).
4. **Base** = `floor(D + fSTR)`. S15: "DMG = floor(floor(WpnDmg+fSTR)*qRatio)*Random#1~1.05)".
5. **Ratio** `w = atk / Defense` (S15 "Ratio = Attacker's Attack / Target's Defense"). No level correction [M2].
6. **Caps** (S15, S25): `C_nc = (cap_nc + DamageLimitTrait/256) × (1 + PDL/100)`, `C_c = (cap_c + DamageLimitTrait/256) × (1 + PDL/100)` with `cap_nc` / `cap_c` from 2.2. S25: "This Job Trait provides an increase to the player's pDIF cap as a flat value"; S15: PDL gear "multiplicative with this limit" [M5, M6].
7. **Expected pDIF** `EP(w, C)` (4.3): non-crit `E_nc = EP(w, C_nc)`, crit `E_c = EP(w + 1, C_c)` (S15 "If you critical hit: wRatio = (cRatio + 1)").
8. **Expected damage per landed hit**:
   `DamagePerHit = base × 1.025 × [ (1 − c) × E_nc + c × E_c × (1 + CritDamage/100) ]`.
   - `1.025` is the mean of the 1.00–1.05 randomizer (S15 "Randomizer: Always 5% … In the average equation it is exactly half, or expressed as 1+0.05/2 = 1.025").
   - `(1 + CritDamage/100)` from S16 "Critical Hit Damage = (Base Damage + fSTR) * Critical pDIF * (Sum of Direct Modifiers)".
   - The two inner floors of step 4's formula act on random values and are not applied to the expectation [M1].

### 3.11 Per round and time to TP

For each hit kind `K` (Main, OffHand, Kick, Zanshin, Daken):

- `ExpectedHits_K = ExpectedSwings_K × HitRate_K / 100`
- `DamagePerRound_K = ExpectedHits_K × DamagePerHit_K`
- `TpPerRound_K = ExpectedHits_K × TpPerHit_K`

Totals are sums over kinds. Then:

- `DamagePerSecond = DamagePerRound / SecondsPerRound`, `TpPerSecond = TpPerRound / SecondsPerRound`.
- `RoundsToTarget = max(0, TargetTP − StartTP) / TpPerRound` (expected rounds, continuous); `+∞` when `TpPerRound = 0` and TP is needed.
- `RoundsToTargetWhole = ceiling(RoundsToTarget)` (as in S14's examples: "needs 9 attack rounds"). `int.MaxValue` when infinite.
- `SecondsToTarget = RoundsToTarget × SecondsPerRound`.

Regain and other TP sources are out of scope [M16].

## 4. Order of operations and rounding

### 4.1 Order

1. Validate (2.5, 2.6, 3.4, `null` → `ArgumentNullException`).
2. Weapon class, dual wield, fists (2.2, 3.2).
3. Delay (3.1), then `TpPerHit` (3.6).
4. Hit rates (3.3) and crit rates (3.9).
5. Per-kind damage (3.10; Daken 3.8).
6. Slot distributions (3.4), Zanshin (3.7), 8-attack limit (3.4) → `ExpectedSwings`.
7. Per round and time (3.11).

### 4.2 Rounding

Arithmetic in `double`. Integers are produced only here:

| Value | Rounding |
|---|---|
| Hit rate | `floor((acc − Evasion) / 2)`, inputs are integers |
| `TpBase` | `floor` of `TpBaseRaw` |
| `TpPerHit` | `floor(TpBase × (100 + StoreTP) / 100)` |
| Hand-to-hand skill term | `floor(MainHandSkill × 0.11)` [M4b] |
| Weapon rank | `floor` |
| `base` | `floor(D + fSTR)` and `floor(D + fSTR2)` |
| Daken dAGI term | `floor(dAGI / 10)` |

Every floor of a value computed from non-integer doubles (`TpBaseRaw`, `MainHandSkill × 0.11`) is `floor(x + 1e-9)` so that, for example, a raw 65.0 computed as 64.99999999 floors to 65. Nothing else is rounded: delays, ratios, pDIF, probabilities and expected damage stay exact doubles.

### 4.3 Expected pDIF

Melee limits (S15 "2. qRatio"), for `w ≥ 0`:

| w | UL |
|---|---|
| w < 0.5 | w + 0.5 |
| 0.5 ≤ w < 0.7 | 1 |
| 0.7 ≤ w < 1.2 | w + 0.3 |
| 1.2 ≤ w < 1.5 | 1.25 w |
| w ≥ 1.5 | w + 0.375 |

| w | LL |
|---|---|
| w < 0.38 | 0 [M1b] |
| 0.38 ≤ w < 1.25 | w × 1176/1024 − 448/1024 |
| 1.25 ≤ w < 1.51 | 1 |
| 1.51 ≤ w < 2.44 | w × 1176/1024 − 755/1024 |
| w ≥ 2.44 | w − 0.375 |

Spike (S15 "sRatio"): `s(w) = min(0.333, max(0, (0.5 − |w − 1|) × 1.2))` [M1c].

Random model (S15 "Randomly select a value between LL and UL … If the value is less than zero, set to zero … greater than the cap … set to the cap value"): with probability `s` the pDIF is exactly 1; otherwise it is `U ~ Uniform(LL, UL)` clamped to `[0, C]`. Hence

```
EP(w, C) = s + (1 − s) × EClamp(LL(w), UL(w), C)
```

`EClamp(a, b, C)` = expected value of `min(max(U, 0), C)` for `U ~ Uniform(a, b)`:

- if `b ≤ a`: `min(max(a, 0), C)`;
- else, with `lo = max(a, 0)`, `hi = min(b, C)`, `top = max(a, C)`:
  `EClamp = [ (hi > lo ? (hi² − lo²) / 2 : 0) + (b > top ? C × (b − top) : 0) ] / (b − a)`.

When neither clamp is reached this is `(LL + UL) / 2`. The ranged `E_r` of 3.8 uses the same `EClamp` with no spike.

## 5. Worked examples

Each becomes a test with these numbers (doubles, relative tolerance 1e-9). Values written with "…" are repeating; the test uses the exact formula value. Examples A and B use spec 01's computed `PlayerStats` (from `StatCalculator.Compute`); C, D and E feed the internal seam `MeleeInputs` (6.4) directly, so those tests do not depend on spec 01's numbers. Enemies are spec 03 `Enemy` records passed through `EnemyCalculator.Apply(enemy, DebuffSelection.None)`; fields not listed (Int, Mnd, Chr, MagicEvasion, MagicDefense, MagicDamageTakenPercent) are 0 and Level is 135.

Enemies:

| Enemy | Defense | Evasion | Vit | Agi |
|---|---|---|---|---|
| E1 | 1200 | 1000 | 280 | 250 |
| E2 | 1100 | 1150 | 260 | 300 |
| E3 | 1300 | 1200 | 290 | 280 |
| E4 | 1250 | 1300 | 280 | 270 |

### Example A — WAR/SAM with a great axe (spec 01 example d) vs E1

Inputs (spec 01 (d), `BuffSelection.None`): Main Chango R15 [weapons] (Great Axe, DMG 352, Delay 480), Sub Utu Grip. STR 279, DEX 235, Accuracy 1039, Attack 1581, HasteTotal 15, DualWield 0, StoreTP 30, DA 46, TA 2, QA 3, CritRate 20, CritDamage 18, PDL 13, DamageLimitTrait 51 (WAR Damage Limit+ II at 80, S25), Zanshin 0. Class `TwoHanded`.

| Step | Working | Value |
|---|---|---|
| BaseDelay / RoundDelayRaw | 480; 480 × (1 − 0.15) | 480 / **408** |
| RoundDelay | max(408, 96) | **408**; DelayReduction **0.15**; SecondsPerRound **6.8** |
| TpDelay | 480 | 480 |
| TpBaseRaw / TpBase | 61 + 300 × 88/360 = 134.333… | **134** |
| TpPerHit | floor(134 × 130 / 100) = floor(174.2) | **174** |
| HitRate | 75 + floor(39/2) = 94; cap 95 | **94** |
| dDEX / crit | 235 − 250 = −15 → 0; 20% | **c = 0.20** |
| rank / fSTR | floor(352/9) = 39; ΔSTR −1 → (−1 + 8)/4 | **39 / 1.75** |
| base | floor(353.75) | **353** |
| C_nc / C_c | (3.75 + 0.19921875) × 1.13; (4.75 + 0.19921875) × 1.13 | **4.4626171875 / 5.5926171875** |
| w | 1581 / 1200 | **1.3175** |
| non-crit | UL 1.25w = 1.646875; LL 1; s = (0.5 − 0.3175) × 1.2 = 0.219; EClamp = 1.3234375; E_nc = 0.219 + 0.781 × 1.3234375 | **1.2526046875** |
| crit | w+1 = 2.3175; UL 2.6925; LL 2.3175 × 1176/1024 − 755/1024 = 1.92419921875; s 0 | **E_c = 2.308349609375** |
| DamagePerHit | 353 × 1.025 × (0.8 × 1.2526046875 + 0.2 × 2.308349609375 × 1.18) = 361.825 × 1.5468542578125 | **559.6905418330078125** |
| Main distribution | P4 0.03; P3 0.97 × 0.02 = 0.0194; P2 0.97 × 0.98 × 0.46 = 0.437276; P1 0.97 × 0.98 × 0.54 = 0.513324 | swings **1.566076** |
| ExpectedHits | 1.566076 × 0.94 | **1.47211144** |
| DamagePerRound | 1.47211144 × 559.6905418330078125 | **823.926849492169…** |
| TpPerRound | 1.47211144 × 174 | **256.14739056** |
| RoundsToTarget (1000 from 0) | 1000 / 256.14739056 | **3.904002292640…**, whole **4** |
| SecondsToTarget | × 6.8 | **26.547215589952…** |
| DamagePerSecond | 823.926849492169… / 6.8 | **121.165713160613…** |

OffHand, Kick, Zanshin and Daken are null.

### Example B — NIN/WAR dual-wielding katanas (spec 01 example e) vs E2

**B1.** Inputs (spec 01 (e)): Main Heishi Shorinken R15 (Katana, DMG 166, Delay 227), Sub Kunimitsu R30 (Katana, DMG 163, Delay 227). STR 318, DEX 347, AGI 346, Accuracy 1378, AccuracyOffHand 1359, Attack 1251, AttackOffHand 1071, HasteTotal 25, DualWield 70, StoreTP 57, DA 12, TA 0, QA 0, CritRate 18, CritRateOffHand 18, CritDamage 0, PDL 14, DamageLimitTrait 26 (NIN and WAR both Damage Limit+ I), Daken 59 (spec 01 E1). Ammo empty → **no Daken**. Class `OneHanded`, dual wielding.

| Step | Working | Value |
|---|---|---|
| BaseDelay / ReducedDelay | 227 + 227; 454 × 0.30 | 454 / 136.2 |
| RoundDelayRaw / RoundDelay | 136.2 × 0.75 = 102.15; floor 90.8 | **102.15**; SecondsPerRound **1.7025**; DelayReduction **0.775** (spec 01 `DelayMain` 51.075 = 102.15 / 2) |
| TpDelay | 136.2 / 2 | **68.1** |
| TpBaseRaw / TpBase / TpPerHit | 61 + (68.1 − 180) × 63/360 = 41.4175 → 41; floor(41 × 157/100) = floor(64.37) | **41 / 64** |
| HitRate main / off | 75 + floor(228/2) = 189 → 99; 75 + floor(209/2) = 179 → 95 | **99 / 95** |
| crit | dDEX 47 → 47 − 35 = 12; 18 + 12 | **c = 0.30** both hands |
| caps | (3.25 + 0.1015625) × 1.14; (4.25 + 0.1015625) × 1.14 | **3.82078125 / 4.96078125** |
| main: rank, fSTR, base | 18; ΔSTR 58 → 62/4 = 15.5 (≤ 26); floor(181.5) | **18, 15.5, 181** |
| main: w = 1251/1100 = 1.137272… | UL 1.437272…; LL 0.868586647727…; s → 0.333; EClamp 1.1529296875 | **E_nc = 1.1020041015625** |
| main crit: w+1 | UL 2.512272…; LL 1.717219460227… | **E_c = 2.11474609375** |
| main DamagePerHit | 181 × 1.025 × (0.7 × 1.1020041015625 + 0.3 × 2.11474609375) | **260.81599837255859375** |
| off: rank, fSTR, base | 18; 15.5; floor(178.5) | **18, 15.5, 178** |
| off: w = 1071/1100 = 0.973636… | UL 1.273636…; LL 0.680660511363…; s 0.333; EClamp 0.9771484375 | **E_nc = 0.9847580078125** |
| off crit | UL 2.348636…; LL 1.529293323863… | **E_c = 1.93896484375** |
| off DamagePerHit | 178 × 1.025 × (0.7 × 0.9847580078125 + 0.3 × 1.93896484375) | **231.8976096904296875** |
| distributions (each hand) | P2 0.12, P1 0.88 | swings **1.12 / 1.12** |
| ExpectedHits | 1.12 × 0.99; 1.12 × 0.95 | **1.1088 / 1.064** |
| DamagePerRound | 289.1927789954934192 + 246.73905671061752 | **535.9318357061109392** |
| TpPerRound | 2.1728 × 64 | **139.0592** |
| RoundsToTarget / whole / seconds | 1000 / 139.0592; ceiling; × 1.7025 | **7.191181885125…** / **8** / **12.242987159425…** |
| DamagePerSecond | / 1.7025 | **314.791092925762…** |

**B2. Daken.** As B1 plus Ammo Happo Shuriken +1 [ammo] (Skill Type Throwing, DMG 99, Delay 188, Accuracy 6, Attack 6, Ranged Accuracy 11). Seam inputs that change: Accuracy 1384, AccuracyOffHand 1365, Attack 1257, AttackOffHand 1077, RangedAccuracy 1006, RangedAttack 907 (given). Everything else as B1.

| Step | Working | Value |
|---|---|---|
| main | w = 1257/1100; E_nc 1.1059123046875; E_c 2.12060546875 | DamagePerHit **261.64966510595703125** |
| off | w = 1077/1100; E_nc 0.9886662109375; E_c 1.94482421875 | DamagePerHit **232.71745874316406…** (232.7174587431640625) |
| melee per round | 1.1088 × 261.649… + 1.064 × 232.717… = 290.1171486694851216 + 247.611376102726496 | 537.7285247722116176 |
| Daken chance / hit rate | p(59) = 0.59; 75 + floor((1006 + 100 − 1150)/2) = 75 − 22 | **0.59 / 53** |
| Daken rank / fSTR2 / base | floor(99/9) = 11; ΔSTR 58 → 62/2 = 31 (cap [−22, 38]); floor(130) | **11 / 31 / 130** |
| ranged ratio | r = 907/1100 = 0.824545… < 0.9: UL 0.916161…, LL 0.824545…; C_r 3.82078125 | E_r = **0.870353535353…** |
| Daken crit | dAGI 346 − 300 = 46 → 4; 18 + 4 | **0.22** |
| Daken DamagePerHit | 130 × 0.870353535… × (1 + 0.25 × 0.22) | **119.368987373737…** |
| Daken TP | 61 + 8 × 88/360 = 62.955… → 62; floor(62 × 157/100) = floor(97.34) | **97** |
| Daken per round | hits 0.59 × 0.53 = 0.3127; damage 37.326682351767…; TP 30.3319 | |
| DamagePerRound / TpPerRound | 537.7285247722116 + 37.3266823517677 ; 139.0592 + 30.3319 | **575.05520712397…** / **169.3911** |
| RoundsToTarget / whole / seconds | | **5.903497881529…** / **6** / **10.050705143304…** |

### Example C — MNK/WAR hand-to-hand with Martial Arts and Kick Attacks vs E3

Seam inputs: Main Godhands R15 [weapons] (Hand-to-Hand, DMG 221, Delay 138). MartialArts **218** (Martial Arts IX = 270 base delay → 210, plus Bhikku Cyclas +3 "Martial Arts" 8). KickAttacks 59, KickAttacksDamage 120 (Anchorite's Gaiters +3 [feet]). MainHandSkill 759, HandToHandSkill 490. STR 300, DEX 290, Accuracy 1300, Attack 1450. HasteTotal = 25 (gear) + 307/1024 × 100 (Haste II) = **54.98046875**. StoreTP 40, DA 10, TA 5, QA 2, CritRate 15, CritDamage 0, PDL 10, DamageLimitTrait 77 (MNK Damage Limit+ III). Class `HandToHand`, two fists.

| Step | Working | Value |
|---|---|---|
| BaseDelay / ReducedDelay | 480 + 138; 618 − 218 | 618 / 400 |
| RoundDelayRaw / RoundDelay | 400 × (1 − 0.5498046875) = 400 × 0.4501953125; floor 123.6 | **180.078125**; SecondsPerRound **3.001302083333…**; DelayReduction **0.708611448220…** |
| TpDelay (per fist) | 400 / 2 | **200** |
| TpBaseRaw / TpBase / TpPerHit | 61 + 20 × 88/360 = 65.888…; floor(65 × 140/100) | **65 / 91** |
| HitRate (both fists, kicks) | 75 + floor(100/2) = 125 → 99 | **99** |
| crit | dDEX 10 → 1; 15 + 1 | **0.16** |
| fist D / rank | 221 + 3 + floor(83.49) = 307; floor(224/9) | **307 / 24** |
| fSTR / base | ΔSTR 10 → 16/4 = 4; floor(311) | **4 / 311** |
| caps | (3.5 + 77/256) × 1.10; (4.5 + 77/256) × 1.10 | **4.180859375 / 5.280859375** |
| w = 1450/1300 = 1.115384… | UL 1.415384…; LL 0.843449519230…; s 0.333; EClamp 1.129417067307… | **E_nc = 1.086321183894…** |
| crit w + 1 | UL 2.490384…; LL 1.692082331730… | **E_c = 2.091233473557…** |
| fist DamagePerHit | 311 × 1.025 × (0.84 E_nc + 0.16 E_c) | **397.546581817878…** |
| kick D / rank / base | 3 + 83 + 120 = 206; floor(123/9) = 13; fSTR 4; floor(210) | **206 / 13 / 210** |
| kick DamagePerHit | same w, caps, c | **268.439814089242…** |
| fist distribution | P4 0.02; P3 0.98 × 0.05 = 0.049; P2 0.98 × 0.95 × 0.10 = 0.0931; P1 0.8379 | 1.2511 per fist |
| 8-attack limit | only (4, 4, kick) exceeds: kick dropped with prob 0.02 × 0.02 × 0.59 = 0.000236 | swings **1.2511 / 1.2511 / 0.589764** |
| ExpectedHits | × 0.99 | **1.238589 / 1.238589 / 0.58386636** |
| DamagePerRound | 2 × 492.396823227224… + 156.732977131363… | **1141.526623585812…** |
| TpPerRound | 3.06104436 × 91 | **278.55503676** |
| RoundsToTarget / whole / seconds | | **3.589954831301…** / **4** / **10.774538914258…** |
| DamagePerSecond | | **380.343794756574…** |

### Example D — SAM/WAR great katana with Zanshin vs E4

Seam inputs: Main Dojikiri Yasutsuna R15 [weapons] (Great Katana, DMG 330, Delay 450). MainJob SAM. STR 290, DEX 260, Accuracy 1250, Attack 1500, StoreTP 70, DA 15, TA 3, QA 0, Zanshin 81, CritRate 15, CritDamage 0, PDL 10, DamageLimitTrait 51. Class `GreatKatana` (hit cap 95).

**D1. Hasso selected** (`HassoRequiresTwoHanded` true). HasteTotal = 25 + 102/1024 × 100 = **34.9609375**. (Hasso's STR and accuracy are already in the given stats.)

| Step | Working | Value |
|---|---|---|
| RoundDelay | 450 × 0.650390625; floor 90 | **292.67578125**; SecondsPerRound **4.8779296875** |
| TpBase / TpPerHit | 61 + 270 × 88/360 = 127; floor(127 × 170/100) = floor(215.9) | **127 / 215** |
| HitRate main | 75 + floor(−50/2) | **50** |
| crit | dDEX −10 → 0 | **0.15** |
| rank / fSTR / base | 36; ΔSTR 10 → 4; 334 | |
| caps | (3.5 + 0.19921875) × 1.1; (4.5 + 0.19921875) × 1.1 | **4.069140625 / 5.169140625** |
| w = 1.2 | UL 1.5; LL 0.940625; s → 0.333; EClamp 1.2203125 | **E_nc = 1.1469484375** |
| crit w = 2.2 | UL 2.575; LL 1.7892578125 | **E_c = 2.18212890625** |
| DamagePerHit (main, Zanshin) | 334 × 1.025 × (0.85 × 1.1469484375 + 0.15 × 2.18212890625) | **445.816902599609375** |
| distribution | P3 0.03; P2 0.97 × 0.15 = 0.1455; P1 0.8245 | main swings **1.2055** |
| Zanshin rates | z = 0.81; miss: min(1, 1.0125) = 1; landed: 0.81/4 = 0.2025 | |
| Zanshin swings | 0.8245 × (0.5 × 1 + 0.5 × 0.2025) | **0.495730625** |
| Zanshin hit rate | 75 + floor((1284 − 1300)/2) | **67** |
| ExpectedHits | 1.2055 × 0.5; 0.495730625 × 0.67 | **0.60275 / 0.33213951875** |
| DamagePerRound | 0.93488951875 × 445.816902599609375 | **416.789549521964…** |
| TpPerRound | 0.93488951875 × 215 | **201.00124653125** |
| RoundsToTarget / whole / seconds | | **4.975093524330…** / **5** / **24.268156400421…** |

**D2. No Hasso** (same stats held fixed to isolate the Zanshin rule; HasteTotal 25).

| Step | Working | Value |
|---|---|---|
| RoundDelay | 450 × 0.75 | **337.5**; SecondsPerRound **5.625** |
| Zanshin swings | 0.8245 × 0.5 × 0.81 | **0.3339225**; hits × 0.67 = **0.223728075** |
| DamagePerRound | (0.60275 + 0.223728075) × 445.816902599609375 | **368.457895462987…** |
| TpPerRound | 0.826478075 × 215 | **177.692786125** |
| RoundsToTarget / whole / seconds | | **5.627690475270…** / **6** / **31.655758923398…** |

### Example E — the 80% delay limit (NIN/WAR of B1 with capped magic haste) vs E2

**E1.** As B1, but HasteTotal **68.75** (gear 25 + magic 448/1024 = 43.75 after spec 01's cap, e.g. Haste II + two Marches).

| Step | Working | Value |
|---|---|---|
| RoundDelayRaw | 136.2 × (1 − 0.6875) | **42.5625** |
| RoundDelay | max(42.5625, 0.2 × 454) | **90.8** (`AtDelayCap` true); SecondsPerRound **1.513333…**; DelayReduction **0.80**; DelayReductionUncapped **0.90625** |
| TpPerHit | unchanged (haste does not lower TP) | **64** |
| Damage / TP per round | as B1 | **535.9318357061109392 / 139.0592** |
| RoundsToTarget / seconds | 7.191181885125…; × 1.513333… | **10.882655252822…** |
| DamagePerSecond | | **354.139979541482…** |

**E2.** As E1 plus Blitzer's Roll XI (`MeleeDelayReductionPct` 12).

| Step | Working | Value |
|---|---|---|
| RoundDelayRaw / RoundDelay | 136.2 × 0.88 × 0.3125 = 37.455; floor 90.8 | **90.8** (no faster) |
| TpDelay | 68.1 × 0.88 | **59.928** |
| TpBaseRaw / TpBase / TpPerHit | 61 + (59.928 − 180) × 63/360 = 39.9874; floor(39 × 157/100) = floor(61.23) | **39 / 61** |
| TpPerRound | 2.1728 × 61 | **132.5408** |
| RoundsToTarget / seconds | | **7.544846568000…** / **11.417867806240…** |

Past the 80% limit Blitzer only lowers TP per hit (S26, S3).

### Example F — parts

**F1. TP per hit against S14's own examples** (StoreTP 0): `TpDelay` 158.9 → 57; 198 → 65; 280 → 85; 450 → 127. Boundaries: 180 → 61, 540 → 149, 630 → 154, 720 → 161, 900 → 173, 1000 → `173 + 100 × 28/360` = 180.777… → 180. Others: 96 → 46 (46.3); 600 → 152; 700 → 159; 800 → 166. With StoreTP 30: 480 → 174, 1000 → 234. With StoreTP −12 (Samurai Roll bust): 450 → floor(127 × 88/100) = **111**.

**F2. Multi-attack with OA and the 8-attack limit.** Dual wield, QA 0, TA 0, DA 10. Main Kraken Club [weapons] (OA2 15, OA3 25, OA4 25, OA5 15, OA6 10, OA7 3, OA8 2), Sub Demersal Degen +1 [weapons] (OA2 45).

- Main: r = 0.9; P1 = 0.9 × 0.05 = 0.045; P2 = 0.1 + 0.9 × 0.15 = 0.235; P3 = P4 = 0.225; P5 = 0.135; P6 = 0.09; P7 = 0.027; P8 = 0.018. Mean **3.638**.
- Off: P2 = 0.1 + 0.9 × 0.45 = 0.505; P1 = 0.495. Mean **1.505**.
- Limit: main 8 keeps 0 off swings; main 7 keeps at most 1. Dropped off-hand swings = 0.018 × 1.505 + 0.027 × 0.505 × 1 = **0.040725**.
- `ExpectedSwings`: main **3.638**, off **1.464275**.

**F3. fSTR clamps** (rank 18 / rank 0): ΔSTR 58 → 15.5 / 8; ΔSTR 10 → 4 / 4; ΔSTR −1 → 1.75 / 1.75; ΔSTR −30 → −4.25 / −1; ΔSTR 200 → 26 / 8; ΔSTR −200 → −18 / −1.

**F4. EClamp at the cap.** One-handed non-crit, DamageLimitTrait 0, PDL 0 (C = 3.25), w = 3.5: UL 3.875, LL 3.125, s 0. EClamp = [(3.25² − 3.125²)/2 + 3.25 × (3.875 − 3.25)] / 0.75 = (0.3984375 + 2.03125) / 0.75 = **3.2395833333…** (S15's own average formula would give 0.8333… × 3.25 + 0.1666… × 3.5 = 3.2916…; see [M1d]).

**F5. Mighty Strikes.** Example A with `AllMeleeHitsCritical`: c = 1 → DamagePerHit = 361.825 × 2.308349609375 × 1.18 = 361.825 × 2.7238525390625 = **985.5579449462890625**.

## 6. API surface

Namespace `FFXIGearOptimizer.Engine.Melee` (suggested). Names in code blocks are required.

### 6.1 Inputs

```csharp
public enum WeaponClass { OneHanded, HandToHand, GreatKatana, TwoHanded, Scythe }

public sealed record MeleeLoadout(Job MainJob, Item? Main, Item? Sub, Item? Ammo)
{
    public static MeleeLoadout From(CharacterBuild build, GearSet gear);   // copies MainJob and the three slots
}

public sealed record MeleeOptions
{
    public double TargetTP { get; init; } = 1000;
    public double StartTP { get; init; } = 0;
    public double DelayPerSecond { get; init; } = 60;
    public static MeleeOptions Default { get; }
}
```

### 6.2 Calculator

```csharp
public static class MeleeRoundCalculator
{
    public static MeleeRoundResult Compute(PlayerStats player, EnemyStats enemy,
                                           MeleeLoadout loadout, BuffEffects buffs,
                                           MeleeOptions? options = null);      // null → Default
}
```

Pure; no I/O. Allocates only the result objects; no LINQ or closures in the per-call path (the optimizer calls it per candidate set). `buffs` must be the same `BuffEffects` that produced `player` (callers get it from `BuffResolver.Resolve`).

### 6.3 Result

```csharp
public sealed record MeleeRoundResult
{
    public WeaponClass WeaponClass { get; }
    public bool DualWielding { get; }
    public int Fists { get; }                        // 2 or 1 for hand-to-hand, 0 otherwise
    public double BaseDelay { get; }
    public double ReducedDelay { get; }
    public double TpDelay { get; }
    public double RoundDelayRaw { get; }
    public double RoundDelay { get; }
    public bool AtDelayCap { get; }
    public double DelayReduction { get; }
    public double DelayReductionUncapped { get; }
    public double SecondsPerRound { get; }
    public int TpPerHit { get; }                     // melee hits (Daken has its own)
    public IReadOnlyList<double> MainSwingDistribution { get; }     // [0..8], [0] = 0
    public IReadOnlyList<double> OffHandSwingDistribution { get; }  // empty when one weapon
    public MeleeHitKind Main { get; }
    public MeleeHitKind? OffHand { get; }            // off-hand weapon or second fist
    public MeleeHitKind? Kick { get; }
    public MeleeHitKind? Zanshin { get; }
    public MeleeHitKind? Daken { get; }
    public double ExpectedSwings { get; }
    public double ExpectedHits { get; }
    public double DamagePerRound { get; }
    public double TpPerRound { get; }
    public double DamagePerSecond { get; }
    public double TpPerSecond { get; }
    public double RoundsToTarget { get; }
    public int RoundsToTargetWhole { get; }
    public double SecondsToTarget { get; }
}

public sealed record MeleeHitKind
{
    public double ExpectedSwings { get; }
    public int HitRate { get; }                      // percent
    public double ExpectedHits { get; }
    public double CritRate { get; }                  // fraction
    public double WeaponDamage { get; }              // D
    public int WeaponRank { get; }
    public double FStr { get; }                      // fSTR, or fSTR2 for Daken
    public int BaseDamage { get; }
    public double Ratio { get; }                     // w, or r for Daken
    public double PdifCap { get; }
    public double CritPdifCap { get; }               // Daken: PdifCap × 1.25
    public double PdifNonCrit { get; }               // E_nc (Daken: E_r)
    public double PdifCrit { get; }                  // E_c  (Daken: 1.25 × E_r)
    public double DamagePerHit { get; }
    public double DamagePerRound { get; }
    public int TpPerHit { get; }
    public double TpPerRound { get; }
}
```

### 6.4 Test seam

`internal sealed record MeleeInputs` holding every value of 2.1–2.3 as plain fields (`WeaponClass`, `DualWielding`, `Fists`, weapon DMG/Delay/OA per hand, shuriken DMG/Delay or none, `MainJob`, `HassoActive`, `BlitzerPct`, `AllMeleeHitsCritical`, and the stats), with `internal static MeleeInputs From(PlayerStats, MeleeLoadout, BuffEffects)` and `internal static MeleeRoundResult Compute(MeleeInputs, EnemyStats, MeleeOptions)`. Examples C, D and E build `MeleeInputs` directly; `Compute(PlayerStats, …)` must equal `Compute(MeleeInputs.From(…), …)`.

### 6.5 Tests

- Every §5 example, asserting every bold value (relative tolerance 1e-9; integers exact).
- `PlayerStats` path: A and B1 from spec 01's builds end to end.
- Invalid input: `Defense` 0, `TargetTP` 0 and 3001, `DelayPerSecond` 0, an item with Σ OA > 100, a Main with `Skill Type` Archery, `null` arguments.
- Zanshin is null for dual wield and hand-to-hand even with `Zanshin` > 0; Kick is null unless hand-to-hand; Daken is null without a shuriken (B1).
- `StartTP ≥ TargetTP` → `RoundsToTarget` 0, `SecondsToTarget` 0.

## 7. Notes for spec authors downstream

- Spec 04 (weapon skills) defines its own pDIF. If it reads S15 differently from 3.10 and 4.3 (cap order with PDL, LL below 0.38, the average formula), the two specs must be reconciled; [M1], [M1b], [M1d], [M5] and [M6] list the choices made here.

## 8. Assumptions and contradictions

### 8.1 Contradictions between or within BG Wiki pages

- **[M1b] pDIF lower limit below wRatio 0.38.** S15's LL table: "0 ≤ wRatio < 0.38 | 0". S15's average section instead uses the formula below 0.38: "compare pDIF max to the uncapped lower equation (wRatio)*(1176/1024)-(448/1024) for values below 0.38 wRatio" with a `lowCap%` term. **Chosen:** the table (LL = 0). At w = 0.38 the formula is −0.0011, so the two differ only for very low ratios.
- **[M1c] Spike plateau.** S15 text: the spike "rose linearly to plateau at 33% between 0.75 and 1.25"; S15 formula: "sRatio = (0.5 - abs(wRatio - 1)) * 1.2 … if (sRatio > .333) then sRatio = 0.333", whose plateau is 0.7775–1.2225. **Chosen:** the formula.
- **[M1d] S15's average-pDIF formula vs its random model.** S15 "avgPDIF = sRatio*1.0 + lowCap%*pDIFminCap + highCap%*pDIFmaxCap + (1 - sRatio - lowCap% - highCap%)*(((pDIFmax - pDIFmin) / 2) + pDIFmin)" averages the remaining mass over the **uncapped** range, which is not the mean of the clamped uniform draw S15 describes ("Randomly select a value between LL and UL … If the value is greater than the cap … set to the cap value"); it also omits the spike from the `(1 − …)` weight inconsistently with `lowCap%`. **Chosen:** the exact expectation of the stated random model (4.3). Differs only when a clamp is reached (F4: 3.2396 vs 3.2917). **Review.**
- **[M4] Minimum hand-to-hand delay.** S4: "even with Haste and Martial Arts, the minimum H2H delay is 96 delay per round"; S2: "Minimum H2H delay is 96 … The 80% Delay reduction cap still applies to your (Base Delay + Weapon Delay)" with "The minimum delay possible for a Spharai (Level 99) would be (480 Base Delay + 86 Weapon Delay)*.2 = 113.2". **Chosen:** `0.2 × (480 + D_main)`, which is 96 only when unarmed.
- **[M3] fSTR lower cap.** S19: "The lower cap of fSTR is - Weapon Rank" but also "Lower cap value at ΔSTR = -(7 + Weapon Rank x2) x2", which through the table gives −rank − 0.25. **Chosen:** −rank (−1 for rank 0).
- **[M19] Daken TP.** S11 says both "Daken does not feed TP" and "Gives TP as if you threw your equipped shuriken (based on its delay)". **Chosen:** "feed" means TP given to the monster (the cited reference is titled "Daken TP feed"); the player gains TP from the shuriken's delay. **Review.**
- **[M11b] Zanshin and unarmed.** S12: "Zanshin will be able to activate on single-swing attack rounds for 1-handed (including 'unarmed') and 2-handed weapons" vs "Zanshin does not work with hand-to-hand". Spec 01 treats an empty Main as hand-to-hand. **Chosen:** no Zanshin when Main is hand-to-hand or empty. **Review.**
- **[M10b] Kick Attacks "attack" vs damage.** S32 item text: `"Kick Attacks" attack +120`. S10: "On some pieces of equipment, the base damage boost is listed as 'Increases Kick Attacks attack.'" The data key is `Kick Attacks DMG`. **Chosen:** base damage (S10). **Review** — +120 base damage is very large next to a 307-damage fist.
- **[M18] Mastered SAM Zanshin.** S12: "Mastered SAM has 60% proc chance base"; spec 01 §9 E2 gives capped SAM `Zanshin` 65. The Zanshin trait table tops out at 60% at 1805 JP; E2's 65 adds 5 merits. Read as consistent ("base" excludes merits); no change.
- **Store TP forms.** S13 `floor(Base × (100 + STP)/100)` vs S14 `floor[Base] + floor[Base × STP/100]`: identical for an integer `TpBase`; not a conflict.

### 8.2 Choices where BG Wiki is silent

- **[M1]** Expected damage drops the two floors that act on random values (`floor(base × qRatio)` and `floor(… × Random)`); the deterministic `floor(D + fSTR)` is kept. Flooring would bias each hit by under 1 damage. **Review.**
- **[M2]** No level correction (dLVL = 0, no cRatio penalty). S15 and S31 say correction does not apply in post-2013 content; the engine has no player-vs-zone level input.
- **[M3]** fSTR is an exact quarter (S19 calls its table an "approximation" and gives no floor). The off hand uses full STR (S19 gives no off-hand rule; spec 01 halves STR only in `AttackOffHand`).
- **[M4b]** Hand-to-hand base damage uses `MainHandSkill` (H2H skill including the weapon's own skill bonus) and floors `skill × 0.11` (S23 "raises every 9 Hand-to-Hand skill points").
- **[M5]** Cap = `(weapon cap + DamageLimitTrait/256) × (1 + PDL/100)`: Damage Limit+ adds first (S25 table, e.g. "Great Katana … 3.6 … new pDIF cap of 3.8"), PDL multiplies the result (S15 "multiplicative with this limit"). Daken uses the Throwing cap with the same two terms.
- **[M6]** Crit cap = non-crit cap + 1 (S15 table: 3.25/4.25, 3.5/4.5, 3.75/4.75, 4/5), then the same DL/PDL terms.
- **[M7]** Every swing of a slot has that slot's hit rate; the second fist uses main-hand `Accuracy`, `Attack` and `CritRate` (spec 01 gives no off-hand values for hand-to-hand). Great Katana and Scythe use the two-handed hit cap 95 (S17 "95% for two-handed weapons").
- **[M8]** `OAk` = percent chance of exactly k attacks when the OA check is reached; the hand-to-hand weapon's OA applies to both fists.
- **[M9]** The 8-attack limit drops off-hand swings before main-hand swings, then the kick. Zanshin (at most 2 swings in its round) and Daken are outside the limit.
- **[M10]** Kick Attacks: one check per round; kick weapon rank `floor((3 + KickAttacksDamage)/9)`; main-hand hit rate (cap 99), Attack and crit; TP per kick = fist `TpPerHit`. The Kick Attacks job-point bonus (S10 "Increase physical attack by 2 and accuracy by 1") and Footwork's "+20 + DMG of the currently equipped weapon" and "25/256" attack (S29) are not modelled: spec 02 exposes Footwork only as a Kick Attacks rate.
- **[M11]** Zanshin: Hasso-Zanshin's landed-hit trigger needs a round with no multi-attack proc (S9 order 6); the +34 accuracy applies to both triggers; damage, crit and TP as a main-hand hit. Not modelled: the Zanshin job-point attack bonus, "Zanshin: Double Attack"/"Zanshin OA2" gear (data key `Zanshin OA2`), Ikishoten, Seigan counters.
- **[M12]** Daken: one check per round; ranged accuracy bonus exactly +100; hit cap 95 and floor 20; crit rate = `CritRate` with dAGI in place of dDEX; Mighty Strikes does not apply; no True Shot or distance correction (S15 ranged) because Daken is "Piercing, not Ranged" (S11).
- **[M13]** Blitzer is a separate multiplicative factor on both round delay and `TpDelay`.
- **[M14]** 60 delay per second.
- **[M15]** Every landed hit deals more than 0 damage, so every landed hit gives TP.
- **[M16]** Not modelled: Double/Triple Attack damage+ and their job-point attack, Double Damage, enspells, Aftermath, Virtue-stone / follow-up weapons, the Hattori set's extra off-hand attack, Sneak/Trick Attack, Regain, Impetus, and TP from being hit.
- **[M17]** Hand-to-hand has two fists when `HandToHandSkill > 0`, else one (S23).
- **[M20] Data gap for Daken.** Most shurikens in `data/ammo.json` (Seki, Togakushi, Sasuke, Sasuke +1, Date) have no `Skill Type`, so spec 01 gives `RangedSkill` = 0 and a near-zero `RangedAccuracy` with them (spec 01 §4.3, §9 E9 only rebuilds `ranged.json`). Daken's hit rate then floors at 20%. Example B2 uses Happo Shuriken +1, which has `Skill Type: Throwing`. **Fix needed in data or spec 01:** treat every S30 shuriken as Throwing.

## 9. Errata

Errata override the text above them.

- **R1 ([M20], 2026-12-02).** Resolved by spec 01 erratum E11: the five untyped shurikens (Togakushi, Seki, Sasuke, Sasuke +1, Date) are Throwing, so Daken's hit rate uses the real `RangedAccuracy` with them. Add a test: Daken with Seki Shuriken gives the same hit rate as with a typed shuriken of equal stats.
- **R2 (Example A, Zanshin; 2026-12-02, from the first implementation review).** Spec 01 gives WAR/SAM (sub level 59) the SAM Zanshin trait tier III = 35 (Zanshin rev 775984 "tier=III |jlevels=SAM50 … |value=35%"; SAM gift and merit need SAM main). In §5 Example A replace "Zanshin 0" with "Zanshin 35" and replace "OffHand, Kick, Zanshin and Daken are null." with "OffHand, Kick and Daken are null." Add and replace these rows (main-hand rows unchanged):

| Step | Working | Value |
|---|---|---|
| Zanshin swings | P1 × (1 − h) × z = 0.513324 × 0.06 × 0.35 (no Hasso: WAR main) | **0.010779804** |
| Zanshin hit rate | 75 + floor((1073 − 1000)/2) = 111 → cap 95 | **95** |
| Zanshin hits / DamagePerHit / TpPerHit | 0.010779804 × 0.95; as main | **0.0102408138** / 559.6905418330078125 / 174 |
| Zanshin DamagePerRound / TpPerRound | | 5.7316866245329437017578125 / 1.7819016012 |
| ExpectedSwings (total) | 1.566076 + 0.010779804 | **1.576855804** |
| ExpectedHits | 1.47211144 + 0.0102408138 | **1.4823522538** |
| DamagePerRound | 1.4823522538 × 559.6905418330078125 | **829.6585361167023140923828125** |
| TpPerRound | 1.4823522538 × 174 | **257.9292921612** |
| RoundsToTarget (1000 from 0) | 1000 / 257.9292921612 | **3.877031536902844351045…**, whole **4** |
| SecondsToTarget | × 6.8 | **26.363814450939341587106…** |
| DamagePerSecond | / 6.8 | **122.00860825245622266064453125** |
| TpPerSecond | / 6.8 | **37.930778259** |

Main-hand ExpectedHits stays 1.47211144 (main DamagePerRound 823.926849492169370390625). F5 (Mighty Strikes) is unchanged. Spec 01 (d)'s trait table should also list "Zanshin | SAM III (50 ≤ 59 < 75) = **35**".

The Example A tests assert these values with a non-null Zanshin kind; no test holds Zanshin at 0.

- **R3 (§3.11, §4.2, whole rounds).** Replace `RoundsToTargetWhole = ceiling(RoundsToTarget)` with `RoundsToTargetWhole = ceiling(RoundsToTarget − 1e-9)`: a whole number of rounds computed as n + ε in double counts as n. Add the row `RoundsToTargetWhole | ceiling(x − 1e-9)` to the §4.2 table. Test: DA 30, hit rate 70, 100 TP per hit, 1820 TP needed gives exactly 20 whole rounds.
- **R4 (§6.1, §6.3, type name).** The melee weapon class enum is `public enum MeleeWeaponClass { OneHanded, HandToHand, GreatKatana, TwoHanded, Scythe }` (it clashed with the engine's existing `WeaponClass`). The property `MeleeRoundResult.WeaponClass` keeps its name and has type `MeleeWeaponClass`.
- **R5 (clarifications).** §3.5: Kick is null when `KickAttacks ≤ 0`. §3.10 step 6: a dual-wield off hand uses Main's (one-handed) caps. Hand-to-hand with Blitzer's Roll: Example C with `BlitzerPct = 12` gives `TpDelay` 176, `TpPerHit` 84 and `RoundDelayRaw` 158.46875 (worked in the review); add it as a test, with the other test gaps the review lists.
- **R6 (§6, accepted behaviour).** `MeleeRoundCalculator.Compute` may allocate one internal `MeleeInputs` per call besides the result objects (the §6.4 test seam needs it). Dual wield selected with an empty Sub slot throws `ArgumentException`.
