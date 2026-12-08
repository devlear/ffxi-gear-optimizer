# Spec 09 — Enspell damage on melee hits (expected values)

Functional specification (no code). Adds the additional-effect damage of Red Mage enspells (Enfire … Enwater and Enfire II … Enwater II) to spec 06's melee round. Given the enspell, the player's Enhancing Magic skill and enspell gear, the enemy and the conditions, compute the expected enspell damage of one landed hit per hand and the expected enspell damage per round, using spec 06's expected hits. Every rule cites a BG Wiki page by its number in §2; readings where BG Wiki is silent are in §8 as **[E#]**.

**Reuse.** Magic evasion with the rank multiplier, hit rate, resist states and RRR, affinity, day/weather with obis and Twilight Cape, TMDA and Magic Critical Hit II are spec 05 §3.8–§3.15 unchanged (with spec 07 §5 for items). Swings, hit rates and expected hits per hit kind are spec 06 §3.2–§3.11 unchanged. This spec states only what is specific to enspells.

## 1. What it does

1. Computes the enspell base damage from Enhancing Magic skill (§3.1), the tier II growth (§3.5), and the per-hand flat and percent bonuses (§3.2).
2. Computes magic accuracy and hit rate for the enspell's element (§3.3) and the expected damage of one enspell proc per hand by the floor chain of §4.
3. Multiplies by spec 06's expected landed hits of the kinds that carry the enspell (§3.4, §3.5) and adds the result to the round's damage.

With `MeleeOptions.Enspell` null (the default) spec 06's results are unchanged, bit for bit.

Out of scope: Endark, Endark II, Enlight, Enlight II (decaying potency, `Unsupported`), Accession, enspell effects received from another player, the tier II resistance-down side effect, Sambas and weapon additional effects (overwritten by the enspell, S1), and TP or enmity (S1: enspell damage "does not generate additional enmity, nor does it give additional TP to the target").

## 2. Sources

All pages read 2026-12-06 with `api.php?action=query&prop=revisions&rvprop=ids|timestamp|content`; cached in `tools-scratch/spec08/`.

| # | Page | URL | rev | read |
|---|------|-----|-----|------|
| S1 | Category:Enspell (target of "Enspell") | https://www.bg-wiki.com/ffxi/Category:Enspell | 776943 | 2026-12-06 |
| S2 | Composure | https://www.bg-wiki.com/ffxi/Composure | 752312 | 2026-12-06 |
| S3 | Enfire | https://www.bg-wiki.com/ffxi/Enfire | 614543 | 2026-12-06 |
| S4 | Enfire II | https://www.bg-wiki.com/ffxi/Enfire_II | 614545 | 2026-12-06 |
| S5 | Category:Enhancing Magic | https://www.bg-wiki.com/ffxi/Category:Enhancing_Magic | 780288 | 2026-12-06 |
| S6 | Magic Critical Hit | https://www.bg-wiki.com/ffxi/Magic_Critical_Hit | 773113 | 2026-12-06 |
| S7 | Magic Damage | https://www.bg-wiki.com/ffxi/Magic_Damage | 777379 | 2026-12-06 |
| S8 | Temper | https://www.bg-wiki.com/ffxi/Temper | 634382 | 2026-12-06 |
| S9 | Red Mage (job gifts, via `data/rebuilt/job_gifts.json`) | https://www.bg-wiki.com/ffxi/Red_Mage | 752314 | as recorded in that file |

"Sword Enhancement" does not exist on BG Wiki (checked 2026-12-06); S1 documents the "Sword enhancement spell damage" stat.

Engine inputs: spec 01 `PlayerStats` (`EnhancingMagicSkill`, `MagicAccuracy`, `MagicAccuracySkill`), `GearSet` raw keys, `CharacterBuild` (main job, JP spent); spec 03 `EnemyStats`; spec 06 `MeleeRoundResult` hit kinds; spec 07 `ItemEffectTotals`.

## 3. Rules

### 3.1 Base damage (S1)

| Enhancing skill `s` | Base |
|---|---|
| s ≤ 180 | `fl(s / 9) + 5` |
| s > 180 | `fl((s − 180) / 8) + 25` |

