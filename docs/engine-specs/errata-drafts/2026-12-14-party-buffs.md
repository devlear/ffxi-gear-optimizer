# Errata research: party buffs (SMN wards, bar spells, Auspice, RUN, Carols) and enemy debuffs (Gambit, Rayke, Tomahawk)

All pages read 2026-12-14 from BG Wiki only, through `api.php?action=parse&prop=wikitext|revid`. "rev" is the page revision id. Quotes are short and exact.

Engine names used below: `BuffStat` members and `BuffEffects` from 02-buffs.md §7; `Stat` outputs from 01-player-stats.md §7; `DebuffSelection` / `EnemyStats` from 03-enemy.md §7.

---

## 0. Sources read

| Page | URL | rev |
|---|---|---|
| Blood Pact: Ward | https://www.bg-wiki.com/ffxi/Blood_Pact:_Ward | 752337 |
| Template:WardList (full ward list) | https://www.bg-wiki.com/ffxi/Template:WardList | 645659 |
| Category:Blood Pact | https://www.bg-wiki.com/ffxi/Category:Blood_Pact | 745754 |
| Altana's Favor | https://www.bg-wiki.com/ffxi/Altana%27s_Favor | 726818 |
| Shining Ruby | https://www.bg-wiki.com/ffxi/Shining_Ruby | 770131 |
| Aerial Armor | https://www.bg-wiki.com/ffxi/Aerial_Armor | 233104 |
| Frost Armor | https://www.bg-wiki.com/ffxi/Frost_Armor | 233111 |
| Rolling Thunder | https://www.bg-wiki.com/ffxi/Rolling_Thunder | 770126 |
| Katabatic Blades | https://www.bg-wiki.com/ffxi/Katabatic_Blades | 593303 |
| Crimson Howl | https://www.bg-wiki.com/ffxi/Crimson_Howl | 770125 |
| Lightning Armor | https://www.bg-wiki.com/ffxi/Lightning_Armor | 432785 |
| Chinook | https://www.bg-wiki.com/ffxi/Chinook | 593305 |
| Ecliptic Growl | https://www.bg-wiki.com/ffxi/Ecliptic_Growl | 734943 |
| Glittering Ruby | https://www.bg-wiki.com/ffxi/Glittering_Ruby | 692663 |
| Earthen Ward | https://www.bg-wiki.com/ffxi/Earthen_Ward | 438206 |
| Hastega | https://www.bg-wiki.com/ffxi/Hastega | 389682 |
| Noctoshield | https://www.bg-wiki.com/ffxi/Noctoshield | 233113 |
| Ecliptic Howl | https://www.bg-wiki.com/ffxi/Ecliptic_Howl | 533670 |
| Dream Shroud | https://www.bg-wiki.com/ffxi/Dream_Shroud | 233123 |
| Earthen Armor | https://www.bg-wiki.com/ffxi/Earthen_Armor | 770127 |
| Fleet Wind | https://www.bg-wiki.com/ffxi/Fleet_Wind | 463695 |
| Inferno Howl | https://www.bg-wiki.com/ffxi/Inferno_Howl | 474084 |
| Wind's Blessing (curly apostrophe in title) | https://www.bg-wiki.com/ffxi/Wind%E2%80%99s_Blessing | 730050 |
| Soothing Ruby | https://www.bg-wiki.com/ffxi/Soothing_Ruby | 776364 |
| Heavenward Howl | https://www.bg-wiki.com/ffxi/Heavenward_Howl | 272610 |
| Hastega II | https://www.bg-wiki.com/ffxi/Hastega_II | 747840 |
| Soothing Current | https://www.bg-wiki.com/ffxi/Soothing_Current | 435979 |
| Crystal Blessing | https://www.bg-wiki.com/ffxi/Crystal_Blessing | 389678 |
| Perfect Defense | https://www.bg-wiki.com/ffxi/Perfect_Defense | 770128 |
| Spring Water | https://www.bg-wiki.com/ffxi/Spring_Water | 770115 |
| Fenrir (Avatar) | https://www.bg-wiki.com/ffxi/Fenrir_(Avatar) | 778013 |
| Avatar's Favor | https://www.bg-wiki.com/ffxi/Avatar%27s_Favor | 774118 |
| Astral Conduit | https://www.bg-wiki.com/ffxi/Astral_Conduit | 588437 |
| Category:Summoning Magic ("Summoning Magic Skill" redirects) | https://www.bg-wiki.com/ffxi/Category:Summoning_Magic | 699466 |
| Attack Speed ("Magic Haste" redirects) | https://www.bg-wiki.com/ffxi/Attack_Speed | 782546 |
| Haste | https://www.bg-wiki.com/ffxi/Haste | 667025 |
| Warcry | https://www.bg-wiki.com/ffxi/Warcry | 779775 |
| Phalanx (Status) | https://www.bg-wiki.com/ffxi/Phalanx_(Status) | 776952 |
| Category:Barspell | https://www.bg-wiki.com/ffxi/Category:Barspell | 780910 |
| Barfire | https://www.bg-wiki.com/ffxi/Barfire | 727288 |
| Barfira | https://www.bg-wiki.com/ffxi/Barfira | 727289 |
| Barstone | https://www.bg-wiki.com/ffxi/Barstone | 727294 |
| Barblizzara | https://www.bg-wiki.com/ffxi/Barblizzara | 727291 |
| Job Points | https://www.bg-wiki.com/ffxi/Job_Points | 781447 |
| Auspice | https://www.bg-wiki.com/ffxi/Auspice | 707548 |
| Afflatus Misery | https://www.bg-wiki.com/ffxi/Afflatus_Misery | 777245 |
| Enlight | https://www.bg-wiki.com/ffxi/Enlight | 614546 |
| Valiance | https://www.bg-wiki.com/ffxi/Valiance | 588541 |
| Vallation | https://www.bg-wiki.com/ffxi/Vallation | 588540 |
| Pflug | https://www.bg-wiki.com/ffxi/Pflug | 698590 |
| Battuta | https://www.bg-wiki.com/ffxi/Battuta | 707559 |
| Liement | https://www.bg-wiki.com/ffxi/Liement | 783474 |
| Gambit | https://www.bg-wiki.com/ffxi/Gambit | 588548 |
| Rayke | https://www.bg-wiki.com/ffxi/Rayke | 754312 |
| Embolden | https://www.bg-wiki.com/ffxi/Embolden | 588545 |
| One for All | https://www.bg-wiki.com/ffxi/One_for_All | 692916 |
| Elemental Sforzo | https://www.bg-wiki.com/ffxi/Elemental_Sforzo | 677480 |
| Category:Rune ("Rune Enchantment" redirects) | https://www.bg-wiki.com/ffxi/Category:Rune | 760726 |
| Ignis | https://www.bg-wiki.com/ffxi/Ignis | 725247 |
| Rune Fencer | https://www.bg-wiki.com/ffxi/Rune_Fencer | 735331 |
| Community Rune Fencer Guide | https://www.bg-wiki.com/ffxi/Community_Rune_Fencer_Guide | 784417 |
| Runeist Mitons | https://www.bg-wiki.com/ffxi/Runeist_Mitons | 685129 |
| Runeist Mitons +3 | https://www.bg-wiki.com/ffxi/Runeist_Mitons_%2B3 | 738799 |
| Resist ("SDT" redirects) | https://www.bg-wiki.com/ffxi/Resist | 773885 |
| Tomahawk (Ability) | https://www.bg-wiki.com/ffxi/Tomahawk_(Ability) | 763723 |
| Damage Type | https://www.bg-wiki.com/ffxi/Damage_Type | 781768 |
| Category:Carol | https://www.bg-wiki.com/ffxi/Category:Carol | 778414 |
| Fire Carol | https://www.bg-wiki.com/ffxi/Fire_Carol | 667383 |
| Fire Carol II | https://www.bg-wiki.com/ffxi/Fire_Carol_II | 667391 |
| Bgwiki:SongPotency (Carol tables) | https://www.bg-wiki.com/ffxi/Bgwiki:SongPotency | 784307 |

