# Spec 07 — Item effects on weapon skills and melee rounds

Functional specification (no code). Some items change weapon skill (WS) or melee round damage through effects that the item export (`data/*.json`) does not hold as plain stats: hidden "WS damage +N%" bonuses, aftermaths, "occasionally attacks N times", "occasionally deals N× damage", elemental obis, gorgets and belts, and a few named weapons. This spec defines a small set of typed **effect kinds**, says which quantity of specs 04 (physical WS), 05 (magical/hybrid WS) and 06 (melee round) each one changes, and defines how the engine resolves them for a gear set and a situation. The per-item values live in `data/rebuilt/item_effects.json`, built per `specs/data-requests/item-effects.md`.

Every rule cites a BG Wiki page by its number in section 1. Where BG Wiki is silent or contradicts itself, the chosen reading is listed in section 9 and marked **[A#]** where used. Contradictions between pages are in section 10.

## 1. Sources

All pages read 2026-12-02. "rev" is the MediaWiki revision id returned by the API (`action=parse&prop=wikitext|revid`, or `action=query&prop=revisions&rvprop=ids|content`). URL = `https://www.bg-wiki.com/ffxi/<Page>` with spaces as `_`.

### 1.1 Mechanics pages

| # | Page | rev |
|---|---|---|
| S1 | Weapon Skill Damage | 766072 |
| S2 | Aftermath | 776717 |
| S3 | Relic Aftermath | 609674 |
| S4 | Mythic Aftermath | 578866 |
| S5 | Empyrean Aftermath | 766069 |
| S6 | Aeonic Aftermath | 753746 |
| S7 | Prime Aftermath | 767933 |
| S8 | Occasionally Attacks X Times (page "Occasionally Attacks Twice" redirects here) | 741582 |
| S9 | Magic Damage | 777379 |
| S10 | Weather | 781565 |
| S11 | Days of the Week (page "Day" redirects here) | 781580 |
| S12 | Category:Elemental Obi (page "Elemental Obis" redirects here) | 781640 |
| S13 | Category:Elemental Gorgets | 781638 |
| S14 | Category:Elemental Belts | 781637 |
| S15 | Category:Elements | 580338 |
| S16 | Elemental Wheel | 438477 |
| S17 | BGWiki:Ultimate Weapon Augments (page "Ultimate Weapon Augments" redirects here) | 761208 |
| S18 | Category:Mythic Weapons (Ergon note §) | 776722 |
| S19 | Category:Skillchain | 782554 |
| S20 | Savage Blade | 741022 |
| S21 | Atonement | 741075 |
| S22 | Retribution | 766402 |

### 1.2 Item pages

| # | Page | rev | | # | Page | rev |
|---|---|---|---|---|---|---|
| I1 | Naegling | 766319 | | I30 | Ragnarok (Level 119 III) | 582665 |
| I2 | Karambit | 766317 | | I31 | Spharai (Level 119 III) | 674586 |
| I3 | Maxentius | 766327 | | I32 | Yoichinoyumi (Level 119 III) | 765783 |
| I4 | Tauret | 766318 | | I33 | Aymur (Level 119 III) | 582713 |
| I5 | Kaja Sword | 574224 | | I34 | Burtgang (Level 119 III) | 598209 |
| I6 | Dolichenus | 766321 | | I35 | Carnwenhan (Level 119 III) | 697409 |
| I7 | Shining One | 766324 | | I36 | Death Penalty (Level 119 III) | 770295 |
| I8 | Lycurgos | 766322 | | I37 | Epeolatry (Level 119 III) | 648472 |
| I9 | Hachimonji | 766326 | | I38 | Idris (Level 119 III) | 666001 |
| I10 | Xoanon | 766328 | | I39 | Kenkonken (Level 119 III) | 778097 |
| I11 | Ultio Grip | 748403 | | I40 | Laevateinn (Level 119 III) | 744701 |
| I12 | Kraken Club | 731136 | | I41 | Nagi (Level 119 III) | 582716 |
| I13 | Demers. Degen +1 (page "Demersal Degen +1" redirects here) | 757743 | | I42 | Nirvana (Level 119 III) | 582718 |
| I14 | Blurred Sword +1 | 428366 | | I43 | Tizona (Level 119 III) | 582719 |
| I15 | Tenkomaru | 712306 | | I44 | Yagrush (Level 119 III) | 677419 |
| I16 | Hachirin-no-Obi | 767461 | | I45 | Gastraphetes (Level 119 III) | 765784 |
| I17 | Karin Obi | 637174 | | I46 | Masamune (Level 119 III) | 582700 |
| I18 | Twilight Cape | 700576 | | I47 | Verethragna (Level 119 III) | 761287 |
| I19 | Orpheus's Sash | 678545 | | I48 | Twashtar (Level 119 III) | 713481 |
| I20 | Zodiac Ring | 729365 | | I49 | Armageddon (Level 119 III) | 765787 |
| I21 | Fotia Gorget | 670641 | | I50 | Chango | 766007 |
| I22 | Fotia Belt | 692694 | | I51 | Fail-Not | 765789 |
| I23 | Flame Gorget | 576315 | | I52 | Fomalhaut | 765790 |
| I24 | Flame Belt | 773976 | | I53 | Caliburnus (Level 119 II) | 689165 |
| I25 | Mandau (Level 119 III) | 674588 | | I54 | Caliburnus (Level 119 III) | 692668 |
| I26 | Kikoku (Level 119 III) | 582667 | | I55 | Lorg Mor (Level 119 III) | 763858 |
| I27 | Guttler (Level 119 III) | 665966 | | I56 | Opashoro (Level 119 III) | 771777 |
| I28 | Apocalypse (Level 119 III) | 582670 | | I57 | Drepanum | 766323 |
| I29 | Gungnir (Level 119 III) | 592547 | | I58 | Nandaka | 766320 |

The other Relic/Mythic/Empyrean/Aeonic/Prime item pages (for example "Excalibur (Level 119 III)", "Almace (Level 119 III)", "Sequence") were read for section 4 and are cited per item in `item_effects.json`. Pages that do not exist (checked 2026-12-02): "Occasionally Attacks", "Occasionally Attacks Twice or Thrice", "Aegis (Level 119 III)", "Ochain (Level 119 III)", "Gjallarhorn (Level 119 III)", "Daurdabla (Level 119 III)" (shields and instruments: "Shields and Instruments lack any Aftermath effects", S2).

## 2. Scope

### 2.1 In scope

An effect is in scope when it changes the damage, hit count, accuracy, attack, critical rate or TP of a WS or of a melee/ranged attack round, and the item export does not already carry it as a plain stat key. The item families are:

1. Named WS damage bonuses: hidden Relic/Mythic bonuses, Rank-15 augment bonuses of Ultimate Weapons, and items whose description says `"<WS>" damage +N%` (Naegling, Karambit, Maxentius, Tauret, Kaja weapons, other Ambuscade weapons, Ultio Grip, Dervish Sword, Foreshock Sword).
2. Aftermaths: Relic, Mythic/Ergon, Empyrean, Aeonic, Prime (S2–S7).
3. "Occasionally attacks N times" and "occasionally deals N× damage" (S8, Relic hidden effects, aftermaths).
4. Day/weather and elemental-affinity items: the nine elemental obis, Twilight Cape, Orpheus's Sash (S9–S12).
5. Elemental gorgets and belts, Fotia Gorget and Fotia Belt (fTP, S13, S14).
6. A few named-weapon extras: Naegling WS attack, Shining One and Tauret critical rate, Lycurgos TP Bonus, Dolichenus WSD, Hachimonji Store TP conversion, Fail-Not/Fomalhaut TP Bonus restriction, Karambit Store TP on critical hits.

### 2.2 Already in the export (not repeated here)

- `OA2`…`OA8` (Kraken Club, Blurred Knife +1, Demersal Degen +1), `Double Damage%`, `DA Damage%`, `TA Damage%`, `* Elemental Bonus` other than Orpheus's Sash, `Weapon Skill Accuracy`, `Elemental WS Damage%`: plain keys, read by the WS/round specs directly (spec 01 §2.4 passes most of them through).
- Two raw keys are **replaced** by this spec and must not also be read (`replacesRawKeys`, §8.2): `ftp` on Fotia Gorget and Fotia Belt (S13/S14 rule instead), and `Elemental Bonus` on Orpheus's Sash (distance rule, §5.2, instead of a flat 15).

### 2.3 Loader-converted keys

`WeatherStats` (spec 01 §2.4 ignores it, A12 there) is converted by the effect catalog at load into `stat` effects with a weather condition (§3.3, condition `weather`). Example: Shigure Tekko +1 `{"Water":{"Accuracy":30,"Attack":30}}` becomes Accuracy +30 and Attack +30 while the weather element is Water (single or double). `AbilityStats` stays out of scope (Jumps, Flourishes, Grimoire are not modelled by specs 02–06).

### 2.4 Out of scope (with reason)

Zodiac Ring and similar "elemental magic" day bonuses (I20: "Does not work for … Cures and spells like Impact", applies to Elemental Magic spells, not WS); Maxentius magic-burst bonus (spells only, I3); Drepanum skillchain bonus by MP (skillchain damage, I57); Nandaka defense down ("Roughly Defense -1% per enfeebling effect", I58: not exact); Xoanon Magic Damage by TP (only the 3000-TP value is given, I10; recorded as a gap); Gokotai Regain; Ullr ranged accuracy at distance; pet/avatar/automaton parts of aftermaths; aftermath effects that do not change damage (Regen, Refresh, Damage Taken, Enmity, Shock Spikes, durations); Iridescence (no Iridal/Chatoyant Staff in the export).

## 3. Effect kinds

Every effect has a `kind`, a `slots` list (the item must be equipped in one of these `GearSlot`s for the effect to apply) and an optional `when` (conditions, §3.12). Values are in the units given per kind. Eleven kinds:

### 3.1 `wsDamage` — "Weapon Skill Potency Bonus"

Fields: `ws` (list of WS names, as in `data/rebuilt/weaponskills.json`), `percent`, `augmented` (bool).

- `augmented = false` adds `percent/100` to **WsPotencyBonus**; `augmented = true` adds to **AugmentedWsPotencyBonus**. S1: "Weapon Skill Potency Bonus includes "Name of Weapon Skill Damage +__%" damage bonuses on items … or the hidden bonuses on certain Ultimate Weapons"; augmented "Name: DMG +__%" bonuses "are calculated separately and not additive with non-augmented bonuses".
- Specs 04/05 apply `(1 + WsPotencyBonus)` and then `(1 + AugmentedWsPotencyBonus)` as two separate multipliers of the WS damage, flooring after each (S1, magical formula: "… × WSD Boost JT × Weapon Skill Potency Bonus × Augmented Weapon Skill Potency Bonus", "Every multiplication/division in the next step is floored after"; physical: listed under "Sources known to affect All hits and are Multiplicative with Flooring Between Steps").
- It multiplies **every hit** of a physical WS (I1: "The "Savage Blade" damage boost applies to all hits in the Weapon Skill"; same note on I2, I3, I4, I7), the whole magical damage of a magical WS, and both parts of a hybrid WS.
- Two non-augmented sources for the same WS add (Xoanon +20% and Ultio Grip +10% on Retribution = +30%) **[A3]**.
- Example of the two terms: Relic hidden +40% and Rank-15 augment +20% give `1.40 × 1.20 = 1.68` (I25: "At Rank 15 Augment level, total damage bonus is +68% because they are different terms in the equation that get multiplied together"); Mythic +30% and +15% give `1.30 × 1.15 = 1.495` (I41: "+49.5%").

### 3.2 `ftp` — raises fTP

Fields: `value` (decimal fTP added), optional `ws` (list; absent = every WS).

- Adds `value` to **FtpBonus**. Specs 04/05 add FtpBonus to the fTP of the **first hit**; when the WS's fTP replicates (`ftpReplicates` in weaponskills.json) later hits get the same raised fTP (S13: "add 25/256 fTP (~+0.1) to the first hit. Many Weapon Skills have their first hit's fTP copied over to all the remaining hits as well").
- Gorgets and belts: `value = 25/256 = 0.09765625`, with condition `skillchain` (§3.12). Gorget plus belt = 50/256 (S1: "when used together they raise the fTP modifier by 50/256").
- Applies to magical WS fTP as well **[A12]**.

### 3.3 `stat` — adds to a stat

Fields: `stat` (an `ItemEffectStat`, §8.3), one value form, `during` (`always` | `weaponSkill` | `autoAttack`), `hand` (`both` | `self`, default `both`).

Value forms (exactly one):

| Form | Meaning |
|---|---|
| `value` | constant |
| `tpFormula {slope, intercept, floor}` | `v = slope × TP + intercept`, then `floor` if `floor` is true |
| `tpAnchors [[tp, v], …]` | linear interpolation between anchors, constant outside them, no rounding |
| `perUnit {unit, unitValue, cap, floor}` | `v = unitValue × units`, floored if `floor`, then `min(v, cap)` if cap given; `unit` is `buffCount`, `skillchainSteps` or `currentHp` from the context (§6.2) |

`hand = self` means the stat applies only to hits made by the weapon carrying the effect (Tauret: "only Tauret itself gets the critical hit bonus", I4). `during = weaponSkill` applies only while computing a WS; `autoAttack` only to melee rounds (and only to auto-attack hits).

Where each stat goes is in §7.2.

### 3.4 `occasionalAttacks` — "grants occasionally-attacks-N"

Fields: `distribution` (map N → percent, N in 2..8), `hand` (`self` | `offHandOnly`), `weaponSkills` (`never` | `oncePerWeaponSkill`).

- Adds an "occasionally attacks N times" table to the hand holding the weapon, in the same representation as the export's `OA2`…`OA8` keys (percent chance that a swing becomes N attacks). S8: OAT "is only present on weapons and only applies to the weapon on which the statistic is present", is "processed after Quadruple Attack, Triple Attack, and Double Attack checks", and "the total attacks per round from all multi-attack sources are limited to eight". Spec 06 owns that ordering.
- Ordinary OAT does not apply to WS (S8: "generally does not apply to weapon skills"); Mythic Aftermath Lv3 does, once: "can trigger once on any physical Weapon Skills" (S4) → `oncePerWeaponSkill`. Spec 04 then adds at most one OA proc to the WS.
- `{2: 40, 3: 20}` means 40% two attacks, 20% three attacks, 40% one attack **[A4]**.

### 3.5 `occasionalDamage` — "occasionally deals N× damage"

Fields: `multipliers` (map k → percent; k may be 2, 2.5 or 3), `hits` (`firstMainHandSwing` | `allHitsOfWeapon` | `firstHitOfWeaponMainHand` | `firstRangedShot` | `allRangedShots`), `weaponSkills` (`never`).

- On a proc the hit's **base damage** is multiplied by k before pDIF. S5: "the position of the "k" term that doubles the damage is implemented directly after base damage like relics. IE: Damage = floor(floor((wpn+fSTR)*k*pDIF)*1~1.05)".
- Relic hidden effects: first swing of the round only, "Will never activate on hits from Double Attack, Triple Attack, etc." (I25) → `firstMainHandSwing` **[A5]**.
- Empyrean aftermath: "can proc on any additional hits (Double Attack, Triple Attack, Zanshin)" but "cannot proc on Weapon Skills" (S5) → `allHitsOfWeapon`.

### 3.6 `aftermath` — container

Fields: `family` (`relic` | `mythic` | `empyrean` | `aeonic` | `prime`), `ws` (the WS that creates it, informational), `levels` (list of `{level, minTp, maxTp, effects[]}`; inner effects use kinds 3.3–3.5 and never carry their own `slots`).

The aftermath applies only when the context has an `ActiveAftermath` (§6.2) and this item is in its `slots`. The level is the entry whose `[minTp, maxTp]` contains `ActiveAftermath.Tp`. That TP excludes TP Bonus (S2: "No form of TP Bonus influences Aftermath duration or effect"; "TP Bonus effects from gear and other sources do not have any effect on these Aftermath tiers").

### 3.7 `forceDayWeather` — elemental obis

Fields: `elements` (list of `Element`). The resolver unions these into `ForcedDayWeatherElements`, which is spec 05's `ObiElements`: spec 05 §3.12.3 forces a day or weather proc whose **day/weather element** is in the set (I17: "Gain full benefit of Firesday/fire weather bonuses"; I16: "Gain full benefit of day and weather bonuses"; S12: "Each obi forces the day/weather elemental bonus or penalty of one particular element … to occur 100% of the time"). Obis also force penalties (S12: "The Obis will also force penalties for opposed elements").

### 3.8 `dayWeatherBonus` — Twilight Cape

Fields: `value` (5, percent). Sets `DayWeatherBonusPercent` = 5, which is spec 05's `TwilightCape` input; spec 05 §3.12.2 applies it on a matching day or weather proc, never twice, never as a penalty (S9: "Twilight Cape and matching weather proc or matching day proc (will never apply twice): +0.05"; S12: "This effect will never apply as a penalty") **[A10]**.

### 3.9 `affinity` — Orpheus's Sash

Fields: `elements` (`all` or list), `near {yalms, value}`, `far {yalms, value}`. Adds an integer percent to spec 05's `AffinityPercent` (S9 §Affinity; I19: "≤1.93' Elemental Affinity = +15", "≥13' Elemental Affinity = +1"). See §5.2.

### 3.10 `storeTpToMultiAttack` — Hachimonji

Fields: `tiers` `[{from, to, stat}]`. With the weapon in Main, total Store TP `s` is converted for auto-attacks: DoubleAttack += min(s, 100), TripleAttack += clamp(s − 100, 0, 100), QuadAttack += max(s − 200, 0) (I9 table: "1~100 Double Attack +1%", "101~200 Triple Attack +1%", "201+ Quadruple Attack +1%"; example "Store TP of +137 would have Double Attack +100% and Triple Attack +37%"). Store TP then does not change TP on hits of a multi-attack proc and still changes single hits and WS hits (I9). Spec 06 applies the TP part.

### 3.11 `restrictTpBonus` — Fail-Not, Fomalhaut

Fields: `skills` (list of combat skills). The item's own `TP Bonus` counts only for WS of those skills (I51: "The TP Bonus from this weapon is only applied to Archery weapon skills"; I52 the same for Marksmanship). The resolver reports the amount to remove as `TpBonusRemoved`.

### 3.12 Conditions (`when`)

All present conditions must hold. Absent = no restriction.

| Condition | Holds when |
|---|---|
| `ws: [names]` | the WS being computed is in the list |
| `wsSkills: [skills]` | the WS's `weaponType` is in the list (Shining One: Polearm) |
| `rangedWs: false` | the WS is not a ranged WS (Naegling, Shining One) |
| `skillchain: [properties]` | the WS's `skillchain` list shares at least one property with the list (gorgets/belts, S13 table) |
| `weather: Element` | the context weather element equals it (single or double) |
| `inFrontOfTarget: true` | the context says the player is in front of the target (Tenkomaru, I15: "When in front of enemy") |

## 4. Item families

Values below are what `item_effects.json` must contain; the request lists every item. "Main" = `slots: ["Main"]`; ranged weapons use `["Ranged"]`. An "(sub)" copy of an item in the export (e.g. `Almace (sub)`) carries the same effects as its main-hand entry; the slot conditions make them inactive in Sub **[A21]**.

### 4.1 Relic (119 III; S3, S17, item pages)

All relics: hidden `wsDamage` +40 on their WS (e.g. I25 "Mercy Stroke damage +40%", I30 "Scourge damage +40%"), slots Main (Ranged for Yoichinoyumi/Annihilator). R15 entries add `wsDamage` +20 `augmented` (S17, e.g. "Mercy Stroke: Damage +20%"; the "Main Hand:" rows keep slots Main). Hidden first-swing effect (`occasionalDamage`) and the 119 III aftermath (one level, 1000–3000 TP; "Potency is constant regardless of TP", S3):

| Weapon | WS | First swing (k, rate) | Aftermath (damage-relevant parts) |
|---|---|---|---|
| Spharai | Final Heaven | 3, 13% ("first main-hand swing", I31) | SubtleBlow +10, KickAttacks +15 |
| Mandau | Mercy Stroke | 3, 13% | CritRate +5, CritDamage +5 |
| Excalibur | Knights of Round | 3, 13% | none (Regen/Refresh) |
| Ragnarok | Scourge | 2.5, 16% | Accuracy +15, CritRate +10 |
| Guttler | Onslaught | 2.5, 16% | AttackPct +10 |
| Bravura | Metatron Torment | 2, 20% | none (Damage taken, Regen) |
| Apocalypse | Catastrophe | 2, 20% | Accuracy +15, JobAbilityHaste +10% ("Job Ability Type Haste", S3) |
| Gungnir | Geirskogul | 2.5, 16% | AttackPct +5, DoubleAttack +5 |
| Kikoku | Blade: Metsu | 3, 16% | AttackPct +10, SubtleBlow +10 |
| Amanomurakumo | Tachi: Kaiten | 2.5, 16% | StoreTP +10, Zanshin +10 |
| Mjollnir | Randgrith | 3, 13% | Accuracy +20, MagicAccuracy +20 |
| Claustrum | Gate of Tartarus | 2.5, 16% | none (Damage taken, Refresh) |
| Yoichinoyumi | Namas Arrow | 3, 13%, `firstRangedShot` | RangedAccuracy +30, Snapshot +5 |
| Annihilator | Coronach | 3, 13%, `firstRangedShot` | RangedAttackPct +10 |

### 4.2 Mythic and Ergon (119 III; S4, S17, S18, item pages)

- Hidden `wsDamage` +30 on the mythic WS (e.g. I41 "Blade: Kamu damage +30%"). **Ergon weapons (Epeolatry, Idris) have none**: "completed Ergon Weapons lack the 30% damage boost factor" (S18).
- R15: `wsDamage` +15 `augmented` (S17), except Burtgang (§10 C1).
- Aftermath levels (S4: "1000-1999 TP, 2000-2999 TP, and 3000TP for Level 3"): Lv1 and Lv2 from the item page's `am1`/`am2`; Lv3 `occasionalAttacks {2: 40, 3: 20}`, `oncePerWeaponSkill` (S4 95~119/III table: "40% 2x / 20% 3x"). The standard formulas (I41 and most mythics):
  - melee: Lv1 Accuracy `floor(TP/50 + 10)`; Lv2 Attack `floor(TP × 0.06 − 80)`. These agree with the S4 ranges "Accuracy 30~49", "Attack 40~99".
  - Death Penalty: Lv1 RangedAccuracy `floor(TP/50 + 10)`, Lv2 RangedAttack `floor(TP × 0.06 − 80)` (I36); Lv3 `occasionalDamage {2: 40, 3: 20}`, `allRangedShots`, `weaponSkills: never` (I36: "Occasionally deals double (40%?) or triple (20%?) damage") **[A8]**. Gastraphetes the same kinds, Lv1/Lv2 values unknown ("?", I45) → gaps.
  - Laevateinn, Murgleis, Tupsimati, Idris: Lv1 MagicAccuracy unknown ("?") → gap; Lv2 MagicAttackBonus `floor(TP/50 − 10)` (I40, I38).
  - Kenkonken: Lv3 `hand: offHandOnly` (I39: "(Offhand Only)").
  - Tizona: Lv1 Accuracy standard; Lv2 Magic Accuracy unknown → gap (I43).
  - Nirvana, Carnwenhan, Yagrush: page formulas contradict S4 (§10 C2, C3) → see [A19].

### 4.3 Empyrean (119 III; S5, S17)

- No hidden WS bonus (WS pages list only "Empyrean Aftermath"). R15: `wsDamage` +10 `augmented` on the empyrean WS (S17), none for Gambanteinn ("Dagan" potency) and Hvergelmir ("Myrkr" potency).
- Aftermath (119 III, "Occasional Triple Damage", S5): Lv1 1000–1999 30%, Lv2 2000–2999 40%, Lv3 3000 50% → `occasionalDamage {3: rate}`, `allHitsOfWeapon` (Gandiva, Armageddon: `allRangedShots` **[A6]**), `weaponSkills: never`. Verethragna: `firstHitOfWeaponMainHand` **[A7]**.

### 4.4 Aeonic (S6, S17)

- No hidden WS bonus. R15: `wsDamage` +10 `augmented` (S17, e.g. "Upheaval: Damage +10%").
- Aftermath: SkillchainBonus and MagicBurstBonus by TP band (S6): 1000–1499: 3; 1500–1999: 4; 2000–2199: 5; 2200–2399: 6; 2400–2599: 7; 2600–2799: 8; 2800–2999: 9; 3000: 10 (levels 1, 1, 2, 2, 2, 2, 2, 3). "The Aeonic Skillchain Bonus is subject to the 50% cap" (S6); the cap belongs to the skillchain consumer, the resolver reports the raw sum.
- Fail-Not and Fomalhaut: `restrictTpBonus` (Archery / Marksmanship).

### 4.5 Prime (S7, I53–I56)

Export `<Name> IV` = BG Wiki "(Level 119 II)" (stage 4), `<Name> V` = "(Level 119 III)" (stage 5) (Caliburnus IV DMG 172 = I53 "DMG:172"; Caliburnus V DMG 181 = I54). Aftermath "Physical damage limit+" (S7: "Stage 4 = 4% to 10%", "Stage 5 = 6% to 12%"; S2: "scale the PDL+ amount from 1000 to 3000 TP in a linear fashion"): one level 1000–3000, `stat PDL tpFormula {slope 0.003, intercept 1}` (IV) or `{0.003, 3}` (V), no floor **[A13]**. Lorg Mor and Opashoro instead (S7): Lorg Mor IV MagicDamage 30/50/80 at 1000/2000/3000 (Cure part ignored) **[A14]**, Lorg Mor V unknown (gap); Opashoro IV at 3000: MagicAttackBonus +30, MagicDamage +50; V at 3000: +40, +80; lower TP unknown (gap). Loughnashade (horn) has no aftermath (S2).

### 4.6 Named WS weapons and others

| Item | Effects (source) |
|---|---|
| Naegling | `wsDamage` Savage Blade +15, Main (I1, S20); `stat AttackPct perUnit buffCount unitValue 1`, `during weaponSkill`, `rangedWs: false`, Main (I1: "Attack +1% per buff effect", "Applies to all Weapon Skills", "Does not apply to Ranged Weapon Skills") |
| Kaja Sword | Savage Blade +15, Main (I5) |
| Karambit, Kaja Knuckles | Asuran Fists +50 (I2); Karambit also `stat StoreTP 50 during autoAttack` on critical hits only (I2: ""Auto-Attack": "Store TP"+50 gained when landing critical hits") — `when` condition `criticalHitsOnly` for spec 06 |
| Maxentius, Kaja Rod | Black Halo +50, Main |
| Tauret, Kaja Knife | Evisceration +50, Main; Tauret also `stat CritRate tpAnchors [[0,50],[3000,0]]`, `during autoAttack`, `hand self` (I4: "When TP = 0, Critical Hit Rate bonus is +50%; when TP = 3000 … +0%", "Is not active during Weapon Skills") **[A15]** |
| Dolichenus, Kaja Axe | Decimation +120, Main; Dolichenus also `stat WeaponSkillDamage perUnit skillchainSteps unitValue 3`, `during weaponSkill`, Main (I6) **[A17]** |
| Gokotai, Kaja Katana | Blade: Ku +60, Main |
| Hachimonji, Kaja Tachi | Tachi: Kasha +25; Hachimonji also `storeTpToMultiAttack` (I9) |
| Lycurgos, Kaja Chopper | Steel Cyclone +30; Lycurgos also `stat TPBonus perUnit currentHp unitValue 0.2 floor cap 1000`, `during weaponSkill` (I8: "TP Bonus = Current HP ÷ 5", "caps at +1000") **[A16]** |
| Nandaka, Kaja Claymore | Ground Strike +15 |
| Shining One, Kaja Lance | Impulse Drive +40; Shining One also `stat CritRate tpAnchors [[1000,5],[2000,10],[3000,15]]`, `during weaponSkill`, `wsSkills [Polearm]`, `rangedWs false` (I7) **[A15]** |
| Drepanum, Kaja Scythe | Spiral Hell +100 |
| Xoanon, Kaja Staff | Retribution +20 |
| Ultio Grip | Retribution +10, slots Sub (I11: "Increases Retribution damage by 10%", marked {{Verification}} on S22) |
| Ullr, Kaja Bow | Empyreal Arrow +50, Ranged |
| Dervish Sword, Foreshock Sword | Spinning Slash +35 |
| Blurred Sword +1 | `occasionalAttacks {2: ?}` — rate not on BG Wiki (I14) → gap |
| Tenkomaru | `occasionalAttacks {2: ?}`, `inFrontOfTarget` (I15) → rate gap |

### 4.7 Gorgets, belts, obis, cape, sash

- Fotia Gorget (Neck), Fotia Belt (Waist): `ftp 25/256`, every WS; `replacesRawKeys ["ftp"]` (I21: "This is not Weapon Skill Damage proper … it adds 25/256 ƒTP").
- Elemental gorgets (Neck) and belts (Waist): `ftp 25/256` and `stat Accuracy +10 during weaponSkill`, both with `skillchain` (S13, S14 tables): Flame — Liquefaction, Fusion; Soil — Scission, Gravitation; Aqua — Reverberation, Distortion; Breeze — Detonation, Fragmentation; Snow — Induration, Distortion; Thunder — Impaction, Fragmentation; Light — Transfixion, Fusion, Light; Shadow — Compression, Gravitation, Darkness (§10 C10).
- Elemental obis (Waist): `forceDayWeather` with their element (Karin Fire, Hyorin Ice, Furin Wind, Dorin Earth, Rairin Lightning, Suirin Water, Korin Light, Anrin Dark); Hachirin-no-Obi all eight.
- Twilight Cape (Back): `dayWeatherBonus 5`.
- Orpheus's Sash (Waist): `affinity all, near {1.93, 15}, far {13, 1}`; `replacesRawKeys ["Elemental Bonus"]`.

## 5. Day & Weather and affinity: the item side

**Spec 05 §3.12 owns the Day & Weather factor**: element relations (its §3.12.1), the day and weather terms and their proc rates (day 1/5, weather 1/3, spec 05 [A9]/[C2]), the effective weather (Storm overrides area weather), the Twilight Cape term, the 1.40 cap, and the enumeration of proc combinations inside its expected-damage sum (spec 05 §3.12.4, §4). Spec 07 does **not** compute that factor and has no proc rates of its own. It owns only which equipped items feed it, and Orpheus's Sash's affinity.

### 5.1 What spec 07 hands to spec 05

| Spec 05 input (its §2.2) | Spec 07 output | Rule |
|---|---|---|
| `ObiElements` | `ForcedDayWeatherElements` = union of the `elements` of every equipped `forceDayWeather` effect (§3.7) | spec 05 §3.12.3 forces a day or weather proc whose element is in this set |
| `TwilightCape` | `DayWeatherBonusPercent` = 5 when an equipped `dayWeatherBonus` effect exists, else 0 (§3.8) | spec 05 §3.12.2 Twilight row (+5 on a matching day **or** weather proc, never twice, never a penalty) |
| `AffinityPercent[e]` | `AffinityPercent[e]` from `affinity` effects (§5.2) | added to spec 05 §3.8's sum **in place of** Orpheus's Sash's raw `Elemental Bonus` 15 |

Spec 05 derives `ObiElements` and `TwilightCape` from item names; both derivations must give the same result as this table (the item lists in §4.7 and spec 05 §3.12.3 are identical: eight obis plus Hachirin-no-Obi, and Twilight Cape). Spec 05 already contains everything else this spec needs (Twilight Cape, the 1.40 cap, the enumeration); **nothing is added to spec 05's factor**. The only addition is §5.2, which replaces spec 05's fixed Orpheus value (spec 05 [A21]).

### 5.2 Affinity (Orpheus's Sash) — addition to spec 05 §3.8

Affinity value `a` from `TargetDistance d` (yalms): `d ≤ 1.93` → 15; `d ≥ 13` → 1; between, `floor(15 − 14 × (d − 1.93) / (13 − 1.93))` **[A11]**. The resolver adds `a` (integer percent, every element) to `AffinityPercent`, which spec 05 §3.8 adds to the element's `* Elemental Bonus` keys (S9: "Elemental Magic Attack Bonus from gear is additive with this term"; I19: "≤1.93' Elemental Affinity = +15", "≥13' Elemental Affinity = +1"). Spec 05 must skip Orpheus's raw `Elemental Bonus` (`ReplacedRawKeys`, §8.2). At `TargetDistance` ≤ 1.93 the result equals spec 05's current value (15), so spec 05's examples are unchanged at melee range.

## 6. Inputs

### 6.1 Gear

The `GearSet` of spec 01 and the `ItemCatalog`. An item's effects come from `ItemEffectCatalog.For(item)` by `Name2` (the export's unique variant name; e.g. `Mandau R15`). Items without an entry have no effects.