S1's rows are "< 180" and "> 180"; both give 25 at 180, so the boundary row is immaterial. Checks: 150 → 21, 180 → 25, 188 → 26, 500 → 65, 650 → 83 (S1 Example 2: "650 Enhancing Magic Skill granting you a base Enspell damage of 83").

Tier I: S1 "determined only by the caster's total Enhancing Magic Skill at the time of cast". The caller may give `CastEnhancingSkill`; when null the current `PlayerStats.EnhancingMagicSkill` is used [E1]. Tier II uses the current skill every round (§3.5).

### 3.2 Per-hand flat and multiplier (S1, S2)

S1: "((Base Enspell damage + RDM Group 2 Merit Points + RDM Enspell Job Point Gifts + Sword Enhancement Spell Damage +n) × (Composure + Sword Enhancement Spell Damage +n%)) × Staff × Affinity × Resist × Resistance Rank Reduction × Day & Weather × TMDA × Potency Multipliers".

For hand `h` ∈ {Main, Sub}:

```
N_h   = base + Merits + Gifts + G_nonweapon[EnSpell Damage] + Weapon_h[EnSpell Damage]
Mul_h = 100 + (Composure ? 200 : 0) + G_nonweapon[EnSpell Damage%] + Weapon_h[EnSpell Damage%]     (percent)
x0_h  = fl(N_h × Mul_h / 100)
```

- S1: weapon "+n" and "+n%" "only applies to the weapon on which it is listed"; non-weapon "+n" "applies to both main and off-hand weapons"; merits and gifts "are applied to both". `Weapon_Main` = the Main item, `Weapon_Sub` = the Sub item when dual wielding; every other slot (including Ranged, Ammo, a grip or a shield) is non-weapon [E2].
- S2: Composure "Triples (+200%) the base damage of Enspells … any Enspell+n effect is also tripled"; "This ability is not accessible if Red Mage is set as a sub job". So `Composure` requires RDM main (`ArgumentException` otherwise).
- `Gifts` = Σ `job_gifts.json` RDM entries with `stat` `EnspellDamage` and `cost ≤` RDM JP spent, RDM main only (spec 01 §3.3 rule). Full JP: 5 + 5 + 6 + 7 = **23**.
- `Merits` = caller input `EnspellMerits` (≥ 0); spec 01's `MeritSet` has no enspell category [E3].
- Data values: Ayanmo Manopolas +2 `EnSpell Damage` 17, Vitiation Tights +3 5, Pukulatmuj +1 R15 11 and `EnSpell Damage%` 150, Crocea Mors R25C `EnSpell Damage%` 500, Demersal Degen +1 R15 `EnSpell Damage%` 50.
- S1: "not affected by the Magic Damage statistic or Magic Attack Bonus/Magic Defense Bonus"; "Enspells cannot Magic Burst".

### 3.3 Magic accuracy (S1)

S1: enspell magic accuracy uses "Magic Accuracy from various sources", "Magic Accuracy Skill from main hand weapons", "Enhancing Magic Skill (Red Mage main job only)".

```
MAcc = MagicAccuracy + MagicAccuracySkill + (RDM main ? EnhancingMagicSkill : 0) + ExtraMagicAccuracy
```

No dSTAT term (S1 lists none) [E4]. MEva, hit rate, resist states, RRR: spec 05 §3.10.2–§3.11 with the enspell element's rank (`ResistanceRankPercent`; S1: enspells "still benefit from the temporary change in a monster's Resistance Rank during a Skillchain"). One resist roll per hit (S1 "Magic Accuracy and Resist state calculations are performed on a per-hit basis").

### 3.4 Which hits carry tier I (S1)

S1: tier I damage "is applied to all physical melee strikes of an attack round". Spec 06 hit kinds:

| Kind | Carries tier I | Hand for §3.2 |
|---|---|---|
| Main | yes | Main |
| OffHand (dual-wield weapon) | yes | Sub |
| OffHand (second fist) | yes | Main (both fists are the Main weapon, spec 06 [M7]) |
| Kick | yes [E5] | Main |
| Zanshin | yes | Main |
| Daken | no (a ranged throw, not a melee strike) [E5] | — |

