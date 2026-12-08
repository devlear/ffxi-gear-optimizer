# spell_damage.json build report

Source: BG Wiki only (api.php `action=query&prop=revisions`, wikitext + revid), retrieved 2026-12-06, throttled to one request per 3.2 s. Scripts: `tools-scratch/spelldmg/` (`fetch.py`, `build.py`, `validate.py`, `report.py`); raw pages are cached there.

## Pages read (revision ids)

| Page | revid | Used for |
|---|---|---|
| Magic Damage | 777379 | all dInt bands of the 36 nukes, 6 -ja spells and 8 Helix II (the "Elemental Magic" tables, the -ja table, the "Helix II Spells" row) |
| Category:Ninjutsu | 777033 | ninjutsu V, M, skill range (Elemental Ninjutsu table) |
| Category:Helix | 728349 | day/weather forcing quote |
| Quick Draw | 775674 | damage formula, gear multiplier 2; url/revid of the six shots |
| Kaustra | 684622 | formula constants |
| Impact | 736763 | base 939, multiplier 2.335 |
| Category:Elemental Magic | 761157 | fetched, not needed |
| Stone | 615623 | spell page: element, MAcc bonus note, banded-field comparison |
| Stone II | 691574 | spell page: element, MAcc bonus note, banded-field comparison |
| Stone III | 691580 | spell page: element, MAcc bonus note, banded-field comparison |
| Stone IV | 691262 | spell page: element, MAcc bonus note, banded-field comparison |
| Stone V | 691585 | spell page: element, MAcc bonus note, banded-field comparison |
| Stone VI | 472117 | spell page: element, MAcc bonus note, banded-field comparison |
| Water (Spell) | 615639 | spell page: element, MAcc bonus note, banded-field comparison |
| Water II | 691576 | spell page: element, MAcc bonus note, banded-field comparison |
| Water III | 728479 | spell page: element, MAcc bonus note, banded-field comparison |
| Water IV | 767865 | spell page: element, MAcc bonus note, banded-field comparison |
| Water V | 691587 | spell page: element, MAcc bonus note, banded-field comparison |
| Water VI | 472118 | spell page: element, MAcc bonus note, banded-field comparison |
| Aero | 604628 | spell page: element, MAcc bonus note, banded-field comparison |
| Aero II | 691572 | spell page: element, MAcc bonus note, banded-field comparison |
| Aero III | 691577 | spell page: element, MAcc bonus note, banded-field comparison |
| Aero IV | 691264 | spell page: element, MAcc bonus note, banded-field comparison |
| Aero V | 691583 | spell page: element, MAcc bonus note, banded-field comparison |
| Aero VI | 472119 | spell page: element, MAcc bonus note, banded-field comparison |
| Fire (Spell) | 614564 | spell page: element, MAcc bonus note, banded-field comparison |
| Fire II | 691571 | spell page: element, MAcc bonus note, banded-field comparison |
| Fire III | 691579 | spell page: element, MAcc bonus note, banded-field comparison |
| Fire IV | 691265 | spell page: element, MAcc bonus note, banded-field comparison |
| Fire V | 691588 | spell page: element, MAcc bonus note, banded-field comparison |
| Fire VI | 472120 | spell page: element, MAcc bonus note, banded-field comparison |
| Blizzard | 604775 | spell page: element, MAcc bonus note, banded-field comparison |
| Blizzard II | 691573 | spell page: element, MAcc bonus note, banded-field comparison |
| Blizzard III | 691578 | spell page: element, MAcc bonus note, banded-field comparison |
| Blizzard IV | 691266 | spell page: element, MAcc bonus note, banded-field comparison |
| Blizzard V | 691584 | spell page: element, MAcc bonus note, banded-field comparison |
| Blizzard VI | 472121 | spell page: element, MAcc bonus note, banded-field comparison |
| Thunder | 615631 | spell page: element, MAcc bonus note, banded-field comparison |
| Thunder II | 691575 | spell page: element, MAcc bonus note, banded-field comparison |
| Thunder III | 728492 | spell page: element, MAcc bonus note, banded-field comparison |
| Thunder IV | 728494 | spell page: element, MAcc bonus note, banded-field comparison |
| Thunder V | 704985 | spell page: element, MAcc bonus note, banded-field comparison |
| Thunder VI | 472122 | spell page: element, MAcc bonus note, banded-field comparison |
| Stoneja | 649796 | spell page: element, MAcc bonus note, banded-field comparison |
| Waterja | 649822 | spell page: element, MAcc bonus note, banded-field comparison |
| Aeroja | 604639 | spell page: element, MAcc bonus note, banded-field comparison |
| Firaja | 614563 | spell page: element, MAcc bonus note, banded-field comparison |
| Blizzaja | 604771 | spell page: element, MAcc bonus note, banded-field comparison |
| Thundaja | 649804 | spell page: element, MAcc bonus note, banded-field comparison |
| Geohelix II | 471926 | spell page: element, MAcc bonus note, banded-field comparison |
| Hydrohelix II | 471928 | spell page: element, MAcc bonus note, banded-field comparison |
| Anemohelix II | 471929 | spell page: element, MAcc bonus note, banded-field comparison |
| Pyrohelix II | 471930 | spell page: element, MAcc bonus note, banded-field comparison |
| Cryohelix II | 471931 | spell page: element, MAcc bonus note, banded-field comparison |
| Ionohelix II | 471932 | spell page: element, MAcc bonus note, banded-field comparison |
| Luminohelix II | 471934 | spell page: element, MAcc bonus note, banded-field comparison |
| Noctohelix II | 471933 | spell page: element, MAcc bonus note, banded-field comparison |
| Doton: Ichi | 776835 | spell page: element, MAcc bonus note, banded-field comparison |
| Doton: Ni | 776836 | spell page: element, MAcc bonus note, banded-field comparison |
| Doton: San | 776837 | spell page: element, MAcc bonus note, banded-field comparison |
| Suiton: Ichi | 776827 | spell page: element, MAcc bonus note, banded-field comparison |
| Suiton: Ni | 776830 | spell page: element, MAcc bonus note, banded-field comparison |
| Suiton: San | 776831 | spell page: element, MAcc bonus note, banded-field comparison |
| Huton: Ichi | 776838 | spell page: element, MAcc bonus note, banded-field comparison |
| Huton: Ni | 776839 | spell page: element, MAcc bonus note, banded-field comparison |
| Huton: San | 776840 | spell page: element, MAcc bonus note, banded-field comparison |
| Katon: Ichi | 776824 | spell page: element, MAcc bonus note, banded-field comparison |
| Katon: Ni | 776825 | spell page: element, MAcc bonus note, banded-field comparison |
| Katon: San | 776826 | spell page: element, MAcc bonus note, banded-field comparison |
| Hyoton: Ichi | 776842 | spell page: element, MAcc bonus note, banded-field comparison |
| Hyoton: Ni | 776844 | spell page: element, MAcc bonus note, banded-field comparison |
| Hyoton: San | 776845 | spell page: element, MAcc bonus note, banded-field comparison |
| Raiton: Ichi | 776832 | spell page: element, MAcc bonus note, banded-field comparison |
| Raiton: Ni | 776833 | spell page: element, MAcc bonus note, banded-field comparison |
| Raiton: San | 776834 | spell page: element, MAcc bonus note, banded-field comparison |
| Earth/Water/Wind/Fire/Ice/Thunder Shot | missing | all six: page does not exist (api.php `missing`) |

