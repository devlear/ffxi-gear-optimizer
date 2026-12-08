# weaponskills.json build report

Source: BG Wiki only (revids per entry, fetched 2026-12-01). Scripts: `tools-scratch/fetch.ps1`, `build.py`, `validate.py`, `report.py`; raw pages are cached in `tools-scratch/cache/`.

## Counts

Total entries: **220** (request listed 224; 4 removed, 0 added, see below).

| Weapon type | Entries | Request said |
|---|---|---|
| Hand-to-Hand | 17 | 17 |
| Dagger | 18 | 18 |
| Sword | 20 | 20 |
| Great Sword | 15 | 15 |
| Axe | 15 | 15 |
| Great Axe | 15 | 16 |
| Scythe | 15 | 15 |
| Polearm | 15 | 16 |
| Katana | 15 | 15 |
| Great Katana | 15 | 16 |
| Club | 17 | 18 |
| Staff | 17 | 17 |
| Archery | 12 | 12 |
| Marksmanship | 14 | 14 |

Kinds: physical 169, magical 38, hybrid 9, none 4.

## Flags

- `pageIncomplete`: 56
- `hitsInferred`: 125
- `wscMaxMerit`: 14
- `multipleVersions`: 1
- `wscFullyUpgraded`: 0 (no page showed a WSC that changes with weapon upgrades; only merit ranges)

## Validation
- File parses as JSON; 220 unique names; every entry has all 16 fields in the requested order.
- Savage Blade and Leaden Salute are deep-equal to the request examples. Their `notes` strings are copied from the examples; every other `notes` is generated.
- Each weapon-type page on BG Wiki (`Category:<Type>`, Weapon Skill Page Row names) was compared with the lists: see Removed and Added.

## Removed (4): Unity Concord Alter Ego (NPC) only
The pages say 'Exclusive to ... Unity Concord Leader Alter Egos', and the weapon-type tables on BG Wiki do not list them: Celidon's Torment (Polearm), Nott (Club), Soturi's Fury (Great Axe), Tachi: Mudo (Great Katana). The counts for those four types are therefore 15, 17, 15, 15.

## Added
None. The type tables list Glory Slash and Uriel Blade (Sword) and Tartarus Torpor (Staff), but all three are already in the request's Excluded list (Campaign weapons), so they stay out.

## Entries with nulls

- `ftp` has a null (page has no usable value): 8 entries: Energy Drain, Energy Steal, Atonement, Spirits Within, Onslaught, Disaster, Zesho Meppo, Dagda
- Effect `byTp` nulls because the page value is ?/Information Needed/blank (flagged `pageIncomplete`): 48 entries: Asuran Fists, Backhand Blow, Shijin Spiral, Shoulder Tackle, Stringing Pummel, Dancing Edge, Mordant Rime, Shadowstitch, Death Blossom, Flat Blade, Swift Blade, Vorpal Blade, Power Slash, Bora Axe, Decimation, Rampage, Ruinator, Smash Axe, Keen Edge, Ukko's Fury, Vorpal Scythe, Leg Sweep, Penta Thrust, Skewer, Vorpal Thrust, Blade: Jin, Blade: Ku, Blade: Rin, Tachi: Ageha, Tachi: Hobaku, Tachi: Rana, Brainshaker, Flash Nova, Hexa Strike, Realmrazer, Skullbreaker, True Strike, Omniscience, Apex Arrow, Arching Arrow, Blast Arrow, Dulling Arrow, Jishnu's Radiance, Sidewinder, Blast Shot, Heavy Shot, Slug Shot, Sniper Shot
- Effect `byTp` nulls because the page value is not a single number (multi-part Aftermath text, "15% MP, 22% HP", etc.; raw text is in `notes`, not flagged): 2 entries: Dagan, Gate of Tartarus
- `wsc` null: Dagda
- `magical.dstat.cap` null (shown as ?/blank/N/A): Sanguine Blade, Garland of Bliss, Omniscience, Vidohunir, Leaden Salute, Trueflight
- `magical.dstat` null (page shows 0/None/N/A or gives none): 19 entries: Energy Drain, Energy Steal, Atonement, Seraph Blade, Shining Blade, Spirits Within, Herculean Slash, Cloudsplitter, Infernal Scythe, Blade: Chi, Blade: Yu, Tachi: Goten, Tachi: Jinpu, Tachi: Kagero, Tachi: Koki, Seraph Strike, Shining Strike, Flaming Arrow, Hot Shot
- `hits` null: the 4 non-damaging WSs (Dagan, Moonlight, Myrkr, Starlight); their ftp and wsc are null/empty too.