`EnspellPerRound = Σ_K ExpectedHits_K × E_hit(hand_K)`, with `ExpectedHits_K` from spec 06 §3.11 (it already applies the 8-attack limit and hit rate).

### 3.5 Tier II (S1)

- S1: "tier II Enspells only apply to the first hit of an attack round"; "Main-hand multi-attack hits do not receive any additional effect damage"; "Off-hand hits also do not receive any additional effect damage."
- Growth: "Each subsequent attack round beyond the first adds one point to a hidden counter … modifies base Enspell damage by +1 … until it has reached a cap equal to double the base Enspell damage based on your current Enhancing Magic Skill". So `base2 = min(base(currentSkill) + Counter, 2 × base(currentSkill))`. `Counter` is a caller input (≥ 0); null means fully grown (`2 × base`) [E6].
- The enspell lands with the first main-hand swing only, so `EnspellPerRound = (HitRate_Main / 100) × E_hit(Main)` [E7]. Zanshin, kicks, multi-attack and off-hand hits do not carry it.

### 3.6 Endark and Enlight

S1: "Endark/Enlight have a set initial potency that decays over time". All four return `Status = Unsupported`, reason `DecayingEnspell`, and `EnspellDamagePerRound = 0`.

## 4. Order of operations and expected value

Per hand, per scenario (resist state, day proc, weather proc, MCrit II proc), each step floored (S7 "After each multiplication step, the product is floored"):

| Step | Operation |
|---|---|
| 1 | `x = fl(N_h × Mul_h / 100)` (§3.2) |
| 2 | Staff ×1 (spec 05 §3.9) |
| 3 | Affinity `x = fl(x × (100 + Aff) / 100)` (spec 05 §3.8 + spec 07 §5.2) |
| 4 | Resist `x = fl(x × r)` |
| 5 | RRR `x = fl(x × rrr)` |
| 6 | Day & weather `x = fl(x × min(140, 100 + DW%) / 100)` (spec 05 §3.12) |
| 7 | TMDA `x = fl(x × (100 + MDT%) / 100)` |
| 8 | MCrit II `x = fl(x × 5/4)` when it procs (S6: applies to "Enspell damage") [E8] |
| 9 | Extra potency `x = fl(x × (100 + ExtraPotencyPercent) / 100)` |

`E_hit(h) = Σ probability × x`, exact rational, carried as `decimal`; the per-round value multiplies it by spec 06's `double` expected hits and is reported as `double` (spec 06 §4.2). S1's note that damage "is subject to rounding errors (1024/1000, or about ~2.4% increase)" is not modelled [E9].

`DamagePerRound` (spec 06) becomes `melee + EnspellDamagePerRound`; `DamagePerSecond` follows. TP values are unchanged.

## 5. Inputs and outputs

`EnspellSetup.From(PlayerStats stats, GearSet gear, CharacterBuild build, EnspellId spell, EnspellConditions conditions)` builds the per-hand values once per gear set. `EnspellConditions`: `Composure`, `EnspellMerits`, `CastEnhancingSkill?`, `Counter?` (tier II), `Day`, `Weather`, `Storm`, `ResistanceRankPercent` (default 100), `ExtraMagicAccuracy`, `ExtraAffinityPercent`, `ExtraPotencyPercent`.

Output on `MeleeRoundResult`: `EnspellDamagePerRound` (0 when no enspell) and `Enspell` (`EnspellBreakdown?`, null when no enspell): `Status`, `Reason`, `Base`, `MainFlat`, `MainMultiplierPercent`, `SubFlat?`, `SubMultiplierPercent?`, `MagicAccuracy`, `MagicEvasion`, `HitRate`, `ExpectedPerHitMain`, `ExpectedPerHitSub?`, `ExpectedProcsPerRound`, `DamagePerRound`.

## 6. Worked examples

Every number was recomputed with exact fractions by `tools-scratch/spec08/ex09.py` (21 asserted values, all equal; the scenario tables are printed by the script). Spec 06 values (swing distributions, hit rates) are given as `MeleeInputs` seam values (spec 06 §6.4), so the examples need no accuracy or delay arithmetic. Enemy: MagicEvasion 1100, Fire rank 100, MDT 0, affinity 0 unless stated.