---

## 1. SMN Blood Pact: Ward (party buffs)

The full ward list is Template:WardList (rev 645659). Category:Blood Pact: Ward does not exist on BG Wiki. There is no "Frenzied Howl". Heavenly Strike is a Rage.

General rules (Blood Pact: Ward, rev 752337):
- "Spell potency is fixed and unaffected by [[Summoning Magic Skill]]." "Typically, it is a function of the player's level."
- But Rolling Thunder, Katabatic Blades and Inferno Howl say potency is affected by Summoning Magic skill (conflict; see open questions).
- Job points (Astral Conduit, rev 588437) raise ward **duration** only ("Increase effect duration of Blood Pact: Ward abilities by 1%"). No job point or merit raises ward potency.
- BG Wiki names no gear stat "Blood Pact: Ward potency +". Blood Pact Damage gear is for Rage only. The only gear tie found: Carbuncle's Cuffs add Regen 5/tick with Shining Ruby (Shining Ruby page).
- "Area of Effects are centered on the Avatar and hits all party members within ~14 yalms."

### 1.1 Wards with a stat effect

| Ward (avatar, lvl) | Effect | Exact value / formula | Scales with | Page, rev | Engine stat |
|---|---|---|---|---|---|
| Hastega (Garuda, 48) | Magic haste | "15% (153/1024)" | fixed | Hastega 389682; Attack Speed 782546 | `MagicHaste` (existing) |
| Hastega II (Garuda, 99) | Magic haste | "30% (307/1024)" | fixed | Hastega II 747840 | `MagicHaste` (existing) |
| Crimson Howl (Ifrit, 38) | Attack % | "Attack Boost % = floor( (Summoner Level ÷ 4) + 4.75 ) ÷ 256" (29/256 at 99). "Overwrites and prevents [[Warcry]] and [[Blood Rage]]." Page says "Enhances attacks"; ranged attack not mentioned | Summoner level | Crimson Howl 770125; Warcry 779775 ("Is overwritten and prevented by Crimson Howl") | `AttackPct` (existing) |
| Crystal Blessing (Shiva, 99) | TP Bonus | "Grants a [[TP Bonus]] effect of 250." | fixed | Crystal Blessing 389678 | new `BuffStat.TPBonus` → existing output `TPBonus` |
| Ecliptic Howl (Fenrir, 54) | Accuracy and evasion | Moon-phase table. Acc/Eva pairs: 1/25 (New), 5/21, 9/17, 13/13, 17/9, 21/5, 25/1 (Full). "The total ... will be 26" | moon phase | Ecliptic Howl 533670 | `AccuracyFlat`, `EvasionFlat` (existing) |
| Dream Shroud (Diabolos, 56) | MAB and MDB | Vana'diel-hour table. MAB 13 at 0:00–1:00 down to 1 at 12:00–13:00; MDB = the mirror (1 … 13). Each row sums to 14. Table fits MAB = 13 − min(h, 24 − h), h = hour 0..23 | Vana'diel hour | Dream Shroud 233123 | `MagicAttackBonus`, `MagicDefenseBonus` (existing) |
| Glittering Ruby (Carbuncle, 44) | One random attribute | "Potency is approximately equal to: 3 + floor(Level÷5)" (22 at 99). "Boosts a random stat for each target". "Will overwrite itself if the same stat is chosen" | Level (whose level not stated) | Glittering Ruby 692663 | base stat (STR … CHR), existing |
| Ecliptic Growl (Fenrir, 43) | Attributes | "Bonus is between +1-7 stat based on moon phase." **BG Wiki does not say which attributes or give the moon table.** Does not take stats Glittering Ruby already boosted | moon phase | Ecliptic Growl 734943 | gap |
| Shining Ruby (Carbuncle, 24) | Protect + Shell | Defense "+ about 10% (25/256)", applied to defense after Protect and other buffs. Magic damage taken "about 4% (10/256)" lower. Shares a slot with Rampart < Shining Ruby < Wind's Blessing < One for All | fixed | Shining Ruby 770131 | `DefensePct` (existing); MDT: new stat `MagicDamageTakenPct` (report only) |
| Soothing Current (Leviathan, 99) | Cure received | "Increases healing received from cure effects by 15%." "Does not bypass the 30% cure potency received cap." | fixed | Soothing Current 435979 | `CurePotencyReceivedPct` (existing) |
| Noctoshield (Diabolos, 49) | Phalanx | "a flat -13 damage Phalanx effect that is overwritten by either Phalanx spell" | fixed | Noctoshield 233113; Phalanx (Status) 776952 | new stat `Phalanx` (report only) |
| Earthen Ward (Titan, 46) | Stoneskin | "Potency = 2×Level + 50" | Level (whose not stated) | Earthen Ward 438206 | new stat `Stoneskin` (report only) |
| Wind's Blessing (Siren, 88) | Magic Shield | "Damage Reduction = Siren's MND ÷ 5" (magic only, does not decay). Same slot as Shining Ruby / One for All | Siren's MND (not known to the engine) | Wind's Blessing 730050 | new stat `MagicShield` (report only, caller passes value) |
| Inferno Howl (Ifrit, 88) | Enfire on party | "Formula seems to be 20+TRUNC((Skill-300)/10)" | Summoning Magic skill | Inferno Howl 474084 | new: party enspell (spec 09 excludes "enspell effects received from another player") |
| Rolling Thunder (Ramuh, 31) | Enthunder on party | "Potency is affected by summoning magic skill" — **BG Wiki gives no value** | skill | Rolling Thunder 770126 | gap |
| Katabatic Blades (Siren, 31) | Enaero on party | "similar, if not the same, formula as Rolling Thunder" — **BG Wiki gives no value** | skill | Katabatic Blades 593303 | gap |