All pages read on 2026-12-06.

## Counts per family

| Family | Entries |
|---|---|
| nuke | 36 |
| ja | 6 |
| helix | 8 |
| kaustra | 1 |
| impact | 1 |
| ninjutsu | 18 |
| quickDraw | 6 |
| **Total** | **76** |

## Which page each table came from

- nuke (36), ja (6): Magic Damage, revision 777379. Nukes are in the two "Elemental Magic" tables (tiers I-III, then IV-VI); the -ja spells are in the third table (Stoneja ... Thundaja).
- helix (8): the "Helix II Spells" row of Magic Damage (75/2, 175/1, 225/0). Its last cell is `0{{Verification}}`; the number is kept and each entry has a note.
- ninjutsu (18): Category:Ninjutsu rev 777033, Elemental Ninjutsu tier table (Ichi 28/0.5/50-250, Ni 69/1/125-325, San 134/1.5/275-475).
- kaustra: Kaustra page. impact: Impact page. quickDraw: Quick Draw page.

## Conventions chosen (please review)

1. **Trailing blank columns are not emitted.** Magic Damage rows for tier I-V spells stop at a band whose M is 0 (the flat cap; the "Cap" column repeats that V) and leave the later columns empty, e.g. Stone has V/M for 0, 50, 100 only. `dInt` stops at the first band with `m` 0 and has no `null` bands, because those empty cells mean "no band", not a missing number. Tier VI (and any row whose last printed band is the 600+ cell) ends at that band (Fire VI 600 -> 3112/0). If the engine wants null bands for the blanks (the request says "one object per column"), say so and I will regenerate.
2. Bands per spell: tier I 3, II 4, III 5, IV 6, V 7, VI 8, -ja 7, Helix II 3.
3. Tier I Water and Fire: "Water" and "Fire" are disambiguation pages on BG Wiki; url/revid are for "Water (Spell)" (rev 615639) and "Fire (Spell)" (rev 614564). `name` stays "Water" / "Fire".
4. `element` is "Thunder" for the Thunder nukes, Thundaja, Ionohelix II and Raiton; the Ionohelix II and Raiton pages use the lightning template word (noted in each entry).
5. `magicAccuracyBonus` comes from the spell page `notes` field: tier II +10, III +20, IV +20 ("*+20 Magic Accuracy."), V +25. Tier I, tier VI, -ja, helix, Kaustra, Impact and ninjutsu pages state no bonus, so 0 (absence of a statement, not a stated 0).
6. The old single `base`/`multiplier` fields are not used; they are quoted in each entry's notes where they differ from band 0.
7. Impact: single band {0, 939, 2.335}; the Impact page has no banded fields. Its page class is "Elemental Magic", so `skill` = Elemental.