### Example 1 — Enfire, one weapon, Composure, Firesday without obi

RDM main, full JP. EnhancingMagicSkill 500, MagicAccuracy 300, MagicAccuracySkill 255. Main Crocea Mors R25C (`EnSpell Damage%` 500); Hands Ayanmo Manopolas +2 (17), Legs Vitiation Tights +3 (5). Composure, merits 0. Day Firesday.

- Base **65**; N = 65 + 0 + 23 + 22 = **110**; Mul = 100 + 200 + 500 = **800**; x0 = **880**.
- MAcc = 300 + 255 + 500 = **1055**; dMAcc −45 → 50 + fl(−22.5) = **27%**.
- Scenario damages: day proc (1/5) 968 / 484 / 242 / 121; no proc (4/5) 880 / 440 / 220 / 110.
- **E_hit = 2033727663/5000000 = 406.7455326.**
- Spec 06 seam: DA 10, TA 0, QA 0, no OA → swings 1.1; HitRate_Main 95 → ExpectedHits **1.045**.
- **EnspellDamagePerRound = 1.045 × 406.7455326 = 425.049081567.**

### Example 2 — Enfire, dual wield with multi-attacks, MCrit II

As Example 1, plus Sub Demersal Degen +1 R15 (OA2 45, `EnSpell Damage%` 50), DA 12, TA 6 (Temper II, S8), MagicCritRateII 5. HitRate_Main 95, HitRate_Off 90.