### 1.2 Wards with no stat the engine uses (exclude)

| Ward | Effect per BG Wiki | Page, rev |
|---|---|---|
| Frost Armor | Ice Spikes; no value on page | 233111 |
| Lightning Armor | Shock Spikes; no value on page | 432785 |
| Aerial Armor | Blink, "3~4 Shadows" | 233104 |
| Chinook | Aquaveil, "Prevents up to 3 interruptions" | 593305 |
| Fleet Wind | "+20% Movement Speed" | 463695 |
| Earthen Armor | −45% on single hits over 75% max HP | 770127 |
| Heavenward Howl | Endrain 5–15% / Enaspir 1–5% by moon | 272610 |
| Altana's Favor | Arise / Reraise III | 726818 |
| Perfect Defense | Damage reduction by MP left; no numbers. Data files call it a Rage | 770128 |
| Soothing Ruby, Spring Water, Healing Ruby (II), Whispering Wind, Raise II, Reraise II | heals / erase / raise | 776364, 770115 |
| Lunatic Voice, Somnolence, Lunar Cry, Lunar Roar, Slowga, Nightmare, Ultimate Terror, Sleepga, Mewing Lullaby, Bitter Elegy, Eerie Eye, Tidal Roar, Diamond Storm, Shock Squall, Pavor Nocturnus, Pacifying Ruby | enemy-target wards (enfeebles), not party buffs | WardList 645659 |

### 1.3 Avatar's Favor (SMN job ability, party aura) — extra, not asked but same menu

Avatar's Favor (rev 774118): "Effect is granted to any party member within 10' of the Avatar." Potency is a tier 1..15 set by Summoning Magic skill (tiers 1..8: 0~316, 317~381, 382~446, 447~511, 512~574, 575~669, 670~734, 735+) plus "Avatar's Favor +N" gear (tiers 9..15 need gear; Beckoner's Horn +3 = +5 tiers). Max-potency table (`?` = BG Wiki shows {{question}}; `v` = marked {{verification}}):

| Avatar | Effect | Tier 1..15 | Engine stat |
|---|---|---|---|
| Carbuncle | Regen | 12, 14, 16, 18, 20, 21, 24, 26, 27, 28, 29, 30, 31, 32, 33 | `Regen` |
| Cait Sith | MDB | ?, ?, ?, ?, ?, ?, 22, 24, 26, 27, 28, ?, 34, 36, 38 | `MagicDefenseBonus` |
| Ifrit | Double Attack % | 12, ?, 16, 16, 17, 19, 19, 20, 20, 21v, 21v, 22v, 22v, 23v, 23v | `DoubleAttack` |
| Shiva | MAB | 15, 18, 21, 24, 27, 30, 33, 36, 39, 42, 45, 48, 51, 54, 57 | `MagicAttackBonus` |
| Siren | Subtle Blow II | ?, ?, ?, ?, 15, 17, 19, 20, 21, 22, 23, 24, 25, 26, 27 | new `BuffStat.SubtleBlowII` → existing output `SubtleBlowII` |
| Garuda | Evasion | 13, 16, 19, 22, 25, 28, 31, 34, 37, 40, 43, 46, 49, 52, 55 | `EvasionFlat` |
| Titan | Defense | 57, 62, 67, 72, 77, 82, 87, 92, 97, 102, 107, 112, 117, 122, 127 | `DefenseFlat` |
| Ramuh | Critical hit rate % | 12, ?, ?, 18, 19, 21, 21, 22, 22, 23, 23, 24, 24, 25, 25 | `CriticalHitRate` |
| Leviathan | Magic accuracy | only tier 13 = 44; all others ? | `MagicAccuracy` |
| Fenrir | Magic evasion | all ? | gap |
| Diabolos | Refresh | 3, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8, 9v, 9, 10v, 10v | `Refresh` |

"The Avatar does not receive the effects of Favor." Siren's Favor "does not exceed total Subtle Blow Cap" (reference title only).

---

## 2. Bar spells (WHM -ra and RDM/RUN single-target)

