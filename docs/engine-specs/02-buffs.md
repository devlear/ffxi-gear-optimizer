# Spec 02 — Buffs

**Status:** ready to implement. **Depends on:** spec 01 (player stats; `StatCalculator.Compute(CharacterBuild build, GearSet gear, BuffSelection buffs)`), data request `specs/data-requests/buffs-and-traits.md` (`data/rebuilt/buffs.json`).
**What it does:** turns the buffs a player has (Bard songs, Corsair rolls, Geomancer bubbles, White/Red Mage spells, Scholar storms, food, job abilities) into stat changes, and says exactly where in spec 01's calculation each change goes.
**Not in scope:** enemy debuffs (Geo-Frailty, Dia, Threnody, …: the enemy spec), gear and traits (spec 01), buff durations, timers, ranges, enmity, the 80% total-delay cap and gear haste (the attack-round spec), pets' own stat sheets (pet stats from rolls are reported but not applied).

All page references are BG Wiki, read on **2026-12-01**. Section 1 lists every page with its revision id. Where this spec says "assumption", BG Wiki does not settle the point and the assumption is listed in §8; implement it as written and keep the test.

---

## 1. Sources

All read 2026-12-01. `rev` is the page revision id.

**General / mechanics**
| Page | URL | rev |
|---|---|---|
| Attack | https://www.bg-wiki.com/ffxi/Attack | 587629 |
| Accuracy | https://www.bg-wiki.com/ffxi/Accuracy | 587627 |
| Defense | https://www.bg-wiki.com/ffxi/Defense | 776968 |
| Attack Speed (haste categories and caps) | https://www.bg-wiki.com/ffxi/Attack_Speed | 782546 |
| Job Points (20 ranks per category) | https://www.bg-wiki.com/ffxi/Job_Points | 781447 |

**Bard**
| Page | URL | rev |
|---|---|---|
| Category:Song | https://www.bg-wiki.com/ffxi/Category:Song | 758360 |
| Bgwiki:SongPotency (per-Song+ tables at capped skill) | https://www.bg-wiki.com/ffxi/Bgwiki:SongPotency | 778413 |
| Category:Minuet | https://www.bg-wiki.com/ffxi/Category:Minuet | 735344 |
| Valor Minuet V | https://www.bg-wiki.com/ffxi/Valor_Minuet_V | 723029 |
| Aria of Passion | https://www.bg-wiki.com/ffxi/Aria_of_Passion | 784298 |
| Category:March | https://www.bg-wiki.com/ffxi/Category:March | 782791 |
| Victory March | https://www.bg-wiki.com/ffxi/Victory_March | 755464 |
| Honor March | https://www.bg-wiki.com/ffxi/Honor_March | 750440 |
| Category:Madrigal | https://www.bg-wiki.com/ffxi/Category:Madrigal | 662336 |
| Category:Prelude | https://www.bg-wiki.com/ffxi/Category:Prelude | 512280 |
| Category:Minne | https://www.bg-wiki.com/ffxi/Category:Minne | 520693 |
| Knight's Minne V | https://www.bg-wiki.com/ffxi/Knight%27s_Minne_V | 667344 |
| Category:Paeon | https://www.bg-wiki.com/ffxi/Category:Paeon | 602736 |
| Category:Ballad | https://www.bg-wiki.com/ffxi/Category:Ballad | 662339 |
| Category:Etude | https://www.bg-wiki.com/ffxi/Category:Etude | 517707 |
| Herculean Etude | https://www.bg-wiki.com/ffxi/Herculean_Etude | 667376 |
| Category:Mambo | https://www.bg-wiki.com/ffxi/Category:Mambo | 517711 |
| Category:Carol | https://www.bg-wiki.com/ffxi/Category:Carol | 778414 |
| Soul Voice | https://www.bg-wiki.com/ffxi/Soul_Voice | 782789 |
| Marcato | https://www.bg-wiki.com/ffxi/Marcato | 782790 |

**Corsair**
| Page | URL | rev |
|---|---|---|
| Category:Phantom Roll | https://www.bg-wiki.com/ffxi/Category:Phantom_Roll | 780130 |
| Crooked Cards | https://www.bg-wiki.com/ffxi/Crooked_Cards | 519671 |
| Bust | https://www.bg-wiki.com/ffxi/Bust | 771665 |
| Double-Up | https://www.bg-wiki.com/ffxi/Double-Up | 166953 |
| Allies' Roll | https://www.bg-wiki.com/ffxi/Allies%27_Roll | 766785 |
| Avenger's Roll | https://www.bg-wiki.com/ffxi/Avenger%27s_Roll | 766786 |
| Beast Roll | https://www.bg-wiki.com/ffxi/Beast_Roll | 766787 |
| Blitzer's Roll | https://www.bg-wiki.com/ffxi/Blitzer%27s_Roll | 766788 |
| Bolter's Roll | https://www.bg-wiki.com/ffxi/Bolter%27s_Roll | 766790 |
| Caster's Roll | https://www.bg-wiki.com/ffxi/Caster%27s_Roll | 766791 |
| Chaos Roll | https://www.bg-wiki.com/ffxi/Chaos_Roll | 766792 |
| Choral Roll | https://www.bg-wiki.com/ffxi/Choral_Roll | 766793 |
| Companion's Roll | https://www.bg-wiki.com/ffxi/Companion%27s_Roll | 766794 |
| Corsair's Roll | https://www.bg-wiki.com/ffxi/Corsair%27s_Roll | 766795 |
| Courser's Roll | https://www.bg-wiki.com/ffxi/Courser%27s_Roll | 766796 |
| Dancer's Roll | https://www.bg-wiki.com/ffxi/Dancer%27s_Roll | 766797 |
| Drachen Roll | https://www.bg-wiki.com/ffxi/Drachen_Roll | 766798 |
| Evoker's Roll | https://www.bg-wiki.com/ffxi/Evoker%27s_Roll | 766799 |
| Fighter's Roll | https://www.bg-wiki.com/ffxi/Fighter%27s_Roll | 766800 |
| Gallant's Roll | https://www.bg-wiki.com/ffxi/Gallant%27s_Roll | 766801 |
| Healer's Roll | https://www.bg-wiki.com/ffxi/Healer%27s_Roll | 766802 |
| Hunter's Roll | https://www.bg-wiki.com/ffxi/Hunter%27s_Roll | 766803 |
| Magus's Roll | https://www.bg-wiki.com/ffxi/Magus%27s_Roll | 766804 |
| Miser's Roll | https://www.bg-wiki.com/ffxi/Miser%27s_Roll | 766805 |
| Monk's Roll | https://www.bg-wiki.com/ffxi/Monk%27s_Roll | 766806 |
| Naturalist's Roll | https://www.bg-wiki.com/ffxi/Naturalist%27s_Roll | 766807 |
| Ninja Roll | https://www.bg-wiki.com/ffxi/Ninja_Roll | 766808 |
| Puppet Roll | https://www.bg-wiki.com/ffxi/Puppet_Roll | 766809 |
| Rogue's Roll | https://www.bg-wiki.com/ffxi/Rogue%27s_Roll | 766810 |
| Runeist's Roll | https://www.bg-wiki.com/ffxi/Runeist%27s_Roll | 766811 |
| Samurai Roll | https://www.bg-wiki.com/ffxi/Samurai_Roll | 766812 |
| Scholar's Roll | https://www.bg-wiki.com/ffxi/Scholar%27s_Roll | 766813 |
| Tactician's Roll | https://www.bg-wiki.com/ffxi/Tactician%27s_Roll | 766814 |
| Warlock's Roll | https://www.bg-wiki.com/ffxi/Warlock%27s_Roll | 766815 |
| Wizard's Roll | https://www.bg-wiki.com/ffxi/Wizard%27s_Roll | 766816 |

**Geomancer**
| Page | URL | rev |
|---|---|---|
| Category:Geomancy (spell table, Geomancy+ table) | https://www.bg-wiki.com/ffxi/Category:Geomancy | 754542 |
| Indi-Fury | https://www.bg-wiki.com/ffxi/Indi-Fury | 697308 |
| Indi-Haste | https://www.bg-wiki.com/ffxi/Indi-Haste | 697131 |
| Indi-Barrier | https://www.bg-wiki.com/ffxi/Indi-Barrier | 584915 |
| Indi-STR | https://www.bg-wiki.com/ffxi/Indi-STR | 584875 |
| Bolster | https://www.bg-wiki.com/ffxi/Bolster | 679518 |
| Blaze of Glory | https://www.bg-wiki.com/ffxi/Blaze_of_Glory | 677492 |
| Ecliptic Attrition | https://www.bg-wiki.com/ffxi/Ecliptic_Attrition | 677488 |
| Entrust | https://www.bg-wiki.com/ffxi/Entrust | 677949 |