### 6.2 `EffectContext`

| Field | Meaning | Default |
|---|---|---|
| `WeaponSkill` | the WS being computed (a weaponskills.json entry), or null for a melee round | null |
| `TpSpent` | TP spent on the WS, **before** TP Bonus, 1000–3000 (Shining One "TP consumed") | 1000 |
| `Aftermath` | `ActiveAftermath(int Tp)` for the aftermath of the weapon currently in Main (Ranged for ranged Ultimate Weapons), or null. `Tp` is the TP of the WS that created it, before TP Bonus, 1000–3000 | null |
| `BuffCount` | number of buff status effects on the player (Naegling) | 0 |
| `SkillchainSteps` | skillchains made before this WS (Dolichenus) | 0 |
| `CurrentHp` | current HP (Lycurgos) | 0 |
| `CurrentTp` | TP during auto-attacks (Tauret) | 0 |
| `Weather` | spec 05's **effective** weather (`WeatherCondition?`: Storm if set, else area weather; spec 05 §3.12.2). Used only by the `weather` condition (§3.12, WeatherStats §2.3); the Day & Weather factor itself is spec 05's | null |
| `TargetDistance` | yalms (Orpheus's Sash) | 0 |
| `InFrontOfTarget` | Tenkomaru condition | false |

`ActiveAftermath.Tp` outside 1000–3000 throws `ArgumentOutOfRangeException`. The aftermath applies only while the weapon that grants it is in its slot **[A2]**. One aftermath at a time (S2 overwrite rules).

## 7. Resolution

### 7.1 Steps

1. For each counted slot (spec 01 §5.3; Sub counts for grips and off-hand weapons) take the item's effects whose `slots` contain that slot.
2. Drop effects whose `when` fails. For `aftermath`, keep only the level containing `Aftermath.Tp`, and only for the weapon in Main/Ranged.
3. Sum by kind into `ItemEffectTotals` (§8). Stats of the same name add. Value forms are evaluated with the context (`tpFormula`/`tpAnchors` use `Aftermath.Tp` inside an aftermath, `TpSpent` for `during weaponSkill`, `CurrentTp` for `during autoAttack`).
4. Collect `ForcedDayWeatherElements`, `DayWeatherBonusPercent` and `AffinityPercent` (§5.1, §5.2). The resolver does **not** compute the Day & Weather factor; spec 05 does, with these as inputs.

### 7.2 Where each output goes

| Output | Used by | As |
|---|---|---|
| `WsPotencyBonus` | 04, 05 | the "Weapon Skill Potency Bonus" multiplier `1 + x`, every hit / whole magical damage |
| `AugmentedWsPotencyBonus` | 04, 05 | the "Augmented WS Potency Bonus" multiplier `1 + x` |
| `FtpBonus` | 04, 05 | added to the first hit's fTP (copied when fTP replicates) |
| `Stats` flat: Accuracy, RangedAccuracy, Attack, RangedAttack, MagicAccuracy, MagicAttackBonus, MagicDamage | 02 order | spec 02 §5 step 3 (flat buff) |
| `Stats` percent: AttackPct, RangedAttackPct | 02 order | added to ΣPct in spec 02 §5 step 4 (as a fraction: +10 → 0.10) |
| `Stats` rates: CritRate, CritDamage, DoubleAttack, TripleAttack, QuadAttack, StoreTP, SubtleBlow, Zanshin, KickAttacks, Snapshot, PDL, SkillchainBonus, MagicBurstBonus, WeaponSkillDamage, TPBonus | 04/05/06 | added to the spec 01 output of the same name (spec 02 §5 step 6) |
| `Stats` JobAbilityHaste (percent) | 02 | `floor(percent × 1024 / 100)` added to the JA haste sum before its 256 cap (spec 02 §4 item 10, A3) |
| `OccasionalAttacks` (main, off) | 06; 04 if `oncePerWeaponSkill` | multi-attack table per hand |
| `OccasionalDamage` | 06 | k on the matching hits |
| `StoreTpMultiAttack` | 06 | §3.10 |
| `ForcedDayWeatherElements` | 05 | its `ObiElements` input (§3.12.3 there) |
| `DayWeatherBonusPercent` | 05 | its `TwilightCape` input (true when 5) |
| `AffinityPercent` | 05 | added to its `AffinityPercent` sum (§3.8 there), replacing Orpheus's raw key |
| `TpBonusRemoved` | 04, 05 | subtracted from TP Bonus for this WS |

Stats with `during weaponSkill` must only be applied when computing a WS; the WS spec recomputes the affected stat (e.g. attack) with them.

## 8. API surface

Namespace `FFXIGearOptimizer.Engine.ItemEffects`. The names in this block are required exactly as written.

### 8.1 Types

```text
public sealed class ItemEffectCatalog
    public static ItemEffectCatalog Load(string itemEffectsJsonPath, ItemCatalog items); // also converts WeatherStats (§2.3)
    public IReadOnlyList<ItemEffect> For(Item item);                                      // empty when none
    public IReadOnlySet<string> ReplacedRawKeys(Item item);

public abstract record ItemEffect(IReadOnlyList<GearSlot> Slots, EffectCondition? When);
public sealed record WsDamageEffect(..., IReadOnlyList<string> Ws, decimal Percent, bool Augmented) : ItemEffect;
public sealed record FtpEffect(..., decimal Value, IReadOnlyList<string>? Ws) : ItemEffect;
public sealed record StatEffect(..., ItemEffectStat Stat, EffectValue Value, EffectPhase During, EffectHand Hand) : ItemEffect;
public sealed record OccasionalAttacksEffect(..., IReadOnlyDictionary<int, decimal> Distribution, EffectHand Hand, OaOnWs WeaponSkills) : ItemEffect;
public sealed record OccasionalDamageEffect(..., IReadOnlyDictionary<decimal, decimal> Multipliers, OccasionalDamageHits Hits) : ItemEffect;
public sealed record AftermathEffect(..., AftermathFamily Family, string Ws, IReadOnlyList<AftermathLevel> Levels) : ItemEffect;
public sealed record AftermathLevel(int Level, int MinTp, int MaxTp, IReadOnlyList<ItemEffect> Effects);
public sealed record ForceDayWeatherEffect(..., IReadOnlyList<Element> Elements) : ItemEffect;
public sealed record DayWeatherBonusEffect(..., int Percent) : ItemEffect;
public sealed record AffinityEffect(..., IReadOnlyList<Element> Elements, decimal NearYalms, int NearValue, decimal FarYalms, int FarValue) : ItemEffect;
public sealed record StoreTpToMultiAttackEffect(...) : ItemEffect;
public sealed record RestrictTpBonusEffect(..., IReadOnlyList<string> Skills) : ItemEffect;

public sealed record EffectContext(...);                 // §6.2, all fields with the defaults shown
public sealed record ActiveAftermath(int Tp);
public enum AftermathFamily { Relic, Mythic, Empyrean, Aeonic, Prime }
public enum EffectPhase { Always, WeaponSkill, AutoAttack }
public enum EffectHand { Both, Self, OffHandOnly }
public enum OaOnWs { Never, OncePerWeaponSkill }
public enum OccasionalDamageHits { FirstMainHandSwing, AllHitsOfWeapon, FirstHitOfWeaponMainHand, FirstRangedShot, AllRangedShots }

public static class ItemEffectResolver
    public static ItemEffectTotals Resolve(ItemEffectCatalog catalog, GearSet gear, EffectContext context);

public sealed record ItemEffectTotals
    public decimal WsPotencyBonus { get; }            // fraction, 0.15 = +15%
    public decimal AugmentedWsPotencyBonus { get; }
    public decimal FtpBonus { get; }
    public IReadOnlyDictionary<ItemEffectStat, decimal> Stats { get; }          // phase-filtered by the context
    public OccasionalAttacks? MainHandOccasionalAttacks { get; }               // (distribution, OaOnWs)
    public OccasionalAttacks? OffHandOccasionalAttacks { get; }
    public IReadOnlyList<OccasionalDamage> OccasionalDamage { get; }           // (k → rate, hits, hand)
    public StoreTpToMultiAttackEffect? StoreTpMultiAttack { get; }
    public IReadOnlySet<Element> ForcedDayWeatherElements { get; }   // spec 05 ObiElements
    public int DayWeatherBonusPercent { get; }        // 5 with Twilight Cape, else 0 (spec 05 TwilightCape)
    public int AffinityPercent { get; }               // Orpheus's Sash, every element, integer percent
    public int TpBonusRemoved { get; }
    public static ItemEffectTotals None { get; }
```

`Element` is spec 02's enum. `Resolve` must not allocate per call beyond the result in the optimizer's hot path once the catalog is loaded (precompile effects per `Item`, like spec 01 §2.3).

### 8.2 `replacesRawKeys`

Consumers of raw item keys (specs 04/05) must skip a key listed in `ReplacedRawKeys(item)`.

### 8.3 `ItemEffectStat`

`Accuracy, RangedAccuracy, Attack, RangedAttack, AttackPct, RangedAttackPct, MagicAccuracy, MagicAttackBonus, MagicDamage, CritRate, CritDamage, DoubleAttack, TripleAttack, QuadAttack, StoreTP, SubtleBlow, Zanshin, KickAttacks, Snapshot, JobAbilityHaste, PDL, SkillchainBonus, MagicBurstBonus, WeaponSkillDamage, TPBonus`. All in the export's units (percent stats in percent: CritRate 5 = 5%).

### 8.4 Tests

Each §11 example is one xUnit test with the exact numbers (decimals exact; doubles 1e-9). Add: an item without an entry yields `ItemEffectTotals.None`; an Ultimate Weapon in Sub yields no aftermath or WS bonus; `ActiveAftermath(999)` throws; `ReplacedRawKeys` for Fotia Gorget contains `ftp`.

## 9. Assumptions

| # | Topic | Choice | Why |
|---|---|---|---|
| A1 | TP for Shining One | `TpSpent` excludes TP Bonus | I7 says "TP consumed"; TP Bonus is not consumed |
| A2 | Aftermath and swapping | an aftermath only applies while its weapon is in Main (Ranged) | BG Wiki is silent; the bonus is tied to "the correct Weapon Skills while wearing" the weapon (S2) |
| A3 | Two non-augmented bonuses on one WS | add | S1 puts them in one "Weapon Skill Potency Bonus" term |
| A4 | Mythic Lv3 "40% 2x / 20% 3x" | 40% → 2 attacks, 20% → 3, 40% → 1 | S4 gives only "40% 2x 20% 3x" |
| A5 | Relic first-swing effect | main hand only, auto-attack rounds only (not WS), first swing only | I25 "first swing of an attack round"; never on DA/TA hits |
| A6 | Empyrean ranged aftermath | every ranged shot | S5 is written for melee hits |
| A7 | Verethragna aftermath | first main-hand hit only (S5) | S2 and S5 differ (§10 C6) |
| A8 | Mythic ranged Lv3 | ranged shots only, never on WS | the "can trigger once on any physical WS" note (S4) is about OAT |
| A9 | Day/weather proc chance without obi | not decided here: spec 05 owns it (day 1/5, weather 1/3, spec 05 [A9]/[C2]) | §5; §10 C4 |
| A10 | Twilight Cape | day or weather proc; also on magical WS — the same reading as spec 05 §3.12.2 | S9 wording; S10/S12 say WS are affected "the same as Elemental Magic" (§10 C5) |
| A11 | Orpheus between 1.93' and 13' | linear, floored | I19 gives only the end points |
| A12 | Gorget/belt fTP on magical WS | applies | S13/S14 do not restrict to physical; Fotia Belt notes say they affect "Magical WS accuracy as well" |
| A13 | Prime PDL | linear in TP, exact (no rounding) | S2 "linear fashion"; no rounding given |
| A14 | Lorg Mor IV aftermath | 1000–1999: 30, 2000–2999: 50, 3000: 80 Magic Damage | S7 gives only these three points |
| A15 | Tauret, Shining One between anchors | linear interpolation, no rounding | I4/I7 give end points only |
| A16 | Lycurgos | `floor(HP/5)`, cap 1000 | I8 |
| A17 | Dolichenus | adds to WeaponSkillDamage (the gear WSD term) | I6 calls it "Weapon Skill Damage" |
| A18 | Burtgang R15 | no WS damage or fTP effect (S17: Enmity +100) | §10 C1 |
| A19 | Nirvana; Carnwenhan/Yagrush Lv2 | Nirvana uses the standard melee formulas; Carnwenhan/Yagrush Lv2 Accuracy is a gap (null) | §10 C2, C3: the page formulas give values far outside S4's ranges (e.g. Nirvana Lv2 at 2000 TP = 1120 Attack) |
| A20 | Hachimonji TP | spec 06 applies "multi-attack hits get no Store TP" | I9 |
| A21 | "(sub)" export copies | same effects as the main entry; slots decide | export convention |
| A22 | Gaps | a `null` value means "unknown": the effect is skipped and the item's `gaps` lists it | BRIEF rule 5 |

## 10. Contradictions found

| # | Pages | Passage A | Passage B | Resolution |
|---|---|---|---|---|
| C1 | S21 vs S17 | Atonement: "Burtgang (Level 119 III) … damage +30% … R15: fTP +1" | Augments page: "Atonement: Enmity +100" | [A18]; review |
| C2 | I42 vs S4 | Nirvana `am1=floor(TP/10 + 20) Accuracy`, `am2=floor(TP×0.6 − 80) Attack` | S4 95~119/III: "Accuracy 30~49", "Attack 40~99" for Nirvana | [A19]; review |
| C3 | I35, I44 vs S4 | Carnwenhan/Yagrush `am2=floor(TP/10 + 10) Accuracy {{verification}}` | S4 lists them under Accuracy 30~49 and Magic Accuracy 30~49, not Attack | gap; review |
| C4 | S11 vs S12, S10 | Days: "approximately a 1/5 chance of being boosted by 10%" | Obi: "base proc rate of ~33%"; Weather: "approximately a 1/3 chance" | spec 05 owns it: day 1/5, weather 1/3 (spec 05 [C2]) |
| C5 | S12 vs S9 | Obi: "+5% bonus for the element matching weather from Twilight Cape" | Magic Damage: "matching weather proc or matching day proc"; I18 "Same elemental magic as weather/day" | day or weather |
| C6 | S2 vs S5 | Aftermath: Verethragna "can only proc on hits generated by its "main" hand" | Empyrean Aftermath: "only on hits generated by one of the hands and only on the first hit" | [A7] |
| C7 | I21 description vs notes | "Weapon skill damage +10%" | "This is not Weapon Skill Damage proper … adds 25/256 ƒTP"; S1 "WSD on gear (except belts/gorgets)" | fTP |
| C8 | S13 text vs table | "as long as one of the elements are involved" | table lists the Light property only for Light Gorget and Darkness only for Shadow Gorget | table |
| C9 | S2 vs S6 | Aeonic level-3 properties "applied to the Weapon Skill that activates the Aftermath … just equipping an Aeonic Weapon grants" them | "these properties are applied when used during the Aftermath's duration" | not needed here (weaponskills.json already lists the property) |
| C10 | I36 | in-game text "Occasionally attacks twice or thrice" | page: "this is incorrect and it actually does 'Occasionally deals double … or triple … damage'" | page note |
| C11 | S5 | "Aftermath potency is thought to be static regardless of TP" | same page: "there's some weak evidence to contradict this" | static |

### 10.1 Open interface points with specs 04, 05 and 06

These are not BG Wiki contradictions, but places where another spec reads the same quantity differently today.

**Ruling (coordinator, 2026-12-02):** each row is settled as its last column states. Spec 07 is the owner of these quantities. The implementation of spec 07 makes the change in the spec 04/05/06 calculators: they take `AffinityPercent`, `FtpBonus`, the augmented WS potency term, the Mythic Lv3 once-per-WS extra attack, the round's `OccasionalAttacks`/`OccasionalDamage`, and the WS-phase Accuracy from spec 07 in place of the raw keys. With no spec 07 item equipped, every spec 04/05/06 worked example must give the same result as before.

| # | Spec | Today there | Spec 07 | Needed |
|---|---|---|---|---|
| X1 | 05 §2.2, §3.8, [A21] | Orpheus's Sash fixed at the raw `Elemental Bonus` 15 | distance rule (§5.2), raw key replaced | 05 reads `AffinityPercent` from spec 07 and skips the raw key |
| X2 | 04 §2.2 `FtpBonus`, [A25]; 05 §2.2 `FtpBonus`, [A12] | sum of raw `ftp` (Fotia only); elemental gorgets/belts not modelled | `FtpBonus` incl. skillchain-matched gorgets/belts; raw `ftp` replaced | 04/05 take `FtpBonus` from spec 07 |
| X3 | 04 `WsOptions.WeaponSkillPotencyPercent`, [A27] | one caller option, notes not parsed; no augmented term | two terms: `WsPotencyBonus` and `AugmentedWsPotencyBonus` (S1: separate multipliers) | 04 adds an augmented potency multiplier after its potency step, fed from spec 07 (05 already has both) |
| X4 | 04 [A19] | OA on WS not modelled | Mythic Lv3 `oncePerWeaponSkill` | 04 models one OA proc on the first swing, or 07's Lv3 effect stays unused on WS |
| X5 | 06 [M16] | Aftermath and Double Damage not modelled | aftermath stats, Empyrean/Relic `occasionalDamage`, Mythic Lv3 OA | 06 consumes `OccasionalAttacks`/`OccasionalDamage`, or these effects stay unused in rounds |
| X6 | 04 §2.2 `WeaponSkillAccuracy` | Fotia's raw `Weapon Skill Accuracy` 10 | elemental gorgets/belts add `Accuracy` +10 during WS | 04 adds spec 07's WS-phase Accuracy; no double count (Fotia carries no spec 07 Accuracy) |

## 11. Worked examples

### Example 1 — Naegling + Savage Blade

Gear: Naegling in Main. WS: Savage Blade (physical, 2 hits, fTP not replicating). Context: `BuffCount = 6`, `TpSpent = 2000`.

- `WsPotencyBonus = 0.15`, `AugmentedWsPotencyBonus = 0`, `Stats[AttackPct] = 6` (during WS).
- Attack during the WS, with spec 02 step 3 value `B = 1500` and Berserk `89/256 = 0.34765625` in ΣPct: `floor(1500 × (1 + 0.34765625 + 0.06)) = floor(2111.484375) = 2111`.
- If spec 04 gives hit damages 18,437 and 7,204 before this multiplier: `floor(18437 × 1.15) = floor(21202.55) = 21202`; `floor(7204 × 1.15) = floor(8284.6) = 8284`; total 29,486.
- Variants: Kaja Sword in Main and Naegling in Sub → `WsPotencyBonus = 0.15` (Kaja only), `AttackPct = 0`. Naegling in Main on a ranged WS → `AttackPct = 0`, `WsPotencyBonus = 0`.

### Example 2 — Mandau R15 + Mercy Stroke (two terms)

`WsPotencyBonus = 0.40`, `AugmentedWsPotencyBonus = 0.20`. A hit of 10,000: `floor(10000 × 1.40) = 14000`, `floor(14000 × 1.20) = 16800` (= +68%, I25). `OccasionalDamage = [{k 3: 13%, FirstMainHandSwing}]` for melee rounds.

### Example 3 — Mythic aftermath (Nagi in Main)

| `ActiveAftermath.Tp` | Level | Output |
|---|---|---|
| 1000 | 1 | Accuracy `floor(1000/50 + 10) = 30` |
| 1999 | 1 | Accuracy `floor(39.98 + 10) = 49` |
| 2000 | 2 | Attack `floor(120 − 80) = 40` |
| 2500 | 2 | Attack `floor(150 − 80) = 70` |
| 2999 | 2 | Attack `floor(179.94 − 80) = 99` |
| 3000 | 3 | `MainHandOccasionalAttacks = {2: 40, 3: 20}, OncePerWeaponSkill` |

- Lv3 in a round with no DA/TA/QA proc: expected main-hand attacks `0.4 × 1 + 0.4 × 2 + 0.2 × 3 = 1.8`.
- Lv3 on Blade: Kamu (1 hit): expected hits `1 + 0.4 × 1 + 0.2 × 2 = 1.8`.
- WS at 2500 TP with Moonshade Earring (+250 TP Bonus): the aftermath uses 2500 → Lv2, Attack 70.
- With Nagi R15 and Blade: Kamu: `WsPotencyBonus = 0.30`, `AugmentedWsPotencyBonus = 0.15`; a 20,000 hit → `floor(20000 × 1.30) = 26000` → `floor(26000 × 1.15) = 29900` (+49.5%).

### Example 4 — Empyrean aftermath (Masamune in Main)

`ActiveAftermath(2400)` → Lv2 → `OccasionalDamage = [{k 3: 40%, AllHitsOfWeapon}]`. A Masamune hit with base damage `wpn + fSTR = 330`, pDIF 2.5, random factor 1.0: no proc `floor(330 × 1 × 2.5) = 825`; proc `floor(330 × 3 × 2.5) = 2475`; expected `0.6 × 825 + 0.4 × 2475 = 1485`. A WS hit is not affected (k = 1). `Tp` 1500 → 30%; 3000 → 50%.

### Example 5 — Aeonic aftermath (Chango R15, Upheaval)

- WS at 1000 TP with Chango's TP Bonus +500 (fTP uses 1500): the aftermath it creates uses 1000 → `ActiveAftermath(1000)` → SkillchainBonus +3, MagicBurstBonus +3. With 45 SkillchainBonus from gear the reported sum is 48.
- `ActiveAftermath(2450)` → 7 and 7. `ActiveAftermath(3000)` → 10 and 10; with gear 45 the raw sum 55 is reported (the skillchain consumer caps at 50, S6).
- Upheaval with Chango R15: `AugmentedWsPotencyBonus = 0.10`, `WsPotencyBonus = 0`.

### Example 6 — Weather obi on a magical WS (Red Lotus Blade, Fire)

Spec 07 only supplies the inputs; the outcomes and probabilities below follow spec 05 §3.12 (day 1/5, weather 1/3, Twilight +5, cap 140) and are spec 05 test material written from spec 07's outputs. Each row: spec 07 outputs → spec 05 factor outcomes `{factor p}` → expected value of `floor(4000 × factor)` (spec 05 step 6 on a damage of 4,000).

| Gear | Day | Weather | Spec 07 outputs | Outcomes (spec 05) | E[damage] from 4,000 |
|---|---|---|---|---|---|
| Hachirin-no-Obi + Twilight Cape | Firesday | Fire single | forced all 8, bonus 5 | {1.25 p 1} | 5000 |
| Hachirin-no-Obi + Twilight Cape | Firesday | Fire double | forced all 8, bonus 5 | {1.40 p 1} (1.40 = cap) | 5600 |
| Twilight Cape, no obi | Firesday | Fire single | forced none, bonus 5 | {1.25 p 1/15, 1.15 p 6/15, 1.00 p 8/15} | 12920/3 = 4306.67 |
| Karin Obi + Twilight Cape | Firesday | Water double | forced {Fire}, bonus 5 | {1.15 p 2/3, 0.90 p 1/3} | 12800/3 = 4266.67 |
| Hachirin-no-Obi + Twilight Cape | Firesday | Water double | forced all 8, bonus 5 | {0.90 p 1} | 3600 |
| Karin Obi | Watersday | none | forced {Fire}, bonus 0 | Watersday penalizes Fire, not forced by Karin: {1.00 p 4/5, 0.90 p 1/5} | 3920 |

Expected factors, for reference only (spec 05 averages floored damages, not factors): 5/4, 7/5, 323/300, 16/15, 9/10, 49/50. The Karin rows match spec 05 Example 10(a) plus Twilight's +5 on the forced day proc. Recomputed by `tools-scratch/spec07/check_examples.py`.

### Example 7 — Gorget and belt (Savage Blade: Fragmentation, Scission)

Breeze Gorget (Fragmentation) + Soil Belt (Scission): `FtpBonus = 50/256 = 0.1953125`, `Stats[Accuracy] = 20` during the WS. First-hit fTP at 2000 TP: `10.25 + 0.1953125 = 10.4453125`; second hit stays 1.0 (not replicating). Flame Gorget instead of Breeze: no match, `FtpBonus = 0.09765625` (belt only). Fotia Gorget: matches always; its raw `ftp` key is skipped.

### Example 8 — Prime and Orpheus

- Caliburnus V, `ActiveAftermath(1500)`: PDL `0.003 × 1500 + 3 = 7.5`; Caliburnus IV at 3000: `10`.
- Orpheus's Sash: `TargetDistance` 1.5 → `AffinityPercent` 15; 13 → 1; 7 → `floor(15 − 14 × 5.07/11.07) = floor(3169/369 = 8.588…) = 8`.

## 12. Errata

Added after the first implementation review (Task 13). Where an erratum and an earlier section differ, the erratum wins.

- **I1 (WS-phase Accuracy, X6).** An `Accuracy` stat effect with `during: weaponSkill` (elemental gorgets and belts) is **not** routed through spec 02. Spec 04 adds it to `WeaponSkillAccuracy` for the WS being computed, so it applies to every hit of a physical WS: melee main, off-hand and ranged (spec 04 §4.7). Spec 05 ignores it, as it ignores `Weapon Skill Accuracy` gear (spec 05 [A5]). `Accuracy` effects with `during: always` (aftermaths, WeatherStats) keep the spec 02 step 3 route. `StatCalculator` must not also merge the WS-phase Accuracy, so it is counted once. Source: Category:Elemental Gorgets rev 781638, "They give +10 [[Accuracy]] to all hits of the [[:Category:Weapon Skills|Weapon Skill]]", and Fotia "provides the same [[fTP]] and Accuracy boost". Example 7's `Stats[Accuracy] = 20` stays as the resolver output. Add a ranged-WS test with an elemental gorget whose skillchain property matches.
- **I2 (potency floors, §3.1, Examples 1–3).** Spec 05 applies the two terms as steps 13 and 14 of its floor chain, flooring after each. Spec 04 multiplies its expected per-hit damage by `(1 + WeaponSkillPotencyPercent/100 + WsPotencyBonus) × (1 + AugmentedWsPotencyBonus)` with no floor between or after, per spec 04 [A1]. The floored figures in Examples 1–3 illustrate the actual-damage formula (S1) and are tested through spec 05's step 13–14 arithmetic.
- **I3 (one aftermath, §6.2).** `ActiveAftermath(int Tp, GearSlot Slot = GearSlot.Main)`. Only the `aftermath` effect of the item in `Slot` applies; aftermaths of items in other slots are ignored. `Slot` must be `Main` or `Ranged`; any other slot throws `ArgumentException`.
- **I4 (Aeonic MagicBurstBonus, §7.2).** `MagicBurstBonus` goes into the uncapped (Magic Burst Damage II) part of spec 05's magic burst term, outside the gear cap of 40 on Magic Burst Damage I.
- **I5 (`criticalHitsOnly`, §3.12).** Add the condition row: `criticalHitsOnly: true` — the stat applies only to auto-attack hits that crit (spec 06), kicks included; never in a WS. Kicks counting as auto-attack hits is an assumption (Karambit rev 766317 says only "Auto-Attack").
- **I6 (replaced raw keys, §8.2).** If the totals passed to `WsAttacker.From` or `WsCaster.From` are not `ItemEffectTotals.None` and `gear.Data.ItemEffects` is null, throw `InvalidOperationException` (the raw keys could otherwise be counted twice). `MeleeRoundCalculator.Compute` is exempt: `MeleeLoadout` carries no `GameData`, and spec 06 reads neither replaced key (`ftp`, `Elemental Bonus`); its XML doc says so.
- **I7 (`hand: self`, §3.3).** The loader throws `InvalidDataException` for a `stat` effect with `hand: self` whose stat is anything other than `CritRate`.
- **I8 (tests, §8.4).** Add: one test per §7.2 route that goes through `StatCalculator.Compute(build, gear, buffs, totals)` and checks the stat sheet (each stat the routing table names, including AttackPct with its `/100`, the ranged stats, PDL, WeaponSkillDamage, TPBonus, CritDamage, QuadAttack, Zanshin, MagicDamage, MagicBurstBonus per I4, DoubleAttack, StoreTP, SubtleBlow, KickAttacks, Snapshot, MagicAccuracy, MagicAttackBonus); Example 1's attack 2111 computed end to end from Naegling's resolved totals and a Berserk buff selection; Xoanon + Ultio Grip on Retribution resolving to 0.30; relic first swing on hand-to-hand (Spharai); Empyrean `allHitsOfWeapon` on the hand-to-hand second fist; Verethragna (first main-hand hit, [A7]).
- **I9 (old entry points).** `WsAttacker.From(stats, gear)`, `WsCaster.From(stats, gear, ws, level)` and `MeleeRoundCalculator.Compute` without totals stay as they are (no-item results unchanged), and their XML docs say that spec 07 effects are not applied. Callers that use item effects call only the overloads that take `ItemEffectTotals`.
- **I10 (accepted limits, documented only).** (a) A `never` and a `oncePerWeaponSkill` occasionally-attacks table in the same hand merge into one table; no current data does this. Document it on the resolver. (b) `ItemEffectTotals` collections are the builder's instances behind read-only interfaces; document that callers must not cast and change them, and make `Skipped`'s setter `internal init` like the other members. (c) `Resolve` allocates a builder when anything applies; accepted.
- **I11 (open gaps, no change now).** `EffectContext` has no Dual Wield flag, so a weapon in Sub always counts (no current data depends on it). Ranged occasional damage is reported but unused until a ranged round exists. WeatherStats keys outside §8.3 (PDT, Gear Haste, Regen) are dropped.
