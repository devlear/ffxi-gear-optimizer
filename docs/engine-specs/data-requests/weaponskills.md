# Data request: weapon skills

**Output:** `data/rebuilt/weaponskills.json`
**Source:** BG Wiki only (https://www.bg-wiki.com). Follow `BRIEF.md`.
**List built:** 2026-12-01 from `Category:Weapon_Skills` (308 members), split by the weapon-type categories (`Category:Hand-to-Hand` ... `Category:Marksmanship`).

## How to read a page

Use the MediaWiki API, one page at a time, with pauses between calls. BG Wiki rate-limits fast clients (HTTP 429 / Cloudflare 1015). Wait a minute and retry if that happens.

```
https://www.bg-wiki.com/api.php?action=parse&page=<Page_Title>&prop=wikitext|revid|categories&format=json
```

Every player WS page uses the `{{Standard WS}}` template. Its fields map onto this request as follows:

| Template field | Use |
|---|---|
| `type` | `weaponType` (must match the group the WS is listed under below) |
| `class` | `kind` (`Physical`, `Magical`, `Hybrid`; `None` for non-damaging WSs, see rules) |
| `element` | `element` |
| `dstat`, `cap` | `magical.dstat` |
| `tpmod` | what TP changes: `fTP` means "damage varies with TP"; anything else means an `effects` entry |
| `fTP` | the constant fTP when `tpmod` is not `fTP` |
| `100TP` / `200TP` / `300TP` | values at 1000 / 2000 / 3000 TP (BG Wiki writes TP/10) |
| `statmod` | `wsc` |
| `atkmod` | a fixed attack modifier (an `effects` entry) |
| `sc1` / `sc2` / `sc3` | `skillchain`, in that order |
| `description` | hit count ("two hits", "fourfold attack", "comprised of eight hits") |
| `notes`, Merit WS template, categories | fTP replication, merit/upgrade WSC changes, equipment bonuses |

A WS is **fTP replicating** when its page is in `Category:fTP Replicating WS` or its notes say so. Otherwise only the first hit gets the fTP and later hits use 1.0.

## 1. The weapon skills

224 player weapon skills: 17 Hand-to-Hand, 18 Dagger, 20 Sword, 15 Great Sword, 15 Axe, 16 Great Axe, 15 Scythe, 16 Polearm, 15 Katana, 16 Great Katana, 18 Club, 17 Staff, 12 Archery, 14 Marksmanship.

Each line is the WS name and its BG Wiki page title. The page title is also the URL path: `https://www.bg-wiki.com/ffxi/<Page_Title>`. The category tags show where to look harder: `merit` means the WSC changes with merits, `fTP-replicating` means `ftpReplicates` should be true, `elemental` means magical or hybrid, and `info-needed` means the page itself says some data is missing.

Relic, mythic, empyrean, aeonic, prime, and merit WSs are included. Each one has its own page, for example Final Heaven, Leaden Salute, Ukko's Fury, Dimidiation, Maru Kala and Shijin Spiral.

### Hand-to-Hand (17)

- Ascetic's Fury — page `Ascetic's_Fury` — page categories: fTP-replicating
- Asuran Fists — page `Asuran_Fists` — page categories: fTP-replicating, info-needed
- Backhand Blow — page `Backhand_Blow` — page categories: fTP-replicating, info-needed
- Combo — page `Combo` — page categories: fTP-replicating
- Dragon Blow — page `Dragon_Blow`
- Dragon Kick — page `Dragon_Kick` — page categories: fTP-replicating
- Final Heaven — page `Final_Heaven`
- Howling Fist — page `Howling_Fist` — page categories: fTP-replicating
- Maru Kala — page `Maru_Kala` — page categories: info-needed
- One Inch Punch — page `One_Inch_Punch` — page categories: fTP-replicating
- Raging Fists — page `Raging_Fists` — page categories: fTP-replicating
- Shijin Spiral — page `Shijin_Spiral` — page categories: merit, fTP-replicating, info-needed
- Shoulder Tackle — page `Shoulder_Tackle` — page categories: fTP-replicating, info-needed
- Spinning Attack — page `Spinning_Attack` — page categories: fTP-replicating
- Stringing Pummel — page `Stringing_Pummel` — page categories: fTP-replicating, info-needed
- Tornado Kick — page `Tornado_Kick` — page categories: fTP-replicating
- Victory Smite — page `Victory_Smite` — page categories: fTP-replicating

### Dagger (18)

- Aeolian Edge — page `Aeolian_Edge` — page categories: elemental
- Cyclone — page `Cyclone` — page categories: elemental
- Dancing Edge — page `Dancing_Edge` — page categories: fTP-replicating, info-needed
- Energy Drain — page `Energy_Drain` — page categories: elemental
- Energy Steal — page `Energy_Steal` — page categories: elemental
- Evisceration — page `Evisceration`
- Exenterator — page `Exenterator` — page categories: merit
- Gust Slash — page `Gust_Slash` — page categories: elemental
- Mandalic Stab — page `Mandalic_Stab`
- Mercy Stroke — page `Mercy_Stroke`
- Mordant Rime — page `Mordant_Rime` — page categories: info-needed
- Pyrrhic Kleos — page `Pyrrhic_Kleos`
- Rudra's Storm — page `Rudra's_Storm`
- Ruthless Stroke — page `Ruthless_Stroke` — page categories: info-needed
- Shadowstitch — page `Shadowstitch` — page categories: info-needed
- Shark Bite — page `Shark_Bite`
- Viper Bite — page `Viper_Bite`
- Wasp Sting — page `Wasp_Sting`

### Sword (20)

- Atonement — page `Atonement` — page categories: elemental
- Burning Blade — page `Burning_Blade` — page categories: elemental
- Chant du Cygne — page `Chant_du_Cygne`
- Circle Blade — page `Circle_Blade`
- Death Blossom — page `Death_Blossom` — page categories: info-needed
- Expiacion — page `Expiacion`
- Fast Blade — page `Fast_Blade`
- Fast Blade II — page `Fast_Blade_II`
- Flat Blade — page `Flat_Blade` — page categories: info-needed
- Imperator — page `Imperator` — page categories: info-needed
- Knights of Round — page `Knights_of_Round`
- Red Lotus Blade — page `Red_Lotus_Blade` — page categories: elemental
- Requiescat — page `Requiescat` — page categories: merit
- Sanguine Blade — page `Sanguine_Blade` — page categories: elemental
- Savage Blade — page `Savage_Blade`
- Seraph Blade — page `Seraph_Blade` — page categories: elemental
- Shining Blade — page `Shining_Blade` — page categories: elemental
- Spirits Within — page `Spirits_Within` — page categories: elemental
- Swift Blade — page `Swift_Blade` — page categories: info-needed
- Vorpal Blade — page `Vorpal_Blade` — page categories: info-needed

### Great Sword (15)

- Crescent Moon — page `Crescent_Moon`
- Dimidiation — page `Dimidiation`
- Fimbulvetr — page `Fimbulvetr`
- Freezebite — page `Freezebite` — page categories: elemental
- Frostbite — page `Frostbite` — page categories: elemental
- Ground Strike — page `Ground_Strike`
- Hard Slash — page `Hard_Slash`
- Herculean Slash — page `Herculean_Slash` — page categories: elemental
- Power Slash — page `Power_Slash` — page categories: info-needed
- Resolution — page `Resolution` — page categories: merit
- Scourge — page `Scourge`
- Shockwave — page `Shockwave`
- Sickle Moon — page `Sickle_Moon`
- Spinning Slash — page `Spinning_Slash`
- Torcleaver — page `Torcleaver`

### Axe (15)

- Avalanche Axe — page `Avalanche_Axe`
- Blitz — page `Blitz`
- Bora Axe — page `Bora_Axe` — page categories: info-needed
- Calamity — page `Calamity`
- Cloudsplitter — page `Cloudsplitter` — page categories: elemental
- Decimation — page `Decimation` — page categories: fTP-replicating, info-needed
- Gale Axe — page `Gale_Axe`
- Mistral Axe — page `Mistral_Axe`
- Onslaught — page `Onslaught`
- Primal Rend — page `Primal_Rend` — page categories: elemental
- Raging Axe — page `Raging_Axe`
- Rampage — page `Rampage` — page categories: info-needed
- Ruinator — page `Ruinator` — page categories: merit, info-needed
- Smash Axe — page `Smash_Axe` — page categories: info-needed
- Spinning Axe — page `Spinning_Axe`

### Great Axe (16)

- Armor Break — page `Armor_Break`
- Disaster — page `Disaster` — page categories: info-needed
- Fell Cleave — page `Fell_Cleave`
- Full Break — page `Full_Break`
- Iron Tempest — page `Iron_Tempest`
- Keen Edge — page `Keen_Edge` — page categories: info-needed
- King's Justice — page `King's_Justice`
- Metatron Torment — page `Metatron_Torment`
- Raging Rush — page `Raging_Rush`
- Shield Break — page `Shield_Break`
- Soturi's Fury — page `Soturi's_Fury`
- Steel Cyclone — page `Steel_Cyclone`
- Sturmwind — page `Sturmwind`
- Ukko's Fury — page `Ukko's_Fury` — page categories: info-needed
- Upheaval — page `Upheaval` — page categories: merit
- Weapon Break — page `Weapon_Break`

### Scythe (15)

- Catastrophe — page `Catastrophe`
- Cross Reaper — page `Cross_Reaper`
- Dark Harvest — page `Dark_Harvest` — page categories: elemental
- Entropy — page `Entropy` — page categories: merit
- Guillotine — page `Guillotine`
- Infernal Scythe — page `Infernal_Scythe` — page categories: elemental
- Insurgency — page `Insurgency`
- Nightmare Scythe — page `Nightmare_Scythe`
- Origin — page `Origin`
- Quietus — page `Quietus`
- Shadow of Death — page `Shadow_of_Death` — page categories: elemental
- Slice — page `Slice`
- Spinning Scythe — page `Spinning_Scythe`
- Spiral Hell — page `Spiral_Hell`
- Vorpal Scythe — page `Vorpal_Scythe` — page categories: info-needed

### Polearm (16)

- Camlann's Torment — page `Camlann's_Torment`
- Celidon's Torment — page `Celidon's_Torment` — page categories: info-needed
- Diarmuid — page `Diarmuid` — page categories: info-needed
- Double Thrust — page `Double_Thrust`
- Drakesbane — page `Drakesbane`
- Geirskogul — page `Geirskogul`
- Impulse Drive — page `Impulse_Drive`
- Leg Sweep — page `Leg_Sweep` — page categories: info-needed
- Penta Thrust — page `Penta_Thrust` — page categories: info-needed
- Raiden Thrust — page `Raiden_Thrust` — page categories: elemental
- Skewer — page `Skewer` — page categories: info-needed
- Sonic Thrust — page `Sonic_Thrust`
- Stardiver — page `Stardiver` — page categories: merit
- Thunder Thrust — page `Thunder_Thrust` — page categories: elemental
- Vorpal Thrust — page `Vorpal_Thrust` — page categories: info-needed
- Wheeling Thrust — page `Wheeling_Thrust`

### Katana (15)

- Blade: Chi — page `Blade:_Chi` — page categories: elemental
- Blade: Ei — page `Blade:_Ei` — page categories: elemental
- Blade: Hi — page `Blade:_Hi`
- Blade: Jin — page `Blade:_Jin` — page categories: info-needed
- Blade: Kamu — page `Blade:_Kamu`
- Blade: Ku — page `Blade:_Ku` — page categories: info-needed
- Blade: Metsu — page `Blade:_Metsu`
- Blade: Retsu — page `Blade:_Retsu`
- Blade: Rin — page `Blade:_Rin` — page categories: info-needed
- Blade: Shun — page `Blade:_Shun` — page categories: merit
- Blade: Teki — page `Blade:_Teki` — page categories: elemental
- Blade: Ten — page `Blade:_Ten`
- Blade: To — page `Blade:_To` — page categories: elemental
- Blade: Yu — page `Blade:_Yu` — page categories: elemental
- Zesho Meppo — page `Zesho_Meppo` — page categories: info-needed

### Great Katana (16)

- Tachi: Ageha — page `Tachi:_Ageha` — page categories: info-needed
- Tachi: Enpi — page `Tachi:_Enpi`
- Tachi: Fudo — page `Tachi:_Fudo`
- Tachi: Gekko — page `Tachi:_Gekko`
- Tachi: Goten — page `Tachi:_Goten` — page categories: elemental
- Tachi: Hobaku — page `Tachi:_Hobaku` — page categories: info-needed
- Tachi: Jinpu — page `Tachi:_Jinpu` — page categories: elemental
- Tachi: Kagero — page `Tachi:_Kagero` — page categories: elemental
- Tachi: Kaiten — page `Tachi:_Kaiten`
- Tachi: Kasha — page `Tachi:_Kasha`
- Tachi: Koki — page `Tachi:_Koki` — page categories: elemental
- Tachi: Mudo — page `Tachi:_Mudo`
- Tachi: Mumei — page `Tachi:_Mumei` — page categories: info-needed
- Tachi: Rana — page `Tachi:_Rana` — page categories: info-needed
- Tachi: Shoha — page `Tachi:_Shoha` — page categories: merit
- Tachi: Yukikaze — page `Tachi:_Yukikaze`

### Club (18)

- Black Halo — page `Black_Halo`
- Brainshaker — page `Brainshaker` — page categories: info-needed
- Dagan — page `Dagan`
- Dagda — page `Dagda` — page categories: info-needed
- Exudation — page `Exudation`
- Flash Nova — page `Flash_Nova` — page categories: elemental, info-needed
- Hexa Strike — page `Hexa_Strike` — page categories: info-needed
- Judgment — page `Judgment`
- Moonlight — page `Moonlight`
- Mystic Boon — page `Mystic_Boon`
- Nott — page `Nott`
- Randgrith — page `Randgrith`
- Realmrazer — page `Realmrazer` — page categories: merit, info-needed
- Seraph Strike — page `Seraph_Strike` — page categories: elemental
- Shining Strike — page `Shining_Strike` — page categories: elemental
- Skullbreaker — page `Skullbreaker` — page categories: info-needed
- Starlight — page `Starlight`
- True Strike — page `True_Strike` — page categories: info-needed

### Staff (17)

- Cataclysm — page `Cataclysm` — page categories: elemental
- Earth Crusher — page `Earth_Crusher` — page categories: elemental
- Full Swing — page `Full_Swing`
- Garland of Bliss — page `Garland_of_Bliss` — page categories: elemental, info-needed
- Gate of Tartarus — page `Gate_of_Tartarus`
- Heavy Swing — page `Heavy_Swing`
- Myrkr — page `Myrkr`
- Omniscience — page `Omniscience` — page categories: elemental, info-needed
- Oshala — page `Oshala` — page categories: info-needed
- Retribution — page `Retribution`
- Rock Crusher — page `Rock_Crusher` — page categories: elemental
- Shattersoul — page `Shattersoul` — page categories: merit
- Shell Crusher — page `Shell_Crusher`
- Spirit Taker — page `Spirit_Taker`
- Starburst — page `Starburst` — page categories: elemental
- Sunburst — page `Sunburst` — page categories: elemental
- Vidohunir — page `Vidohunir` — page categories: elemental, info-needed

### Archery (12)

- Apex Arrow — page `Apex_Arrow` — page categories: merit, info-needed
- Arching Arrow — page `Arching_Arrow` — page categories: info-needed
- Blast Arrow — page `Blast_Arrow` — page categories: info-needed
- Dulling Arrow — page `Dulling_Arrow` — page categories: info-needed
- Empyreal Arrow — page `Empyreal_Arrow`
- Flaming Arrow — page `Flaming_Arrow` — page categories: elemental
- Jishnu's Radiance — page `Jishnu's_Radiance` — page categories: info-needed
- Namas Arrow — page `Namas_Arrow`
- Piercing Arrow — page `Piercing_Arrow`
- Refulgent Arrow — page `Refulgent_Arrow`
- Sarv — page `Sarv` — page categories: info-needed
- Sidewinder — page `Sidewinder` — page categories: info-needed

### Marksmanship (14)

- Blast Shot — page `Blast_Shot` — page categories: info-needed
- Coronach — page `Coronach`
- Detonator — page `Detonator`
- Heavy Shot — page `Heavy_Shot` — page categories: info-needed
- Hot Shot — page `Hot_Shot` — page categories: elemental
- Last Stand — page `Last_Stand` — page categories: merit
- Leaden Salute — page `Leaden_Salute` — page categories: elemental, info-needed
- Numbing Shot — page `Numbing_Shot`
- Slug Shot — page `Slug_Shot` — page categories: info-needed
- Sniper Shot — page `Sniper_Shot` — page categories: info-needed
- Split Shot — page `Split_Shot`
- Terminus — page `Terminus` — page categories: info-needed
- Trueflight — page `Trueflight` — page categories: elemental, info-needed
- Wildfire — page `Wildfire` — page categories: elemental


### Excluded (84 members of `Category:Weapon_Skills`)

These are not player weapon skills, so they are left out. They are automaton (pet) WSs, Trust WSs, Campaign NPC weapon WSs, and the "joke relic" NPC versions. `AoE Weapon Skills` is a list page, not a WS. If you find one of these described as usable by a player character, report it instead of adding it.

- 12 Blades of Remorse (Trust Weapon Skills)
- Abyssal Drain (Trust Weapon Skills)
- Abyssal Strike (Trust Weapon Skills)
- Arcuballista (Automaton)
- Arduous Decision (Trust Weapon Skills)
- Armor Piercer (Automaton)
- Armor Shatterer (Automaton)
- Arrogance Incarnate (Trust Weapon Skills)
- Arrow of Apathy (Campaign Weapons)
- Auroral Uppercut (Trust Weapon Skills)
- Aurous Charge (Trust Weapon Skills)
- Bear Killer (Campaign Weapons, Trust Weapon Skills)
- Berserk-Ruf (Trust Weapon Skills)
- Bloody Quarrel (Campaign Weapons)
- Bloody Tomahawk (Campaign Weapons)
- Bone Crusher (Automaton)
- Camaraderie of the Crevasse (Trust Weapon Skills)
- Cannibal Blade (Automaton)
- Chimera Ripper (Automaton)
- Cobra Clamp (Campaign Weapons, Trust Weapon Skills)
- Coming Up Roses (Trust Weapon Skills)
- Critical Mass (Trust Weapon Skills)
- Cruel Riposte (Campaign Weapons)
- Daze (Weaponskill) (Automaton)
- Death Knell (Campaign Weapons)
- Debonair Rush (Trust Weapon Skills)
- Dominion Slash (Trust Weapon Skills)
- Fiery Tailings (Trust Weapon Skills)
- Final Paradise (Joke Relic Weapons)
- Glory Slash (Campaign Weapons)
- Hollow Smite (Trust Weapon Skills)
- Howling Gust (Trust Weapon Skills)
- Iainuki (Campaign Weapons, Trust Weapon Skills)
- Imperial Authority (Trust Weapon Skills)
- Inexorable Strike (Trust Weapon Skills)
- Inspirit (Trust Weapon Skills)
- Into the Light (Trust Weapon Skills)
- Iridal Pierce (Trust Weapon Skills)
- Justicebreaker (Trust Weapon Skills)
- King Cobra Clamp (Trust Weapon Skills)
- Knights of Rotund (Joke Relic Weapons)
- Knockout (Automaton)
- Knuckle Sandwich (Trust Weapon Skills)
- Luminous Lance (Trust Weapon Skills)
- Lunar Revolution (Trust Weapon Skills)
- Magic Mortar (Automaton)
- Meteoric Impact (Trust Weapon Skills)
- Napalm Tomahawk (Campaign Weapons)
- Nullifying Dropkick (Trust Weapon Skills)
- Oppresive Embrace (Campaign Weapons)
- Orbital Earthrend (Campaign Weapons)
- Peacebreaker (Trust Weapon Skills)
- Pocket Sand (Trust Weapon Skills)
- Prominence (Campaign Weapons)
- Rejuvenation (Trust Weapon Skills)
- Revelation (Trust Weapon Skills)
- Righteous Rasp (Trust Weapon Skills)
- Rising Dragon (Campaign Weapons)
- Ruthlessness (Trust Weapon Skills)
- Salaheem Spirit (Trust Weapon Skills)
- Salamander Flame (Trust Weapon Skills)
- Sarva's Storm (Trust Weapon Skills)
- Scouring Bubbles (Trust Weapon Skills)
- Sharp Eye (Trust Weapon Skills)
- Shield Subverter (Automaton, Trust Weapon Skills)
- Sixth Element (Automaton, Trust Weapon Skills)
- Slapstick (Automaton)
- Spine Chiller (Campaign Weapons)
- Stalking Prey (Trust Weapon Skills)
- Starward Yowl (Trust Weapon Skills)
- Stellar Arrow (Trust Weapon Skills)
- String Clipper (Automaton)
- String Shredder (Automaton)
- Tachi: Kamai (Trust Weapon Skills)
- Tachi: Suikawari (Joke Relic Weapons)
- Tartarus Torpor (Campaign Weapons)
- Tongue Lash (Campaign Weapons)
- Tripe Gripe (Trust Weapon Skills)
- Typhonic Arrow (Trust Weapon Skills)
- Uriel Blade (Campaign Weapons)
- Victory Beacon (Trust Weapon Skills)
- Volant Angon (Campaign Weapons)
- Warden of Terror (Campaign Weapons)

### Checking the list

Before you start, compare each group above with the weapon skill table on that weapon type's BG Wiki page (for example `Sword`, `Great_Katana`). If BG Wiki lists a player WS that is missing here, add it and report it. If a page above turns out to belong to an NPC, pet or Trust, leave it out and report it. Either way, the counts in your report must match the file.

## 2. What to record for each WS

- **fTP** at 1000, 2000 and 3000 TP. If damage does not vary with TP (`tpmod` is not `fTP`), use the constant `fTP` value at all three points.
- **fTP replication**: true or false (see above).
- **Hits**: the number of hits from the description. Do not count the extra hits from off-hand or multi-attack.
- **WSC**: each attribute and its fraction (`50% STR` becomes `"STR": 0.5`).
  - For merit WSs, the WSC grows with merit points. Record the value at **5/5 merits** and add the flag `wscMaxMerit`.
  - For WSs whose WSC changes when a weapon is upgraded, record the value for the **fully upgraded** weapon and add the flag `wscFullyUpgraded`. Put the other values in `notes`.
- **Kind**: physical, magical or hybrid (or `none`, see rules).
- **Element**: for magical and hybrid WSs only.
- **Skillchain properties**, in `sc1`, `sc2`, `sc3` order.
- **TP-scaled effects**, when `tpmod` is not `fTP`: crit chance, accuracy, attack or defense ignored by TP.
- **Fixed modifiers**: `atkmod`, or a fixed crit, accuracy or defense-ignored bonus stated in the notes.
- **Magical WSs**: the dSTAT term (`dstat` and `cap`), and whether the base damage comes from the weapon level (only when BG Wiki says so).
- **Ranged or melee.**
- **Page URL** and the page `revid` you read.

## 3. JSON shape

The file is one JSON array. Each element looks like this:

| Field | Type | Meaning |
|---|---|---|
| `name` | string | WS name as on BG Wiki |
| `weaponType` | string | One of: `Hand-to-Hand`, `Dagger`, `Sword`, `Great Sword`, `Axe`, `Great Axe`, `Scythe`, `Polearm`, `Katana`, `Great Katana`, `Club`, `Staff`, `Archery`, `Marksmanship` |
| `url` | string | `https://www.bg-wiki.com/ffxi/<Page_Title>` |
| `revid` | int | Revision id of the page you read (*added for traceability*) |
| `kind` | string | `"physical"`, `"magical"`, `"hybrid"`, or `"none"` for WSs that deal no damage (Starlight, Moonlight, Myrkr) |
| `ranged` | bool | true for Archery and Marksmanship WSs, and any other WS whose page says it is a ranged attack |
| `ftp` | [n, n, n] | fTP at 1000/2000/3000 TP; a value is `null` when the page lacks it |
| `ftpReplicates` | bool or null | true when every hit gets the fTP |
| `hits` | int or null | number of hits |
| `wsc` | object | attribute → fraction, keys from `STR DEX VIT AGI INT MND CHR`; `{}` when there is none |
| `element` | string or null | `Fire Ice Wind Earth Thunder Water Light Dark`; null for physical WSs |
| `skillchain` | [string] | e.g. `["Fragmentation","Scission"]`; `[]` when there is none |
| `effects` | [effect] | see below; `[]` when there is none |
| `magical` | object or null | see below; null for physical and non-damaging WSs |
| `flags` | [string] | see below (*added so code can find flagged entries*) |
| `notes` | string | anything not captured above; `""` when there is nothing |

**Effect** = `{ "type": string, "byTp": [n, n, n] }`. A fixed bonus repeats the same value three times. Allowed `type` values:

| `type` | Unit | Example |
|---|---|---|
| `critRate` | percentage points added to crit chance | "+10% / +25% / +45%" → `[10, 25, 45]` |
| `accuracy` | accuracy points added | "+20 / +40 / +60" → `[20, 40, 60]` |
| `attackMultiplier` | multiplier on attack, 1.0 = unchanged | `atkmod` 1.25 → `[1.25, 1.25, 1.25]`; "attack +25% at 3000 TP" → `[..., ..., 1.25]` |
| `defenseIgnored` | fraction of target defense ignored | "ignores 10%/30%/50% defense" → `[0.1, 0.3, 0.5]` |
| `other` | as stated in `notes` | anything else that varies with TP (MP restored, duration, drain). Describe it in `notes` |

Do not add an effect for "damage varies with TP". That is what `ftp` records.

**Magical** = 

```json
{
  "dstat": {
    "playerAttribute": "INT",
    "monsterAttribute": "INT",
    "coefficient": 1.0,
    "offset": 0,
    "cap": null,
    "text": "as written on the page"
  },
  "baseFromWeaponLevel": true,
  "notes": ""
}
```

- `dstat` is null when the page gives no dSTAT. It means `coefficient × (player playerAttribute - monster monsterAttribute) + offset`, limited to `cap`: the offset is added after scaling, as the pages write it. For example, `(pINT-mINT+8)` becomes offset 8 and coefficient 1.0, `(pINT-mINT)/2 + 8` becomes offset 8 and coefficient 0.5, and `(pAGI-mINT)×2` becomes offset 0 and coefficient 2. (Corrected 2026-12-02, see spec 05 [C6]; the earlier wording put the offset inside the scaling.)
- `cap` is null when the page leaves it blank or shows `?`.
- `baseFromWeaponLevel` is true or false only when BG Wiki states it, either on the WS page or on a BG Wiki general page about magical WS damage (give that page's URL in `magical.notes`). Otherwise it is null.
- For hybrid WSs, use `notes` to say what the magical part is built on, as the page states it.

**Flags:** `wscMaxMerit`, `wscFullyUpgraded`, `hitsInferred` (the description does not give a number), `pageIncomplete` (the page has `{{question}}` or blank values you needed), `multipleVersions`.

### Example 1: physical, two hits (Savage Blade, revid 741022)

```json
{
  "name": "Savage Blade",
  "weaponType": "Sword",
  "url": "https://www.bg-wiki.com/ffxi/Savage_Blade",
  "revid": 741022,
  "kind": "physical",
  "ranged": false,
  "ftp": [4.0, 10.25, 13.75],
  "ftpReplicates": false,
  "hits": 2,
  "wsc": { "STR": 0.5, "MND": 0.5 },
  "element": null,
  "skillchain": ["Fragmentation", "Scission"],
  "effects": [],
  "magical": null,
  "flags": [],
  "notes": "Kaja Sword / Naegling in the main hand: Savage Blade damage +15%, applies to all hits."
}
```

### Example 2: magical, ranged (Leaden Salute, revid 741167)

```json
{
  "name": "Leaden Salute",
  "weaponType": "Marksmanship",
  "url": "https://www.bg-wiki.com/ffxi/Leaden_Salute",
  "revid": 741167,
  "kind": "magical",
  "ranged": true,
  "ftp": [4.0, 6.7, 10.0],
  "ftpReplicates": false,
  "hits": 1,
  "wsc": { "AGI": 1.0 },
  "element": "Dark",
  "skillchain": ["Gravitation", "Transfixion"],
  "effects": [],
  "magical": {
    "dstat": { "playerAttribute": "AGI", "monsterAttribute": "INT", "coefficient": 2.0, "offset": 0, "cap": null, "text": "(pAGI-mINT)×2" },
    "baseFromWeaponLevel": null,
    "notes": "dSTAT cap shown as ? on the page. The page does not state the base damage."
  },
  "flags": ["hitsInferred", "pageIncomplete"],
  "notes": "Mythic WS (Death Penalty). Death Penalty Lv90/95 damage +15%; Lv99/99 II damage +30%; Mythic Aftermath."
}
```

## 4. Rules for the fulfiller

1. **Never guess a number.** If the page has no value, shows `{{question}}` or `?`, or leaves the field blank, record `null` at that spot (inside `ftp`, `byTp`, `hits`, `cap` and so on). Add `pageIncomplete` and say what is missing in `notes`. Do not fill gaps from other sites, forums linked from the page, memory, or other calculators.
2. **"Varies" fTP.** If the page says damage varies with TP but gives no numbers, or gives only one or two of the three, set `ftp` to the known values and `null` for the rest, and flag `pageIncomplete`. If it gives values only for some other TP (for example 1500), do not interpolate. Put them in `notes`.
3. **Ranges and footnotes.** If a value is a range or is marked unverified, record the value BG Wiki presents as current, and put the range or caveat in `notes`.
4. **Multiple versions.** Some pages cover several versions of a WS: pre- and post-update values, weapon stages (relic/mythic/empyrean/aeonic levels), merit levels, or main-hand vs off-hand.
   - Record one entry per WS name, using the **current, fully upgraded / max-merit** version.
   - Add `multipleVersions` (plus `wscMaxMerit` or `wscFullyUpgraded` when it is the WSC that changes) and list the other versions' values in `notes`.
   - Pages titled like `Daze (Weaponskill)` are disambiguated titles. Keep `name` as the in-game WS name and `url` as the real page.
5. **Hit count.** Use the description. "Delivers a single attack", or a description with no hit count for a single-target attack, becomes `hits: 1` with `hitsInferred`. If it is unclear, use `null`.
6. **Non-damaging WSs** (Starlight, Moonlight, Myrkr): `kind: "none"`, `ftp: [null, null, null]`, `wsc: {}`. Put the TP-scaled amount in an `other` effect and explain it in `notes`.
7. **Conflicts.** If the page contradicts itself (the template says one thing and the notes say another) or contradicts its categories, record the template value. Put the conflict in `notes` and list it in your report.
8. **Do not invent fields or values.** Every entry must have every field above, in that order, with the BG Wiki `url`.
9. **Report back:** the counts by weapon type, the number of entries with each flag, and every WS that you added, removed or found in conflict.
