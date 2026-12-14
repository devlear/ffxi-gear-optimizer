# Spec 01: Player stats

**Status:** ready to implement.
**Depends on:** `data/*.json` (items, set bonuses, job tables), `data/rebuilt/traits.json` (job traits, being built by the data request `specs/data-requests/buffs-and-traits.md`), and `data/rebuilt/skill_caps.json` plus `data/rebuilt/job_gifts.json` (both requested in §2.7 below).
**Used by:** spec 02 (buffs: `StatCalculator.Compute` calls its `BuffResolver`), spec 03 (enemy), and the damage and weapon-skill specs.
**Snapshot date for every citation:** 2026-12-01.

This spec says how to compute a level-99 player's total stats from three inputs: the character build (jobs, master level, merits, job points), the gear set (16 slots) and, through spec 02, the buffs. With `BuffSelection.None` it must give exactly the buff-free numbers in §6.

---

## 1. Sources

All pages are on BG Wiki and were read on **2026-12-01** with the MediaWiki API (`action=query&prop=revisions`). The URL is `https://www.bg-wiki.com/ffxi/` followed by the title, with spaces written as `_`. The revid is the revision that was read. The short name in brackets is how the rest of this spec cites the page.

### 1.1 Mechanics

| # | Page | URL | revid |
|---|---|---|---|
| 1 | [Attack] | https://www.bg-wiki.com/ffxi/Attack | 587629 |
| 2 | [Accuracy] | https://www.bg-wiki.com/ffxi/Accuracy | 587627 |
| 3 | [Ranged Attack] | https://www.bg-wiki.com/ffxi/Ranged_Attack | 587630 |
| 4 | [Ranged Accuracy] | https://www.bg-wiki.com/ffxi/Ranged_Accuracy | 587628 |
| 5 | [Evasion] | https://www.bg-wiki.com/ffxi/Evasion | 638214 |
| 6 | [Defense] | https://www.bg-wiki.com/ffxi/Defense | 776968 |
| 7 | [Attack Speed] | https://www.bg-wiki.com/ffxi/Attack_Speed | 782546 |
| 8 | [Delay] | https://www.bg-wiki.com/ffxi/Delay | 655617 |
| 9 | [Dual Wield] | https://www.bg-wiki.com/ffxi/Dual_Wield | 753673 |
| 10 | [Martial Arts] | https://www.bg-wiki.com/ffxi/Martial_Arts | 733372 |
| 11 | [Store TP] | https://www.bg-wiki.com/ffxi/Store_TP | 746863 |
| 12 | [Double Attack] | https://www.bg-wiki.com/ffxi/Double_Attack | 778573 |
| 13 | [Triple Attack] | https://www.bg-wiki.com/ffxi/Triple_Attack | 712391 |
| 14 | [Quadruple Attack] | https://www.bg-wiki.com/ffxi/Quadruple_Attack | 746690 |
| 15 | [Critical Hit Rate] | https://www.bg-wiki.com/ffxi/Critical_Hit_Rate | 761045 |
| 16 | [Crit. Atk. Bonus] | https://www.bg-wiki.com/ffxi/Crit._Atk._Bonus | 766074 |
| 17 | [Fencer] | https://www.bg-wiki.com/ffxi/Fencer | 774904 |
| 18 | [TP Bonus] | https://www.bg-wiki.com/ffxi/TP_Bonus | 774982 |
| 19 | [Weapon Skill Damage] | https://www.bg-wiki.com/ffxi/Weapon_Skill_Damage | 766072 |
| 20 | [Damage Limit+] | https://www.bg-wiki.com/ffxi/Damage_Limit%2B | 736540 |
| 21 | [Damage Taken] | https://www.bg-wiki.com/ffxi/Damage_Taken | 736655 |
| 22 | [Magic Attack Bonus] | https://www.bg-wiki.com/ffxi/Magic_Attack_Bonus | 713388 |
| 23 | [Magic Defense Bonus] | https://www.bg-wiki.com/ffxi/Magic_Defense_Bonus | 713294 |
| 24 | [Magic Accuracy] | https://www.bg-wiki.com/ffxi/Magic_Accuracy | 735959 |
| 25 | [Magic Evasion] | https://www.bg-wiki.com/ffxi/Magic_Evasion | 692236 |
| 26 | [Magic Damage (Statistic)] | https://www.bg-wiki.com/ffxi/Magic_Damage_(Statistic) | 690021 |
| 27 | [Magic Burst] | https://www.bg-wiki.com/ffxi/Magic_Burst | 769862 |
| 28 | [Subtle Blow] | https://www.bg-wiki.com/ffxi/Subtle_Blow | 754702 |
| 29 | [Fast Cast] | https://www.bg-wiki.com/ffxi/Fast_Cast | 780482 |
| 30 | [Enmity] | https://www.bg-wiki.com/ffxi/Enmity | 741521 |
| 31 | [Skillchain Bonus] | https://www.bg-wiki.com/ffxi/Skillchain_Bonus | 710304 |
| 32 | [Hit Points] | https://www.bg-wiki.com/ffxi/Hit_Points | 696921 |
| 33 | [Mana Points] | https://www.bg-wiki.com/ffxi/Mana_Points | 718163 |
| 34 | [Item Level] | https://www.bg-wiki.com/ffxi/Item_Level | 675843 |

### 1.2 Character progression

| # | Page | URL | revid |
|---|---|---|---|
| 35 | [Master Levels] | https://www.bg-wiki.com/ffxi/Master_Levels | 761025 |
| 36 | [Merit Points] | https://www.bg-wiki.com/ffxi/Merit_Points | 777664 |
| 37 | [Job Points] | https://www.bg-wiki.com/ffxi/Job_Points | 781447 |
| 38 | [Support Job] | https://www.bg-wiki.com/ffxi/Support_Job | 713554 |
| 39 | [Category:Combat Skills] | https://www.bg-wiki.com/ffxi/Category:Combat_Skills | 782857 |
| 40 | [Category:Job Traits] | https://www.bg-wiki.com/ffxi/Category:Job_Traits | 237024 |
| 41 | [Category:Base Stats] | https://www.bg-wiki.com/ffxi/Category:Base_Stats | 675161 |
| 42 | [Strength] | https://www.bg-wiki.com/ffxi/Strength | 717082 |
| 43 | [Dexterity] | https://www.bg-wiki.com/ffxi/Dexterity | 716541 |
| 44 | [Vitality] | https://www.bg-wiki.com/ffxi/Vitality | 692035 |
| 45 | [Agility] | https://www.bg-wiki.com/ffxi/Agility | 716542 |
| 46 | [Intelligence] | https://www.bg-wiki.com/ffxi/Intelligence | 705342 |
| 47 | [Mind] | https://www.bg-wiki.com/ffxi/Mind | 675413 |
| 48 | [Charisma] | https://www.bg-wiki.com/ffxi/Charisma | 413941 |
| 49 | [Category:Hume] | https://www.bg-wiki.com/ffxi/Category:Hume | 675154 |
| 50 | [Category:Elvaan] | https://www.bg-wiki.com/ffxi/Category:Elvaan | 675155 |
| 51 | [Category:Tarutaru] | https://www.bg-wiki.com/ffxi/Category:Tarutaru | 675156 |
| 52 | [Category:Mithra] | https://www.bg-wiki.com/ffxi/Category:Mithra | 675157 |
| 53 | [Category:Galka] | https://www.bg-wiki.com/ffxi/Category:Galka | 675158 |
| 54 | [Category:Playable race] | https://www.bg-wiki.com/ffxi/Category:Playable_race | 240851 |

### 1.3 Job pages (skills, gifts, merits)

