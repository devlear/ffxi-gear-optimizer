# Report: buffs.json, traits.json, skill_caps.json, job_gifts.json

Source: BG Wiki only (MediaWiki API, cached in `tools-scratch/buffs/cache/`). Scripts: `tools-scratch/buffs/` (`build_*.py` -> `*_raw.json` -> `assemble.py` -> `data/rebuilt/`; `validate.py` re-runs the checks below). Snapshot 2026-12-01/02.

## Entry counts

| File | Contents |
|---|---|
| buffs.json | songs 58 (Minuet 5, March 3, Madrigal 2, Prelude 2, Minne 5, Paeon 6, Ballad 3, Etude 16, Mambo 2, Carol 16); rolls 31 (26 in scope + 5 `excluded`); geomancy 30; whiteMagic 16 (Haste, Haste II, Boost x7, Gain x7); gainPlusGear 4 rows; foods 397; jobAbilities 26; storms 16; songModifiers, rollModifiers, geoModifiers; gaps 67; conflicts 11 |
| traits.json | `traits` 68 (16 Resist-* style traits are `"excluded": true` with no tiers); gaps 21 |
| skill_caps.json | 22 jobs, 208 job/skill entries (`byLevel` present for 97, null for 111); top-level `_meta` key holds page revids, gaps, conflicts |
| job_gifts.json | 22 jobs; 1315 gift rows kept, 27 omitted as trait tiers (`omittedAsTraitTiers`), 49 passive JP categories (`passiveJobPointCategories`, all categories in `allJobPointCategories`); `_meta` holds gaps (57) |

Shape notes: skill_caps.json and job_gifts.json are keyed by three-letter job code at the top level, plus a `_meta` key (not a job). traits.json is `{generated, gaps, traits[]}`. Fractions are `{num,den}`; Geomancy percentages are `pctTenths` integers; Smite / Damage Limit+ are in /256. `gainPlusGear` is the flat list the request asked for; its URL/revid are in `gainPlusGearSource`.

## Nulls and why

- Fighter's Roll `values.bust`: BUST cell blank on the page; `bustIsNegative` null.
- Scholar's Roll `rollPlusPerPoint`: Roll +1 cell is `{{question}}`.
- Companion's Roll `jobBonus`: no Modifier row (spec 02 also lists "none listed").
- Storms: 2/5 and 3/5 Stormsurge columns not on the page; left out (one gap).
- Traits with placeholder tier values: Magic Accuracy Bonus tier 4, Magic Evasion Bonus tier 4 (`{{Information Needed}}`), Rapid Shot tier 4 (`{{question}}`): value null.
- Fencer tiers VI-VIII: page lists no job; `grants` has no entry for them.
- 20 traits use stats not in the request's stat table (Smite, Recycle, Dead Aim, True Shot, Tactical Parry/Guard, Shield Mastery, Shield Def. Bonus, Clear Mind, Occult Acumen, Inquartata, Tandem Strike/Blow, Ninja Tool Expertise, Daken, Elemental Celerity, Stormsurge): named from the link text and listed as "new stat". Also new stats on rolls: SkillchainAccuracy, MeleeDelayReductionPct, SpellInterruptionPct, CurePotencyReceivedPct; geomancy debuffs: MovementSpeedPct, ParalysisProcRate, PoisonDamagePerTick, SlowPct.
- 55 foods have no Food Effect box (values taken from the item description, `effectSource` says so); Tropical Crepe +1 has no page.
- skill_caps `byLevel` null (111 entries): Skill Caps/<Job> pages only carry weapon-skill and a few columns, not defensive/magic skills (Evasion, Parrying, Shield, Guard, magic schools) and GEO/RUN have no Skill Caps page; each entry carries a `byLevelNote` saying which.
- job_gifts: gift rows whose description is not a stat the engine reads (cast time, recast, Treasure Hunter, Barrage count, Third Eye, etc.) have `stat` null and `unparsed` true; 57 gaps list them. Pet gifts (familiar, wyvern, automaton, avatar, spirit) have `unit` `pet`. SAM "Hasso and Seigan Effect" gifts are `conditional`.
- Songs: some per-merit/JP fields null where the page gives none (e.g. Paeon, Victory/Advancing March, Mambo have no merit/JP data); Etude skill tiers copied as written.

## Disagreements with the specs (page value kept)