**White / Red Mage, Scholar, food**
| Page | URL | rev |
|---|---|---|
| Haste | https://www.bg-wiki.com/ffxi/Haste | 667025 |
| Haste II | https://www.bg-wiki.com/ffxi/Haste_II | 637579 |
| Category:Boost Spell | https://www.bg-wiki.com/ffxi/Category:Boost_Spell | 230073 |
| Boost-STR | https://www.bg-wiki.com/ffxi/Boost-STR | 604785 |
| Category:Gain Spell | https://www.bg-wiki.com/ffxi/Category:Gain_Spell | 757929 |
| Gain-STR | https://www.bg-wiki.com/ffxi/Gain-STR | 614633 |
| Category:Storm | https://www.bg-wiki.com/ffxi/Category:Storm | 565614 |
| Sandstorm | https://www.bg-wiki.com/ffxi/Sandstorm | 615699 |
| Category:Food | https://www.bg-wiki.com/ffxi/Category:Food | 717764 |
| Grape Daifuku | https://www.bg-wiki.com/ffxi/Grape_Daifuku | 594774 |
| Rolanberry Daifuku | https://www.bg-wiki.com/ffxi/Rolanberry_Daifuku | 594770 |
| Sublime Sushi | https://www.bg-wiki.com/ffxi/Sublime_Sushi | 645500 |
| Red Curry Bun | https://www.bg-wiki.com/ffxi/Red_Curry_Bun | 677698 |
| Tropical Crepe | https://www.bg-wiki.com/ffxi/Tropical_Crepe | 573269 |
| Miso Ramen | https://www.bg-wiki.com/ffxi/Miso_Ramen | 706162 |

**Job abilities**
| Page | URL | rev |
|---|---|---|
| Berserk | https://www.bg-wiki.com/ffxi/Berserk | 775019 |
| Warcry | https://www.bg-wiki.com/ffxi/Warcry | 779775 |
| Aggressor | https://www.bg-wiki.com/ffxi/Aggressor | 727446 |
| Defender | https://www.bg-wiki.com/ffxi/Defender | 752292 |
| Blood Rage | https://www.bg-wiki.com/ffxi/Blood_Rage | 707576 |
| Brazen Rush | https://www.bg-wiki.com/ffxi/Brazen_Rush | 677955 |
| Mighty Strikes | https://www.bg-wiki.com/ffxi/Mighty_Strikes | 709512 |
| Last Resort | https://www.bg-wiki.com/ffxi/Last_Resort | 708213 |
| Desperate Blows | https://www.bg-wiki.com/ffxi/Desperate_Blows | 707826 |
| Souleater | https://www.bg-wiki.com/ffxi/Souleater | 754178 |
| Diabolic Eye | https://www.bg-wiki.com/ffxi/Diabolic_Eye | 707832 |
| Hasso | https://www.bg-wiki.com/ffxi/Hasso | 752340 |
| Focus | https://www.bg-wiki.com/ffxi/Focus | 752297 |
| Dodge | https://www.bg-wiki.com/ffxi/Dodge | 722186 |
| Counterstance | https://www.bg-wiki.com/ffxi/Counterstance | 707754 |
| Footwork | https://www.bg-wiki.com/ffxi/Footwork | 752301 |
| Impetus | https://www.bg-wiki.com/ffxi/Impetus | 752306 |
| Boost (MNK ability) | https://www.bg-wiki.com/ffxi/Boost | 752296 |
| Innin | https://www.bg-wiki.com/ffxi/Innin | 752345 |
| Yonin | https://www.bg-wiki.com/ffxi/Yonin | 752344 |
| Composure | https://www.bg-wiki.com/ffxi/Composure | 752312 |
| Saber Dance | https://www.bg-wiki.com/ffxi/Saber_Dance | 752275 |
| Haste Samba | https://www.bg-wiki.com/ffxi/Haste_Samba | 588482 |
| Swordplay | https://www.bg-wiki.com/ffxi/Swordplay | 696374 |
| Velocity Shot | https://www.bg-wiki.com/ffxi/Velocity_Shot | 752264 |
| Sharpshot | https://www.bg-wiki.com/ffxi/Sharpshot | 752265 |

### 1.1 Conflicts and gaps found in the sources

Report these as data `conflicts`/`gaps` (data request) and do not "fix" them in code:

1. **Knight's Minne V with Marcato.** Category:Minne says Marcato gives "+610 Defense" with 5/5 merits, 20/20 JP, +9. From the same page's rules: 387 (SongPotency, +9) + 10 (merits: "+2 Defense per merit level", Knight's Minne V page) + 20 (JP) = 417, × 1.5 = 625. 610 = floor(407 × 1.5), i.e. without merits. This spec follows the rules (625).
2. **"Bonus of +N" wording** on the category pages is sometimes the total (Minuet +372, Mambo +204, Etude 36, Ballad 16, Paeon 25) and sometimes the increment (Madrigal +59 = 119 × 0.5, Prelude +54 = 108 × 0.5). Both readings agree with the rule in §3.1.
3. **Honor March** Song+ table (SongPotency, Honor March page) steps +12/1024, +16 Attack, +4 Accuracy per point; it is **not** floor(base × (1 + 0.1n)) (which would give 151, 201, 50 at +2). The table is authoritative; see §3.1.
4. **Fighter's Roll**: the page says its numbers come from a defunct website ("take the numbers below with a grain of salt") and its BUST cell is blank. **Courser's Roll**: values copied from Blitzer's Roll "under the assumption that they are similar". **Scholar's Roll**: the "Roll +1" cell is blank.
5. **Red Curry Bun**: description says "Ranged Attack+23% (Max. 150)"; the Food Effects box says "(Cap: 75@375 Base Ranged Attack)"; and 652 × 23% = 149.96, which floors to 149, not the stated cap of 150 "@652".
6. **Yonin**: evasion bonus "not tested … likely +30".
7. **Velocity Shot**: "Increases Ranged Attack by approximately 15% and reduces Attack by approximately 15%".
8. **Hasso**: "+10% haste", no /1024 fraction given.
9. **Haste Samba**: only merits 0 (51/1024) and 5 (101/1024) are given.
10. **Impetus** job points: "Increase maximum physical attack by 2" — the page does not say how that interacts with the 50-hit cap.
11. **Category:Storm**: Stormsurge stat bonus given only for 1/5, 4/5, 5/5 merits.

---

## 2. Inputs

The caller builds a `BuffSelection` (§7) and passes it to `StatCalculator.Compute`. Every field is optional; `BuffSelection.None` has no buffs. Nothing in the selection is guessed or defaulted from the job: if a buff is not in the selection, it is not applied.

### 2.1 Songs — `Songs: IReadOnlyList<SongBuff>`

One `SongBuff` per song on the player:

| Field | Type | Range / default | Meaning |
|---|---|---|---|
| `Song` | `SongId` | the 44 ids in §3.1 | which song |
| `SongBonus` | `int` | 0..`songPlusMax` of the song's family; default 0 | total "<Family> +N" from the singer's instrument and gear (e.g. Minuet +8). Values above the family max are an error. "All songs +N" gear is added in by the caller. |
| `Enhancer` | `SongEnhancer` | `None` (default), `Marcato`, `SoulVoice` | Soul Voice and Marcato do not stack (Soul Voice, Marcato pages), so it is one value |
| `MeritLevels` | `int` | 0..5, default 5 | Bard Group 1 merit for this family (Minuet, Madrigal, Minne only; ignored for other families) |
| `JobPointLevels` | `int` | 0..20, default 20 | Bard job points for this family (Minuet, Minne only; ignored otherwise) |

The singer's skill is assumed to be at or above the song's skill cap (§8 A1).

### 2.2 Rolls — `Rolls: IReadOnlyList<RollBuff>`

| Field | Type | Range / default | Meaning |
|---|---|---|---|
| `Roll` | `RollId` | the 26 in-scope ids in §3.2 | which roll |
| `Number` | `int` | 1..11 | the roll total; ignored if `Busted` |
| `Busted` | `bool` | default false | the roll is a Bust (the bust penalty applies instead) |
| `RollBonus` | `int` | 0..8, default 0 | the Corsair's "Phantom Roll +N". Only the highest piece counts (Category:Phantom Roll), so it is one number |
| `CrookedCards` | `bool` | default false | Crooked Cards was used on this roll |
| `JobBonus` | `bool` | default false | the roll's job bonus applies: a party member on the roll's job was in the zone (Category:Phantom Roll), or, for Allies'/Blitzer's/Caster's/Courser's/Tactician's, the Corsair wore the bonus equipment named on the roll's page |
| `CorsairLevel` | `int` | 1..99, default 99 | level of the Corsair (or COR sub job) for the level penalty (§3.2.3) |

### 2.3 Geomancy — `Geomancy: IReadOnlyList<GeoBuff>`

| Field | Type | Range / default | Meaning |
|---|---|---|---|
| `Spell` | `GeoSpell` | the 18 ids in §3.3 | which effect (Indi and Geo versions share one id) |
| `Source` | `GeoSource` | `Indi`, `Geo`, `EntrustedIndi` | how it reached the player |
| `GeomancyBonus` | `int` | 0..10, default 0 | the caster's "Geomancy +N" (highest item only; Category:Geomancy). Ignored for `EntrustedIndi` |
| `Enhancer` | `GeoEnhancer` | `None` (default), `Bolster`, `BlazeOfGlory`, `EclipticAttrition`, `BlazeAndEcliptic` | Bolster applies to `Indi` and `Geo`; the other three only to `Geo`. Any enhancer on `EntrustedIndi`, or Blaze/Ecliptic on `Indi`, is an error |

Combined Geomancy + Handbell skill is assumed to be 900 (§8 A2).

### 2.4 White/Red Mage spells

| Field | Type | Default | Meaning |
|---|---|---|---|
| `Haste` | `HasteSpell` | `None` | `None`, `Haste`, `HasteII` (one status: the two overwrite each other) |
| `Boost` | `StatBoost?` | null | `StatBoost(BaseStat Stat, int Potency = 25)`; Boost-STR … Boost-CHR; `Potency` 5..25 |
| `Gain` | `StatBoost?` | null | Gain-STR … Gain-CHR; same shape |

### 2.5 Storm — `Storm: StormBuff?`

`StormBuff(Element Element, int StormsurgeMerits = 0)`. `Element` ∈ Fire, Ice, Wind, Earth, Lightning, Water, Light, Dark. Tier I and II give the same stat bonus, so the tier is not an input. `StormsurgeMerits` ∈ {0, 1, 4, 5} (BG Wiki gives no values for 2 and 3: those are an error).

### 2.6 Food — `Food: string?`

The item name exactly as BG Wiki titles the page (e.g. `"Grape Daifuku"`), looked up in `buffs.json` → `foods`. Unknown names are an error. For foods with party-size variants, the Solo values are used (§8 A9).

### 2.7 Job abilities — `JobAbilities: IReadOnlyList<JobAbilityBuff>`

`JobAbilityBuff(JobAbility Ability, int Level = 99, int JobPointLevels = 20, int MeritLevels = 5, int Stacks = 0, int Potency = 0)`:

| Field | Meaning |
|---|---|
| `Ability` | one of the ids in §3.7 |
| `Level` | level of the job that uses it (99 for a main job; the sub job level, e.g. 49 or 53, for a sub job) |
| `JobPointLevels` | 0..20 in that ability's job point category; must be 0 when `Level` < 99 (job points are main-job only) |
| `MeritLevels` | 0..5 in the ability's merit (Last Resort Effect, Desperate Blows, Diabolic Eye, Haste Samba) |
| `Stacks` | ability-specific count: Impetus consecutive hits (0..50), Swordplay ticks (0..) |
| `Potency` | ability-specific current value for decaying effects: Innin/Yonin (10..30, default 0 ⇒ 30), Saber Dance (20..50, default 0 ⇒ 50), Brazen Rush (0..100, default 0 ⇒ 100) |

A job ability whose own job is not the player's main or sub job is not rejected (the engine doesn't validate that; party abilities like Warcry come from others). Abilities that only work on a main job (Innin, Yonin, Composure) with `Level` < 99 are an error.