## Nulls

None. Every `dInt` band and every ninjutsu / Kaustra / Quick Draw coefficient has a number. 0 null fields.

## Spell page vs Magic Damage / Category:Ninjutsu (Magic Damage / category used)

Tiers I-III, the -ja spells and Helix II agree with Magic Damage in every field the page has. Tier VI pages have empty banded fields; the Fire II, Kaustra and Impact pages have none. Differences, all tier IV and V nukes, plus the Ni ninjutsu pages:

| Spell | Difference (page value vs Magic Damage / category) |
|---|---|
| Water IV | multiplier049=4.6 vs Magic Damage 4.7 |
| Water IV | base50=670 vs Magic Damage 675 |
| Water IV | base100=865 vs Magic Damage 870 |
| Water IV | base200=1160 vs Magic Damage 1165 |
| Water V | multiplier049=5.5 vs Magic Damage 5.6 |
| Water V | base50=975 vs Magic Damage 980; multiplier5099=4.7 vs Magic Damage 4.74 |
| Water V | base100=1210 vs Magic Damage 1217 |
| Aero IV | multiplier049=4.2 vs Magic Damage 4.4 |
| Aero IV | base50=690 vs Magic Damage 700 |
| Aero IV | base100=880 vs Magic Damage 890 |
| Aero IV | base200=1170 vs Magic Damage 1180 |
| Aero V | multiplier049=5 vs Magic Damage 5.2 |
| Aero V | base50=1000 vs Magic Damage 1010; multiplier5099=4.4 vs Magic Damage 4.5 |
| Aero V | base100=1220 vs Magic Damage 1235 |
| Fire IV | multiplier049=3.8 vs Magic Damage 4.2 |
| Fire IV | base50=710 vs Magic Damage 730 |
| Fire IV | base100=895 vs Magic Damage 915 |
| Fire IV | base200=1180 vs Magic Damage 1195 |
| Fire V | multiplier049=4.5 vs Magic Damage 4.8 |
| Fire V | base50=1025 vs Magic Damage 1040; multiplier5099=4.1 vs Magic Damage 4.24 |
| Fire V | base100=1230 vs Magic Damage 1252 |
| Blizzard IV | multiplier049=3.4 vs Magic Damage 3.9 |
| Blizzard IV | base50=730 vs Magic Damage 755 |
| Blizzard IV | base100=910 vs Magic Damage 935 |
| Blizzard IV | base200=1190 vs Magic Damage 1210 |
| Blizzard V | multiplier049=4 vs Magic Damage 4.4 |
| Blizzard V | base50=1050 vs Magic Damage 1070; multiplier5099=3.8 vs Magic Damage 4 |
| Blizzard V | base100=1240 vs Magic Damage 1270 |
| Thunder IV | multiplier049=3 vs Magic Damage 3.6 |
| Thunder IV | base50=750 vs Magic Damage 780 |
| Thunder IV | base100=925 vs Magic Damage 955 |
| Thunder IV | base200=1200 vs Magic Damage 1225 |
| Thunder V | multiplier049=3.5 vs Magic Damage 4 |
| Thunder V | base50=1075 vs Magic Damage 1100; multiplier5099=3.5 vs Magic Damage 3.74 |
| Thunder V | base100=1250 vs Magic Damage 1287 |
| Doton: Ni | page base=68 mult=1.0 vs category V=69 M=1 |
| Suiton: Ni | page base=68 mult=1.0 vs category V=69 M=1 |
| Huton: Ni | page base=68 mult=1.0 vs category V=69 M=1 |
| Hyoton: Ni | page base=68 mult=1.0 vs category V=69 M=1 |
| Raiton: Ni | page base=68 mult=1.0 vs category V=69 M=1 |