- Main distribution (spec 06 §3.4): P3 0.06, P2 0.1128, P1 0.8272 → swings **1.2328**. Off hand with OA2 45: P3 0.06, P2 0.1128 + 0.8272 × 0.45 = 0.48504, P1 0.45496 → swings **1.60504**. No 8-attack cut (max 6).
- ExpectedHits main 1.2328 × 0.95 = **1.17116**; off 1.60504 × 0.90 = **1.444536**.
- Main: N 110, Mul 800, x0 880. Unresisted, day proc, MCrit II: 880 → D&W 968 → MCrit 1210. **E_hit(Main) = 20591018973/50000000 = 411.82037946.**
- Sub: N 110 (Crocea's percent does not apply), Mul = 100 + 200 + 50 = 350, x0 **385**. Unresisted, day proc, MCrit II: 385 → 423 → 528. **E_hit(Sub) = 17986402863/100000000 = 179.86402863.**
- Per round: main **482.3075556083736**, off **259.82006446106568**, **EnspellDamagePerRound = 742.12762006943928.**

### Example 3 — Enfire II on the Example 2 set

Tier II, same caster and conditions.

| Counter | base2 | N | x0 | E_hit(Main) | per round (× 0.95) |
|---|---|---|---|---|---|
| 10 | min(65 + 10, 130) = **75** | 120 | 960 | 44926892919/100000000 = **449.26892919** | **426.8054827305** |
| null (grown) | **130** | 175 | 1400 | 16378214343/25000000 = **655.12857372** | **622.372145034** |
| 70 | min(135, 130) = **130** | 175 | 1400 | same as null | same as null |

Off-hand and multi-attack hits add nothing; the 1.17116 expected main hits of Example 2 are not used.

### Example 4 — rank 50 resist floor, no Composure, weapon flat bonus

RDM main, full JP, Main Pukulatmuj +1 R15 (`EnSpell Damage` 11, `EnSpell Damage%` 150), no other enspell gear, no Composure, no day. Enemy Fire rank 50.

- N = 65 + 23 + 11 = **99**; Mul 250; x0 fl(247.5) = **247**.
- MEva fl(1100 × 1.126) = 1238; hit floored to **5%**; combined factors 1/2, 1/4, 1/8, 1/16 → damages **123 / 61 / 30 / 15** with probabilities 1/20, 19/400, 361/8000, 6859/8000.
- **E_hit = 37219/1600 = 23.261875.**

### Example 5 — unit tests

- Base damage: skill 0 → 5; 150 → 21; 179 → 24; 180 → 25; 181 → 25; 188 → 26; 500 → 65; 650 → 83.
- No enspell: spec 06 Examples A–F give identical results with `MeleeOptions.Enspell = null` and `EnspellDamagePerRound = 0`, `Enspell = null`.
- Endark → `Unsupported` (`DecayingEnspell`), `EnspellDamagePerRound` 0, melee values unchanged.
- Composure with WAR main → `ArgumentException`.
- Daken: a NIN/RDM with a shuriken and Enfire (Enhancing skill from the sub job) gets no enspell on Daken; MAcc has no skill term (not RDM main).

## 7. Public API

Namespace `FFXIGearOptimizer.Engine.Melee` (spec 06). Names in this block are required.

```text
public enum EnspellId { Enfire, Enblizzard, Enaero, Enstone, Enthunder, Enwater,
                        EnfireII, EnblizzardII, EnaeroII, EnstoneII, EnthunderII, EnwaterII,
                        Enlight, Endark, EnlightII, EndarkII }
public sealed record EnspellConditions { /* §5, init-only */ }
public sealed record EnspellSetup
{
    public static EnspellSetup From(PlayerStats stats, GearSet gear, CharacterBuild build,
                                    EnspellId spell, EnspellConditions conditions, ItemEffectTotals? effects = null);
}
public sealed record MeleeOptions            // spec 06, one member added
{
    public EnspellSetup? Enspell { get; init; } = null;
}
// MeleeRoundResult (spec 06) gains:
//   public double EnspellDamagePerRound { get; }      // 0 when Enspell is null or unsupported
//   public EnspellBreakdown? Enspell { get; }          // null when Enspell is null
public sealed record EnspellBreakdown(EnspellStatus Status, string? Reason, int Base, int MainFlat, int MainMultiplierPercent,
    int? SubFlat, int? SubMultiplierPercent, int MagicAccuracy, int MagicEvasion, decimal HitRate,
    decimal ExpectedPerHitMain, decimal? ExpectedPerHitSub, double ExpectedProcsPerRound, double DamagePerRound);
public enum EnspellStatus { Ok, Unsupported }
```

- `MeleeRoundCalculator.Compute(...)` keeps its signatures; it reads `options.Enspell`. `EnspellSetup.From` holds everything that does not depend on the enemy (N and Mul per hand, MAcc, element, forced elements). `Compute` then computes `E_hit` per hand with fixed loops (at most 2 × 2 × 2 × 4 scenarios) and allocates nothing beyond the `EnspellBreakdown`.
- `EnspellSetup` is immutable and safe to reuse across `Compute` calls.

**Tests** (`EnspellTests.cs`): each §6 example asserting every bold value and the scenario damages; the no-enspell equality test over spec 06's examples; the Unsupported and exception cases of Example 5.

## 8. Assumptions

| # | Assumption |
|---|---|
| E1 | Tier I base uses `CastEnhancingSkill` if given, else the current skill. |
| E2 | Only Main (and Sub when dual wielding) are "weapons" for S1's per-weapon rule; non-weapon `EnSpell Damage%` (none in the data today) applies to both hands. |
| E3 | RDM enspell merits are a caller input. |
| E4 | No dSTAT in enspell magic accuracy (S1's list has none). |
| E5 | Kicks carry tier I (they are physical melee strikes); Daken does not (ranged throw). |
| E6 | Tier II counter is a caller input; null = fully grown. |
| E7 | Tier II needs the first main-hand swing to land; a miss followed by a landed hit (multi-attack, off hand, Zanshin) carries nothing. |
| E8 | MCrit II goes after TMDA, as in spec 05 and spec 08. |
| E9 | S1's "1024/1000" rounding note is not modelled. |

No contradictions between the pages read were found for enspells. One data observation is in the report: Crocea Mors R25C carries `EnSpell Damage%` 500 in `data/gear_overrides.json`; this spec uses the data value as given.

## Errata

- **N1.** Spec 07's occasional-damage effects (Empyrean aftermath, Relic first swing and similar) scale physical damage only, never the enspell. This confirms the implementation.
- **N2.** The RDM Enspell Damage +23 job-point gift comes from `job_gifts.json` only. `job_mastery_bonuses.json` lists the same 23; whoever applies mastery bonuses as stats must not add it a second time.