### 2.8 Validation

`BuffSelection` construction (or `BuffResolver.Resolve`) throws `ArgumentException` naming the field for: unknown ids/names; out-of-range numbers above; an enhancer not allowed for the source; more than 12 songs + rolls in total (12 shared slots, Category:Song / Category:Phantom Roll); Berserk with Defender; Warcry with Blood Rage (they overwrite each other, Warcry / Blood Rage pages); Hasso with a non-two-handed main weapon is **not** an error — the effect is applied only if spec 01 says the main weapon is two-handed (Hasso page: "works only with two-handed weapons").

---

## 3. Effects

Notation: `n/1024` and `n/256` are exact fractions (keep them exact: use `decimal`, never `double`). "Flat" means added as an integer. "%" means a percentage modifier (applied as §5 says). `L` = the `Level` input.

Stat names used below are the `BuffStat` enum (§7).

### 3.1 Bard songs

**Potency** of one song:

1. `table = SongPotency[song][SongBonus]` — the per-Song+ table in `buffs.json` (from Bgwiki:SongPotency; values at capped skill). Where the table has no row, use `floor(capPotency × (10 + SongBonus) / 10)` for families whose rule is "+10% per +1" (Minuet, March, Madrigal, Prelude, Minne, Mambo) and `capPotency + SongBonus` for "+1 per +1" families (Etude, Paeon, Ballad). The tables agree with these rules for every song except Honor March (§1.1 item 3).
2. `p = table + MeritLevels × meritPerLevel + JobPointLevels × jpPerLevel` (merits and job points are "applied after the percentage bonus from +song", Category:Minuet, Category:Minne; Madrigal has merits only; other families have neither).
3. `Soul Voice`: `p = 2 × p`. `Marcato`: `p = floor(p × 3 / 2)`. Both are "after Merit Point and Job Point bonuses" (Category:Minuet). For March haste, the floor is in /1024 units.