1. Dragonfoe Mambo: own page says "caps at 48"; Category:Mambo and Bgwiki:SongPotency (the tables the entry is built from) say 72. The entry keeps 72 (with its Song+ table); the 48 is only in `conflicts`. The request says to prefer the song's own page, so a consumer may want 48; decide before use.
2. Song count: spec 02 refers to 44 song ids; this build has 42 non-Carol songs (Etude 16 as BG Wiki lists them, not 14) plus 16 Carols = 58.
3. Etude potency tiers (Herculean Etude page): skill ranges overlap (446-474 -> 14 and 450+ -> 15). Copied as written.
4. Velocity Shot (page text) vs spec 02 section 1.1 item 7: page wording kept in `notesVerbatim`.
5. Ranger Double Shot Effect JP category: the page marks it conditional ("while ..."), spec 01 section 3.4 treats it as passive (RNG Double Shot +20). Data has `passive: false`.
6. Job gifts BRD/SAM/RNG at 910 JP: gift is named "Magic Accuracy Bonus", description says "magic evasion bonus by 10". The name is used (needed for spec 01 section 3.3 totals); recorded with `nameDescriptionConflict`.
7. Job gifts also listed in traits.json `jobPointGift` (Critical Hit Rate, WSD, Counter, etc.): duplicated in both files; `alsoListedInTraitsJson` marks them. Spec 01 section 3.3 totals only match when gifts are counted in job_gifts.json and NOT double-counted via traits.
8. SAM Zanshin: page has two "Hasso and Seigan Effect" gifts (+5 each, conditional on Hasso/Seigan); they are excluded from the +10 total to match spec 01 (2+2+3+3 = 10).
9. Skill ranks and caps: job page vs Skill Caps/<Job> page disagree for Thief/Dagger (A+ 424 vs A 417), Ranger/Archery and Marksmanship (A+ 424 vs A 417), Ninja/Katana (A+ 424 vs A 417), Puppetmaster/Hand-to-Hand (A+ 424 vs B+ 404), Dancer/Dagger (A+ 424 vs B+ 404). The job page value is `cap99`; the other is in `_meta.conflicts` and in the entry's `byLevelNote`.
10. Foods: Food Effects box vs item description differ for 10 foods (Black Pudding, C. Salis. Steak, Cursed Soup, Fried Popoto +1, Marinara Pizza +1, Marinara Slice +1, Meat Jerky, Pepperoni, Roast Pipira, Roast Trout), listed in `conflicts`; the box is used. Red Curry Bun solo/2-3/4+ variants recorded as `partySizeVariants`.
11. Spec 02 section 6.8 uses "Gain-STR 20" as an example input; the page's maximum is +25 (skill 500+). Not a conflict, noted for test authors.
12. PLD gift "Cure Potency Bonus" (1200 JP, +50 HP healed) is read as `CurePotency` +50; spec 01 section 3.3 lists no Cure Potency for PLD. Extra row, not a mismatch in any spec total.

## Validation

- All four files parse as UTF-8 JSON (2-space indent) and match the requested shapes; every entry carries `url`/`revid` or `sources`. Apostrophes in URLs are written `%27`.
- Spec 02 section 6 worked examples read back with the same numbers: Minuet V +8 = 223 and IV +8 = 201 (merit 1, JP 1); Blade Madrigal +3 = 78; Victory March +8 = 293/1024; Advancing March +8 = 194/1024 (+0 = 108); Herculean Etude +9 = 24; Knight's Minne V +9 = 387 (merit 2/level, JP 1); Honor March tables; Fury 347 with +10 step 270 (27 per Geomancy+); Geo-Haste 299 with +10 = 110; Geo-STR 25 / +10 = 20; Haste 150/1024, Haste II 307/1024; Boost-STR 5..25; Firestorm 5/5 = 7; Grape Daifuku (Accuracy +10% cap 80, STR +2), Miso Ramen (Defense +10% cap 170), Red Curry Bun solo caps; Chaos, Hunter's, Wizard's, Gallant's, Samurai rolls and Crooked Cards +20%; Bolster x2, Blaze 50%, Ecliptic 25%. Warcry/Berserk/Last Resort/Haste Samba/Hasso text contains the quoted values.
- Spec 02 roll table (26 rows): all values 1-11, bust, Roll+1, job bonus and lucky/unlucky numbers match (Companion's pair values not compared element-wise; Fighter's bust blank as the spec says).
- Spec 01 section 3.3: 164 gift values compared across 22 jobs, 0 mismatches. Section 2.7 WAR skill caps (16 skills) all match.

## Unresolved

- Roll +1 for Scholar's Roll and Fighter's bust: page gaps, nothing else to cite.
- Gain Stat + gear (Vitiation Gloves +2/+3/+4: 20/30/30): the page does not say what the bonus multiplies; recorded as written.
- Soul Voice / Marcato order relative to Merit and Job Point bonuses is stated by spec 02 (citing Category:Minuet), not re-read from a page; not stored in the data.
- Spec 02 note "Fury 347/27 per Geomancy+": no page gives the per-point step; `perGeomancyPlus` null, the table columns are what the page gives (3/5/6/7/10).
- Etude and Paeon skill-cap table oddities (overlapping tiers, two-tier Paeon V "T1/T2" cap text) are copied as written.