| # | Page | revid | | # | Page | revid |
|---|---|---|---|---|---|---|
| 55 | [Warrior](https://www.bg-wiki.com/ffxi/Warrior) | 678043 | | 66 | [Ranger](https://www.bg-wiki.com/ffxi/Ranger) | 752364 |
| 56 | [Monk](https://www.bg-wiki.com/ffxi/Monk) | 766024 | | 67 | [Summoner](https://www.bg-wiki.com/ffxi/Summoner) | 735375 |
| 57 | [White Mage](https://www.bg-wiki.com/ffxi/White_Mage) | 724188 | | 68 | [Samurai](https://www.bg-wiki.com/ffxi/Samurai) | 696531 |
| 58 | [Black Mage](https://www.bg-wiki.com/ffxi/Black_Mage) | 780104 | | 69 | [Ninja](https://www.bg-wiki.com/ffxi/Ninja) | 697034 |
| 59 | [Red Mage](https://www.bg-wiki.com/ffxi/Red_Mage) | 752314 | | 70 | [Dragoon](https://www.bg-wiki.com/ffxi/Dragoon) | 703552 |
| 60 | [Thief](https://www.bg-wiki.com/ffxi/Thief) | 749527 | | 71 | [Blue Mage](https://www.bg-wiki.com/ffxi/Blue_Mage) | 699561 |
| 61 | [Paladin](https://www.bg-wiki.com/ffxi/Paladin) | 750720 | | 72 | [Corsair](https://www.bg-wiki.com/ffxi/Corsair) | 732437 |
| 62 | [Dark Knight](https://www.bg-wiki.com/ffxi/Dark_Knight) | 750654 | | 73 | [Puppetmaster](https://www.bg-wiki.com/ffxi/Puppetmaster) | 782856 |
| 63 | [Beastmaster](https://www.bg-wiki.com/ffxi/Beastmaster) | 777211 | | 74 | [Dancer](https://www.bg-wiki.com/ffxi/Dancer) | 780982 |
| 64 | [Bard](https://www.bg-wiki.com/ffxi/Bard) | 777303 | | 75 | [Scholar](https://www.bg-wiki.com/ffxi/Scholar) | 780254 |
| 65 | (unused) | | | 76 | [Geomancer](https://www.bg-wiki.com/ffxi/Geomancer) | 754412 |
| | | | | 77 | [Rune Fencer](https://www.bg-wiki.com/ffxi/Rune_Fencer) | 735331 |

### 1.4 Skill cap pages (`https://www.bg-wiki.com/ffxi/Skill_Caps/<Job>`)

| # | Page | revid | | # | Page | revid |
|---|---|---|---|---|---|---|
| 78 | Skill Caps/Warrior | 232660 | | 88 | Skill Caps/Ranger | 232669 |
| 79 | Skill Caps/Monk | 232661 | | 89 | Skill Caps/Summoner | 232673 |
| 80 | Skill Caps/White Mage | 232642 | | 90 | Skill Caps/Samurai | 232670 |
| 81 | Skill Caps/Black Mage | 232662 | | 91 | Skill Caps/Ninja | 232671 |
| 82 | Skill Caps/Red Mage | 232663 | | 92 | Skill Caps/Dragoon | 232672 |
| 83 | Skill Caps/Thief | 612843 | | 93 | Skill Caps/Blue Mage | 744620 |
| 84 | Skill Caps/Paladin | 232665 | | 94 | Skill Caps/Corsair | 232674 |
| 85 | Skill Caps/Dark Knight | 232666 | | 95 | Skill Caps/Puppetmaster | 232675 |
| 86 | Skill Caps/Beastmaster | 777213 | | 96 | Skill Caps/Dancer | 232658 |
| 87 | Skill Caps/Bard | 232668 | | 97 | Skill Caps/Scholar | 232659 |

(BG Wiki has no Skill Caps page for Geomancer or Rune Fencer. For those two jobs, the skill table on the job page is the source.)

### 1.5 Job trait pages

| # | Page | revid | | # | Page | revid |
|---|---|---|---|---|---|---|
| 98 | [Attack Bonus](https://www.bg-wiki.com/ffxi/Attack_Bonus) | 643015 | | 113 | [Kick Attacks](https://www.bg-wiki.com/ffxi/Kick_Attacks) | 722342 |
| 99 | [Accuracy Bonus](https://www.bg-wiki.com/ffxi/Accuracy_Bonus) | 473610 | | 114 | [Zanshin](https://www.bg-wiki.com/ffxi/Zanshin) | 775984 |
| 100 | [Evasion Bonus](https://www.bg-wiki.com/ffxi/Evasion_Bonus) | 473618 | | 115 | [True Shot](https://www.bg-wiki.com/ffxi/True_Shot) | 710578 |
| 101 | [Defense Bonus](https://www.bg-wiki.com/ffxi/Defense_Bonus) | 776934 | | 116 | [Conserve MP](https://www.bg-wiki.com/ffxi/Conserve_MP) | 774901 |
| 102 | [Max HP Boost](https://www.bg-wiki.com/ffxi/Max_HP_Boost) | 748047 | | 117 | [Conserve TP](https://www.bg-wiki.com/ffxi/Conserve_TP) | 762199 |
| 103 | [Max MP Boost](https://www.bg-wiki.com/ffxi/Max_MP_Boost) | 473597 | | 118 | [Rapid Shot](https://www.bg-wiki.com/ffxi/Rapid_Shot) | 778549 |
| 104 | [Smite](https://www.bg-wiki.com/ffxi/Smite) | 569256 | | 119 | [Snapshot](https://www.bg-wiki.com/ffxi/Snapshot) | 781181 |
| 105 | [Mag. Burst Bonus](https://www.bg-wiki.com/ffxi/Mag._Burst_Bonus) | 588619 | | 120 | [Daken](https://www.bg-wiki.com/ffxi/Daken) | 764521 |
| 106 | [Magic Accuracy Bonus](https://www.bg-wiki.com/ffxi/Magic_Accuracy_Bonus) | 783004 | | 121 | [Counter](https://www.bg-wiki.com/ffxi/Counter) | 775883 |
| 107 | [Magic Evasion Bonus](https://www.bg-wiki.com/ffxi/Magic_Evasion_Bonus) | 515323 | | 122 | [Shield Mastery](https://www.bg-wiki.com/ffxi/Shield_Mastery) | 781207 |
| 108 | [Clear Mind](https://www.bg-wiki.com/ffxi/Clear_Mind) | 473588 | | 123 | [Occult Acumen](https://www.bg-wiki.com/ffxi/Occult_Acumen) | 774074 |
| 109 | [Elemental Celerity](https://www.bg-wiki.com/ffxi/Elemental_Celerity) | 665984 | | 124 | [Inquartata](https://www.bg-wiki.com/ffxi/Inquartata) | 775608 |
| 110 | [Tactical Parry](https://www.bg-wiki.com/ffxi/Tactical_Parry) | 665015 | | | | |

(Rows 111 and 112 are not used.)

### 1.6 Equipment categories and item pages (used to check data)

| # | Page | URL | revid |
|---|---|---|---|
| 125 | [Category:Grips] | https://www.bg-wiki.com/ffxi/Category:Grips | 778410 |
| 126 | [Category:Shields] | https://www.bg-wiki.com/ffxi/Category:Shields | 778356 |
| 127 | [Category:Hand-to-Hand] | https://www.bg-wiki.com/ffxi/Category:Hand-to-Hand | 778357 |
| 128 | [Utu Grip] | https://www.bg-wiki.com/ffxi/Utu_Grip | 706796 |
| 129 | [Khonsu] | https://www.bg-wiki.com/ffxi/Khonsu | 766330 |
| 130 | [Alber Strap] | https://www.bg-wiki.com/ffxi/Alber_Strap | 586152 |
| 131 | [Niobid Strap] | https://www.bg-wiki.com/ffxi/Niobid_Strap | 585789 |
| 132 | [Enki Strap] | https://www.bg-wiki.com/ffxi/Enki_Strap | 587066 |
| 133 | [Stikini Ring +1] | https://www.bg-wiki.com/ffxi/Stikini_Ring_%2B1 | 474712 |

**Total pages cited: 130.** Rows 1–133 are numbered, and rows 65, 111 and 112 are unused. Every row that has a revid is one page.

---

## 2. Inputs

### 2.1 `CharacterBuild`

| Field | Range | Meaning |
|---|---|---|
| `MainJob` | `Job` | the main job, always level 99 |
| `SubJob` | `Job` | must differ from `MainJob` (throw `ArgumentException`) |
| `MasterLevel` | 0–50 | the main job's master level. Values outside the range throw. [Master Levels]: "the cap on Master Levels is 50 per job" |
| `Merits` | `MeritSet` | merit levels by category (§2.1.1) |
| `JobPoints` | `JobPointSet` | per job: total JP spent (0–2100) and, per JP category, its level (0–20) |

There is no separate gifts field. Gifts follow from the JP spent in the main job: [Job Points] grants each gift when the total spent reaches the gift's cost. Only the **main** job's gifts and JP categories apply.

#### 2.1.1 `MeritSet`

Category limits are from [Merit Points]. Every category maximum in the table is a count of **levels**.

| Category | Items and per-level effect | Max per item | Category max |
|---|---|---|---|
| HP/MP | HP +10/level, MP +10/level (Merit Capacity also lives here and has no stat effect) | 15 | 75 |
| Attributes | STR, DEX, VIT, AGI, INT, MND, CHR: +1/level | 15 | 105 (all 7 can be capped) |
| Combat skills | each combat skill of the **main** job: +2/level | 8 | 152 |
| Magic skills | each magic skill of the **main** job: +2/level | 8 | 112 |
| Other | Critical Hit Rate +1%/level; Enemy Critical Hit Rate −1%/level; Enmity ±1/level; Spell Interruption Rate −2%/level | 5 | 10 |
| Group 1 | job-specific (§3.2) | 5 | 10 |
| Group 2 | job-specific (§3.2) | 5 | 10 |

[Merit Points]: "Only skills available on the current 75 job can be accessed", so skill merits count only for skills that the main job has. A `MeritSet` that breaks a limit throws `ArgumentException`.

### 2.2 `GearSet`

There are 16 slots: `Main, Sub, Ranged, Ammo, Head, Neck, Ear1, Ear2, Body, Hands, Ring1, Ring2, Back, Waist, Legs, Feet`. Each slot holds an `Item?`, and `null` means empty. The set validates where an item may go, and throws `ArgumentException` when an item is put in the wrong slot:

| Slot | Allowed item source (data file) and extra rule |
|---|---|
| Main | `weapons.json` (Type `Weapon`); not `SubHandOnly` |
| Sub | `weapons.json` (not `MainHandOnly`), `grip.json`, `shields.json` |
| Ranged | `ranged.json` |
| Ammo | `ammo.json` |
| Head/Body/Hands/Legs/Feet/Neck/Back/Waist | `head/body/hands/legs/feet/neck/back/waist.json` |
| Ear1/Ear2 | `earrings.json` |
| Ring1/Ring2 | `rings.json` |

`GearSet` does **not** check the item's `Jobs` list. The optimizer filters by job. Whether a Sub item counts is decided at compute time (§5.3). That decision is never a validation error.

### 2.3 `ItemCatalog`

`ItemCatalog.Load(dataDirectory)` reads every item file listed in §2.2. Each item keeps the file it came from as its slot family.

- **Keys:** `Find(name)` matches `Name2` first, then `Name`, then each entry of `Aliases`. Matching is ordinal and case-insensitive. A name not found returns `null`.
- **Duplicates across files:** `Find(name)` returns the first match in this file order: `weapons, grip, shields, ranged, ammo, head, neck, earrings, body, hands, rings, back, waist, legs, feet`. Add `Find(string name, GearSlot slot)`, which searches only the files allowed in that slot. Known duplicates in the current data:
  - Utu Grip, Khonsu, Alber Strap, Niobid Strap and Enki Strap appear in both `grip.json` and `shields.json`.
  - Neo Animator, Seki Shuriken and Date Shuriken appear in both `ammo.json` and `ranged.json`.
  - Stikini Ring +1 appears twice in `rings.json`, once with `Refresh` 1. Within one file, the entry with more stat keys wins.
- **Overrides:** `gear_overrides.json` (1554 entries: patches, `Add:true` additive variants, and copies with `Remove`) is **already baked into** the item files. The catalog must **not** load or re-apply it. One test must show this: for each override that has a `Name`, the item's stats as loaded equal the item file, not file + override.
- **Per item:** the catalog keeps a precompiled stat vector (an array indexed by the internal gear-stat key, §2.4) and, for earrings, a second vector for `SlotStats.ear2`. `Compute` then never touches strings or dictionaries.

### 2.4 Gear stat keys and the stat each feeds

Item values are summed over the counted slots (§5.3) into `G[key]`. The table covers **every key** found in the item files.

Notes on the table:

- **Direct** means it is added straight into the output.
- **Hand** means it is per hand (§5.3).
- **Pass** means it is summed and exposed as a pass-through `Stat`, with no formula in this spec.
- **Ignored** means it is not read by spec 01.

| Item key(s) | Feeds | How |
|---|---|---|
| `STR, DEX, VIT, AGI, INT, MND, CHR` | attributes | direct (§4.1) |
| `HP`, `MP` | HP, MP | direct (§4.2) |
| `HP%`, `MP%` | `HPPercent`, `MPPercent` | pass (no base HP is known; see §8 A7) |
| `Accuracy` | Accuracy (both hands) | direct |
| `Attack` | Attack (both hands) | direct |
| `Ranged Accuracy`, `Ranged Attack` | ranged accuracy and attack | direct |
| `Evasion`, `Defense` | Evasion, Defense | direct |
| `Magic Accuracy`, `Magic Attack`, `Magic Defense`, `Magic Evasion`, `Magic Damage` | MAcc, MAB, MDB, MEva, Magic Damage | direct |
| `Gear Haste` | GearHaste (percent) | direct, cap 25% |
| `Dual Wield` | DualWield (percent) | direct |
| `Martial Arts` | delay reduction for hand-to-hand (flat delay) | direct (§4.6) |
| `DA`, `TA`, `QA` | DoubleAttack, TripleAttack, QuadAttack (percent) | direct |
| `Crit Rate` | CritRate | **hand** if on a weapon, otherwise both hands |
| `Crit Damage` | CritDamage | direct |
| `Store TP` | StoreTP | direct |
| `Weapon Skill Damage` | WeaponSkillDamage | direct |
| `TP Bonus` | TPBonus | Main weapon only, plus every non-weapon slot (§4.9) |
| `PDL` | PDL (percent) | direct |
| `DT`, `PDT`, `MDT`, `BDT`, `PDT2`, `MDT2` | damage taken (§4.10) | direct |
| `Subtle Blow`, `Subtle Blow II` | SubtleBlow, SubtleBlowII | direct |
| `Enmity` | Enmity | direct |
| `Fast Cast` | FastCast | direct, cap 80 |
| `Skillchain Bonus` | SkillchainBonus | direct, cap 50 |
| `Magic Burst Damage` | MagicBurstDamage (term I, cap 40) | direct (§4.11) |
| `Magic Burst Damage II` | MagicBurstDamage (term II, no cap) | direct |
| `<Weapon> Skill`: `Hand-to-Hand, Dagger, Sword, Great Sword, Axe, Great Axe, Scythe, Polearm, Katana, Great Katana, Club, Staff, Archery, Marksmanship, Throwing` | that combat skill | on a weapon: **hand** (§4.3); elsewhere both hands |
| `Shield Skill`, `Parrying Skill` | ShieldSkill, ParryingSkill | `Parrying Skill` on a weapon counts **only from Main** ([Dual Wield]) |
| `<Magic> Skill`: `Divine, Healing, Enhancing, Enfeebling, Elemental, Dark Magic Skill`, `Summoning Magic Skill`, `Ninjutsu Skill`, `Singing Skill`, `String Instrument Skill`, `Wind Instrument Skill`, `Blue Magic Skill`, `Geomancy Skill` | that magic skill | direct |
| `Magic Accuracy Skill` | MagicAccuracySkill | counts **only from Main** ([Dual Wield]) |
| `Weapon Skill Accuracy` | WeaponSkillAccuracy | pass |
| `Zanshin`, `Daken`, `Kick Attacks`, `Counter`, `Conserve MP`, `Conserve TP`, `Double Shot`, `Triple Shot`, `True Shot`, `Snapshot`, `Rapid Shot`, `Barrage`, `Recycle`, `Regain`, `Refresh`, `Regen`, `FUA`, `Double Damage%`, `DA Damage%`, `TA Damage%`, `OA2`…`OA8`, `Fencer`, `Cure Potency`, `Cure Potency II`, `SIRD` | the `Stat` member of the same name (§7) | pass; `Fencer` also raises the Fencer tier (§4.9) |
| `SlotStats.ear2.*` | the same key as above | added **only** when the item is in `Ear2` |
| `DMG`, `Delay`, `Skill Type`, `Type`, `Rank`, `Rare`, `MainHandOnly`, `SubHandOnly` | weapon facts | read by §4.6 and §5.3, not summed |
| `WSC`, `ftp` | weapon-skill data | ignored here (weapon-skill spec) |
| `Name`, `Name2`, `Aliases`, `Jobs`, `IconId` | identity | not summed |
| `AbilityStats`, `WeatherStats`, `Unquantified` | conditional effects | **ignored** (§8 A12) |
| `Pet:*`, `Pet *`, `Automaton *`, `Avatar *`, `Blood Pact *` | pet stats | ignored |
| every `* Resist`, `Resist *`, `Absorb *`, `Annul *`, `Occ. Resist Status Ailments`, `* Elemental Bonus`, `Elemental Bonus` | resistances and affinities | ignored |
| every `* Recast*`, `* Spellcasting Time%`, `Quick Cast%`, `* Duration`, `* Potency*` (except `Cure Potency`, `Cure Potency II`), `Utsusemi Enmity`, `Hasso+ JA Haste`, `Jump Double Attack%`, `Innin DA%`, `Climactic Crit Damage`, `Striking Crit Rate`, `Crit TP Bonus`, `Sneak Attack Bonus`, `Trick Attack Bonus`, `Ebullience Bonus`, `Futae Bonus`, `Sekkanoki WSD%`, `Ninjutsu Damage%`, `Ninjutsu Magic Attack`, `Quick Draw *`, `Magic Burst Accuracy`, `Magic Crit Rate II`, `Klimaform Damage%`, `Elemental WS Damage%`, `EnSpell Damage`, `EnSpell Damage%`, `Additional Ammo *`, `Barrage Ranged Accuracy`, `Double Shot Damage%`, `Triple Shot Damage%`, `Ranged Crit Damage`, `Kick Attacks DMG`, `Zanshin OA2`, `Shield Block Rate`, `Parrying Rate`, `TP During Evasion`, `Treasure Hunter`, `All Songs`, `Phantom Roll*`, `Divine Benison`, `Chakra`, `Mana Wall%`, `Afflatus Misery Stored%`, `Automaton *`, `Cure MP Conversion`, `Waltz Potency`, `Step Duration`, `Flourish Recast%`, `Song Double Attack%`, `Vivacious Pulse Potency%`, `Phalanx Received`, `Regen Duration`, `Regen Potency*`, `Cure Potency Received`, `Drain *`, `Enhancing Magic Received Duration` | conditional or ability-specific | ignored by spec 01 (later specs may read the raw item) |

`Item` must keep its raw key/value map so that later specs can read ignored keys.

### 2.5 Set bonuses (`data/set_bonuses.json`)

The file has 126 sets: `{ Id, Text, Jobs, Items, Tiers }`. `Tiers` maps a piece count (as a string) to the **total** stats at that count. For example, Adhemar +1 has `"2":{"Crit Rate":4}` … `"5":{"Crit Rate":10}`. Only 11 sets have non-empty `Tiers`: Emicho, Argosy, Adhemar, Amalric, Ryuo, Kaykaus, Lustratio, Souveran, Rao, Apogee and Carmine. The other 115 have `"Tiers":{}`, contribute nothing, and must not throw.

How to apply:

1. For each counted slot (§5.3), take the item's base name: `Name` with one trailing ` (…)` removed. So `"Adhemar Jacket +1 (Path A)"` becomes `"Adhemar Jacket +1"`.
2. An item belongs to a set when its base name equals an entry of `Items` (ordinal, case-insensitive). The set applies only when the **main job** (lower-case abbreviation) is in `Jobs`. An empty `Jobs` list means every job.
3. `count` = the number of counted slots whose item belongs to the set. Two slots holding the same item count twice.
4. The bonus is the `Tiers` entry with the largest key ≤ `count`. Use none if no key is ≤ `count`. Tiers are totals, not increments: never add tier 2 and tier 3 together.
5. Add the bonus stats into `G` exactly like item stats (same keys, §2.4).

Precompute set membership per item at catalog load, as a small int set id, so the hot path only counts.

### 2.6 Job tables in `data/`

| File | Use in spec 01 | Checked against BG Wiki |
|---|---|---|
| `job_base_stats.json` | `base[job]` is the level-99 main-job attributes. `sub_bonus[job]` is added when that job is the **sub** job. | **Cannot be checked.** BG Wiki has no level-99 base attribute table. [Category:Base Stats] and the race pages give level-1 race values only, and [Support Job] says only that the sub job gives "half of the job's stat contribution". The file is used as-is (§8 A1–A3). Note that BST, BRD and BLU `sub_bonus` is a flat 9 in every stat, and SCH/GEO have unusual values (8, 11). |
| `job_skills.json` | level-99 skill caps. **Superseded** by `data/rebuilt/skill_caps.json` (§2.7). | Mismatches: BST Scythe is 368 in data and 388 on [Beastmaster]. The data **omits** Parrying, Shield and Guard skills for every job, and omits many magic skills: Enhancing, Enfeebling and Healing (e.g. BLM Enfeebling 378 and Enhancing 300; RDM Healing 368, Enhancing 404 and Enfeebling 424, all on the job pages). |
| `job_gifts.json` | **Not used.** | It is a generic list (HP+10 at 5 JP, MP+10 at 10, …) that matches no job's gift table on [Job Points] or the job pages. |
| `job_mastery_bonuses.json` | **Not used.** It equals gifts plus passive JP categories, but with errors. | Mismatches against the job pages: WAR Accuracy 26 (wiki total 36); MNK Attack 40 (wiki 56); BLM Magic Accuracy 32 (wiki 42 gift + 20 JP = 62); BLU Magic Accuracy 36 (wiki 36 + 20 = 56); COR True Shot 6 (wiki 8); PUP Martial Arts 40 (wiki: delivered as trait tiers). It omits Defense for every job, omits Magic Accuracy for RNG/SAM/DRG, and omits WHM Magic Evasion and skill gifts. It also includes gifts that duplicate trait tiers (DW 5, Daken 14, Subtle Blow, Martial Arts), which would count them twice. |

### 2.7 Rebuilt data this spec needs

Rules are in `BRIEF.md`: BG Wiki only, each entry carries `url` and `revid`, and gaps are written `null` and listed in `gaps`.

1. **`data/rebuilt/traits.json`** is being built per `specs/data-requests/buffs-and-traits.md`. Spec 01 reads, per trait: `id`, `stat`, `alsoStats`, `unit`, `tiers[] {tier, value}`, and `grants[] {job, levels[] {tier, level}, jobPointGift[] {tier, jobPoints}, requiresSetSpells}`. How it is used is in §5.2.
2. **`data/rebuilt/skill_caps.json`** (new request):
   - Contents: `{ job: { skill: { "rank": "A+", "cap99": 424, "byLevel": [ {"level": 1, "cap": …}, … ] } } }` for every combat skill (including Parrying, Shield, Guard and Evasion) and magic skill on each job page's skill table. `byLevel` comes from the matching Skill Caps/<Job> page and is needed for sub-job skills (§5.1).
   - Sources: the job pages (rows 55–77) and Skill Caps/<Job> (rows 78–97).
   - Checks: the cap99 values must match the job pages. For example, WAR: Great Axe A+ 424, Axe 417, Great Sword 404, Scythe 404, Staff 398, Sword 398, Club 388, Dagger 388, Polearm 388, Hand-to-Hand 334, Archery 334, Marksmanship 334, Throwing 334, Shield 378, Evasion 373, Parrying 368.
3. **`data/rebuilt/job_gifts.json`** (new request):
   - Contents: per job, each `{{Job Page Job Point Gift Table Entry}}` from the job page: `gift`, `description`, `cost` and the parsed `stat`/`value`. Tiers that are trait tiers are left out, because traits.json carries them.
   - Check: its 2100-JP totals must equal §3.3.
   - Also, per job, list the **passive JP categories** of [Job Points] (§3.4) with their per-level value.

---

## 3. The capped default

`CharacterBuild.Capped(main, sub)` returns the build below. It is the default for the UI and for every worked example.

### 3.1 General

| Part | Value |
|---|---|
| Master level | 50, so the sub job is level 49 + floor(50/5) = 59 (§5.1) |
| HP/MP merits | HP 15 levels (+150), MP 15 levels (+150) |
| Attribute merits | 15 levels in each of the 7 attributes (+15 each, 105 total = category max) |
| Combat skill merits | 8 levels (+16) in **every** combat skill the main job has |
| Magic skill merits | 8 levels (+16) in **every** magic skill the main job has |
| Other | Critical Hit Rate 5 (+5%), Enemy Critical Hit Rate 5 (no stat in this spec) |
| Job points | 2,100 spent in the main job: all 10 categories at level 20 ([Job Points]: 20 levels per category, costing 1+2+…+20 = 210 JP each, 10 categories = 2,100) |
| Gifts | all of the main job's gifts (every cost is ≤ 2,100) |
| Sub job | no merits, JP or gifts apply from the sub job |

### 3.2 Per-job Group 1/Group 2 choices

Each group allows 10 levels, at most 5 per item. Only choices that change a §4 output are listed. Every other job spends its groups on abilities, recasts or spells, with no stat effect in this spec.

| Main job | Group 1 (stat effect) | Group 2 (stat effect) | Source |
|---|---|---|---|
| WAR | Double Attack Rate 5 (+1%/level = **+5 DA**), Berserk Recast 5 | none with a stat effect (Savagery: +100 TP Bonus **only on Warcry**, not modelled) | [Warrior] merits |
| THF | Triple Attack Rate 5 (+1%/level = **+5 TA**) + 5 levels in a non-stat item | none | [Thief] |
| SAM | Store TP 5 (+2/level = **+10 STP**, [Store TP]); Zanshin 5 (+1%/level = **+5 Zanshin**) | none | [Samurai], [Store TP], [Zanshin] |
| NIN | Subtle Blow Effect 5 ("Increase subtle blow effect by 1" per level = **+5 Subtle Blow**) + 5 levels in an elemental ninjutsu item | none with a stat effect | [Ninja] |
| RNG | Rapid Shot 5 (**+5 RapidShot**) + 5 non-stat | none | [Ranger] |
| RDM | none with a stat effect | Magic Accuracy 5 and Accuracy 5: **+5 Magic Accuracy and +5 Accuracy** (§8 A16) | [Red Mage] |
| every other job | none | none | |

### 3.3 Gift totals at 2,100 JP (main job only)

This is the sum of each job page's `Job Page Job Point Gift Table Entry` rows. Spells, Capacity, "Superior/Master" rows and tiers that are trait tiers are left out, because traits.json supplies those tiers (marked "via trait"). "Def" means Defense, "MDB" Magic Defense Bonus, "MEva" Magic Evasion, "MAcc" Magic Accuracy.

| Job | Gift totals | Via trait (do **not** add here) |
|---|---|---|
| WAR | Def 70, Atk 70, Eva 36, Acc 36, MEva 36, MAcc 36, Fencer TP Bonus +230, Crit Rate +10, Crit Damage +10, WSD +3 | Double Attack tiers VI–IX |
| MNK | Def 36, Atk 56, Eva 42, Acc 41, MEva 36, MAcc 36, Guard skill +36, Counter +10, Counter damage +5 (pass) | Martial Arts, Subtle Blow |
| WHM | MDB 50, MAB 22, MEva 50, MAcc 50, Acc 14, Healing skill +36, Divine skill +36, Cure Potency +23 | |
| BLM | MDB 14, MAB 50, MEva 42, MAcc 42, Elemental skill +36, Dark skill +36, Magic Burst Damage +23, Magic Damage +23 | |
| RDM | MDB 28, MAB 28, MEva 56, MAcc 70, Acc 22, Enfeebling skill +36, Enhancing skill +36, Enspell damage +23 (ignored) | Fast Cast tiers VI–IX |
| THF | Def 28, Atk 50, Eva 70, Acc 36, MEva 36, MAcc 36, Triple Attack +8, Crit Damage +8 | Dual Wield tier IV |
| PLD | Def 106, Atk 28, Eva 22, Acc 28, MEva 42, MAcc 42, Divine skill +36 | |
| DRK | Def 28, Atk 106, Eva 22, Acc 22, MEva 36, MAcc 42, Dark skill +36, Crit Damage +8, WSD +8 | |
| BST | Def 70, Atk 70, Eva 36, Acc 36, MEva 36, MAcc 36, Fencer TP Bonus +230 | |
| BRD | Def 22, Eva 22, Acc 21, MDB 15, MEva 36, MAcc 36 (§8 A18) | |
| RNG | Def 22, Atk 70, Eva 14, Acc 70, MEva 36, MAcc 36, Conserve TP +15, True Shot +8, Barrage +1 (pass), ranged Crit Damage +8 (ignored) | |
| SMN | MDB 22, MEva 22, Def 22, Eva 22, Summoning skill +36 | |
| SAM | Def 70, Atk 70, Eva 36, Acc 36, MEva 36, MAcc 36, Zanshin +10, Store TP +8, Skillchain Bonus +8 | |
| NIN | Def 56, Atk 70, Eva 64, Acc 56, MAB 28, MEva 50, MAcc 50, Ninjutsu skill +36, WSD +5 | Daken |
| DRG | Def 70, Atk 70, Eva 36, Acc 64, MEva 36, MAcc 36, Crit Damage +8 | |
| BLU | Def 70, Atk 70, Eva 36, Acc 36, MDB 36, MAB 36, MEva 36, MAcc 36, Blue Magic skill +36 | |
| COR | Def 22, Atk 36, Eva 22, Acc 36, MAB 14, MEva 36, MAcc 36, True Shot +8 | |
| PUP | Atk 42, Eva 56, Acc 50, MEva 36, MAcc 36 | Martial Arts |
| DNC | Def 42, Atk 42, Eva 64, Acc 64, MEva 36, MAcc 36, Crit Damage +8, Skillchain Bonus +8 | Subtle Blow, Dual Wield |
| SCH | MDB 22, MAB 36, MEva 42, MAcc 42, Dark/Enhancing/Elemental/Healing skill +36 each, Magic Burst Damage +13 | |
| GEO | MDB 28, MAB 42, MEva 50, MAcc 50, Geomancy/Handbell/Elemental/Dark skill +36 each, Magic Damage +13 | |
| RUN | Def 36, Atk 50, Eva 56, Acc 56, MDB 56, MEva 70, MAcc 36, Enhancing skill +36, Parry +8 (§8 A19) | |

Gift Attack, Accuracy, Defense and Evasion are physical bonuses. They apply to melee (both hands) **and** ranged attack and accuracy (§8 A10). A gift with a lower cost applies once the JP spent reaches its `cost`. For a build that is not capped, sum only the entries whose `cost ≤ spent` (from `job_gifts.json` in rebuilt data).

### 3.4 Passive JP categories (main job, at level 20 in the capped default)

These are only the [Job Points] categories whose effect is an always-on stat. Every other category is conditional on an ability, a buff or a pet, and is left out.

| Job | Category effect at 20/20 | Feeds |
|---|---|---|
| WHM | Magic Accuracy +20 | MagicAccuracy |
| BLM | Magic Burst Damage +20%; Magic Accuracy +20; Magic Damage +20 | MagicBurstDamage (separate term, §4.11), MagicAccuracy, MagicDamage |
| RDM | Magic Accuracy +20; Magic Attack Bonus +20 | MagicAccuracy, MagicAttackBonus |
| GEO | Magic Attack Bonus +20; Magic Accuracy +20 | MAB, MAcc |
| BLU | Magic Accuracy +20 | MAcc |
| COR | Ranged Accuracy +20; Triple Shot +20% | RangedAccuracy; TripleShot |
| RNG | Double Shot +20% | DoubleShot |

For a non-capped build, the value is per-level value × category level.

---

## 4. Outputs

Every output is a `Stat` member (§7). `PlayerStats[stat]` returns the final value, and `PlayerStats.Uncapped(stat)` returns the value before that stat's cap. For a stat with no cap, the two are equal.

Notation:

- `A` is a final attribute (§4.1).
- `G[k]` is the gear sum for key `k` (§2.4, §5.3).
- `T(x)` is the trait value for stat x (§5.2, 0 if none).
- `Gift(x)` comes from §3.3.
- `JP(x)` comes from §3.4.
- `Merit(x)` comes from §2.1.1/§3.2.
- `floor` means round toward −∞, applied exactly where written.

Values are integers unless the table says "percent (double)". Percent stats are kept as numbers like `25` (meaning 25%), not `0.25`.

### 4.1 Attributes: `STR, DEX, VIT, AGI, INT, MND, CHR`

```
A = base[main][A] + sub_bonus[sub][A] + MasterLevel + Merit(A) + G[A]
```

- `+MasterLevel` is from [Master Levels]: "+1 STR, DEX, VIT, AGI, INT, MND, and CHR per level".
- Spec 02 applies attribute buffs after this step (spec 02 §4 step 1). Everything below uses the buffed attribute.
- `Uncapped` equals the value; there is no cap.

### 4.2 `HP`, `MP` (bonus above the race/job base; §8 A7)

```
HP = G[HP] + 10·Merit(HP levels) + 7·MasterLevel + T(MaxHPBoost)
MP = hasMp ? G[MP] + 10·Merit(MP levels) + 2·MasterLevel + T(MaxMPBoost) : 0
```

- The per-level HP and MP amounts are from [Master Levels]: "+7 Maximum HP per level" and "+2 Maximum MP per level".
- `T(MaxHPBoost)` is the single highest tier available ([Max HP Boost]: "The values … are not additive, only the highest level obtained is the total"). The same rule applies to Max MP Boost.
- `hasMp` is true when the main or the sub job is one of WHM, BLM, RDM, PLD, DRK, BRD, SMN, BLU, SCH, GEO, RUN (§8 A8).
- `HPPercent` and `MPPercent` are reported as `G[HP%]` and `G[MP%]` and are **not** applied.

### 4.3 Skills

For every skill `s`, with `cap(job, s, level)` taken from `skill_caps.json`:

```
mainCap = main job has s natively ? cap99(main, s) + MasterLevel + 2·Merit(s levels) : 0
subCap  = sub job has s natively  ? cap(sub, s, subLevel) : 0
Skill(s) = max(mainCap, subCap) + Gift(s) + JPskill(s) + G_nonweapon[s]
```

- `G_nonweapon[s]` sums the skill key from every counted slot **except** Main, Sub (weapon), Ranged and Ammo. Ear2 slot stats are included.
- Skill bonuses on weapons are per hand. The weapon's **own** skill type goes into the hand skill below.
- A Main weapon's bonus to a **different** skill counts in `Skill(s)` only for `Parrying Skill` and `Magic Accuracy Skill`, and only from Main ([Dual Wield]). Example: Naegling (Sword) adds `Parrying Skill` 250 to ParryingSkill and `Magic Accuracy Skill` 250 to MagicAccuracySkill. The same keys on a Sub weapon are ignored.
- Any other cross-type skill on a weapon goes into `Skill(s)` regardless of hand. No such item exists in the current data.
- ML adds to combat **and** magic skills that the job learns natively ([Master Levels]: "+1 to the cap of Combat Skills and Magic Skills per level … Only skills that are learned naturally"). See §8 A5 for the job-page conflict.

Per-hand weapon skill (Stats `MainHandSkill`, `OffHandSkill`, `RangedSkill`):

```
MainHandSkill = Skill(type(Main)) + Main[<type(Main)> Skill]
OffHandSkill  = Skill(type(Sub))  + Sub[<type(Sub)> Skill]     (0 if no off-hand weapon)
RangedSkill   = Skill(type(R))    + R[<type(R)> Skill] + Ammo[<type(R)> Skill]
```

- R is the Ranged item. If Ranged is empty and Ammo has `Skill Type: Throwing`, R is the Ammo item. If neither applies, `RangedSkill` = 0.
- An empty Main means unarmed: type Hand-to-Hand, with no weapon bonus.
- `MagicAccuracySkill` = `Main[Magic Accuracy Skill]` + `G_nonweapon[Magic Accuracy Skill]`. It is reported only. It is not converted into magic accuracy, because that depends on the spell's skill (magic spec).

### 4.4 Accuracy and attack

Accuracy from skill (from [Accuracy]; the same tiers are used for ranged per [Ranged Accuracy]):

```
AccFromSkill(s) = s                              if s ≤ 200
                = floor((s − 200) × 0.9) + 200   if 201 ≤ s ≤ 400
                = floor((s − 400) × 0.8) + 380   if 401 ≤ s ≤ 600
                = floor((s − 600) × 0.9) + 540   if s ≥ 601
```

| Stat | Formula |
|---|---|
| `Accuracy` (main hand) | `AccFromSkill(MainHandSkill) + floor(DEX × 0.75) + G[Accuracy] + T(AccuracyFlat) + Gift(Acc) + Merit(Acc)` |
| `AccuracyOffHand` | same, with `OffHandSkill`. It is 0 when there is no off-hand weapon. |
| `RangedAccuracy` | `AccFromSkill(RangedSkill) + floor(AGI × 0.75) + G[Ranged Accuracy] + T(AccuracyFlat) + Gift(Acc) + JP(RAcc)`. It is 0 when `RangedSkill` = 0. |
| `Attack` (main hand) | `pre = 8 + MainHandSkill + STR + G[Attack] + T(AttackFlat) + Gift(Atk)`. If Main is two-handed or hand-to-hand (including unarmed): `floor(pre × (256 + smite) / 256)`, otherwise `pre`. |
| `AttackOffHand` | `8 + OffHandSkill + floor(STR / 2) + G[Attack] + T(AttackFlat) + Gift(Atk)`. It is 0 when there is no off-hand weapon. No Smite applies, because the off hand is always one-handed. |
| `RangedAttack` | `8 + RangedSkill + STR + G[Ranged Attack] + T(AttackFlat) + Gift(Atk)`. It is 0 when `RangedSkill` = 0. No Smite ([Smite]: "Physical attacks does not include ranged attack"). |

Notes:

- `8 + skill + STR` is from [Attack] and [Ranged Attack]. The off hand uses `floor(STR/2)` per [Attack].
- Hand-to-hand uses STR at 1:1 (§8 A6).
- `smite` = the Smite trait numerator (25, 38, 51, 64 or 76 out of 256; [Smite]), or 0.
- `T(AttackFlat)` and `T(AccuracyFlat)` are flat (§8 A9). Attack Bonus and Accuracy Bonus apply to ranged too ([Attack Bonus]: "Physical attacks includes both attack and ranged attack").

### 4.5 Defensive and magic stats

| Stat | Formula | Source |
|---|---|---|
| `Evasion` | `floor(AGI / 2) + EvaFromSkill(Skill(Evasion)) + G[Evasion] + T(EvasionFlat) + Gift(Eva)`, where `EvaFromSkill(s) = s` if s ≤ 200, else `floor((s − 200) × 0.9) + 200` | [Evasion] |
| `Defense` | `floor(VIT × 1.5) + 122 + G[Defense] + T(DefenseFlat) + Gift(Def)` | [Defense]: base for levels 90–99 is `floor(VIT×1.5) + Level + 18 + floor((Level − 89)/2)`, which is 99 + 18 + 5 = 122 at level 99 |
| `MagicAttackBonus` | `G[Magic Attack] + T(MagicAttackBonus) + Gift(MAB) + JP(MAB)` | [Magic Attack Bonus] |
| `MagicAccuracy` | `G[Magic Accuracy] + T(MagicAccuracy) + Gift(MAcc) + JP(MAcc) + Merit(MAcc)`. Skill-based magic accuracy is excluded (§4.3). | [Magic Accuracy] |
| `MagicEvasion` | `G[Magic Evasion] + T(MagicEvasion) + Gift(MEva)`. The base from the "G rank" skill is excluded (§8 A11). | [Magic Evasion] |
| `MagicDefenseBonus` | `G[Magic Defense] + T(MagicDefenseBonus) + Gift(MDB)` | [Magic Defense Bonus] |
| `MagicDamage` | `G[Magic Damage] + Gift(MDmg) + JP(MDmg)` | [Magic Damage (Statistic)] |

### 4.6 Haste and delay

Haste is kept in percent (double), as gear lists it. Spec 02 supplies magic and job-ability haste as `n/1024`. Convert with `pct = n × 100 / 1024`, with no rounding.

| Stat | Value | `Uncapped` |
|---|---|---|
| `GearHaste` | `min(G[Gear Haste], 25)` | `G[Gear Haste]` |
| `MagicHaste` | `min(buffMagic, 43.75)` (448/1024) | `buffMagic` |
| `JobAbilityHaste` | `min(buffJA, 25)` (256/1024) | `buffJA` |
| `HasteTotal` | `GearHaste + MagicHaste + JobAbilityHaste` (each capped; at most 93.75) | sum of the three uncapped values |

The caps are from [Attack Speed]: "Equipment haste has its own cap of 25% (256/1024). Magic haste caps at 43.75% (448/1024). Job abilities haste … caps at 25% (256/1024)." With `BuffSelection.None`, `buffMagic = buffJA = 0`.

`DualWield` = `T(DualWield) + G[Dual Wield]` when the DW trait is active (§5.4), otherwise 0. It is a percent with no own cap; the 80% delay floor below bounds it.

Delay, with `h = HasteTotal / 100` and `dw = DualWield / 100`:

| Case | `DelayMain` (and `DelayOffHand`) | Floor (80% global cap) |
|---|---|---|
| One weapon (one- or two-handed) | `D_main × (1 − h)` | `0.2 × D_main` |
| Dual wield | both hands = `(D_main + D_sub) / 2 × (1 − dw) × (1 − h)` | `0.2 × (D_main + D_sub) / 2` |
| Hand-to-hand (incl. unarmed) | `(480 + D_main − maReduce − G[Martial Arts]) × (1 − h)` | `0.2 × (480 + D_main)` |

- The dual-wield formula is from [Dual Wield]: "(Delay1 + Delay2) × (1 − Dual Wield %) ÷ 2 = New Delay per Hand … both weapons are considered to have the same Delay".
- The floor in the dual-wield row comes from "(1 − Dual Wield %) × (1 − Haste %) ≥ 0.2" ([Dual Wield], [Attack Speed]).
- For hand-to-hand, `maReduce = 480 − (Martial Arts trait base delay)`. The trait values are base delays: 400, 380, 360, 340, 320, 300, 280, 275 and 270 per tier ([Martial Arts]). It is 0 with no trait. An empty Main has `D_main = 0`.
- [Attack Speed]: "use your base delay (480 for H2H) plus weapon delay … Minimum H2H delay is 96. The 80% Delay reduction cap still applies to your (Base Delay + Weapon Delay)". The H2H item `Delay` in the data is the "+weapon delay" amount (e.g. Karambit 96).
- Final delay = `max(value, floor)`. No rounding (§8 A13). `Uncapped(DelayMain)` is the value before the floor.
- `DelayOffHand` = `DelayMain` when dual wielding, otherwise 0.
- `DelayReduction` = `1 − DelayMain / baseDelay`, as a fraction where `baseDelay` is the row's un-hasted delay. It is capped at 0.80; `Uncapped` is the value before the floor.
- `DelayRanged` = the Ranged item's `Delay` (or a throwing Ammo's `Delay` when Ranged is empty). Haste does not reduce it ([Delay]: only Snapshot, Rapid Shot and Velocity Shot do; those are the ranged spec's job).

### 4.7 TP and multi-attack

| Stat | Formula | Cap |
|---|---|---|
| `StoreTP` | `G[Store TP] + T(StoreTP) + Merit(STP) + Gift(STP)` | none ([Store TP]: "There is no known cap to Store TP") |
| `DoubleAttack` | `G[DA] + T(DoubleAttack) + Merit(DA)` | none known |
| `TripleAttack` | `G[TA] + T(TripleAttack) + Merit(TA) + Gift(TA)` | none known |
| `QuadAttack` | `G[QA]` | none known |
| `TPBonus` | §4.9 | none in this spec. The weapon-skill spec caps effective TP at 3000 ([TP Bonus]). |

### 4.8 Critical hits, WSD, PDL

| Stat | Formula | Cap |
|---|---|---|
| `CritRate` (main hand) | `5 + G_nonweapon[Crit Rate] + Main[Crit Rate] + Merit(Crit) + Gift(Crit) + fencerCrit` | none. The output excludes dDEX, which depends on the enemy and is added by the damage spec ([Critical Hit Rate]: "the sum of the base rate (5%), gear …, merit points (0-5%) … and dDEX") |
| `CritRateOffHand` | the same with `Sub[Crit Rate]` instead of `Main[Crit Rate]`, and with no Fencer. It is 0 with no off-hand weapon. | none |
| `CritDamage` | `G[Crit Damage] + T(CritDamage) + Gift(CritDmg)` | 100 ([Crit. Atk. Bonus]) |
| `WeaponSkillDamage` | `G[Weapon Skill Damage] + Gift(WSD)` | none known |
| `PDL` | `G[PDL]` (percent) | none known |
| `DamageLimitTrait` | the Damage Limit+ trait numerator /256 (26, 51, 77, 102 or 128), reported as the numerator | none. The damage spec adds it to the pDIF cap ([Damage Limit+]). |

### 4.9 TP Bonus and Fencer

`fencerActive` is true when the main weapon is **one-handed** (not two-handed, not hand-to-hand, not empty) and no off-hand **weapon** counts. Sub may be empty, a shield, or an ignored item. [Fencer] says it works "with main hand only (shield not required)", and it does not apply while dual wielding.

```
fencerTier  = traitTier(Fencer) > 0 ? min(8, traitTier(Fencer) + G[Fencer]) : 0
fencerTP    = fencerActive ? tierValue(fencerTier).tp + Gift(FencerTP) : 0
fencerCrit  = fencerActive ? tierValue(fencerTier).crit : 0
TPBonus     = Main[TP Bonus] + Σ non-weapon slots [TP Bonus] + fencerTP
```

- Fencer tiers I–VIII give TP Bonus / crit rate of +200/3, +300/5, +400/7, +450/9, +500/10, +550/11, +600/12 and +630/13 ([Fencer]).
- Gear "Fencer +N" raises the tier only when the job already has the trait (§8 A14).
- A `TP Bonus` on the Sub weapon is ignored ([Dual Wield]: TP Bonus applies "only … when the weapon is worn in the main hand", §8 A15). TP Bonus on Ranged, Ammo and armor counts.
- WAR/BST `Gift(FencerTP)` = +230, applied only while Fencer is active.

### 4.10 Damage taken (percent, negative = less damage)

| Stat | Formula | Cap (most negative allowed) |
|---|---|---|
| `DamageTaken` | `G[DT]` | −50 |
| `PhysicalDamageTaken` | `max(G[DT] + G[PDT], −50) + G[PDT2]`, then `max(…, −87.5)` | −50 for the first term, −87.5 overall |
| `MagicDamageTaken` | `max(G[DT] + G[MDT], −50) + G[MDT2]`, then `max(…, −87.5)` | as above |
| `BreathDamageTaken` | `max(G[DT] + G[BDT], −50)` | −50 |

[Damage Taken]: "Gear with -% Damage Taken can be treated as a member of all categories … It does not go past the -50% cap", "There is an overall cap of -87.5% damage taken … including sources that bypass the other caps". The Burtgang/Epeolatry/Aegis-type terms are the data's `PDT2`/`MDT2`. `Uncapped` is the plain sum with no caps.

### 4.11 Other combat and magic outputs

| Stat | Formula | Cap |
|---|---|---|
| `SubtleBlow` | `G[Subtle Blow] + T(SubtleBlow) + Merit(SB)` | 50 |
| `SubtleBlowII` | `G[Subtle Blow II]` | 50 |
| `SubtleBlowTotal` | `min(SubtleBlow, 50) + min(SubtleBlowII, 50)` | 75 ([Subtle Blow]) |
| `Enmity` | `G[Enmity] + Merit(Enmity)` | between −50 and +200 for the gear part ([Enmity]) |
| `FastCast` | `G[Fast Cast] + T(FastCast)` | 80 ([Fast Cast]) |
| `SkillchainBonus` | `G[Skillchain Bonus] + Gift(SC)` | 50 ([Skillchain Bonus]) |
| `MagicBurstDamage` | `min(G[Magic Burst Damage], 40) + G[Magic Burst Damage II] + T(MagicBurstBonus) + Gift(MBD) + JP(MBD)` | the 40 applies only to the gear term I. [Magic Burst]: the trait, "Magic Burst damage Job Points", "Magic Burst damage Gifts" and MBD II gear "are separate from and exceed/are not subject to" the 40% cap. |
| skills | §4.3 | none |
| pass-through stats (§2.4) | `G[key]` plus the trait value for `Zanshin`, `Daken`, `KickAttacks`, `Counter`, `ConserveMP`, `ConserveTP`, `TrueShot`, `RapidShot`, `Snapshot`, plus gifts/merits/JP where §3 names them (SAM Zanshin +5 merit and +10 gift, COR/RNG True Shot +8, RNG Conserve TP +15, COR Triple Shot +20, RNG Double Shot +20, RNG Rapid Shot +5) | none |

---

## 5. Rules

### 5.1 Sub job level

`subLevel = min(99, 49 + floor(MasterLevel / 5))`, so 49 at ML 0 and 59 at ML 50. [Master Levels]: "For every five master levels your earn, your support job level cap will be increased by 1". [Support Job]: the support job is half the main job's level, which is 49 for a level-99 main.

The sub job contributes:

- `sub_bonus` attributes (§4.1).
- Traits whose unlock level ≤ `subLevel` (§5.2).
- Skills that the main job lacks, at `cap(sub, s, subLevel)` (§4.3).

It gives no merits, JP, gifts or master-level bonuses.

### 5.2 Traits

For each trait `t` in `traits.json`:

```
mainTier = highest tier whose grants[main].levels[].level ≤ 99, also counting
           grants[main].jobPointGift[] tiers whose jobPoints ≤ JP spent in main
subTier  = highest tier whose grants[sub].levels[].level ≤ subLevel   (JP gift tiers never count for the sub job)
tier     = max(mainTier, subTier)
T(t.stat) += tiers[tier].value   (and the same for each of t.alsoStats)
```

- "Stacking a higher and lower tier through sub jobs always just results in the highest trait level available" ([Category:Job Traits] / traits.json `subJobRule`).
- Grants with `requiresSetSpells: true` (BLU, marked `*`/`**`) are **skipped**, because spec 01 does not model set Blue Magic (§8 A17).
- Units: `flat` and `pct` are added as numbers. `{num, den}` fractions (Smite) are kept as the numerator over 256.
- These traits are not simple sums and are special-cased:
  - **Fencer:** tier logic in §4.9.
  - **Martial Arts:** the value is a base delay (§4.6).
  - **Smite:** a multiplier (§4.4).
  - **Max HP/MP Boost:** highest tier only (§4.2).
  - **Damage Limit+:** reported, not added.
  - **Dual Wield:** the trait must be active (§5.4).
- A trait value from main and sub is **never** added together. Gear, merits and gifts add on top of the single trait value.

Values the worked examples rely on: these are BG Wiki values, and traits.json must give the same numbers.

| Trait | Tier values | Unlocks used below |
|---|---|---|
| Attack Bonus [98] | 10/22/35/48/60/72/84/96 | WAR 30/65/91 |
| Defense Bonus [101] | 10/22/35/48/60/72 | WAR 10/45/86 |
| Max HP Boost [102] | 30/60/120/180/240/280 | WAR 30/50/70/90; NIN 20/40/60/80/99 |
| Double Attack [12] | 10/12/14/16/18, then JP 20/22/25/28 | WAR 25/50/75/85/99, then JP 125/450/1050/1900 |
| Smite [104] | 25/38/51/64/76 out of 256 | WAR 35/65/95 |
| Fencer [17] | as in §4.9 | WAR 45/58/71/84/97 |
| Crit. Atk. Bonus [16] | 5/8/11/14 | WAR 78/86 |
| Store TP [11] | 10/15/20/25/30 | SAM 10/30/50/70/90 |
| Dual Wield [9] | 10/15/25/30/35 | NIN 10/25/45/65/85 |
| Subtle Blow [28] | 5/10/15/20/25/27/… | NIN 15/30/45/60/75/91 |
| Mag. Burst Bonus [105] | 5/7/9/11/13 | BLM 45/58/71/84/97; NIN 80/90 |
| Magic Attack Bonus [22] | 20/24/28/32/36/40 | BLM 10/30/50/70/81/91; RDM 20/40/86 |
| Magic Defense Bonus [23] | 10/12/14/16/18/20/22 | RDM 25/45/96 |
| Fast Cast [29] | 10/15/20/25/30, then JP 32/34/36/38 | RDM 15/35/55/76/89 |

### 5.3 Which slots count (one- and two-handed)

The weapon class comes from `Skill Type`:

- **Two-handed:** Great Sword, Great Axe, Scythe, Polearm, Great Katana, Staff.
- **Hand-to-hand:** Hand-to-Hand, which is neither one- nor two-handed ([Category:Hand-to-Hand]).
- **One-handed:** everything else (Dagger, Sword, Axe, Club, Katana).
- An empty Main is unarmed hand-to-hand.

| Main | Sub item | Sub counts? |
|---|---|---|
| two-handed | Grip | **yes** |
| two-handed | Shield or weapon | no (ignored) |
| one-handed | Shield | **yes** |
| one-handed | Grip | no (ignored) |
| one-handed | weapon | yes only if the DW trait is active (§5.4); otherwise ignored |
| hand-to-hand / unarmed | anything | no (ignored) |

- Main always counts when it is not null.
- Ranged and Ammo always count when not null. Ammo counts even if it does not match the ranged weapon (§8 A20).
- All armor, jewelry and back slots count when not null.
- Ear2 adds the item's `SlotStats.ear2` on top of its normal stats. Ear1 never does.
- An **empty slot** contributes nothing.
- An ignored item contributes nothing, **including** to set bonus counts.

Per-hand stats ([Dual Wield] "Regarding Offhand Stats"):

- **Hand-only:** `DMG`, the weapon's own `<type> Skill`, and `Crit Rate` count only in their own hand.
- **Main-only:** `TP Bonus`, `Parrying Skill` and `Magic Accuracy Skill` count only from Main.
- **Both hands:** everything else on either weapon (Accuracy, Attack, attributes, Store TP, WSD, MAB, Subtle Blow, Crit Damage, …) counts for both hands, and so does every non-weapon slot.

### 5.4 Dual Wield needs the trait

`dwActive` is true when `T(DualWield) > 0`, meaning the main or sub job reaches a Dual Wield tier at its level. NIN 10, DNC 20, THF 83 and BLU (set spells, skipped) are from [Dual Wield]. Without the trait:

- A weapon in Sub is ignored (§5.3).
- `DualWield` = 0 even if gear has `Dual Wield`. `Uncapped(DualWield)` still reports `G[Dual Wield]`.

### 5.5 Set bonuses

See §2.5. Count only counted slots, and match by base name and main job.

### 5.6 Order of operations, rounding and caps

1. Resolve the counted slots (§5.3), the trait tiers (§5.2) and `dwActive` (§5.4).
2. `G[k]` = the sum over counted slots (Ear2 slot stats included) plus set bonuses (§2.5). These are plain sums, unrounded. Item values are integers in the current data.
3. Attributes (§4.1), then spec 02 step 1 (attribute buffs, floored as spec 02 says).
4. Skills (§4.3), integers.
5. Derived stats (§4.4–§4.5). Floor **only** where written:
   - `floor(DEX×0.75)`, `floor(AGI×0.75)`, `floor(STR/2)`, `floor(AGI/2)`, `floor(VIT×1.5)`.
   - Inside AccFromSkill and EvaFromSkill.
   - The single Smite floor after multiplying.
   No other rounding happens.
6. Spec 02 applies buff effects to the derived stats (spec 02 §4, steps 2 onward). Smite is part of the spec-01 value that spec 02 receives (§8 A21).
7. Haste (§4.6): cap each category, then sum. Then compute delay with doubles, apply the floor, and do no rounding.
8. Every other stat: sum, then apply its own cap. `Uncapped` is always the value just before the stat's own cap.

### 5.7 Hot path

`StatCalculator.Compute` is called thousands of times per search.

- It allocates only the returned `PlayerStats`: one object plus one `double[]` of length `Stat` count × 2 (capped and uncapped).
- Everything that depends only on the build (traits, gifts, JP, merits, base attributes, skill caps) is computed once per distinct `CharacterBuild` and cached. The cache lookup must not allocate: key on the build record's value equality.
- Item stat vectors and set ids are precomputed at catalog load (§2.3).
- No LINQ, boxing, string lookups or closures inside `Compute`.
- Add a test with `GC.GetAllocatedBytesForCurrentThread()` around 1,000 calls that asserts at most `1,000 × (size of one result)` bytes.

---

## 6. Worked examples

All examples use `CharacterBuild.Capped(main, sub)` (§3) and `BuffSelection.None`, unless stated otherwise. Item stats are copied from `data/*.json` exactly as the files hold them, with the file name in brackets. Slots not listed are empty.

### Shared baseline: WAR/SAM, capped (examples a–d)

**Attributes before gear.** WAR `base` + SAM `sub_bonus` + ML 50 + merits 15:

| | STR | DEX | VIT | AGI | INT | MND | CHR |
|---|---|---|---|---|---|---|---|
| WAR base | 97 | 93 | 90 | 93 | 84 | 84 | 87 |
| SAM sub_bonus | 12 | 12 | 12 | 10 | 9 | 9 | 10 |
| ML + merits | 65 | 65 | 65 | 65 | 65 | 65 | 65 |
| **Total** | **174** | **170** | **167** | **168** | **158** | **158** | **162** |

**Traits.** WAR is level 99 with 2,100 JP; SAM is the sub job at level 59.

| Trait | Result |
|---|---|
| Attack Bonus | WAR III = **35** |
| Defense Bonus | WAR III = **35** |
| Max HP Boost | WAR IV = **180** |
| Double Attack | WAR IX (2,100 ≥ 1,900 JP) = **28** |
| Smite | WAR III = **51/256** |
| Fencer | WAR V |
| Crit. Atk. Bonus | WAR II = **8** |
| Store TP | SAM III (50 ≤ 59 < 70) = **20** |
| Dual Wield | none, so `dwActive` = false |

**Gifts (WAR).** Def 70, Atk 70, Eva 36, Acc 36, MEva 36, MAcc 36, Fencer TP +230, Crit +10, Crit Damage +10, WSD +3.

**Merits.** DA +5 (Group 1), Crit Rate +5 (Other), HP +150, MP +150 (MP is not used, because WAR and SAM have no MP).

**Skills** (WAR cap99 + 50 + 16):

| Skill | Value |
|---|---|
| Great Axe | 424 → **490** |
| Sword | 398 → **464** |
| Evasion | 373 → **439** |
| Parrying | 368 → **434** |
| Shield | 378 → **444** |

**Baseline HP** = 150 + 7×50 + 180 = **680** + `G[HP]`. **MP** = **0**.

**Evasion skill term:** EvaFromSkill(439) = floor(239 × 0.9) + 200 = floor(215.1) + 200 = **415**.

### (a) An empty slot: WAR/SAM, Chango only

**Gear.** Main = Chango R15 [weapons]: Great Axe, DMG 352, Delay 480, Accuracy 30, Magic Accuracy 30, Great Axe Skill 269, Magic Accuracy Skill 228, Store TP 10, TP Bonus 500, Magic Damage 155. The other **15 slots are empty**, including Sub. A two-handed weapon with no grip is valid.

| Output | Working | Value |
|---|---|---|
| STR/DEX/VIT/AGI/INT/MND/CHR | baseline, no gear attributes | 174/170/167/168/158/158/162 |
| MainHandSkill | 490 + 269 | **759** |
| Accuracy | AccFromSkill(759) = floor(159×0.9)+540 = floor(143.1)+540 = 683; + floor(170×0.75)=floor(127.5)=127; + G 30; + gift 36 | **876** |
| Attack | pre = 8 + 759 + 174 + 0 + 35 + 70 = 1046; two-handed → floor(1046×307/256) = floor(321122/256) = floor(1254.38) | **1254** |
| AccuracyOffHand, AttackOffHand | no off-hand weapon | **0, 0** |
| RangedAccuracy, RangedAttack, RangedSkill | no ranged item | **0, 0, 0** |
| Evasion | floor(168/2)=84 + 415 + 0 + 0 + 36 | **535** |
| Defense | floor(167×1.5)=floor(250.5)=250 + 122 + 0 + 35 + 70 | **477** |
| MagicAccuracy | 30 + 36 | **66** |
| MagicAttackBonus / MagicDefenseBonus / MagicEvasion | 0 / 0 / 36 | **0 / 0 / 36** |
| MagicDamage | 155 | **155** |
| HP / MP | 680 + 0 / 0 | **680 / 0** |
| GearHaste, HasteTotal | 0 | **0, 0** |
| DelayMain | 480 × (1 − 0) | **480** |
| DelayOffHand | not dual wielding | **0** |
| StoreTP | 10 + 20 | **30** |
| DoubleAttack / TripleAttack / QuadAttack | 28 + 5 / 0 / 0 | **33 / 0 / 0** |
| CritRate | 5 + 0 + 5 + 10 (Fencer inactive: two-handed) | **20** |
| CritDamage | 0 + 8 + 10 | **18** |
| WeaponSkillDamage | 0 + 3 | **3** |
| TPBonus | Chango 500 (Main) | **500** |
| ParryingSkill / EvasionSkill / MagicAccuracySkill | 434 / 439 / 228 (from Main) | **434 / 439 / 228** |
| DamageTaken / PhysicalDamageTaken / MagicDamageTaken | none | **0 / 0 / 0** |

### (b) Grips and shields: WAR/SAM, four Main/Sub pairs, all other slots empty

Items:

- Utu Grip [grip]: Type Grip, Accuracy 30, Attack 30, WSC [DEX, 10].
- Genmei Shield [shields]: Type Shield, Accuracy 15, Attack 15, PDT −10.
- Naegling [weapons]: Sword, DMG 166, Delay 240, DEX 15, INT 15, MND 15, Accuracy 40, Attack 30, Magic Accuracy 40, Magic Attack 16, Sword Skill 250, Parrying Skill 250, Magic Accuracy Skill 250, Magic Damage 217.

**(b1) Chango R15 + Utu Grip.** Two-handed main, so the grip counts.

| Output | Working | Value |
|---|---|---|
| Accuracy | 683 + 127 + (30+30) + 36 | **906** |
| Attack | pre = 8+759+174+30+35+70 = 1076; floor(1076×307/256) = floor(330332/256) = floor(1290.36) | **1290** |
| TPBonus / CritRate | 500 / 20 | **500 / 20** |

**(b2) Naegling + Genmei Shield.** One-handed main, so the shield counts and Fencer is active.

| Output | Working | Value |
|---|---|---|
| DEX / INT / MND | 170+15 / 158+15 / 158+15 | **185 / 173 / 173** |
| MainHandSkill | Sword 464 + 250 | **714** |
| Accuracy | AccFromSkill(714) = floor(114×0.9)+540 = floor(102.6)+540 = 642; + floor(185×0.75)=floor(138.75)=138; + (40+15) + 36 | **871** |
| Attack | 8+714+174+(30+15)+35+70; one-handed, no Smite | **1046** |
| Fencer | active: one-handed main, Sub is a shield; tier V (gear Fencer 0) | TP +500, crit +10 |
| TPBonus | Naegling 0 + 500 (Fencer) + 230 (WAR gift) | **730** |
| CritRate | 5 + 5 + 10 (gift) + 10 (Fencer) | **30** |
| PhysicalDamageTaken | max(0 + (−10), −50) | **−10** |
| ParryingSkill | 434 + Naegling 250 (Main only) | **684** |
| MagicAccuracySkill | Naegling 250 | **250** |
| MagicAttackBonus / MagicAccuracy / MagicDamage | 16 / 40+36 / 217 | **16 / 76 / 217** |
| DelayMain | 240 × 1 | **240** |

**(b3) Naegling + Utu Grip.** One-handed main, so the grip is **ignored**: its Accuracy and Attack do not count.

| Output | Working | Value |
|---|---|---|
| Accuracy | 642 + 138 + 40 + 36 | **856** |
| Attack | 8+714+174+30+35+70 | **1031** |
| TPBonus / CritRate | Fencer active (no off-hand weapon) → 730 / 30 | **730 / 30** |

**(b4) Chango R15 + Genmei Shield.** Two-handed main, so the shield is **ignored**. Every output equals (a): Accuracy **876**, Attack **1254**, PhysicalDamageTaken **0** (not −10).

### (c) Past the caps: WAR/SAM in full Sakpata with a DT stack

**Gear:**

- Main: Chango R15 (as in a).
- Sub: Khonsu [grip]: Accuracy 30, Magic Accuracy 30, Gear Haste 4, DT −6, Enmity −5.
- Head: Sakpata's Helm [head]: Accuracy 40, HP 91, CHR 21, DEX 20, Gear Haste 4, INT 19, VIT 40, MP 44, STR 33, AGI 21, MND 23, Magic Accuracy 40, Evasion 63, Magic Evasion 123, DA 5, Defense 160, Magic Defense 7, Attack 40, Fast Cast 8, DT −7, PDL 5.
- Body: Sakpata's Breastplate [body]: Accuracy 40, HP 136, CHR 26, DEX 25, Gear Haste 2, INT 24, VIT 42, MP 59, STR 42, AGI 25, MND 28, Magic Accuracy 40, Evasion 74, Magic Evasion 139, DA 8, Defense 194, Magic Defense 10, Attack 40, DT −10, PDL 8 (Cure Potency Received 10 is ignored).
- Hands: Sakpata's Gauntlets [hands]: Accuracy 40, HP 91, CHR 26, DEX 35, Gear Haste 4, INT 14, VIT 46, MP 53, STR 24, MND 33, Magic Accuracy 40, Evasion 52, Subtle Blow 8, Magic Evasion 112, DA 6, Defense 146, Magic Defense 6, Attack 40, DT −8, PDL 6.
- Legs: Sakpata's Cuisses [legs]: Accuracy 40, HP 114, CHR 17, Gear Haste 4, INT 32, VIT 34, MP 44, STR 48, AGI 23, MND 21, Magic Accuracy 40, Evasion 58, Magic Evasion 150, DA 7, Defense 174, Magic Defense 9, Attack 40, DT −9, PDL 7.
- Feet: Sakpata's Leggings [feet]: Accuracy 40, HP 68, CHR 32, DEX 20, Gear Haste 2, VIT 30, MP 35, STR 29, AGI 35, MND 19, Magic Accuracy 40, Evasion 91, Magic Evasion 150, DA 4, Defense 125, Magic Defense 7, Attack 40, DT −6, PDL 4.
- Ring1: Defending Ring [rings]: DT −10.
- Ring2: Gelatinous Ring +1 [rings]: PDT −7, MDT 1, HP 35.
- Waist: Sailfi Belt +1 [waist]: Gear Haste 9, TA 2, Attack 15.

Sakpata is not one of the 11 tiered sets, so there is no set bonus.

**Gear sums:**

| Key | Sum |
|---|---|
| STR | 33+42+24+48+29 = 176 |
| DEX | 20+25+35+20 = 100 |
| VIT | 40+42+46+34+30 = 192 |
| AGI | 21+25+23+35 = 104 |
| INT | 19+24+14+32 = 89 |
| MND | 23+28+33+21+19 = 124 |
| CHR | 21+26+26+17+32 = 122 |
| Accuracy | 30 (Chango) + 30 (Khonsu) + 5×40 = 260 |
| Attack | 5×40 + 15 = 215 |
| Gear Haste | 4+4+2+4+4+2+9 = **29** |
| DT | −6−7−10−8−9−6−10 = **−56** |
| PDT / MDT | −7 / +1 |
| DA | 5+8+6+7+4 = 30 |
| PDL | 5+8+6+7+4 = 30 |
| HP | 91+136+91+114+68+35 = 535 |
| Defense | 799 |
| Evasion | 338 |
| Magic Evasion | 674 |
| Magic Defense | 39 |
| Magic Accuracy | 30+30+200 = 260 |

**(c1) `BuffSelection.None`:**

| Output | Working | Value | Uncapped |
|---|---|---|---|
| STR/DEX/VIT/AGI/INT/MND/CHR | baseline + sums | 350/270/359/272/247/282/284 | same |
| **GearHaste** | min(29, 25) | **25** | **29** |
| **HasteTotal** | 25 + 0 + 0 | **25** | **29** |
| DelayMain | 480 × (1 − 0.25) | **360** | 360 |
| **DamageTaken** | max(−56, −50) | **−50** | **−56** |
| **PhysicalDamageTaken** | max(−56 + (−7), −50) + 0 | **−50** | **−63** |
| **MagicDamageTaken** | max(−56 + 1, −50) + 0 | **−50** | **−55** |
| **StoreTP** | 10 (Chango) + 20 (trait); no cap | **30** | **30** |
| DoubleAttack | 28 + 5 + 30 | **63** | 63 |
| TripleAttack | 2 | **2** | 2 |
| PDL | 30 | **30** | 30 |
| Accuracy | 683 + floor(270×0.75)=floor(202.5)=202 + 260 + 36 | **1181** | |
| Attack | pre = 8+759+350+215+35+70 = 1437; floor(1437×307/256) = floor(441159/256) = floor(1723.28) | **1723** | |
| Defense | floor(359×1.5)=floor(538.5)=538 + 122 + 799 + 35 + 70 | **1564** | |
| Evasion | floor(272/2)=136 + 415 + 338 + 36 | **925** | |
| HP | 680 + 535 | **1215** | |
| MagicEvasion / MagicDefenseBonus / MagicAccuracy | 674+36 / 39 / 260+36 | **710 / 39 / 296** | |
| FastCast / SubtleBlow / Enmity | 8 / 8 / −5 | **8 / 8 / −5** | |
| CritRate / TPBonus | 20 / 500 | **20 / 500** | |

**(c2) Same gear, with the spec-02 buff effects set directly.** Use the internal test seam `StatCalculator.Compute(build, gear, BuffEffects)` (§7) with `MagicHaste = 520/1024` and `JobAbilityHaste = 300/1024`. Nothing else changes.

| Output | Working | Value | Uncapped |
|---|---|---|---|
| MagicHaste | 520/1024 = 50.78125 → min(…, 43.75) | **43.75** | **50.78125** |
| JobAbilityHaste | 300/1024 = 29.296875 → min(…, 25) | **25** | **29.296875** |
| **HasteTotal** | 25 + 43.75 + 25 | **93.75** | **109.078125** (29 + 50.78125 + 29.296875) |
| **DelayMain** | 480 × (1 − 0.9375) = 30, below the floor 0.2×480 = 96 | **96** | **30** |
| DelayReduction | 1 − 96/480 | **0.80** | **0.9375** |

### (d) WAR/SAM with a great axe (full TP set)

**Gear:**

- Main: Chango R15 (as in a).
- Sub: Utu Grip [grip] (Accuracy 30, Attack 30).
- Ammo: Knobkierrie [ammo]: Attack 23, Weapon Skill Damage 6.
- Head: Sakpata's Helm; Body: Sakpata's Breastplate (stats as in c).
- Ear1: Moonshade Earring [earrings]: Accuracy 4, TP Bonus 250.
- Ear2: Thrud Earring [earrings]: STR 10, VIT 10, Weapon Skill Damage 3 (no `SlotStats`).
- Ring1: Niqmaddu Ring [rings]: STR 10, DEX 10, VIT 10, QA 3, Subtle Blow II 5.
- Ring2: Regal Ring [rings]: STR 10, DEX 10, VIT 10, AGI 10, Attack 20, Ranged Attack 20.
- Waist: Sailfi Belt +1 [waist]: Gear Haste 9, TA 2, Attack 15.
- Neck, Back, Hands, Legs, Feet and Ranged are empty.

**Gear sums:**

| Key | Sum |
|---|---|
| STR | 33+42+10+10+10 = 105 |
| DEX | 20+25+10+10 = 65 |
| VIT | 40+42+10+10+10 = 112 |
| AGI | 21+25+10 = 56 |
| INT | 43 |
| MND | 51 |
| CHR | 47 |
| Accuracy | 30+30+40+40+4 = 144 |
| Attack | 30+23+40+40+20+15 = 168 |
| Gear Haste | 4+2+9 = 15 |
| DA | 13 |
| TA | 2 |
| QA | 3 |
| WSD | 6+3 = 9 |
| TP Bonus | Chango 500 + Moonshade 250 |
| PDL | 13 |
| DT | −17 |
| HP | 227 |
| Defense | 354 |
| Evasion | 137 |
| Magic Evasion | 262 |
| Magic Defense | 17 |
| Magic Accuracy | 30+40+40 = 110 |
| Fast Cast | 8 |
| Subtle Blow II | 5 |

| Output | Working | Value |
|---|---|---|
| STR/DEX/VIT/AGI/INT/MND/CHR | 174+105 / 170+65 / 167+112 / 168+56 / 158+43 / 158+51 / 162+47 | **279/235/279/224/201/209/209** |
| Accuracy | 683 + floor(235×0.75)=floor(176.25)=176 + 144 + 36 | **1039** |
| Attack | pre = 8+759+279+168+35+70 = 1319; floor(1319×307/256) = floor(404933/256) = floor(1581.77) | **1581** |
| RangedAttack | no ranged item, so 0 (Regal Ring's Ranged Attack 20 is summed but unused) | **0** |
| Evasion | floor(224/2)=112 + 415 + 137 + 36 | **700** |
| Defense | floor(279×1.5)=floor(418.5)=418 + 122 + 354 + 35 + 70 | **999** |
| HP | 680 + 227 | **907** |
| GearHaste / DelayMain | 15 / 480 × 0.85 | **15 / 408** |
| StoreTP | 10 + 20 | **30** |
| DoubleAttack / TripleAttack / QuadAttack | 28+5+13 / 2 / 3 | **46 / 2 / 3** |
| CritRate / CritDamage | 5+5+10 / 8+10 | **20 / 18** |
| WeaponSkillDamage | 9 + 3 (gift) | **12** |
| TPBonus | 500 + 250 (Fencer inactive) | **750** |
| PDL | 13 | **13** |
| DamageTaken / PhysicalDamageTaken / MagicDamageTaken | −17 each | **−17 / −17 / −17** |
| MagicAccuracy / MagicEvasion / MagicDefenseBonus | 110+36 / 262+36 / 17 | **146 / 298 / 17** |
| SubtleBlowII / SubtleBlowTotal | 5 / 0+5 | **5 / 5** |
| FastCast | 8 | **8** |
| MP | WAR/SAM | **0** |

### (e) NIN/WAR dual wielding

**Build:** `Capped(Nin, War)`.

**Attributes before gear.** NIN `base` + WAR `sub_bonus` + 65:

| | STR | DEX | VIT | AGI | INT | MND | CHR |
|---|---|---|---|---|---|---|---|
| NIN base | 93 | 95 | 93 | 95 | 90 | 81 | 84 |
| WAR sub_bonus | 15 | 12 | 10 | 12 | 7 | 7 | 9 |
| ML + merits | 65 | 65 | 65 | 65 | 65 | 65 | 65 |
| **Total** | **173** | **172** | **168** | **172** | **162** | **153** | **158** |

**Traits.** NIN is level 99; WAR is the sub job at level 59.

| Trait | Result |
|---|---|
| Dual Wield | NIN V = **35**, so `dwActive` = true |
| Subtle Blow | NIN VI (level 91) = **27** |
| Max HP Boost | max(NIN V 240, WAR II 60) = **240** |
| Mag. Burst Bonus | NIN II = **7** |
| Attack Bonus | WAR I (30 ≤ 59 < 65) = **10** |
| Defense Bonus | WAR II (45) = **22** |
| Double Attack | WAR II (50) = **12**; JP tiers never apply to the sub job |
| Smite | WAR I, but inactive (one-handed) |
| Fencer | WAR II, but inactive (dual wielding) |

**Gifts (NIN).** Def 56, Atk 70, Eva 64, Acc 56, MAB 28, MEva 50, MAcc 50, Ninjutsu +36, WSD +5.

**Merits.** Subtle Blow +5 (Group 1), Crit Rate +5, HP +150. There is no MP, because NIN and WAR have no MP.

**Skills** (NIN cap99 + 50 + 16):

| Skill | Value |
|---|---|
| Katana | 424 → 490 |
| Evasion | 417 → 483 |
| Parrying | 417 → 483 |
| Throwing | 424 → 490 |
| Ninjutsu | 417 + 50 + 16 + 36 → 519 |

**Gear:**

- Main: Heishi Shorinken R15 [weapons]: Katana, DMG 166, Delay 227, Store TP 10, Accuracy 30, Magic Accuracy 30, TP Bonus 500, Katana Skill 269, Magic Accuracy Skill 242, Magic Damage 186.
- Sub: Kunimitsu R30 [weapons]: Katana, DMG 163, Delay 227, DEX 15, AGI 15, Accuracy 55, Attack 75, Ranged Accuracy 40, Magic Accuracy 55, Magic Attack 20, Magic Damage 217, Magic Burst Damage 10, Store TP 5, Magic Accuracy Skill 248, Katana Skill 248, Weapon Skill Damage 5, Daken 5, Evasion 20, HP 75, Gear Haste 2.
- Head: Ryuo Somen +1 (Path A) [head]: Evasion 36, Magic Evasion 48, Magic Defense 2, STR 33, DEX 29, VIT 14, AGI 20, INT 11, MND 11, CHR 11, Accuracy 55, Ranged Accuracy 35, Gear Haste 7, Store TP 7, Dual Wield 9, Enmity −6, Defense 116, HP 41.
- Body: Hachiya Chainmail +3 [body]: Subtle Blow 9, Evasion 82, Magic Evasion 73, Magic Defense 5, STR 39, DEX 35, VIT 36, AGI 35, INT 34, MND 34, CHR 34, Accuracy 50, Gear Haste 4, Dual Wield 10, Crit Rate 8.
- Hands: Malignance Gloves [hands]: Evasion 80, Magic Evasion 112, Magic Defense 4, DT −5, STR 25, DEX 56, VIT 32, AGI 24, INT 11, MND 42, CHR 21, Accuracy 50, Ranged Accuracy 50, Magic Accuracy 50, Gear Haste 4, Store TP 12, PDL 4.
- Legs: Hachiya Hakama +3 [legs]: Subtle Blow 9, Evasion 78, Magic Evasion 84, Magic Defense 4, STR 42, VIT 24, AGI 31, INT 42, MND 27, CHR 20, Accuracy 56, Ranged Accuracy 35, Gear Haste 6, Store TP 6, Dual Wield 5.
- Feet: Malignance Boots [feet]: Evasion 119, Magic Evasion 150, Magic Defense 5, DT −4, STR 6, DEX 40, VIT 12, AGI 49, INT 0, MND 15, CHR 40, Accuracy 50, Ranged Accuracy 50, Magic Accuracy 50, Gear Haste 3, Store TP 9, PDL 2.
- Ear1: Eabani Earring [earrings]: Evasion 15, Magic Evasion 8, Dual Wield 4.
- Ear2: Hattori Earring +1 [earrings]: Accuracy 13, Magic Accuracy 13, Store TP 4, **SlotStats.ear2:** PDL 8, Katana Skill 11, Throwing Skill 11. These apply because the earring is in Ear2.
- Waist: Reiki Yotai [waist]: Accuracy 10, Ranged Accuracy 10, Store TP 4, Dual Wield 7, Enmity −2.
- Ammo, Ranged, Neck, Ring1, Ring2 and Back are empty.

**Gear sums:**

| Key | Sum |
|---|---|
| STR | 33+39+25+42+6 = 145 |
| DEX | 15+29+35+56+40 = 175 |
| VIT | 14+36+32+24+12 = 118 |
| AGI | 15+20+35+24+31+49 = 174 |
| INT | 11+34+11+42+0 = 98 |
| MND | 11+34+42+27+15 = 129 |
| CHR | 11+34+21+20+40 = 126 |
| Accuracy | 30+55+55+50+50+56+50+13+10 = 369 |
| Attack | 75 |
| Gear Haste | 2+7+4+4+6+3 = **26** |
| Dual Wield | 9+10+5+4+7 = 35 |
| Store TP | 10+5+7+12+6+9+4+4 = 57 |
| Subtle Blow | 18 |
| Crit Rate | 8 (body, both hands) |
| WSD | 5 |
| PDL | 4+2+8 = 14 |
| DT | −9 |
| Evasion | 20+36+82+80+78+119+15 = 430 |
| Magic Evasion | 48+73+112+84+150+8 = 475 |
| Magic Defense | 20 |
| Magic Accuracy | 30+55+50+50+13 = 198 |
| Magic Attack | 20 |
| Magic Damage | 186+217 = 403 |
| Magic Burst Damage | 10 |
| Defense | 116 |
| HP | 75+41 = 116 |
| Enmity | −8 |
| Daken | 5 |

| Output | Working | Value | Uncapped |
|---|---|---|---|
| STR/DEX/VIT/AGI/INT/MND/CHR | 173+145 / 172+175 / 168+118 / 172+174 / 162+98 / 153+129 / 158+126 | **318/347/286/346/260/282/284** | |
| KatanaSkill (type) | 490 + 11 (Hattori Ear2) | **501** | |
| MainHandSkill / OffHandSkill | 501 + 269 / 501 + 248 | **770 / 749** | |
| Accuracy | AccFromSkill(770) = floor(170×0.9)+540 = 153+540 = 693; + floor(347×0.75)=floor(260.25)=260; + 369 + 56 | **1378** | |
| AccuracyOffHand | AccFromSkill(749) = floor(149×0.9)+540 = floor(134.1)+540 = 674; + 260 + 369 + 56 | **1359** | |
| Attack | 8 + 770 + 318 + 75 + 10 + 70 (one-handed, no Smite) | **1251** | |
| AttackOffHand | 8 + 749 + floor(318/2)=159 + 75 + 10 + 70 | **1071** | |
| GearHaste | min(26, 25) | **25** | 26 |
| DualWield | 35 (trait) + 35 (gear) | **70** | 70 |
| DelayMain = DelayOffHand | (227+227)/2 × (1−0.70) × (1−0.25) = 227 × 0.3 × 0.75 = 51.075; floor 0.2×227 = 45.4 | **51.075** | 51.075 |
| DelayReduction | 1 − 51.075/227 | **0.775** | 0.775 |
| StoreTP | 57 | **57** | |
| DoubleAttack | 12 (WAR sub trait; no merit, because WAR merits need WAR main) | **12** | |
| SubtleBlow | 18 + 27 + 5 = 50 | **50** | 50 |
| CritRate / CritRateOffHand | 5 + 8 + 5 (no weapon crit on either) | **18 / 18** | |
| WeaponSkillDamage | Kunimitsu 5 (both hands per [Dual Wield]) + gift 5 | **10** | |
| TPBonus | Heishi 500 (Main); Kunimitsu has none; Fencer inactive | **500** | |
| PDL | 14 | **14** | |
| DamageTaken / PDT / MDT | −9 | **−9 / −9 / −9** | |
| Evasion | floor(346/2)=173 + EvaFromSkill(483)=floor(283×0.9)+200=254+200=454 + 430 + 64 | **1121** | |
| Defense | floor(286×1.5)=429 + 122 + 116 + 22 + 56 | **745** | |
| HP / MP | 150 + 350 + 240 + 116 / 0 | **856 / 0** | |
| MagicAccuracy / MagicAttackBonus / MagicEvasion / MagicDefenseBonus | 198+50 / 20+28 / 475+50 / 20 | **248 / 48 / 525 / 20** | |
| MagicDamage | 403 | **403** | |
| MagicBurstDamage | min(10,40) + 0 + 7 (trait) | **17** | |
| MagicAccuracySkill | Heishi 242 (Main only; Kunimitsu's 248 is ignored) | **242** | |
| ThrowingSkill / NinjutsuSkill / ParryingSkill | 490+11 / 519 / 483 | **501 / 519 / 483** | |
| Enmity / Daken | −8 / 5 | **−8 / 5** | |
| RangedAccuracy | no ranged item | **0** | |

### (f) BLM/RDM caster

**Build:** `Capped(Blm, Rdm)`.

**Attributes before gear.** BLM `base` + RDM `sub_bonus` + 65:

| | STR | DEX | VIT | AGI | INT | MND | CHR |
|---|---|---|---|---|---|---|---|
| BLM base | 84 | 93 | 84 | 93 | 97 | 87 | 90 |
| RDM sub_bonus | 10 | 10 | 9 | 9 | 12 | 12 | 10 |
| ML + merits | 65 | 65 | 65 | 65 | 65 | 65 | 65 |
| **Total** | **159** | **168** | **158** | **167** | **174** | **164** | **165** |

**Traits.** BLM is level 99; RDM is the sub job at level 59.

| Trait | Result |
|---|---|
| Magic Attack Bonus | max(BLM VI 40, RDM II 24) = **40** |
| Mag. Burst Bonus | BLM V = **13** |
| Magic Defense Bonus | RDM II (45) = **12** |
| Fast Cast | RDM III (55) = **20** |
| Dual Wield | none |

**Gifts (BLM).** MDB 14, MAB 50, MEva 42, MAcc 42, Elemental +36, Dark +36, MBD +23, Magic Damage +23.

**JP (BLM).** MAcc +20, MBD +20, Magic Damage +20.

**Merits.** HP +150, MP +150. The BLM group merits are element-specific, so they have no stat effect.

**Skills** (BLM cap99 + 50 + 16, plus gift):

| Skill | Value |
|---|---|
| Club | 378 → 444 |
| Evasion | 300 → 366 |
| Elemental | 424 + 66 + 36 → 526 |
| Dark | 417 + 66 + 36 → 519 |

**Gear:**

- Main: Bunzi's Rod R30 [weapons]: Club, DMG 155, Delay 216, INT 15, MND 15, Magic Accuracy 55, Magic Attack 65, Magic Damage 248, Club Skill 242, Magic Accuracy Skill 255, Magic Burst Damage 10, Accuracy 55, MP 40, Enmity −5.
- Sub: Ammurapi Shield [shields]: INT 13, MND 13, Magic Accuracy 38, Magic Attack 38 (Enhancing Magic Duration 10 is ignored).
- Ammo: Pemphredo Tathlum [ammo]: INT 4, Magic Accuracy 8, Magic Attack 4, Conserve MP 4.
- Head: Agwu's Cap R30 [head]: Accuracy 55, HP 38, CHR 25, DEX 24, Gear Haste 6, INT 33, VIT 11, MP 59, STR 26, AGI 5, MND 26, Magic Accuracy 55, Evasion 72, Magic Evasion 107, Defense 126, Magic Defense 6, Fast Cast 5, SIRD 10, Magic Attack 60, Magic Damage 35, Magic Burst Damage 7, Enmity −5.
- Body: Agwu's Robe R30 [body]: Accuracy 55, HP 61, CHR 35, DEX 30, Gear Haste 3, INT 47, VIT 19, MP 88, STR 33, AGI 20, MND 37, Magic Accuracy 55, Evasion 83, Magic Evasion 123, Defense 154, Magic Defense 9, Fast Cast 8, Refresh 3, Magic Attack 60, Magic Damage 30, Magic Burst Damage 10, Enmity −8.
- Neck: Sibyl Scarf [neck]: INT 10, Magic Attack 10.
- Ear1: Malignance Earring [earrings]: INT 8, MND 8, Magic Accuracy 10, Magic Attack 8, Fast Cast 4.
- Ear2: Regal Earring [earrings]: INT 10, MND 10, CHR 10, Magic Attack 7 (no `SlotStats`).
- Ring1: Freke Ring [rings]: INT 10, Magic Attack 8, SIRD 10.
- Waist: Sacro Cord [waist]: INT 8, MND 8, Magic Accuracy 8, Magic Attack 8, Enmity −3.
- Ranged, Hands, Ring2, Back, Legs and Feet are empty. Agwu is not a tiered set.

**Gear sums:**

| Key | Sum |
|---|---|
| INT | 15+13+4+33+47+10+8+10+10+8 = 158 |
| MND | 15+13+26+37+8+10+8 = 117 |
| STR | 59 |
| DEX | 54 |
| VIT | 30 |
| AGI | 25 |
| CHR | 25+35+10 = 70 |
| Magic Attack | 65+38+4+60+60+10+8+7+8+8 = 268 |
| Magic Accuracy | 55+38+8+55+55+10+8 = 229 |
| Magic Damage | 248+35+30 = 313 |
| Magic Burst Damage | 10+7+10 = 27 |
| Fast Cast | 5+8+4 = 17 |
| Gear Haste | 9 |
| Accuracy | 55+55+55 = 165 |
| Evasion | 155 |
| Magic Evasion | 230 |
| Magic Defense | 15 |
| Defense | 280 |
| HP | 99 |
| MP | 40+59+88 = 187 |
| Enmity | −5−5−8−3 = −21 |
| Refresh | 3 |
| Conserve MP | 4 |

| Output | Working | Value |
|---|---|---|
| STR/DEX/VIT/AGI/INT/MND/CHR | 159+59 / 168+54 / 158+30 / 167+25 / 174+158 / 164+117 / 165+70 | **218/222/188/192/332/281/235** |
| MagicAttackBonus | 268 + 40 + 50 | **358** |
| MagicAccuracy | 229 + 42 + 20 | **291** |
| MagicDamage | 313 + 23 + 20 | **356** |
| MagicBurstDamage | min(27,40) + 0 + 13 + 23 + 20 | **83** (uncapped 83) |
| FastCast | 17 + 20 | **37** |
| MagicDefenseBonus | 15 + 12 + 14 | **41** |
| MagicEvasion | 230 + 42 | **272** |
| ElementalMagicSkill / DarkMagicSkill | 526 / 519 | **526 / 519** |
| MagicAccuracySkill | Bunzi 255 (Main) | **255** |
| HP / MP | 99+150+350 / 187+150+100 | **599 / 437** |
| MainHandSkill | Club 444 + 242 | **686** |
| Accuracy | AccFromSkill(686) = floor(86×0.9)+540 = floor(77.4)+540 = 617; + floor(222×0.75)=floor(166.5)=166; + 165; no gift | **948** |
| Attack | 8 + 686 + 218 (one-handed, no traits or gifts) | **912** |
| Evasion | floor(192/2)=96 + EvaFromSkill(366)=floor(166×0.9)+200=149+200=349 + 155 | **600** |
| Defense | floor(188×1.5)=282 + 122 + 280 | **684** |
| GearHaste / DelayMain | 9 / 216 × 0.91 | **9 / 196.56** |
| Enmity | −21 | **−21** |
| CritRate / TPBonus | 5 + 5 (merit) / 0 (Fencer: BLM has none) | **10 / 0** |

### (g) Set bonus counting: NIN/WAR with Adhemar +1

**Build:** as in (e).

**Gear:**

- Main: Heishi Shorinken R15.
- Head: Adhemar Bonnet +1 (Path B) [head]: Subtle Blow 8, Evasion 49, Magic Evasion 59, Magic Defense 3, STR 31, DEX 33, VIT 15, AGI 19, INT 14, MND 14, CHR 14, Attack 56, Ranged Attack 36, Gear Haste 8, TA 4, Crit Damage 6, Defense 102, HP 41.
- Body: Adhemar Jacket +1 (Path A) [body]: Evasion 55, Magic Evasion 69, Magic Defense 6, STR 26, DEX 45, VIT 23, AGI 41, INT 20, MND 20, CHR 20, Accuracy 55, Attack 35, Ranged Accuracy 35, Ranged Attack 35, Gear Haste 4, TA 4, Dual Wield 6, Enmity −8, Defense 133, HP 63.
- Every other slot is empty.

Set `S24-mnk-thf-rng-nin-blu-cor-dnc-run` has Items `Adhemar Bonnet +1` … `Adhemar Gamashes +1`, Jobs including `nin`, and Tiers 2 → Crit Rate 4 … 5 → Crit Rate 10.

| Case | Working | CritRate | TripleAttack | DualWield | CritDamage |
|---|---|---|---|---|---|
| (g1) both pieces | base names "Adhemar Bonnet +1" and "Adhemar Jacket +1" (the " (Path B)"/" (Path A)" suffixes are stripped) → count 2 → tier "2". Fencer is **active**: the one-handed main has no off-hand weapon, and WAR sub 59 gives Fencer II (+5 crit, +300 TP; the +230 gift is WAR-main only). | 5 + 5 + **4** + 5 = **19** | 4+4 = **8** | 35 + 6 = **41** | 6 + 0 = **6** |
| (g2) Bonnet only | count 1 → no tier ≤ 1. Fencer II as in g1. | 5 + 5 + 5 = **15** | **4** | **35** | **6** |
| (g3) both pieces, `Capped(War, Nin)` | `war` is not in the set's Jobs → no bonus. `GearSet` does not check Heishi's job list (§2.2). NIN is the sub job at 59, so DW is NIN III (45 ≤ 59 < 65) = 25. Fencer V is active (+10 crit). | 5 + 5 + 10 (WAR gift) + 10 (Fencer) = **30** | **8** | 25 + 6 = **31** | 6 + 8 + 10 = **24** |

TPBonus in (g): g1 and g2 = 500 (Heishi) + 300 (Fencer II) = **800**; g3 = 500 + 500 (Fencer V) + 230 (WAR gift) = **1230**.

---

## 7. API surface

The names in this block are required exactly as written. Everything else (internal types, helpers and caching) is the implementer's choice.

```csharp
public enum Job { War, Mnk, Whm, Blm, Rdm, Thf, Pld, Drk, Bst, Brd, Rng, Smn, Sam, Nin, Drg, Blu, Cor, Pup, Dnc, Sch, Geo, Run }

public sealed record CharacterBuild(Job MainJob, Job SubJob, int MasterLevel, MeritSet Merits, JobPointSet JobPoints)
{
    public static CharacterBuild Capped(Job main, Job sub);   // §3
}

public enum GearSlot { Main, Sub, Ranged, Ammo, Head, Neck, Ear1, Ear2, Body, Hands, Ring1, Ring2, Back, Waist, Legs, Feet }

public sealed class ItemCatalog
{
    public static ItemCatalog Load(string dataDirectory);
    public Item? Find(string name);
}

public sealed class GearSet            // slot → Item?
public enum Stat                       // one member per §4 output (list below)
public sealed class PlayerStats
{
    public double this[Stat stat] { get; }
    public double Uncapped(Stat stat);
}

public static class StatCalculator
{
    public static PlayerStats Compute(CharacterBuild build, GearSet gear, BuffSelection buffs);
}
// BuffSelection (defined by spec 02) must have BuffSelection.None from the start.
```

Recommended (not required) members:

- `ItemCatalog.Find(string name, GearSlot slot)`.
- `GearSet` indexer `this[GearSlot] { get; set; }` with the §2.2 validation, and `GearSet.With(GearSlot, Item?)` for the optimizer.
- `MeritSet.Capped(Job main)` and `JobPointSet.Capped(Job main)`.
- An `internal` test seam `StatCalculator.Compute(CharacterBuild, GearSet, BuffEffects)`, used by example (c2).

`Stat` members (each is a §4 output):

- **Attributes:** `STR, DEX, VIT, AGI, INT, MND, CHR`
- **HP/MP:** `HP, MP, HPPercent, MPPercent`
- **Accuracy and attack:** `Accuracy, AccuracyOffHand, RangedAccuracy, Attack, AttackOffHand, RangedAttack`
- **Defense and magic:** `Evasion, Defense, MagicAttackBonus, MagicAccuracy, MagicEvasion, MagicDefenseBonus, MagicDamage`
- **Haste and delay:** `GearHaste, MagicHaste, JobAbilityHaste, HasteTotal, DualWield, DelayMain, DelayOffHand, DelayRanged, DelayReduction`
- **TP and multi-attack:** `StoreTP, DoubleAttack, TripleAttack, QuadAttack, TPBonus`
- **Crits, WSD, PDL:** `CritRate, CritRateOffHand, CritDamage, WeaponSkillDamage, PDL, DamageLimitTrait`
- **Damage taken:** `DamageTaken, PhysicalDamageTaken, MagicDamageTaken, BreathDamageTaken`
- **Other combat and magic:** `SubtleBlow, SubtleBlowII, SubtleBlowTotal, Enmity, FastCast, SkillchainBonus, MagicBurstDamage`
- **Hand skills:** `MainHandSkill, OffHandSkill, RangedSkill`
- **Combat skills:** `HandToHandSkill, DaggerSkill, SwordSkill, GreatSwordSkill, AxeSkill, GreatAxeSkill, ScytheSkill, PolearmSkill, KatanaSkill, GreatKatanaSkill, ClubSkill, StaffSkill, ArcherySkill, MarksmanshipSkill, ThrowingSkill, ShieldSkill, ParryingSkill, EvasionSkill, GuardSkill`
- **Magic skills:** `DivineMagicSkill, HealingMagicSkill, EnhancingMagicSkill, EnfeeblingMagicSkill, ElementalMagicSkill, DarkMagicSkill, SummoningMagicSkill, NinjutsuSkill, SingingSkill, StringInstrumentSkill, WindInstrumentSkill, BlueMagicSkill, GeomancySkill, HandbellSkill, MagicAccuracySkill`
- **Pass-through:** `WeaponSkillAccuracy, Zanshin, Daken, KickAttacks, Counter, ConserveMP, ConserveTP, DoubleShot, TripleShot, TrueShot, Snapshot, RapidShot, Barrage, Recycle, Regain, Refresh, Regen, FollowUpAttack, DoubleDamage, DoubleAttackDamage, TripleAttackDamage, OA2, OA3, OA4, OA5, OA6, OA7, OA8, Fencer, CurePotency, CurePotencyII, SpellInterruptionRate`

Tests (xUnit, `*Tests.cs`):

- Each §6 example is one test that asserts every value in its table (doubles with tolerance 1e-9).
- Add:
  - the override non-reapplication test (§2.3)
  - the allocation test (§5.7)
  - a `BuffSelection.None` equals-buff-free test (shared with spec 02)
  - invalid input tests: ML 51, sub = main, a body item in Head, a `MainHandOnly` item in Sub
  - a test that `Uncapped == this[]` for every uncapped stat

---

## 8. Assumptions

Each item is where BG Wiki is silent, ambiguous or self-contradictory, or where the data disagrees with the wiki. Each shows the choice made.

| # | Topic | Choice | Why |
|---|---|---|---|
| A1 | Level-99 base attributes | Use `job_base_stats.json` `base` as is | BG Wiki has no level-99 attribute table ([Category:Base Stats] and the race pages give level-1 values only) |
| A2 | Race | Race is ignored; the data's `base` is taken to include whatever race it was built for | No race input exists, and the wiki cannot check it |
| A3 | Sub-job attribute bonus at sub level 59 | Use `sub_bonus` unchanged for every ML | [Support Job] says only "half of the job's stat contribution". It is unknown whether the data's value is for sub level 49 or 59. |
| A4 | Master-level bonuses | Applied as [Master Levels] lists them (+1 attributes, +1 skill caps, +7 HP, +2 MP) to the main job only | |
| A5 | ML and magic skill caps | ML adds +1 per level to native magic skills as well as combat skills | Job pages' "ML50" columns show combat +50 but magic at 99 cap + 36 (the gift), which contradicts [Master Levels] |
| A6 | Hand-to-hand STR ratio | STR counts 1:1 for main-hand hand-to-hand attack | [Attack] says 1:1 for every main hand; the history table on [Strength] says 0.75 for hand-to-hand |
| A7 | HP/MP base | Output is the bonus above the race/job base; `HP%`/`MP%` are reported, not applied | BG Wiki has no level-99 base HP/MP per race/job table ([Hit Points], [Mana Points]) |
| A8 | Which jobs have MP | WHM, BLM, RDM, PLD, DRK, BRD, SMN, BLU, SCH, GEO, RUN. MP is 0 if neither job is on the list, and gear MP is then ignored. | Not stated as a list on one page |
| A9 | Units of Attack/Accuracy/Defense/Evasion Bonus traits | Flat points | The trait pages give bare numbers with no "%" |
| A10 | Gift Attack/Accuracy/Defense/Evasion on ranged | Also apply to ranged attack/accuracy | The gift text says "physical"; not stated for ranged |
| A11 | Magic Evasion base | Not included (gear + traits + gifts only) | [Magic Evasion] gives the base as "G rank" skill, and BG Wiki has no G-rank value |
| A12 | Conditional stats | `AbilityStats`, `WeatherStats`, `Unquantified` and latent/ability keys are ignored | Spec 01 is the steady-state, buff-free sheet |
| A13 | Delay rounding | Delay is a double, never rounded | [Delay] and [Attack Speed] show fractional examples and no rounding rule |
| A14 | Gear "Fencer +N" | Raises the tier only when the job has the trait, capped at tier VIII | [Fencer] lists tiers VI–VIII with no job; it does not say whether gear alone grants the trait |
| A15 | TP Bonus on the Sub weapon | Ignored, except the weapons in `tp_bonus_any_hand.json` (errata E18) | [Dual Wield] exempts Magian/Odyssey weapons; [TP Bonus] also names Unity |
| A16 | RDM Group 2 "Magic Accuracy"/"Accuracy" | +1 per merit level, so +5 at 5 levels | The [Red Mage] text says "by 5" without saying whether that is per level or total |
| A17 | BLU traits from set spells | Not modelled; BLU only gets traits with `requiresSetSpells` false | Spec 01 has no Blue Magic set input |
| A18 | BRD gift wording | The 780-JP "defense" entry is taken as Magic Defense Bonus (MDB 15), and the 910-JP "magic evasion" entry as Magic Accuracy | The job page entries break the pattern of the other jobs |
| A19 | RUN gift "Parry +8" | Not modelled (pass-through only if `job_gifts.json` names a stat) | The text does not say whether it is skill or rate |
| A20 | Ammo that does not match the ranged weapon | Ammo stats still count | Not covered on BG Wiki |
| A21 | Smite vs percent attack buffs | Smite is applied inside spec 01 (before spec 02's buffs), with one floor | The order is not documented |
| A22 | Total haste | `HasteTotal` is the sum of the three capped parts (at most 93.75%); the 80% limit is applied to delay, not to haste | [Attack Speed] states the 80% cap on delay reduction |
| A23 | Grip duplicates | `grip.json` wins over `shields.json` (e.g. Utu Grip: Acc 30, Atk 30 from grip.json) | Both files are incomplete against BG Wiki: [Utu Grip] has HP+70, Acc+30, Atk+30, WS DEX+10%; [Khonsu] has Acc+30, MAcc+30, Haste+4%, Enmity−5, DT−6%. Fixing the item data is out of scope; listed as a data gap. |
| A24 | Other data-vs-wiki item gaps | Use the data as is | Alber Strap (wiki: MAB+7, Enmity+5, DA+2%, PDT−2%), Niobid Strap (MP+20, Acc+5, MAcc+5, MAB+5), Enki Strap (INT/MND+10, MAcc+10, MEva+10) and the Stikini Ring +1 duplicate (wiki: Refresh+1 present) differ between files |
| A25 | Skill caps | `data/rebuilt/skill_caps.json` replaces `job_skills.json` | The data omits Parrying/Shield/Guard and several magic skills, and has BST Scythe 368 vs 388 on the wiki |
| A26 | `job_gifts.json` and `job_mastery_bonuses.json` | Not used; replaced by §3.3/§3.4 and rebuilt `job_gifts.json` | They contradict the job pages (§2.6) |
| A27 | Crit rate base | `CritRate` includes the 5% base, excludes dDEX | [Critical Hit Rate]: dDEX depends on the target |
| A28 | Magic burst gifts/JP | Added to `MagicBurstDamage` outside the 40% gear cap | [Magic Burst] lists trait, JP and gifts as separate from the cap; whether they are additive with MBD II is not stated |
| A29 | Enmity cap | Only the gear part is clamped to −50…+200 | [Enmity] gives the gear cap; merits are added after |
| A30 | Combat skill gift totals (e.g. MNK Guard +36) | Added to the skill like magic skill gifts | The gift text says "skill" |

## 9. Errata (2026-12-02)

These corrections come from the task review's BG Wiki checks and **override** anything above that disagrees with them.

| # | Section | Correction | BG Wiki |
|---|---|---|---|
| E1 | §4.11, §6 (e) | **Daken** = gear + NIN trait value: gear raises the trait directly. Example (e)'s Daken is **59** (gear 5 + trait 54), not 5. | [Daken] rev 764521 |
| E2 | §3.3, §4.11 | **Zanshin** for capped SAM = trait 50 + gifts 10 (2/2/3/3) + merits 5 = **65**. Gifts that are the trait's own job point tiers are counted once (this is also why MNK Counter is 22). | [Zanshin] rev 775984, [Samurai] rev 696531, [Counter] rev 775883 |
| E3 | §4.3, §2.4 | **Crit Rate on ammo** counts for both hands (§2.4 wins; §4.3's ammo exclusion is wrong). | [Critical Hit Rate] rev 761045, [Dual Wield] rev 753673 |
| E4 | §4.11, §5.2 | The **Skillchain Bonus, Recycle, Refresh and Regen** traits are added to their stats (Skillchain Bonus: gear and trait are one term, cap 50). | [Skillchain Bonus] rev 710304, trait pages |
| E5 | §4.3, §5.1 | **Sub job skill caps**: when a job's `byLevel` is missing, use the rank's row of the single table on [Category:Combat Skills] (rev 782857) for combat skills, or the same rank's table for magic skills. Rank F at level 59 is **154**. Never fall back to a level-49 value for a level-59 sub job. | [Category:Combat Skills] rev 782857 |
| E6 | §3.3 | **PLD's "+50 amount healed"** gift is flat HP healed, not percent Cure Potency: do not add it to `CurePotency`. **RNG Double Shot** and **COR Triple Shot** job point effects are conditional on the job ability: not passive, not added. The BRD +36 skill gifts are correct. | [Paladin], [Ranger], [Corsair] job pages |
| E7 | §4.6 | **Haste from buffs** (spec 02) arrives **raw** per category; `StatCalculator` applies the category caps (magic 448/1024, job ability 256/1024, gear 256/1024) when combining, and `Uncapped` returns the raw sums. | [Attack Speed] rev 782546 |
| E8 | §5.3 | **Sub slot validity**: the Sub slot holds an off-hand weapon only if it is a one-handed weapon (Dagger, Sword, Axe, Club, Katana) **and** Main holds a one-handed weapon **and** the job has Dual Wield (§5.4). A two-handed weapon, a hand-to-hand weapon, or any item whose type is not one of those five in Sub contributes nothing as a weapon. Hand-to-hand weapons occupy Main only. | [Dual Wield] rev 753673 |
| E9 | §2.2, §2.6 | **Ranged weapon skill type**: 137 entries in `data/ranged.json` have no `Skill Type`. Build `data/rebuilt/ranged_skill_types.json` (`{ "<item name>": "Archery" \| "Marksmanship" \| "Throwing", ... }`, each with its BG Wiki URL) from BG Wiki's item pages or the Archery / Marksmanship / Throwing weapon categories, and use it when `Skill Type` is missing. An item still without a type after that contributes no ranged skill. | Category pages for each skill |
| E10 | §6 (b) | The (b4) test (great axe with a shield) checks every output listed in the example, not a subset. | — |
| E11 | §2.2, §4.3 | **Shuriken skill type** (added for spec 06 [M20]): an item in `data/ammo.json` with no `Skill Type` whose name is a member of BG Wiki's Category:Shurikens has `Skill Type: Throwing`. Today that is Togakushi Shuriken, Seki Shuriken, Sasuke Shuriken, Sasuke Shuriken +1 and Date Shuriken (all five checked as members on 2026-12-02; the category has 17 members). Implement it as a fixed list of these five names. Test: Seki Shuriken in Ammo with no ranged weapon gives the same `RangedSkill` source as Happo Shuriken +1. | https://www.bg-wiki.com/ffxi/Category:Shurikens |
| E12 | §4.4, §8 A6 | **Hand-to-hand STR ratio** (owner review 2026-12-02; replaces A6). For a hand-to-hand Main, including unarmed, `pre = 8 + MainHandSkill + floor(STR × 0.75) + G[Attack] + T(AttackFlat) + Gift(Atk)`, then Smite as before. Other main-hand weapons keep STR at 1.0, the off hand keeps `floor(STR / 2)`, and ranged keeps STR at 1.0. Source: the "History of STR to Attack and Ranged Attack Ratio" table on [Strength], December 11th 2018 column: Two-handed 1.0, One-handed (Main) 1.0, One-handed (Offhand) 0.5, H2H 0.75, Ranged 1.0. Tests: a MNK with a hand-to-hand weapon and an unarmed MNK, both with the attack built from `floor(STR × 0.75)`. Any spec 04/06/07 test whose expected value uses a hand-to-hand attack from `StatCalculator` must be recomputed with this rule; list each changed expected value in the report. | https://www.bg-wiki.com/ffxi/Strength |
| E13 | §2.7 | **Parrying caps** (owner review 2026-12-02). `skill_caps.json` now takes Parrying from the Parrying Skill page (rev 676040) where it differs from the job page: DRG **B-, 144 at level 49, 388 at 99**, capML50 438; PLD **C-, 139 at 49, 368 at 99**, capML50 418 (both were C / 373 from the job pages). Shield and Guard caps were checked against the Shield Skill and Guard Skill pages and match. No code change; any test that asserts a DRG or PLD Parrying value must use the new caps. | https://www.bg-wiki.com/ffxi/Parrying_Skill |
| E14 | §3.2, §8 A16 | **RDM Group 2 merits** (side-by-side check). [Merit Points](https://www.bg-wiki.com/ffxi/Merit_Points) rev 777664, Red Mage Group 2, column "Effect/Merit": "Magic Accuracy +5", "Accuracy +5". The values are per merit level, so the capped character (5 levels each) gets **+25 Magic Accuracy and +25 Accuracy**, not +5. Worked examples and tests that use a capped RDM's Accuracy or Magic Accuracy move by +20. | — |
| E15 | §3.2 | **BLM Group 2 merit** (same page, Black Mage Group 2): "Elemental Magic Magic Accuracy, M.Acc +5" per level. The capped BLM gets **+25 magic accuracy for Elemental Magic only**. Spec 01 reports it as `ElementalMagicAccuracyMerit` (25 for main BLM, else 0); spec 08 adds it (erratum S7). | — |
| E16 | §3.2 | **NIN Group 2 merits** ([Category:Ninjutsu](https://www.bg-wiki.com/ffxi/Category:Ninjutsu) rev 777033: "Group 2 Merits can increase magic attack by 4 and accuracy by 5", per level). The capped NIN gets **+25 ninjutsu magic accuracy and +20 Ninjutsu Magic Attack**. Spec 01 reports them as `NinjutsuMagicAccuracyMerit` (25) and adds 20 to `NinjutsuMagicAttack` for main NIN. | — |
| E17 | §3.4 | **NIN job points** ([Ninja](https://www.bg-wiki.com/ffxi/Ninja) rev 697034, Job Points: "Elemental Ninjutsu Effect … Increase magic damage by 2" per level). Capped (20 levels): **+40 magic damage for elemental ninjutsu only**, reported as `NinjutsuMagicDamageJp` (40 for main NIN with capped job points; 2 × level otherwise). Spec 08 adds it (erratum S8). | — |
| E18 | §4.9, §8 A15 | **TP Bonus from augmented weapons in any slot** (replaces A15's "always ignored"). [TP Bonus] rev 774982: "Weapons with TP Bonus augments grant their TP Bonus to all Weapon Skills, even those performed with a different weapon", naming Trial of the Magians, Odyssey and Unity weapons, which can go "in the off hand or ranged slot". Rebuild `data/rebuilt/tp_bonus_any_hand.json` (data request `tp-bonus-any-hand.md`): the export names (`Name2`) of every weapon whose TP Bonus is such an augment. Then `TPBonus = Main[TP Bonus] + (Sub ∈ anyHand ? Sub[TP Bonus] : 0) + Σ non-weapon slots [TP Bonus] + fencerTP`. Every other Sub TP Bonus is still ignored ("Equipping Aeneas in the offhand will not grant TP Bonus"). An any-hand Sub weapon is an off-hand weapon, so Fencer is off. **Worked check:** RDM/DNC, Main Naegling (no TP Bonus), Sub **Thibron** ([Thibron] rev 760808, augment "TP Bonus +1000"; in the file), Ear Moonshade Earring (TP Bonus 250), no Fencer: `TPBonus` = 0 + **1000** + 250 = **1250** (A15 gave 250). Conflict: [Dual Wield] rev 753673 lists only "Magian and Odyssey weapons"; [TP Bonus] (the specific page) also lists Unity and wins. | [TP Bonus] rev 774982, [Thibron] rev 760808, [Dual Wield] rev 753673 |