Values (capPotency at skill cap = Song+ 0; from the category pages' "Skill Caps per Spell" tables and Bgwiki:SongPotency):

| Family | Songs (capPotency) | Stat(s) | Song+ rule, max | Merit / JP per level |
|---|---|---|---|---|
| Minuet | Valor Minuet 32, II 64, III 96, IV 112, V 124 | AttackFlat and RangedAttackFlat | +10%/pt, max +8 | +1 / +1 |
| March | Advancing 108/1024; Victory 163/1024; Honor 126/1024 **and** AttackFlat & RangedAttackFlat 168 **and** AccuracyFlat & RangedAccuracyFlat 42 | MagicHaste (+ Honor's extras) | table; max +8 (Honor +4) | none |
| Madrigal | Sword 45, Blade 60 | AccuracyFlat (melee only) | +10%/pt, max +9 | +1 / none |
| Prelude | Hunter's 45, Archer's 60 | RangedAccuracyFlat | +10%/pt, max +8 | none |
| Minne | Knight's Minne 30, II 69, III 108, IV 164, V 204 | DefenseFlat | +10%/pt, max +9 | +2 / +1 |
| Mambo | Sheepfoe 48, Dragonfoe 72 | EvasionFlat | +10%/pt, max +9 | none |
| Etude (tier I) | Sinewy, Dextrous, Vivacious, Quick, Learned, Spirited, Enchanting: 9 | STR, DEX, VIT, AGI, INT, MND, CHR respectively | +1/pt, max +9 | none |
| Etude (tier II) | Herculean, Uncanny, Vital, Swift, Sage, Logical, Bewitching: 15 | STR … CHR respectively | +1/pt, max +9 | none |
| Paeon | Army's Paeon 2, II 3, III 4, IV 5, V 7, VI 8 | Regen (HP/tick) | +1/pt, max +9 | none |
| Ballad | Mage's Ballad 1, II 2, III 3 | Refresh (MP/tick) | +1/pt, max +8 | none |

Honor March's Song+ table (Honor March page): haste 126, 138, 150, 162, 174 (/1024); attack 168, 184, 200, 216, 232; accuracy 42, 46, 50, 54, 58 for +0..+4. Soul Voice / Marcato multiply all three.

Carols (elemental resistance) and Threnody/Lullaby/Requiem/Elegy (enemy debuffs) are out of scope: elemental resistance isn't a stat the engine uses. Aubade, Pastoral, Fantasia, Operetta, Capriccio, Round, Gavotte, Hymnus, Mazurka, Sirvente, Dirge, Scherzo: out of scope (no stat the engine uses). Aria of Passion: see errata B9.

### 3.2 Corsair rolls

#### 3.2.1 Value of one roll

1. If `Busted`: `v = bust` (the roll's BUST value; Roll+ and job bonus do not apply — §8 A5). A blank or "No Effect" BUST cell is 0.
2. Else: `v = values[Number] + RollBonus × rollPlus + (JobBonus ? jobBonus : 0)` ("FinalPotency = roll_number_potency + phantom_roll_plus_bonus + job_bonus", Category:Phantom Roll).
3. If `CrookedCards`: `v = v × 6/5`, rounded toward zero ("Phantom roll effect +20% … The penalty for busting is also increased by 20% … Crooked card bonus applies after Roll+ gear and job bonus", Crooked Cards). For /1024 rolls the rounding is in /1024 units.
4. If `CorsairLevel < 99`: `v = v × CorsairLevel / 99`, rounded toward zero ("New roll potency = (COR Level ÷ Target Level) × Normal roll potency", Category:Phantom Roll; target level taken as 99, §8 A6).

#### 3.2.2 Roll table (in scope)

Values for 1..11, then BUST, Roll+1 step, job bonus. Lucky/unlucky numbers are from each page's description and are already reflected in the values.

| Roll | Stat(s) | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 | 11 | Bust | Roll+1 | Bonus (job) | Lucky/Unlucky |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Chaos | AttackPct, RangedAttackPct (/1024) | 64 | 80 | 96 | 256 | 112 | 128 | 160 | 32 | 176 | 192 | 320 | −100 | 32 | 100 (DRK) | 4/8 |
| Samurai | StoreTP | 8 | 32 | 10 | 12 | 14 | 4 | 16 | 20 | 22 | 24 | 40 | −10 | 4 | 10 (SAM) | 2/6 |
| Fighter's | DoubleAttack % | 1 | 2 | 3 | 4 | 10 | 5 | 6 | 6 | 1 | 7 | 15 | blank ⇒ 0 | 1 | 5 (WAR) | 5/9 |
| Rogue's | CriticalHitRate % | 1 | 2 | 3 | 4 | 10 | 5 | 6 | 7 | 1 | 8 | 14 | −5 | 1 | 5 (THF) | 5/9 |
| Hunter's | AccuracyFlat, RangedAccuracyFlat | 10 | 13 | 15 | 40 | 18 | 20 | 25 | 5 | 28 | 30 | 50 | −15 | 5 | 15 (RNG) | 4/8 |
| Ninja | EvasionFlat | 10 | 13 | 15 | 40 | 18 | 20 | 25 | 5 | 28 | 30 | 50 | −15 | 5 | 15 (NIN) | 4/8 |
| Wizard's | MagicAttackBonus | 4 | 6 | 8 | 10 | 25 | 12 | 14 | 17 | 2 | 20 | 30 | −10 | 2 | 10 (BLM) | 5/9 |
| Warlock's | MagicAccuracy | 10 | 13 | 15 | 40 | 18 | 20 | 25 | 5 | 28 | 30 | 50 | −15 | 5 | 15 (RDM) | 4/8 |
| Magus's | MagicDefenseBonus | 5 | 20 | 6 | 8 | 9 | 3 | 10 | 13 | 14 | 15 | 25 | −8 | 2 | 8 (BLU) | 2/6 |
| Runeist's | MagicEvasion | 10 | 13 | 15 | 40 | 18 | 20 | 25 | 5 | 28 | 30 | 50 | −15 | 5 | 15 (RUN) | 4/8 |
| Gallant's | DefensePct (/1024) | 48 | 60 | 200 | 72 | 88 | 104 | 32 | 120 | 140 | 160 | 240 | −120 | 24 | 120 (PLD) | 3/7 |
| Monk's | SubtleBlow | 8 | 10 | 32 | 12 | 14 | 16 | 4 | 20 | 22 | 24 | 40 | −10 | 4 | 10 (MNK) | 3/7 |
| Tactician's | Regain (TP/tick) | 10 | 10 | 10 | 10 | 30 | 10 | 10 | 0 | 20 | 20 | 40 | −10 | 2 | 10 (Navarch's Frac +2 et al.) | 5/8 |
| Allies' | SkillchainBonus %, SkillchainAccuracy % | 2 | 3 | 20 | 5 | 7 | 9 | 11 | 13 | 15 | 1 | 25 | −5 | 1 | 5 (Navarch's Gants +2 et al.) | 3/10 |
| Caster's | FastCast % | 6 | 15 | 7 | 8 | 9 | 10 | 5 | 11 | 12 | 13 | 20 | −10 | 3 | 10 (Navarch's Culottes +2 et al.) | 2/7 |
| Courser's | Snapshot % | 2 | 3 | 11 | 4 | 5 | 6 | 7 | 8 | 1 | 10 | 12 | −3 | 1 | 3 (Navarch's Bottes +2 et al.) | 3/9 |
| Blitzer's | MeleeDelayReductionPct | 2 | 3 | 4 | 11 | 5 | 6 | 7 | 8 | 1 | 10 | 12 | −3 | 1 | 3 (Chasseur's Tricorne +1 et al.) | 4/9 |
| Scholar's | ConserveMP % | 2 | 10 | 3 | 4 | 4 | 1 | 5 | 6 | 7 | 7 | 12 | −3 | blank (gap) | 3 (SCH) | 2/6 |
| Evoker's | Refresh (MP/tick) | 1 | 1 | 1 | 1 | 3 | 2 | 2 | 2 | 1 | 3 | 4 | −1 | 1 | 1 (SMN) | 5/9 |
| Dancer's | Regen (HP/tick) | 3 | 4 | 12 | 5 | 6 | 7 | 1 | 8 | 9 | 10 | 16 | −4 | 2 | 4 (DNC) | 3/7 |
| Healer's | CurePotencyReceivedPct | 3 | 4 | 12 | 5 | 6 | 7 | 1 | 8 | 9 | 10 | 16 | −4 | 1 | 4 (WHM) | 3/7 |
| Choral | SpellInterruptionPct | −8 | −42 | −11 | −15 | −19 | −4 | −23 | −27 | −31 | −35 | −50 | +25 | −4 | −25 (BRD) | 2/6 |
| Beast | PetAttackPct, PetRangedAttackPct (/1024) | 64 | 80 | 96 | 256 | 112 | 128 | 160 | 32 | 176 | 192 | 320 | 0 | 32 | 100 (BST) | 4/8 |
| Drachen | PetAccuracyFlat, PetRangedAccuracyFlat | 10 | 13 | 15 | 40 | 18 | 20 | 25 | 5 | 28 | 30 | 50 | 0 | 5 | 15 (DRG) | 4/8 |
| Puppet | PetMagicAccuracy, PetMagicAttackBonus | 5 | 8 | 35 | 11 | 14 | 18 | 2 | 22 | 26 | 30 | 40 | −12 | 3 | 12 (PUP) | 3/7 |
| Companion's | PetRegain (TP/tick), PetRegen (HP/tick) | 20,4 | 50,20 | 20,6 | 20,8 | 30,10 | 30,12 | 30,14 | 40,16 | 40,18 | 10,3 | 60,25 | 0,0 | 5,2 | none listed | 2/10 |

Notes: Blitzer's delay reduction is its own term, capped at 15% ("This delay reduction term is capped at -15%", Blitzer's Roll); clamp the sum of Blitzer's values to ≤ 15 (no lower clamp). Pet stats are reported in the result but spec 01 does not apply them to the player.

**Excluded rolls** (no player stat the engine uses): Corsair's (experience/capacity points), Miser's (Save TP), Avenger's (counter rate), Naturalist's (enhancing magic duration received), Bolter's (movement speed).

#### 3.2.3 Same roll twice

If the selection holds the same `RollId` more than once (two Corsairs), only the one with the higher final value `v` applies (§8 A7).

### 3.3 Geomancy

**Potency** of one bubble, in the spell's display unit (integer for flat stats, **tenths of a percent** for % stats; e.g. 34.7% = 347):

1. `p = maxPotency + g × perGeomancyPlus`, with `g = GeomancyBonus` (0 for `EntrustedIndi`: "will not factor in Geomancy+ equipment from the caster", Entrust).
2. Enhancer (all rounding is floor, in the display unit):
   - `Bolster`: `p = 2 × p` ("Doubles the potency of all Geomancy effects … including the effect of Geomancy+ equipment"; not for Entrusted spells, Bolster).
   - `BlazeOfGlory`: `p = floor(p × 3/2)` ("Luopan Potency +50% (rounded down), including … Geomancy+").
   - `EclipticAttrition`: `p = floor(p × 5/4)` ("Luopan Potency +25% (rounded down)").
   - `BlazeAndEcliptic`: `p = floor(p × 7/4)` ("Stacks additively with Ecliptic Attrition").