Katon: Ni is the one Ni page that agrees with the category (69). The other five show `base=68`; category value 69 kept (spec C2).

## Contradictions and oddities inside BG Wiki

- **Band boundary gaps greater than 1** (Magic Damage tier IV rows, as printed): Fire IV 915 + 100 x 2.85 = 1200 vs next V 1195, and 1195 + 100 x 1.97 = 1392 vs 1397. Blizzard IV 935 + 100 x 2.8 = 1215 vs 1210, and 1210 + 100 x 1.96 = 1406 vs 1411. Thunder IV 955 + 100 x 2.75 = 1230 vs 1225, and 1225 + 100 x 1.95 = 1420 vs 1425. All six are exactly 5 off, at the 100->200 and 200->300 boundaries of those three rows (Stone IV, Water IV and Aero IV are within 1). Values kept as printed; probably a BG Wiki typo in V200 for those rows.
- Thundaja boundary: 1200 + 50 x 3.75 = 1387.5 vs 1387 (gap 0.5, within tolerance), as the request says.
- Magic Damage prose says "dINT = 50 ~ 99" etc.; spec 08 writes "50-100". The table headers (0-49, 50-99, 100-199, 200-299 ... 600+) match `from` = 0, 50, 100, 200 ...
- Helix II: the row sits under the header 0-49 / 50-99 / 100-199, but the separate sub-header printed just above the Helix I row reads 0-77 / 78-234 / 235+. Helix I is outside the 76; I used the main header (bands from 0, 50, 100), which matches spec 08 Example 4 (dINT 120 -> 225/0). The table footer says "Still need Geo and Helix Spell values" (updated 1/13/2022) and the last cell is flagged {{Verification}}. The Helix II pages themselves print `base={{question}}` and `multiplier=1{{question}}`.
- Stoneja and Thundaja pages say target "Enemy" while the other four -ja pages say "Enemy (AoE)"; all six have aoerange 10', so `aoe` is true for all.
- Quick Draw: none of the six shots has a page (api.php `missing` for all six, checked 2026-12-06), so url/revid are the Quick Draw page. `gearMultiplier` 2 is the "* 2" in "(Gun DMG + Bullet DMG) * 2".

## Checks run (tools-scratch/spelldmg/validate.py, all passed except the noted gaps)

- 76 entries, 76 unique names; families total 76 (36+6+8+1+1+18+6); every entry has url and revid.
- Every banded spell: first `from` is 0 and `from` strictly increases. Boundary test v + (from' - from) x m within 1 of the next v: all pass except the six tier IV cases above.
- Spec 08 values: Fire VI (1130/5.5 ... 3112/0), Stone VI (950/7 ... 3100/0), Thundaja (1000/4, 1200/3.75, 1387/3.75, 1762/2.9, 2052/2, 2252/1, 2352/0), Helix II x8 (75/2, 175/1, 225/0), Stone V (MAcc 25; band 200 = 1600/3 as in Example 2), Impact 939/2.335, Raiton: San 134/1.5/275/475, Hyoton: Ni 69/1, Kaustra 0.067/37/0.67/300, and the spec section 2 revids (Fire VI 472120, Stone V 691585, Stone VI 472117, Thunder VI 472122, Thundaja 649804, Luminohelix II 471934, Noctohelix II 471933, Pyrohelix II 471930, Geohelix II 471926, Raiton: San 776834, Hyoton: Ni 776844, Doton: Ichi 776835, Kaustra 684622, Impact 736763, Quick Draw 775674). **No mismatches.**