| Spell(s) | Effect | Exact value / formula | Scales with | Page, rev | Engine stat |
|---|---|---|---|---|---|
| Barfire/Barblizzard/Baraero/Barstone/Barthunder/Barwater (self) and Barfira/Barblizzara/Baraera/Barstonra/Barthundra/Barwatera (AoE) | Elemental resistance (= magic evasion vs that element) to Fire/Ice/Wind/Earth/Lightning/Water respectively | "Resistance = 40 + floor( Enhancing Magic Skill ÷ 5 )"; "Above 300 skill ... Resistance = 25 + floor( Enhancing Magic Skill ÷ 4 )"; "caps at a base of +150 ... at 500 Enhancing Magic Skill" | Enhancing Magic skill | Category:Barspell 780910 | new stat `ElementalResistance[Element]` (report only) |
| same | WHM Group 1 merit "Barspell Effect" | "+2 Resistance and 2 Magic Defense Bonus ... per merit level for a maximum of 10 Resistance and 10 Magic Defense Bonus". Merit is listed on the -ra pages (Barfira: "+2 resistance and MDB per merit level") | merits 0..5 | Category:Barspell 780910; Barfira 727289 | resistance: as above; MDB: new stat `BarElementMagicDefenseBonus` (report only) |
| same | WHM job points "Bar Spell Effect" | "Increase effect resistance by 2." per rank → "+40" at 20 | JP 0..20 (main WHM) | Job Points 781447; Category:Barspell 780910 | `ElementalResistance` |
| same | Gear, resistance | Shedir Seraweels +15; Cleric's Pantaloons +20 / +1 +22 / +2 +25; Piety Pantaloons +27 / +1 +30 / +2 +33 / +3 +36 | gear | Category:Barspell 780910 | `ElementalResistance` |
| same | Gear, MDB | Blessed Bliaut, Blessed Bliaut +1, Beneficus: MDB +5. With Afflatus Solace: Orison Bliaut +1 +5, +2 +10; Ebers Bliaut +12, +1 +14, +2 +16, +3 +18 | gear | Category:Barspell 780910 | `BarElementMagicDefenseBonus` |
| Barstatus (Baramnesia, Barvira, Barparalyze, Barsilence, Barpetrify, Barpoison, Barblind, Barsleep, and -ra) | Status resistance only | self +30, AoE +20; Sroda Necklace +20 | fixed | Category:Barspell 780910 | no stat: exclude |

Rules (Category:Barspell): "Only one spell from each category can be active at once." "Self-target Barspells will always overwrite AoE Barspells, but not vice-versa." "Barspells will overwrite themselves regardless of potency." Resist page (773885): "Each point of elemental resistance ... corresponds to 1 point of magic evasion for that element."

BG Wiki does not say whether the bar-spell MDB is for all magic or only the barred element.

---

## 3. WHM Auspice