## Judgement calls and disagreements with the request

- **`hitsInferred` is high (125)** because many descriptions give no hit count (rule 5: 1 plus flag). Among them, these say double/triple/quadruple/quintuple damage or twice the attack power with no hit count, so hits 1 may be wrong in game: Rudra's Storm, Viper Bite, Torcleaver, Quietus, Camlann's Torment, Blade: Hi, Tachi: Fudo, Numbing Shot.
- **Atonement and Spirits Within**: page class is `Breath`, which is not an allowed kind. Recorded as `magical` with a note. Atonement element is blank on the page (null); Spirits Within is Light. Their ftp is null (template fTP "see formula below" / "N/A"); the TP-scaled values are in an `other` effect (enmity multiplier; percent of current HP).
- **Starburst / Sunburst**: page says the element is Light or Dark at random; element is null with a note (the field allows one element).
- **Apex Arrow** (description "4x attack", hits 4) and **Refulgent Arrow** (description twofold, hits 2): page notes say it seems to be a one-hit attack. Description value recorded, conflict in `notes`. **Metatron Torment**: notes say single hit; description has no count (1, inferred).
- **fTP replicating**: 20 pages are not in the request tag list but their notes say they are fTP replicating, so `ftpReplicates` is true (tag OR notes): Evisceration, Exenterator, Pyrrhic Kleos, Chant du Cygne, Fast Blade II, Requiescat, Swift Blade, Vorpal Blade, Resolution, Rampage, Ruinator, Entropy, Stardiver, Blade: Jin, Blade: Ku, Blade: Shun, Hexa Strike, Realmrazer, Jishnu's Radiance, Last Stand.
- **baseFromWeaponLevel**: null everywhere except Starburst/Sunburst (false: page states level + 2). The general BG Wiki page https://www.bg-wiki.com/ffxi/Weapon_Skill_Damage (revid 766072, section "Calculating Magical Weapon Skill Damage") does give a weapon-level-based base-damage formula for magical WSs, but the request's Leaden Salute example requires null, so I kept null and did not copy the general statement per entry. Decide whether to apply it globally (true for magical WSs other than Starburst/Sunburst).
- **Hybrid WSs**: the pages give no dSTAT or base; the general-page statement (physical base, duplicated magical first hit) is cited in `magical.notes`. Hybrid fTP values on some pages are written with a leading plus (+0.5/+1.375/+2.25); recorded as plain numbers with a note.
- **Range-only values**: Onslaught fTP is a range (4.275~4.37) with no current value: null, `pageIncomplete`. Values marked `{{verification}}` are recorded and listed in `notes` as unverified. "~25%", "<15%", ">=25%" style crit values are recorded as their number with the raw text in `notes`.
- **atkmod** strings that are not plain numbers: Ascetic's Fury (">2.0", recorded 2.0), Blade: Kamu ("~3.0 (see notes)", 3.0), Tachi: Shoha ("1.35~1.45 (1.375)", 1.375), Ruinator ("1.1 (+10% attack)", 1.1); raw text in `notes`.
- **multipleVersions**: only Gate of Tartarus (two Aftermath tiers in the values). Other pages' weapon-stage differences are only damage bonuses, listed in `notes` under "Equipment".
- **ranged**: true for all Archery/Marksmanship plus Bora Axe and Mistral Axe (their notes say "Ranged Attack").
- Effect `other` entries are added for every non-fTP `tpmod` that is not crit/accuracy/attack/defense (durations, Aftermath, enmity, HP/MP, radius, effect accuracy). Numeric `byTp` is used when each value is a plain number with a unit; units are in `notes`.
- Sidewinder / Slug Shot: the 2000 TP accuracy is "±0" on the page; recorded 0. The first cache of these two pages had a mangled character and was refetched as UTF-8.
- Type check: every page's `type` field matched its group.

## Could not resolve
- Values the pages leave as ?/Information Needed (listed above) stay null.
- Whether Breath WSs should get their own `kind` value.