Values at 900 combined skill and the step per Geomancy+ point (Category:Geomancy table; the step is the table's "+10" column ÷ 10, which equals every other column ÷ its Geomancy+ value — e.g. Fury 8.1/3 = 13.5/5 = 16.2/6 = 18.9/7 = 27/10 = 2.7):

| Spell id | Stat(s) | Max potency (900 skill) | Per Geomancy+ |
|---|---|---|---|
| Fury | AttackPct, RangedAttackPct | 34.7% (347) | 2.7% (27) |
| Barrier | DefensePct | 39.8% (398) | 4.6% (46) |
| Haste | MagicHaste | 29.9% (299) | 1.1% (11) |
| Precision | AccuracyFlat, RangedAccuracyFlat | 50 | 5 |
| Acumen | MagicAttackBonus | 15 | 3 |
| Focus | MagicAccuracy | 50 | 5 |
| Voidance | EvasionFlat | 65 | 6 |
| Attunement | MagicEvasion | 65 | 6 |
| Fend | MagicDefenseBonus | 20 | 4 |
| Refresh | Refresh | 6 | 1 |
| Regen | Regen | 30 | 2 |
| STR, DEX, VIT, AGI, INT, MND, CHR | that base stat | 25 | 2 |

Geo-Haste is converted to /1024 as `floor(p × 1024 / 1000)` (p in tenths of a percent; §8 A3).

Enemy-side bubbles (Frailty, Wilt, Torpor, Malaise, Languor, Slip, Vex, Fade, Slow, Gravity, Paralysis, Poison) are out of scope.

### 3.4 White/Red Mage spells

| Selection | Stat | Value |
|---|---|---|
| `Haste = Haste` | MagicHaste | 150/1024 ("Grants 15% Magic haste (150/1024)", Haste) |
| `Haste = HasteII` | MagicHaste | 307/1024 ("Grants 30% Magic haste (307/1024)", Haste II) |
| `Boost = (stat, P)` | that base stat | +P. P = floor((Enhancing Magic Skill − 300) ÷ 10) + 5, min 5, max 25 (Category:Boost Spell); the caller passes P, default 25 |
| `Gain = (stat, P)` | that base stat | +P, same formula (Category:Gain Spell) |

"Gain Stat +" gear (Vitiation Gloves +2/+3/+4, Category:Gain Spell) is out of scope: the page lists the bonus (+20/+30) without saying what it multiplies.

### 3.5 Scholar storms

Storms grant their stat only with Stormsurge merits (Category:Storm). Tier I and II are the same.

| Element (spells) | Stat | 1/5 | 4/5 | 5/5 |
|---|---|---|---|---|
| Earth (Sandstorm, II) | VIT | +3 | +6 | +7 |
| Water (Rainstorm, II) | MND | +3 | +6 | +7 |
| Wind (Windstorm, II) | AGI | +3 | +6 | +7 |
| Fire (Firestorm, II) | STR | +3 | +6 | +7 |
| Ice (Hailstorm, II) | INT | +3 | +6 | +7 |
| Lightning (Thunderstorm, II) | DEX | +3 | +6 | +7 |
| Dark (Voidstorm, II) | all seven base stats | +1 | +3 | +3 |
| Light (Aurorastorm, II) | CHR | +3 | +6 | +7 |

0 merits: no stat. Klimaform and the storms' weather effects on magic damage are out of scope here (the magic spec).

### 3.6 Food

From `buffs.json` → `foods` (data request): `flat` stats are added; `percent` entries are `(stat, pct, cap)` and are applied as in §5 step 5. Pet effects are ignored. Examples from BG Wiki "Food Effects" boxes:

| Food | Flat | Percent (cap) |
|---|---|---|
| Grape Daifuku | HP+20, STR+2, VIT+3, MAB+3 | Acc 10% (80), Att 10% (50), RAcc 10% (80), RAtt 10% (50) |
| Rolanberry Daifuku | HP+20, DEX+2, VIT+3, MAcc+50 | Acc 10% (80), RAcc 10% (80) |
| Sublime Sushi | HP+40, MP+20, STR+6, DEX+7, MND−3, CHR+6 | Acc 10% (100), RAcc 10% (100) |
| Red Curry Bun (Solo) | HP+25, STR+7, AGI+1, INT−2 | Att 23% (150), RAtt 23% (75 per box; see §1.1 item 5) |
| Tropical Crepe | INT+2, MND+2, MDB+1 | MAcc 20% (90) |
| Miso Ramen | HP+100, STR+5, VIT+5, MDB+5 | Def 10% (170), MEva 10% (50) |

### 3.7 Job abilities

Values for `Level` = L. "JP" = `JobPointLevels`, "M" = `MeritLevels`. Job point categories have 20 ranks (Job Points page).

| Ability (job) | Effect |
|---|---|
| Berserk (WAR) | AttackPct and RangedAttackPct `(64 + 5 × k)/256`, k = number of {50, 60, 70, 80, 90} ≤ L (89/256 at L ≥ 90). DefensePct −64/256. AttackFlat +2 × JP ("Increase physical attack by 2") |
| Warcry (WAR) | AttackPct and RangedAttackPct `floor(L/4 + 4.75)/256` (29/256 at 99, 17/256 at 49). AttackFlat +3 × JP |
| Aggressor (WAR) | AccuracyFlat +25 + JP; EvasionFlat −25 |
| Defender (WAR) | DefensePct `(64 + 5 × k)/256` with k as Berserk ("increases 2% at levels 50, 60, 70, 80, and 90, capping at +35%"; §8 A11); AttackPct and RangedAttackPct −64/256; DefenseFlat +3 × JP |
| Blood Rage (WAR) | CriticalHitRate +20% + 1% × JP |
| Brazen Rush (WAR) | DoubleAttack + `Potency`% (100 at start, decays; default 100); AttackFlat +4 × JP |
| Mighty Strikes (WAR) | AllMeleeHitsCritical = true; AccuracyFlat +2 × JP |
| Last Resort (DRK) | AttackPct `(64 + 5 × M)/256` (89/256 at 5/5); DefensePct `−(64 + 5 × M)/256`; JobAbilityHaste `(15 + 2 × D)%` where D = Desperate Blows merits (pass as `MeritLevels` of a separate `DesperateBlows` entry, 0..5), only if L ≥ 45 ("Base of 15% at level 45", "Adds 2% … per merit level"); AttackFlat +2 × JP. Ranged attack is not mentioned: melee only |
| Souleater (DRK) | AccuracyFlat +25 (the HP-to-damage part is the damage spec's) |
| Diabolic Eye (DRK, merit) | AccuracyFlat +20 + 5 × (M − 1), M 1..5 ("+20 (base)", "+5 for each rank beyond the first"); HPPct −15 |
| Hasso (SAM) | STR + floor(L/7) + JP; AccuracyFlat +10; JobAbilityHaste 10% → 102/1024 (§8 A3). Two-handed main weapon only |
| Focus (MNK) | AccuracyFlat + (L + 1) + JP; CriticalHitRate + (L + 1) × 0.2 % (20% at 99) |
| Dodge (MNK) | EvasionFlat + (L + 1) + 2 × JP |
| Counterstance (MNK) | DefensePct −50%; Counter +45% |
| Footwork (MNK) | KickAttacks +20%. (Kick damage and the kick-only attack bonus belong to the attack-round spec.) |
| Impetus (MNK) | AttackFlat + 2 × S and CriticalHitRate + S %, S = `Stacks` clamped to 0..50. JP not applied (§1.1 item 10, §8 A12) |
| Innin (NIN, main only) | CriticalHitRate + P %, EvasionFlat − P, P = `Potency` (30 at start, decays to 10); AccuracyFlat + JP. Applied as if the player is behind the target |
| Yonin (NIN, main only) | AccuracyFlat − P, EvasionFlat + P (P as Innin); EvasionFlat + 2 × JP |
| Composure (RDM, main only) | AccuracyFlat + floor((24 × L + 74)/49) + JP (50 at 99, 70 with 20 JP) |
| Saber Dance (DNC) | DoubleAttack + P % (P = `Potency`, 50 decaying to 20). While active, the **Double Attack job trait** is removed (gear DA still counts): `SuppressDoubleAttackTrait = true` |
| Haste Samba (DNC) | JobAbilityHaste `51 + 10 × M` /1024 (51 at 0 merits, 101 at 5; §8 A3) |
| Swordplay (RUN) | AccuracyFlat and EvasionFlat `min(3 + 3 × S, 60 + JP)`, S = ticks since activation |
| Velocity Shot (RNG) | RangedAttackMultiplier 1.15, MeleeAttackMultiplier 0.85 ("approximately 15%", "multiplicative with Berserk"); RangedAttackFlat +2 × JP |
| Sharpshot (RNG) | RangedAccuracyFlat +40; RangedAttackFlat +2 × JP |

**Excluded** (not a stat change the engine models here): Boost (MNK: multiplies the next auto-attack's damage and TP, Boost page), Restraint, Meditate, Sekkanoki, Hagakure, Sengikori, Arcane Circle (killer effects), Elemental Sforzo, Vallation, Valiance, Klimaform, Sublimation, Temper/Temper II (RDM/RUN spells; not in this spec's scope).

---

## 4. Stacking

General rule: every buff in the selection applies, effects of different buffs on the same stat **add**, except for the overwrite rules below.

1. **Songs.** Different songs stack, including two songs of one family (Valor Minuet V + Valor Minuet IV both apply; "These spells do stack, so stacking Fire Carol and Fire Carol II", Category:Carol; §8 A4). The same song twice (two bards): only the higher potency applies.
2. **Rolls.** Different rolls stack. The same roll twice: higher value only (§3.2.3).
3. **Roll and bubble on one stat** (e.g. Chaos Roll + Indi-Fury on attack; Hunter's Roll + Indi-Precision on accuracy; Ninja Roll + Indi-Voidance): both apply and add — they are different status effects (§8 A8).
4. **Geomancy.** Different spells stack. The same spell from more than one source (Indi-Fury + Geo-Fury, or two GEOs): only the highest potency (after enhancers) applies (§8 A8).
5. **Song and food on one stat** (Madrigal + Grape Daifuku accuracy): both apply; the food's percentage is computed on the value that already includes the song (§5 step 5).
6. **Food**: one food at a time (the selection holds one).
7. **Boost and Gain on one stat** (Boost-STR + Gain-STR): only the larger applies (§8 A10). Boost on one stat and Gain on another both apply.
8. **Etude, Boost/Gain, storm, Geo base-stat bubble and food on one base stat** all add (different statuses).
9. **Job abilities**: Berserk/Defender and Warcry/Blood Rage pairs are rejected (§2.8). Everything else adds.
10. **Haste.** Three separate categories, each summed in /1024 then capped (Attack Speed):
    - **MagicHaste**: Haste/Haste II (one) + all Marches + Geo/Indi-Haste (one, §4 item 4) — cap **448/1024** (43.75%).
    - **JobAbilityHaste**: Hasso + Haste Samba + Last Resort/Desperate Blows — cap **256/1024** (25%).
    - Gear haste is spec 01's (cap 256/1024). The 80% total delay cap and Blitzer's delay reduction are combined by the attack-round spec.
    Two Marches and Haste II and Geo-Haste therefore stack until the 448 cap; anything above is wasted.
    **Erratum (2026-12-02):** `BuffEffects` reports each haste category **raw** (uncapped); the caps above are applied by `StatCalculator` when it combines categories, so `PlayerStats.Uncapped` can show the raw sum (spec 01 §9 E7).

---

## 5. Order of operations and rounding

`StatCalculator.Compute(build, gear, buffs)` (spec 01) calls `BuffResolver.Resolve(buffs)` once, gets a `BuffEffects` (§7), and applies it in these steps. Each step floors its result to an integer before the next step.

1. **Base stats and HP/MP.** After spec 01 has added gear to STR…CHR, HP, MP: add every flat base-stat and HP/MP buff (Etudes, Boost/Gain, storm, Geo base-stat bubbles, Hasso STR, food flats). Then apply HPPct/MPPct: `HP = floor(HP × (100 + HPPct)/100)` (Diabolic Eye −15).
2. **Derived stats.** Spec 01 derives Attack, Ranged Attack, Accuracy, Ranged Accuracy, Defense, Evasion, Magic Accuracy … from the buffed base stats (e.g. Attack = 8 + Combat Skill + STR, Attack page; Accuracy from DEX = floor(DEX × 0.75), Accuracy page) and adds gear and trait flats. Call the result `X0` per stat.
3. **Flat buffs.** `B = X0 + Σ flat buff values` for that stat (Minuet, Honor March, Madrigal, Prelude, Minne, Mambo, flat rolls, flat bubbles, job-ability flats and job-point flats).
4. **Percentage buffs.** `X = floor(B × (1 + ΣPct))`, where ΣPct is the exact sum of every percentage buff on that stat (Chaos/Beast and Gallant's /1024; Fury and Barrier tenths of a percent; Berserk/Warcry/Last Resort/Defender /256; Counterstance 50%; plus any gear percentage spec 01 assigns to this sum). If `1 + ΣPct < 0`, use 0. Then, for Attack and Ranged Attack only, apply Velocity Shot: `X = floor(X × MeleeAttackMultiplier)` / `floor(X × RangedAttackMultiplier)` (§8 A13).
5. **Food percentages.** For each food `(stat, pct, cap)`: `X = X + min(floor(B × pct / 100), cap)`, with `B` from step 3 (before step 4's percentages; §8 A9).
6. **Rates and counts** (StoreTP, DoubleAttack, CriticalHitRate, SubtleBlow, FastCast, Snapshot, ConserveMP, Regain, Regen, Refresh, SkillchainBonus …): add to spec 01's totals. No rounding (they are integers or exact). Caps on these stats belong to the specs that use them.
7. **Haste**: `MagicHaste = min(448, Σ)`, `JobAbilityHaste = min(256, Σ)` in /1024 units; Blitzer's `MeleeDelayReductionPct = min(15, Σ)`.

Percent → /1024 conversions (where BG Wiki gives only a percentage and a haste category needs /1024): `floor(percent × 1024 / 100)` (§8 A3).

---

## 6. Worked examples

Each becomes a test with these exact numbers. Where an example needs a pre-buff stat, it is given as `X0` (step 2) so the test does not depend on spec 01's numbers; feed it through a `BuffEffects`-level helper (`BuffMath.ApplyToStat`, §7) or build a character that produces it.

### 6.1 Two songs of one type (two Minuets, Marcato on one)

Selection: Valor Minuet V, `SongBonus` 8, `Marcato`, merits 5, JP 20; Valor Minuet IV, `SongBonus` 8, no enhancer, merits 5, JP 20.

- Minuet V: table[+8] = 223 (SongPotency); p = 223 + 5×1 + 20×1 = 248; Marcato: floor(248 × 3/2) = **372** (matches Category:Minuet's "+372 Attack").
- Minuet IV: table[+8] = 201; p = 201 + 5 + 20 = **226**.
- Different songs stack: AttackFlat = RangedAttackFlat = 372 + 226 = **598**.
- With `X0` (Attack) = 1250 and no percentages: B = 1250 + 598 = 1848; X = floor(1848 × 1) = **1848**.

### 6.2 A roll and a bubble on the same stat (Chaos Roll + Indi-Fury)

Selection: Chaos Roll, `Number` 11, `RollBonus` 7, `JobBonus` true (DRK in party), no Crooked Cards; Indi-Fury, `Source` Indi, `GeomancyBonus` 10, no enhancer.

- Chaos: 320 + 7 × 32 + 100 = 644 → 644/1024 = 0.62890625.
- Fury: 347 + 10 × 27 = 617 tenths → 0.617.
- Different statuses, both add: ΣPct = 0.62890625 + 0.617 = 1.24590625.
- `X0` = 1400, plus 100 flat attack from other buffs ⇒ B = 1500. X = floor(1500 × 2.24590625) = floor(3368.859375) = **3368**.

### 6.3 Food + song on accuracy (Blade Madrigal + Hunter's Roll + Grape Daifuku)

Selection: Blade Madrigal, `SongBonus` 3, merits 5, no enhancer; Hunter's Roll, `Number` 11, `RollBonus` 0, `JobBonus` false; Food "Grape Daifuku".

- Madrigal: table[+3] = 78; p = 78 + 5 = **83**.
- Hunter's XI: **50** (AccuracyFlat and RangedAccuracyFlat).
- `X0` (Accuracy) = 1150 ⇒ B = 1150 + 83 + 50 = 1283. No percentage buffs ⇒ X = 1283.
- Food: Accuracy +10% (cap 80): floor(1283 × 10/100) = 128 → min(128, 80) = 80 ⇒ **1363**.
- (Grape Daifuku's STR +2 is applied in step 1 and reaches Attack through spec 01; not part of this number.)

### 6.4 Haste from many sources and the caps

Selection: Haste II; Victory March +8; Advancing March +8; Geo-Haste `GeomancyBonus` 10, no enhancer; job abilities Hasso (99, two-handed weapon), Haste Samba (M 5), Last Resort (99) with Desperate Blows M 5.

- Magic: Haste II 307; Victory March table[+8] 293; Advancing March table[+8] 194; Geo-Haste p = 299 + 10 × 11 = 409 tenths → floor(409 × 1024 / 1000) = floor(418.816) = 418. Σ = 307 + 293 + 194 + 418 = 1212 → **MagicHaste = 448**.
- JA: Hasso floor(10 × 1024/100) = 102; Haste Samba 51 + 10 × 5 = 101; Last Resort (15 + 2 × 5)% = 25% → floor(25 × 1024/100) = 256. Σ = 459 → **JobAbilityHaste = 256**.
- Under the cap: Haste (150) + Advancing March +0 (108) = **258** (no clamp).

### 6.5 Crooked Cards, job bonus and busts

- Hunter's Roll XI, `RollBonus` 7, `JobBonus` (RNG), `CrookedCards`: (50 + 7 × 5 + 15) × 6/5 = 100 × 1.2 = **120** Accuracy and Ranged Accuracy (matches the Crooked Cards page's example).
- Chaos Roll XI, `RollBonus` 8, `JobBonus`, `CrookedCards`: (320 + 256 + 100) = 676; 676 × 6/5 = 811.2 → **811/1024**.
- Samurai Roll `Busted`, `RollBonus` 7, `JobBonus`, `CrookedCards`: bust = −10 (Roll+ and job bonus ignored); × 6/5 = **−12** Store TP.
- Wizard's Roll XI from a level-49 COR sub job (`CorsairLevel` 49), `RollBonus` 0: 30 × 49/99 = 14.85 → **14** MAB.

### 6.6 Geomancy enhancers and the same bubble twice

- Geo-Fury, `GeomancyBonus` 10, `BlazeAndEcliptic`: p = 617; floor(617 × 7/4) = floor(1079.75) = **1079** (107.9%).
- Indi-Fury from a second GEO, `GeomancyBonus` 10, `Bolster`: 2 × 617 = **1234** (123.4%).
- Both in one selection: same spell ⇒ only the higher: AttackPct = **1.234**.
- Entrusted Indi-Fury, `GeomancyBonus` 10 given: ignored ⇒ p = **347** (34.7%).
- Geo-Fury `GeomancyBonus` 3, `BlazeOfGlory`: p = 347 + 81 = 428; floor(428 × 3/2) = **642**.

### 6.7 Warrior abilities on attack and defense

Selection: Berserk (L 99, JP 20); Warcry (L 99, JP 20).

- Berserk: k = 5 ⇒ 89/256; AttackFlat +40; DefensePct −64/256.
- Warcry: floor(99/4 + 4.75) = floor(29.5) = 29 ⇒ 29/256; AttackFlat +60.
- Attack: `X0` = 1000 ⇒ B = 1000 + 40 + 60 = 1100; ΣPct = 118/256 = 0.4609375; X = floor(1100 × 1.4609375) = floor(1607.03125) = **1607**.
- Ranged Attack: `X0` = 900, no flat (JP flats are melee "physical attack" only): floor(900 × 1.4609375) = floor(1314.84375) = **1314**.
- Defense: `X0` = 800 ⇒ floor(800 × (1 − 0.25)) = **600**.
- Same with Warcry from a level-49 WAR sub (L 49, JP 0) instead: 17/256; B = 1040; ΣPct = 106/256 = 0.4140625; X = floor(1040 × 1.4140625) = floor(1470.625) = **1470**.

### 6.8 One base stat from many sources

Selection: Herculean Etude `SongBonus` 9, `SoulVoice`; Boost-STR 25; Gain-STR 20; Storm Fire, Stormsurge 5; Indi-STR `GeomancyBonus` 10; food Grape Daifuku.

- Etude: table[+9] = 24; ×2 = **48**.
- Boost-STR 25 vs Gain-STR 20: one status, larger ⇒ **25**.
- Firestorm 5/5: **7**. Indi-STR: 25 + 10 × 2 = **45**. Grape Daifuku: **2**.
- STR from buffs = 48 + 25 + 7 + 45 + 2 = **127** (step 1; Attack then rises by 127 through spec 01's Attack = 8 + skill + STR).

### 6.9 Defense: Minne + Gallant's + Barrier + Counterstance + Miso Ramen

Selection: Knight's Minne V `SongBonus` 9, merits 5, JP 20, `Marcato`; Gallant's Roll XI, `JobBonus` (PLD); Indi-Barrier `GeomancyBonus` 0; Counterstance; food Miso Ramen.

- Minne: 387 + 2 × 5 + 20 = 417; floor(417 × 3/2) = floor(625.5) = **625** (see §1.1 item 1).
- `X0` (Defense) = 700 ⇒ B = 1325.
- ΣPct = (240 + 120)/1024 + 0.398 − 0.5 = 0.3515625 + 0.398 − 0.5 = 0.2495625.
- X = floor(1325 × 1.2495625) = floor(1655.6703125) = 1655.
- Food: min(floor(1325 × 10/100), 170) = min(132, 170) = 132 ⇒ **1787**.

---

## 7. API surface

Namespace `FFXIGearOptimizer.Engine.Buffs`. All types immutable.

```text
public sealed class BuffSelection
    public static BuffSelection None { get; }                         // every list empty, every optional null/None
    public IReadOnlyList<SongBuff> Songs { get; init; }               // default empty
    public IReadOnlyList<RollBuff> Rolls { get; init; }
    public IReadOnlyList<GeoBuff> Geomancy { get; init; }
    public HasteSpell Haste { get; init; }                            // None | Haste | HasteII
    public StatBoost? Boost { get; init; }
    public StatBoost? Gain { get; init; }
    public StormBuff? Storm { get; init; }
    public string? Food { get; init; }
    public IReadOnlyList<JobAbilityBuff> JobAbilities { get; init; }

public sealed record SongBuff(SongId Song, int SongBonus = 0, SongEnhancer Enhancer = SongEnhancer.None,
                              int MeritLevels = 5, int JobPointLevels = 20);
public sealed record RollBuff(RollId Roll, int Number, bool Busted = false, int RollBonus = 0,
                              bool CrookedCards = false, bool JobBonus = false, int CorsairLevel = 99);
public sealed record GeoBuff(GeoSpell Spell, GeoSource Source, int GeomancyBonus = 0,
                             GeoEnhancer Enhancer = GeoEnhancer.None);
public sealed record StatBoost(BaseStat Stat, int Potency = 25);
public sealed record StormBuff(Element Element, int StormsurgeMerits = 0);
public sealed record JobAbilityBuff(JobAbility Ability, int Level = 99, int JobPointLevels = 20,
                                    int MeritLevels = 5, int Stacks = 0, int Potency = 0);

public enum SongEnhancer { None, Marcato, SoulVoice }
public enum GeoSource { Indi, Geo, EntrustedIndi }
public enum GeoEnhancer { None, Bolster, BlazeOfGlory, EclipticAttrition, BlazeAndEcliptic }
public enum HasteSpell { None, Haste, HasteII }
public enum BaseStat { STR, DEX, VIT, AGI, INT, MND, CHR }
public enum Element { Fire, Ice, Wind, Earth, Lightning, Water, Light, Dark }
public enum SongId { ValorMinuet, ValorMinuetII, …, HonorMarch, SwordMadrigal, BladeMadrigal, HuntersPrelude,
                     ArchersPrelude, KnightsMinne … KnightsMinneV, SheepfoeMambo, DragonfoeMambo,
                     SinewyEtude … BewitchingEtude, ArmysPaeon … ArmysPaeonVI, MagesBallad … MagesBalladIII }
public enum RollId { ChaosRoll, SamuraiRoll, FightersRoll, RoguesRoll, HuntersRoll, NinjaRoll, WizardsRoll,
                     WarlocksRoll, MagussRoll, RuneistsRoll, GallantsRoll, MonksRoll, TacticiansRoll, AlliesRoll,
                     CastersRoll, CoursersRoll, BlitzersRoll, ScholarsRoll, EvokersRoll, DancersRoll, HealersRoll,
                     ChoralRoll, BeastRoll, DrachenRoll, PuppetRoll, CompanionsRoll }
public enum GeoSpell { Fury, Barrier, Haste, Precision, Acumen, Focus, Voidance, Attunement, Fend, Refresh, Regen,
                       STR, DEX, VIT, AGI, INT, MND, CHR }
public enum JobAbility { Berserk, Warcry, Aggressor, Defender, BloodRage, BrazenRush, MightyStrikes, LastResort,
                         DesperateBlows, Souleater, DiabolicEye, Hasso, Focus, Dodge, Counterstance, Footwork,
                         Impetus, Innin, Yonin, Composure, SaberDance, HasteSamba, Swordplay, VelocityShot, Sharpshot }
                         // DesperateBlows only carries MeritLevels for Last Resort's haste; alone it does nothing

public sealed class BuffData                                           // loaded once from data/rebuilt/buffs.json
    public static BuffData Load(string path);

public sealed class BuffResolver
    public BuffResolver(BuffData data);
    public BuffEffects Resolve(BuffSelection selection);               // validates (§2.8), applies §3–§4

public sealed record BuffEffects
    public IReadOnlyDictionary<BuffStat, int> Flat { get; }            // step 1/3/6 additions, already summed
    public IReadOnlyDictionary<BuffStat, decimal> Percent { get; }     // step 4 ΣPct per stat (exact)
    public IReadOnlyList<FoodPercent> FoodPercents { get; }            // (BuffStat Stat, decimal Pct, int? Cap)
    public decimal MeleeAttackMultiplier { get; }                      // 1, or 0.85 with Velocity Shot
    public decimal RangedAttackMultiplier { get; }                     // 1, or 1.15
    public int MagicHaste1024 { get; }                                 // capped at 448
    public int JobAbilityHaste1024 { get; }                            // capped at 256
    public int MeleeDelayReductionPct { get; }                         // Blitzer's, capped at 15
    public bool AllMeleeHitsCritical { get; }                          // Mighty Strikes
    public bool SuppressDoubleAttackTrait { get; }                     // Saber Dance
    public bool HassoRequiresTwoHanded { get; }                        // true when Hasso selected; spec 01 drops Hasso's effects if the main weapon is not 2H
    public static BuffEffects None { get; }

public static class BuffMath
    public static int ApplyToStat(int x0, int flat, decimal pct, decimal multiplier, IEnumerable<FoodPercent> food);
        // §5 steps 3–5 for one stat: B = x0 + flat; X = floor(max(0, B × (1 + pct))); X = floor(X × multiplier);
        // X += Σ min(floor(B × food.Pct / 100), food.Cap)

public enum BuffStat { STR, DEX, VIT, AGI, INT, MND, CHR, HP, MP, HPPct, MPPct,
                       AttackFlat, AttackPct, RangedAttackFlat, RangedAttackPct, AccuracyFlat, RangedAccuracyFlat,
                       DefenseFlat, DefensePct, EvasionFlat, MagicAccuracy, MagicAttackBonus, MagicDefenseBonus,
                       MagicEvasion, DoubleAttack, CriticalHitRate, StoreTP, SubtleBlow, FastCast, Snapshot,
                       ConserveMP, Regain, Regen, Refresh, SkillchainBonus, SkillchainAccuracy, Counter,
                       KickAttacks, CurePotencyReceivedPct, SpellInterruptionPct,
                       PetAttackPct, PetRangedAttackPct, PetAccuracyFlat, PetRangedAccuracyFlat,
                       PetMagicAccuracy, PetMagicAttackBonus, PetRegain, PetRegen }
```

`BuffSelection.None` must make `StatCalculator.Compute(build, gear, BuffSelection.None)` return exactly spec 01's buff-free numbers (test it). Percentages in `Percent` are fractions (0.25 = 25%).

---

## 8. Assumptions

- **A1** Singer skill is at or above every song's skill cap, so potency comes from the capped-skill tables (Bgwiki:SongPotency "all assuming the player has capped skill levels").
- **A2** Geomancy + Handbell skill is 900 (maximum potency) for every bubble, including Indi spells from a sub-job GEO.
- **A3** Where BG Wiki gives a haste only as a percentage (Hasso 10%, Last Resort 15–25%, Geo-Haste in 0.1% steps, Haste Samba at 1–4 merits), it is converted with floor(pct × 1024/100), and Haste Samba at M merits is 51 + 10 × M (/1024), matching the two given points (51, 101).
- **A4** Two different songs of one family stack (stated only for Carols on BG Wiki); the same song from two bards does not (higher applies).
- **A5** On a Bust, Roll+ and the job bonus are not added; Crooked Cards still multiplies (stated) the bust penalty.
- **A6** The roll level penalty uses target level 99 and is applied after Crooked Cards; rounding toward zero.
- **A7** The same roll from two Corsairs: only the higher applies.
- **A8** A roll and a bubble (or a song) on one stat both apply and add; the same Geomancy spell from two sources (Indi + Geo, or two GEOs) does not stack — the higher applies.
- **A9** Food percentages apply to the stat after flat buffs and before percentage buffs (step 3's `B`), are floored, capped, and added after step 4. Foods with party-size variants use Solo values.
- **A10** Boost-X and Gain-X on the same stat do not stack; the larger applies.
- **A11** Defender's +2% steps are taken as 5/256 like Berserk's (BG Wiki gives only "2%" and "+35%").
- **A12** Impetus job points are not applied (meaning unclear on BG Wiki).
- **A13** Velocity Shot is a separate multiplier after the summed percentages (BG Wiki: "multiplicative with Berserk"), exactly 0.85/1.15.
- **A14** Job-point and merit flats from an ability apply to the player receiving the buff (relevant for Warcry from another Warrior); "physical attack" job-point flats are melee Attack only, not Ranged Attack.
- **A15** Percentage buffs (Chaos, Fury, Berserk, Warcry, Last Resort, Defender, Barrier, Gallant's, Counterstance) add into one sum per stat and multiply the whole of `B` (base + gear + traits + flat buffs) — BG Wiki does not give the order; Warcry's "scales dynamically with equipment" is consistent with this.

## 9. Errata (2026-12-02)

These corrections come from the task review's BG Wiki checks and **override** anything above that disagrees with them.

| # | Section | Correction | BG Wiki |
|---|---|---|---|
| B1 | §3.1 | There are **42** song ids (the §3.1 table), not 44. | — |
| B2 | §8 A7 | "Same roll twice": the **stronger** value applies, not the numerically higher. For a roll whose effect is better when more negative (Choral Roll: "mod11=-50%"), the more negative value wins. | [Choral Roll] rev 766793 |
| B3 | Diabolic Eye | Diabolic Eye's "HP-15%" is a percentage of **maximum** HP. Spec 01 reports HP only as the bonus above an unknown base, so do **not** apply it to `HP`; report it as its own output `HpPercent` (−15 and so on) for a later spec to apply to maximum HP. | [Diabolic Eye] rev 707832 |
| B4 | Foods | Food **Enmity** is reported in `BuffEffects` but not applied to any stat (enmity is out of scope for spec 02). Food Double Attack / Triple Attack values are flat rates (e.g. "Triple Attack +1%" adds 1 to `TripleAttack`). | [Behemoth Steak] rev 645762 |
| B5 | §2.8, §4 item 9 | A `BuffSelection` holds each job ability at most once (one player cannot have the same ability active twice); selecting the same job ability twice is `ArgumentException`. Different job abilities that affect the same stat still add. Diabolic Eye with 0 merits is `ArgumentException` (it is a merit ability). | [Diabolic Eye] rev 707832 |
| B6 | Foods | Food **HP% and MP%** follow B3: they are percentages of maximum HP/MP, so they are added to the `HpPercent` / `MpPercent` outputs and **not** applied to spec 01's bonus-only `HP` / `MP`. Flat food HP/MP still adds to `HP` / `MP`. | Food item pages ("HP +x%") |
| B7 | §2 `Flat` values | A buff value BG Wiki gives as a fraction (e.g. Focus's critical hit rate) is kept exact, not rounded: `Flat` values may carry decimals where the source does. | [Focus] |
| B8 | §4 | Attack and accuracy buffs apply to the **off hand** exactly as to the main hand (BG Wiki treats the off hand differently only in its STR term). | [Attack] rev 587629, [Warcry] rev 779775 |
| B9 | §3.1, B1 | **Aria of Passion is in scope** (replaces "Aria of Passion: out of scope"): it raises Physical Damage Limit, which specs 01 and 04 use (`PDL`). [Aria of Passion] rev 784298: "Increases Physical Damage Limit for party members within area of effect"; its "Potency per equipment bonus" table gives PDL +15.6% at +2, 16.9% at +3, 18.2% at +4, 19.5% at +5, 20.8% at +6, 22.1% at +7. That is the "+10% per +1" rule on a base of 13: add family **Aria** to the §3.1 table with Aria of Passion, capPotency **13**, stat **PDL** (percent, added to spec 01 `PDL` like gear PDL), Song+ rule +10%/pt, max **+7**, no merits or job points. Keep the potency exact, not floored (B7): `p = 13 × (10 + SongBonus) / 10`; Soul Voice and Marcato multiply it as in §3.1 step 3, also without flooring. That makes **43** song ids (B1). It needs one of the "3 advanced stages of Loughnashade variants" equipped; the engine does not check the singer's weapon (§8 A1 style assumption). **Worked check:** Aria of Passion, `SongBonus` 2, no enhancer → `PDL` +**15.6**; with Marcato → 15.6 × 1.5 = **23.4**. Physical WS cap with Pdl 15.6 (1H, DamageLimitTrait 0): 3.25 × 1.156 = **3.757**. Open: the page lists no +0/+1 values (the rule gives 13.0 and 14.3). | [Aria of Passion] rev 784298 |