| Effect | Exact value | Who gets it | Scales with | Page, rev | Engine stat |
|---|---|---|---|---|---|
| Subtle Blow | "Grants all players [[Subtle Blow]] +10. This counts towards the cap of +50 Subtle Blow I." | party in AoE (10') | gear on the caster: Orison Duckbills +1 +5, +2 +10; Ebers Duckbills +13, +1 +15, +2 +17, +3 +19 ("Increases Subtle Blow granted by N") | Auspice 707548 | `SubtleBlow` (existing) |
| Light additional damage (Enlight effect) | "the caster (but not party members) will deal additional light damage on melee attacks". "The Enlight effect only triggers on the first swing of each attack round." "Damage determined by enhancing skill, calculated on hit." **BG Wiki gives no damage formula.** | **caster only**, only under Afflatus Misery | Enhancing skill; JP "Afflatus Misery Effect" +1 damage per rank | Auspice 707548; Afflatus Misery 777245; Job Points 781447 | gap |
| Accuracy after a miss | "cumulative physical accuracy bonus with each missed attack". "Caps at +30 Accuracy." "Approximately 10 Accuracy per missed attack round." JP: +1 to the bonus per rank | caster only, Afflatus Misery | misses; JP | Auspice 707548; Afflatus Misery 777245 | conditional; exclude |

Overwrite rules (Auspice): "Auspice overwrites and is overwritten by tier 1 [[Enspell]]s." "Tier 2 [[Enspell]]s overwrite and prevent the application of Auspice." The task brief said party melee get the light damage; BG Wiki says the caster only.

---

## 4. RUN abilities: which are party-wide

Rune elements (Category:Rune 760726). Resistance granted / additional-effect element:
Lux dark/light; Tenebrae light/dark; Unda fire/water; Ignis ice/fire; Gelus wind/ice; Flabra earth/wind; Tellus lightning/earth; Sulpor water/lightning. Max runes: 1 (lvl 1), 2 (35), 3 (65).

| Ability | Party-wide? | Effect | Exact value | Scales with | Page, rev | Engine stat |
|---|---|---|---|---|---|---|
| Valiance (lvl 50) | **Yes** ("for party members within area of effect", 14.0' radius) | Elemental damage taken | "Gives -15% [[SDT]] per [[Rune]] for the related elements." "This term is multiplicative with [[Magic Damage Taken]]." Merit: "Increases damage reduction by 1% per merit level per Rune" (Community RUN Guide: "from 15% to 20% per rune", "not counted as MDT") | runes held (1..3), merits 0..5 | Valiance 588541; Community Rune Fencer Guide 784417 | new stat `ElementalDamageTakenPct[Element]` (report only) |
| Vallation (lvl 10) | No (self) | same as Valiance | −15% per rune, +1% per merit | runes, merits | Vallation 588540 | — |
| Pflug | No (self; no party wording) | Status resistance | 15% per rune (10% as sub), + merits, + Runeist Bottes | runes | Pflug 698590 | no stat: exclude |
| Battuta | No (self) | Parry +40% (56% at 5 merits), counter damage | — | merits | Battuta 707559 | exclude |
| Liement | No (self); "With [[Epeolatry]], Liement becomes a 10' party-AOE" | Absorb elemental damage | 1 rune 100%, 2 runes 115%, 3 runes 130% | runes; Epeolatry for party | Liement 783474 | exclude (absorb is not a stat). Overwrites and prevents Vallation/Valiance |
| Embolden | No (self): "for spells cast on yourself" | Enhancing magic potency on self | "+50%" (to "70% via Job Points", +1% per JP), duration −50%. "(base buff*embolden bonus)+gear bonuses" | JP 0..20 | Embolden 588545; Job Points 781447 | open (does not say which enhancing spells' potencies the engine should scale) |
| One for All (lvl 95) | **Yes** (10' radius) | Magic Shield | "Magic Damage Reduction = Affected Player's Maximum HP × 0.2". Same slot: Rampart < Shining Ruby < Wind's Blessing < One for All | target's max HP | One for All 692916 | new stat `MagicShield` (report only) |
| Elemental Sforzo | No (self) | Magic immunity | — | — | Elemental Sforzo 677480 | exclude |
| Runes themselves | No (self) | Elemental resistance per rune | "Floor((49 × Level ÷ 99) + 5.5) + (2~10 merits) + (1~20 JP)" | RUN level, merits, JP | Category:Rune 760726; Ignis 725247 | self only; out of party scope |
| Gambit, Rayke | — | enemy debuffs | see §5 | | | |

---

## 5. Enemy debuffs

| Debuff | Effect | Exact value | Scales with | Page, rev | Engine |
|---|---|---|---|---|---|
| Gambit (RUN 70) | Enemy elemental damage taken up | "Increases damage taken of the appropriate element(s) by 10% per rune consumed." Example: "Gambit increases dark damage by 30% when used with three Tenebrae runes." So the element is the rune's **additional-effect** element (Tenebrae → dark). "Expends all runes harbored". Category:Rune: "Magic damage increase and element of damage increase." Merits: recast only. JP and Runeist Mitons: duration only | runes consumed (1..3) | Gambit 588548; Category:Rune 760726; Runeist Mitons 685129, +3 738799 | new `EnemyStats` output `ElementalDamageTakenPercent[Element]`. BG Wiki does not say how it combines with Magic Damage Taken (TMDA) |
| Rayke (RUN merit) | Enemy elemental resistance **rank** down | "Enemy resistance ranks will fall 1 tier per rune harbored". "Ignis lowers fire resistance, Sulpor lowers thunder resistance" (the additional-effect element). Ranks: 150, 130, 115, 100, 85, 70, 60, 50, 40, 30, 25, 20, 15, 10, 5. "All methods that lower resistance ranks cannot bring them lower than 150%." "It is not possible to lower a target's elemental resistance from the highest rank of 5% via Rayke or skillchains." Rank is "a multiplier to the monsters base Magic Evasion stat" and also changes skillchain damage, the MB bonus and the forced 1/2 resist at ≤ 50%. "Rayke has no effect on negative status ranks" (Resist references). Merits: duration only | runes harbored | Rayke 754312; Resist 773885 | Specs 05/08/09 already take `ResistanceRankPercent` as a caller input. New: report rank steps down per element |
| Tomahawk (WAR merit) | Enemy damage-type resistance down | "If enemy has a resistance to a certain type of damage this ability will reduce it by 25% (from 50% to 37%, 25% to 18%, etc.)." Includes "100% weapon immunities ... to a 75% resistance" and "resistances to magic and breath damage". "This however has no bearing on elemental resistance, meva, or resistance ranks." Gear (Warrior's Calligae +2, Agoge Calligae +0..+3): "Additional 1% reduction to special weapon resistance per merit level." Merits otherwise add duration only | gear × merits 1..5 | Tomahawk (Ability) 763723 | No engine input holds damage-type resistance (Damage Type 781768 lists Blunt / Slashing / Piercing, with H2H and Ranged split out). New input and output needed; report only |

Tomahawk does raise physical damage dealt, but only against an enemy that has a damage-type resistance (it shrinks that resistance by a quarter). Against an enemy with no resistance it does nothing per this page.

---

## 6. BRD Carols

| Songs | Effect | Exact value | Scales with | Page, rev | Engine stat |
|---|---|---|---|---|---|
| Fire/Ice/Wind/Earth/Lightning/Water/Light/Dark Carol (tier I, BRD 44) | Elemental resistance to the named element | Carol+0..+9: 80, 88, 96, 104, 112, 120, 128, 136, 144, 152 (same for all 8). Skill cap 435~900. "Every Carol +1 ... increases song duration and potency by 10%." "Soul Voice doubles the potency". Marcato "increases potency by 50%" ("228 ... with +9") | Carol+ (max +9), Soul Voice, Marcato | Category:Carol 778414; Fire Carol 667383; Bgwiki:SongPotency 784307 | new stat `ElementalResistance[Element]` (report only) |
| … Carol II (tier II, BRD 90) | Elemental resistance + Nullification | Resistance 100 at every Carol+ 0..+9. Nullification 15%, 16%, 18%, 19%, 21%, 22%, 24%, 25%, 26%, 27% for +0..+9. Soul Voice doubles and Marcato ×1.5 the **Nullification chance**; cap "believed to be 40%". BG Wiki says nothing about SV/Marcato on tier II resistance | Carol+ | Category:Carol 778414; Fire Carol II 667391; Bgwiki:SongPotency 784307 | `ElementalResistance`; new stat `ElementalNullifyPct[Element]` (report only) |

"These spells do stack, so stacking Fire Carol and Fire Carol II would give the best protection" (Category:Carol). Carols give **no** base stat on BG Wiki; no gear adds a base stat to Carols. Category:Carol text says tier II "+1 ... increases ... the Nullification chance by 1%", but the table steps are 1–2%. Use the table.

---

## 7. Draft errata — 02-buffs.md §9 (continue after B8)

| # | Section | Correction | BG Wiki |
|---|---|---|---|
| B9 | §2, §7 | New input `BloodPacts: IReadOnlyList<BloodPactBuff>` (default empty). `public sealed record BloodPactBuff(BloodPactId Pact, int Level = 99, int Potency = 0, BaseStat? Stat = null)`. `public enum BloodPactId { Hastega, HastegaII, CrimsonHowl, CrystalBlessing, EclipticHowl, DreamShroud, GlitteringRuby, ShiningRuby, SoothingCurrent, Noctoshield, EarthenWard, WindsBlessing, InfernoHowl }`. `Level` is the summoner's level, 1..99 (main 99, or the SMN sub level). `Potency` and `Stat` are pact-specific (B11–B15) and must be 0 / null for pacts that do not use them, else `ArgumentException`. Each pact at most once (as B5). Ward potency is not raised by job points or merits (Astral Conduit job points are duration only), so there are no merit/JP fields. | [Blood Pact: Ward] rev 752337, [Template:WardList] rev 645659, [Astral Conduit] rev 588437 |
| B10 | §3.4, §4 item 10 | Hastega: `MagicHaste` +153/1024 ("15% (153/1024)"). Hastega II: `MagicHaste` +307/1024. Both give the "Haste" status, so treat them as the same status as the §2.4 `Haste` field: if `Haste` ≠ None and a Hastega is also selected, only the larger /1024 value applies (assumption: BG Wiki does not state the overwrite). They count in the MagicHaste category (cap 448). | [Hastega] rev 389682, [Hastega II] rev 747840, [Attack Speed] rev 782546 |
| B11 | §3.7, §2.8 | Crimson Howl: `AttackPct` + floor(L/4 + 4.75)/256, L = `Level` (29/256 at 99). Melee attack only: the page does not mention ranged attack (same reading as Last Resort). It "Overwrites and prevents Warcry and Blood Rage": Crimson Howl with Warcry or Blood Rage in one selection is `ArgumentException`. | [Crimson Howl] rev 770125, [Warcry] rev 779775 |
| B12 | §3, §7 | Crystal Blessing: TP Bonus +250. Add `BuffStat.TPBonus`; spec 01 adds it to the existing `TPBonus` output. | [Crystal Blessing] rev 389678 |
| B13 | §3 | Ecliptic Howl: `Potency` = the accuracy part, one of {1, 5, 9, 13, 17, 21, 25} (else `ArgumentException`); `AccuracyFlat` + Potency and `EvasionFlat` + (26 − Potency). Melee accuracy only (the page says "accuracy"; ranged not mentioned). `Potency` is required: 0 is `ArgumentException`. | [Ecliptic Howl] rev 533670 |
| B14 | §3 | Dream Shroud: `Potency` = MAB, 1..13 (required); `MagicAttackBonus` + Potency and `MagicDefenseBonus` + (14 − Potency). From the hour table, MAB = 13 − min(h, 24 − h) for the Vana'diel hour h (0..23) the pact was used; the UI may offer the hour and convert. | [Dream Shroud] rev 233123 |
| B15 | §3, §4 | Glittering Ruby: `Stat` (required) gets + (3 + floor(L/5)) (22 at 99; BG Wiki: "approximately"). It adds to Etudes, Boost/Gain, storms, Geo bubbles and food on the same stat (§4 item 8; assumption, different statuses). Ecliptic Growl is **not** added: BG Wiki gives no attribute list and no moon table ("+1-7 stat based on moon phase"). | [Glittering Ruby] rev 692663, [Ecliptic Growl] rev 734943 |
| B16 | §3, §4, §7 | Shining Ruby: `DefensePct` + 25/256 (step 4, so it applies to defense that already includes flat buffs). Its magic damage taken −10/256 is reported in `BuffEffects` as new stat `MagicDamageTakenPct` (−10/256) and is **not** applied to spec 01's `MagicDamageTaken` (as B3). New §4 rule: Shining Ruby, Wind's Blessing (B18) and One for All (B22) share one slot, priority Shining Ruby < Wind's Blessing < One for All; if more than one is selected only the highest priority applies. | [Shining Ruby] rev 770131, [Wind's Blessing] rev 730050, [One for All] rev 692916 |
| B17 | §3 | Soothing Current: `CurePotencyReceivedPct` + 15. It "Does not bypass the 30% cure potency received cap" (spec 01 keeps its cap). | [Soothing Current] rev 435979 |
| B18 | §3, §7 | Report-only pacts (new stats in `BuffEffects`, not applied to any output, as B3/B4): Noctoshield → `Phalanx` 13 ("flat -13"; overwritten by the Phalanx spell). Earthen Ward → `Stoneskin` 2 × L + 50. Wind's Blessing → `MagicShield` = `Potency`, where the caller passes Siren's MND ÷ 5 (engine has no avatar stats; `Potency` ≥ 1 required). Inferno Howl → `PartyEnspell` (Fire, base 20 + trunc((S − 300)/10)), S = summoning skill passed in `Potency` (≥ 300); spec 09 does not model enspells from another player, so it is not applied to damage. | [Noctoshield] rev 233113, [Earthen Ward] rev 438206, [Wind's Blessing] rev 730050, [Inferno Howl] rev 474084 |
| B19 | §3.7 Excluded | Add to Excluded (no stat, or BG Wiki gives no value): Ecliptic Growl, Rolling Thunder, Katabatic Blades (no enspell value), Frost Armor, Lightning Armor (no spikes value), Aerial Armor, Chinook, Fleet Wind, Earthen Armor, Heavenward Howl, Altana's Favor, Perfect Defense, all healing/raise wards, and all enemy-target wards. | [Template:WardList] rev 645659 and each page in research §1.2 |
| B20 | §2, §3, §7 | Optional: new input `AvatarsFavor: AvatarFavorBuff?` = `(Avatar Avatar, int Tier)`, `Avatar` ∈ {Carbuncle, CaitSith, Ifrit, Shiva, Siren, Garuda, Titan, Ramuh, Leviathan, Diabolos}, `Tier` 1..15. Values come from the Avatar's Favor max-potency table (research §1.3) into `Regen`, `MagicDefenseBonus`, `DoubleAttack`, `MagicAttackBonus`, new `SubtleBlowII`, `EvasionFlat`, `DefenseFlat`, `CriticalHitRate`, `MagicAccuracy`, `Refresh`. A tier whose cell is "?" on BG Wiki is `ArgumentException` (no value). Fenrir is excluded (no values). Add `BuffStat.SubtleBlowII`; spec 01 adds it to `SubtleBlowII`. | [Avatar's Favor] rev 774118 |
| B21 | §2.4, §3.4, §7 | New input `BarElement: BarElementBuff?` = `(Element Element, BarSource Source, int EnhancingSkill = 500, int MeritLevels = 0, int JobPointLevels = 0, int GearResistance = 0, int GearMagicDefenseBonus = 0)`, `Element` ∈ Fire, Ice, Wind, Earth, Lightning, Water; `enum BarSource { Self, Party }` (Self = Barfire etc., Party = Barfira etc.). Base = 40 + floor(skill/5) for skill ≤ 300, else 25 + floor(skill/4), max 150. Resistance = base + 2 × merits + 2 × JP + `GearResistance` (merits 0..5 and JP 0..20; merits only with `Party`, as the merit sits on the -ra pages). Report as new `ElementalResistance[Element]`, not applied to `MagicEvasion` (the engine has no per-element magic evasion). Report 2 × merits + `GearMagicDefenseBonus` as new `BarElementMagicDefenseBonus`, not applied to `MagicDefenseBonus` (BG Wiki does not say if it is general or for that element). One bar-element at a time (one field). Bar-status spells: excluded (status resistance only). | [Category:Barspell] rev 780910, [Barfira] rev 727289, [Job Points] rev 781447, [Resist] rev 773885 |
| B22 | §3.7, §7 | Auspice: new input `Auspice: AuspiceBuff?` = `(int SubtleBlowGear = 0)`, gear 0..19 (Orison Duckbills +1 5, +2 10; Ebers Duckbills 13/15/17/19). `SubtleBlow` + 10 + gear; it counts toward spec 01's Subtle Blow I cap (50). The light additional damage and the accuracy-after-miss bonus go to the **caster only** under Afflatus Misery and BG Wiki gives no damage formula: excluded. Note for spec 09: Auspice and tier I enspells overwrite each other; tier II enspells prevent Auspice. | [Auspice] rev 707548, [Afflatus Misery] rev 777245 |
| B23 | §3.7, §7 | Valiance (party) and One for All (party). Remove Valiance from §3.7 Excluded. New input `Valiance: RuneBuff?` = `(IReadOnlyList<Rune> Runes, int MeritLevels = 0)`, 1..3 runes, merits 0..5; `enum Rune { Ignis, Gelus, Flabra, Tellus, Sulpor, Unda, Lux, Tenebrae }`. For each rune, the rune's **resistance** element gets −(15 + merits)% elemental damage taken (Ignis → ice, Gelus → wind, Flabra → earth, Tellus → lightning, Sulpor → water, Unda → fire, Lux → dark, Tenebrae → light). Report as new `ElementalDamageTakenPct[Element]`; not applied (multiplicative with MDT per BG Wiki). New input `OneForAll: bool`: report `MagicShield` = 0.2 × the player's maximum HP; spec 01 has only bonus HP, so report the factor 0.2 (`MagicShieldMaxHpFactor`), not a number. Slot rule: B16. Vallation, Pflug, Battuta, Liement, Embolden, Elemental Sforzo and runes are self-only: not in the party menu. | [Valiance] rev 588541, [One for All] rev 692916, [Category:Rune] rev 760726, [Community Rune Fencer Guide] rev 784417 |
| B24 | §3.1, §2.1, §7 | Carols are now in scope as report-only. Remove "Carols (elemental resistance) ... out of scope" from §3.1. Add 16 `SongId`s: `FireCarol … DarkCarol`, `FireCarolII … DarkCarolII` (B1's 42 becomes 58). Family Carol, Song+ max 9, no merits/JP. Tier I resistance = 80 × (10 + SongBonus)/10 (table 80 … 152), then Soul Voice × 2 or Marcato × 3/2 floored (228 at +9 Marcato). Tier II: resistance 100 at every Song+ (SV/Marcato not applied: BG Wiki silent); nullification table 15, 16, 18, 19, 21, 22, 24, 25, 26, 27 (%) for +0..+9, × 2 (SV) or × 3/2 (Marcato), cap 40. Report `ElementalResistance[Element]` (adds to B21) and new `ElementalNullifyPct[Element]`; neither is applied. Carols count toward the 12 song + roll slots (§2.8). Carol I and Carol II of one element stack (Category:Carol). | [Category:Carol] rev 778414, [Fire Carol] rev 667383, [Fire Carol II] rev 667391, [Bgwiki:SongPotency] rev 784307 |
| B25 | §7 | `BuffEffects` gains report-only members: `ElementalResistance: IReadOnlyDictionary<Element,int>`, `ElementalNullifyPct: IReadOnlyDictionary<Element,decimal>`, `ElementalDamageTakenPct: IReadOnlyDictionary<Element,int>`, `BarElementMagicDefenseBonus: int`, `MagicDamageTakenPct: decimal`, `Phalanx: int`, `Stoneskin: int`, `MagicShield: int`, `MagicShieldMaxHpFactor: decimal`, `PartyEnspell: (Element, int)?`. `BuffStat` gains applied members `TPBonus`, `SubtleBlowII`. `BuffEffects.None` keeps every new member empty/0/null, so `BuffSelection.None` still equals spec 01's buff-free numbers. | — |
| B26 | §4 | New stacking rules. (a) Crimson Howl excludes Warcry and Blood Rage (B11). (b) Hastega/Hastega II and the Haste field are one status, larger applies (B10). (c) Shining Ruby / Wind's Blessing / One for All: one slot, priority (B16). (d) Glittering Ruby on a stat adds to other buffs on it (B15). (e) Elemental resistance from a bar spell and from Carols of the same element add (different statuses); Carol I + Carol II of one element add; the same Carol from two bards: higher only (as item 1). (f) Everything else in B9–B24 adds to existing buffs on the same stat (e.g. Ecliptic Howl + Madrigal on accuracy; Dream Shroud + food MAB; Auspice + gear Subtle Blow under spec 01's cap). | [Crimson Howl] rev 770125, [Shining Ruby] rev 770131, [Category:Carol] rev 778414, [Category:Barspell] rev 780910 |

## 8. Draft errata — 03-enemy.md §9 (continue after N4)

| # | Section | Correction | BG Wiki |
|---|---|---|---|
| N5 | §2.2, §7.2, §7.3 | Add `public enum Rune { Ignis, Gelus, Flabra, Tellus, Sulpor, Unda, Lux, Tenebrae }` with each rune's **additional-effect** element: Ignis fire, Gelus ice, Flabra wind, Tellus earth, Sulpor lightning, Unda water, Lux light, Tenebrae dark. Used by N6 and N7. | [Category:Rune] rev 760726 |
| N6 | §3, §7.3, §7.4 | Gambit. New `DebuffSelection.Gambit: IReadOnlyList<Rune>` (default empty, 0..3 runes, repeats allowed; more than 3 is `ArgumentOutOfRangeException`). New `EnemyStats.ElementalDamageTakenPercent: IReadOnlyDictionary<Element,int>` = +10 per Gambit rune of that element (three Tenebrae → dark +30). It does **not** change `MagicDamageTakenPercent`, magic evasion, MDB or rank. Specs 05/08/09 do not use it yet; a later erratum there decides how it multiplies. One Gambit at a time (one list). | [Gambit] rev 588548, [Category:Rune] rev 760726 |
| N7 | §3, §7.3, §7.4 | Rayke. New `DebuffSelection.Rayke: IReadOnlyList<Rune>` (0..3, repeats allowed). New `EnemyStats.ResistanceRankStepsDown: IReadOnlyDictionary<Element,int>` = number of Rayke runes of that element. New helper `EnemyCalculator.LowerRank(int rankPercent, int steps)`: move `steps` places toward 150 on the ladder 5, 10, 15, 20, 25, 30, 40, 50, 60, 70, 85, 100, 115, 130, 150; never past 150; a rank of 5 does not move. The caller passes the lowered rank as `ResistanceRankPercent` to specs 05/08/09 (it then changes MEVA, RRR and the MB bonus there). Rayke does not change base `MagicEvasion`, MDB or negative-status ranks. Gambit and Rayke both spend runes, so a selection with both from one RUN is the caller's concern (not validated). | [Rayke] rev 754312, [Resist] rev 773885 |
| N8 | §3.6, §3, §7.3, §7.4 | Tomahawk is no longer excluded. New `DebuffSelection.Tomahawk: bool` and `TomahawkGearMerits: int` (0..5; the merits counted by Warrior's Calligae +2 / Agoge Calligae; must be 0 unless `Tomahawk`). New `EnemyStats.DamageTypeResistanceReductionPercent: int` = 25 + `TomahawkGearMerits` when Tomahawk is on, else 0. Meaning: each damage-type resistance the enemy has (physical types, magic, breath) is cut by that percent of itself ("from 50% to 37%, 25% to 18%"). Report only: the engine has no enemy damage-type resistance input, so physical damage does not change until a later spec adds per-type resistance (Blunt, Slashing, Piercing, Hand-to-Hand, Ranged). It has "no bearing on elemental resistance, meva, or resistance ranks". | [Tomahawk (Ability)] rev 763723, [Damage Type] rev 781768 |

---

## 9. Open questions (BG Wiki unclear or silent)

1. **Ward potency vs skill.** Blood Pact: Ward says potency is "unaffected by Summoning Magic Skill", but Rolling Thunder, Katabatic Blades and Inferno Howl say potency grows with skill. And "Level" in Glittering Ruby / Earthen Ward is not said to be the summoner's or the avatar's.
2. **Ecliptic Growl**: which attributes, and the moon-phase table. BG Wiki gives only "+1-7".
3. **Rolling Thunder / Katabatic Blades**: no damage value. Inferno Howl's formula is "seems to be".
4. **Hastega vs Haste/Haste II**: same status (overwrite) or not? BG Wiki only says Hastega gives "the effect of Haste".
5. **Crimson Howl and Ecliptic Howl on ranged** attack/accuracy: not stated.
6. **Glittering Ruby**: can two Rubies on different stats coexist on one player (the "random" note implies yes)?
7. **Bar-spell MDB** (merits, Blessed Bliaut, Ebers Bliaut): all magic or only the barred element?
8. **Auspice**: BG Wiki says the light damage is caster-only (brief said party melee). No damage formula ("determined by enhancing skill").
9. **Valiance element**: drafted as the rune's resistance element (as runes' "Resistance" column); BG Wiki only says "related elements".
10. **Gambit vs Magic Damage Taken**: additive or multiplicative with the enemy's MDT in TMDA? Does it also raise skillchain or physical-elemental damage?
11. **Rayke + skillchain** on the same element: do their tier drops add? (Both are on Resist, no rule given.)
12. **Tomahawk gear**: is the extra 1% per merit absolute (25 → 30) or relative? Rounding of "37%" / "18%" (looks like floor of 37.5 / 18.75).
13. **Carol II with Soul Voice/Marcato**: BG Wiki only says nullification is multiplied; resistance stays 100? Tier II per-+1 text (1%) disagrees with the table (1–2% steps); draft uses the table.
14. **Avatar's Favor**: many cells are "?" or "verification"; several SMNs' favors at once is not covered.
15. **Embolden**: self-only, ×1.5 (to ×1.7 with JP) on enhancing potency, but which buffs the engine should scale (Haste? Boost? bar spells?) is not listed.
