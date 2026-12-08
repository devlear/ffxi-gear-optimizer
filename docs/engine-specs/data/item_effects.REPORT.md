# item_effects.json — build report

Built 2026-12-02 for `specs/data-requests/item-effects.md` (spec 07). Source: BG Wiki only.

## How it was built

- Pages: 176 pages cached by the spec 07 writer (`tools-scratch/spec07/pages`, revids in its `index.json`) were reused. 34 more were fetched with `action=parse&prop=wikitext|revid` (one request every 3.5 s, no 429s) into `tools-scratch/item-effects/cache/`: the Prime pages not yet cached (Dokoku, Foenaria, Gae Buide, Laphria, Mpu Gandring, Spalirisos, Varga Purnikawa, Pinaka at "(Level 119 II)" and "(Level 119 III)"; Earp, Kusanagi, Lorg Mor, Opashoro at "(Level 119 II)"), and the seven remaining elemental gorgets and seven belts.
- `tools-scratch/item-effects/build.py` writes the file. It holds the values read from the pages and takes `url` and `revid` from the cached revision of each page. It also checks a few values against the page text: the hidden "+30%" line on every Mythic page, each R15 row on the augments page (WS name and percent), and each Kaja description. `validate.py` runs the request's §6 checks and some schema checks. `reqnames.py` compares the entry names with the request's §4 lists.
- Every Ultimate Weapon's export DMG matches the DMG on the cited page. This confirms that Prime IV maps to "(Level 119 II)" and Prime V to "(Level 119 III)".

## Counts

- **227 entries**: Relic 28, Mythic 40, Ergon 4, Empyrean 36 (including 8 "(sub)" copies), Aeonic 28, Prime 28, Named and Ambuscade 29, OA 5, Elemental 29.
- **30 gap lines**, which cover 36 null values (`perUnit.cap: null` and Hachimonji `to: null` mean "no limit", not gaps). They are listed below.

## Gaps (value `null`)

| Entry (both base and R15 unless noted) | Null value | Why |
|---|---|---|
| Laevateinn, Murgleis, Tupsimati, Idris | AM Lv1 MagicAccuracy | The page reads "{{question}} Magic Accuracy". Mythic Aftermath gives only "30~49". |
| Carnwenhan, Yagrush | AM Lv1 MagicAccuracy | The page reads "{{question}} Magic Accuracy". |
| Carnwenhan, Yagrush | AM Lv2 Accuracy | The page formula `floor(TP/10 + 10)` is marked {{verification}} and gives 210~309 (spec 07 C3, A19). |
| Tizona | AM Lv2 MagicAccuracy | The page reads "{{question}} Magic Accuracy". |
| Gastraphetes | AM Lv1 RangedAccuracy, AM Lv2 RangedAttack | The page reads "+{{question}}". Mythic Aftermath gives only the ranges 30~49 and 40~99. |
| Long Mor V | AM MagicDamage, all three bands | Prime Aftermath: "Stage 5 unknown at this time". |
| Opashoro IV, Opashoro V | AM Lv1 and Lv2 MagicAttackBonus and MagicDamage | The pages read "{{Information Needed}}". Only the 3000 TP values are known. |
| Xoanon | MagicDamage by TP (stat, `during: always`) | The page gives only "+100" at TP = 3000. |
| Blurred Sword +1 | occasionalAttacks `{"2": null}` | The page says "Occasionally attacks twice" with no rate. |
| Tenkomaru | occasionalAttacks `{"2": null}`, `when inFrontOfTarget` | The page says "When in front of enemy: Occasionally attacks twice" with no rate. |

The request's rule 6 lists one gap that is not here: "mythic magic Lv1 Magic Accuracy". It is covered by the Laevateinn, Murgleis, Tupsimati, Idris, Carnwenhan and Yagrush rows above.

## Structural choices (within the request, stated for review)

- **Relic aftermath for Excalibur, Bravura and Claustrum**: these are kept as one level (1000–3000) with an empty `effects` list. Their aftermaths are only Regen, Refresh and Damage taken, which the request says to omit.
- **Opashoro**: three bands (1000–1999, 2000–2999, 3000). The lower two hold nulls, because the pages give only am3. **Lorg Mor V** uses the same three bands as Lorg Mor IV, all null.
- **Blurred Sword +1** `slots ["Main","Sub"]`, `hand self`. Tenkomaru is a Great Katana, so it has `slots ["Main"]`.
- **Hachimonji**: the last tier is `{"from": 201, "to": null, "stat": "QuadAttack"}`. `null` here means no upper bound. It is not a gap.
- **Gorgets and belts**: both effects carry `when.skillchain` and a `source` that points to the category page (S13/S14), because the item pages give no numbers.
- **Mythic Lv3 `hand`**: `self`, except Kenkonken, which uses `offHandOnly` ("(Offhand Only)"). Glanzfaust's page says "Level 3 Aftermath: Only the main fist is affected", which is consistent with `self` in Main.

## Contradictions and disagreements (page vs request or spec 07)

1. **Verethragna aftermath hand (new)**. The item page (rev 761287) has am1/am2/am3 "30%/40%/50% Triple Damage on **offhand** (first hit only)". Aftermath (S2) says "main" hand, and Empyrean Aftermath (S5) says "one of the hands and only on the first hit". **Chosen**: spec 07 [A7], `firstHitOfWeaponMainHand`. The schema has no off-hand first-hit option. Spec 07 C6 should add the item page as a third reading.
2. **Burtgang R15**. The augments page has "Atonement: Enmity +100". The Burtgang item page (rev 598209) says this "is not actually any form of Enmity+, instead being a modifier to Atonement's fTP. +100 translates into +1 to fTP". **Chosen**: no effect, per request rule 2 and spec 07 [A18]. Note that the item page itself agrees with the Atonement page (C1), so the evidence for an `ftp +1, ws ["Atonement"]` effect on Burtgang R15 now comes from two pages. Coordinator review recommended.
3. **"Gates of Tartarus"**. The augments page and Relic Aftermath both spell Claustrum's WS "Gates of Tartarus". weaponskills.json and the WS page use "Gate of Tartarus". **Chosen**: "Gate of Tartarus" (quoted in the Claustrum R15 notes).
4. **Kraken Club (request §4.10)**. The request says the export's `OA2`…`OA8` "already match rev 731136". The page (rev 731136) gives only a measured swing-count distribution from 26,327 rounds: 1 swing 2.08%, 2 swings 10.66%, 3: 22.78%, 4: 28.44%, 5: 21.36%, 6: 10.83%, 7: 3.17%, 8: 0.67%. It notes that this data includes other multi-attack sources. The export has OA2 15, OA3 25, OA4 25, OA5 15, OA6 10, OA7 3, OA8 2, and none of these numbers appear on the page. Kraken Club has no entry here, as the request says, but the claim that the export matches the page is not supported by the page.
5. **Death Penalty Lv3 rates**. The item page marks both rates as uncertain: "double (40%{{Question}}) or triple (20%{{Question}})". Mythic Aftermath 95~119/III gives "40% 2x / 20% 3x" without a question mark. **Chosen**: 40/20, per spec 07 §4.2 and [A8], and noted in the entry. The same applies to Gastraphetes Lv3.
6. **Mandau base data note (export)**. Confirmed. The export's base `Mandau` (and `Mandau R15`) both carry `"TA Damage%": 10`, which the augments page lists only at R15 ("Triple Attack" damage +10%). Not copied. Report this to the export owner.
7. **Blurred Knife +1 (export)**. The export has `OA2: 45`. The page (rev 428163) gives no rate. This is consistent with the request: there is no effect entry and the issue is noted. The export's OA2 for this item is unsupported by BG Wiki.
8. **Fotia Belt "Weapon Skill Accuracy"**. Fotia Belt's page notes say "This is not Weapon Skill Accuracy either ... These items affect Magical WS accuracy as well as Physical WS". The export carries a raw `Weapon Skill Accuracy: 10` on Fotia Gorget and Fotia Belt. Spec 07 X6 leaves that key to the export, so this may matter for magical WS accuracy. Not changed here; `replacesRawKeys` stays `["ftp"]` per the request.
9. **Aeonic off-hand TP Bonus (not modelled)**. The Aeneas, Heishi Shorinken, Sequence, Tishtrya and Tri-edge pages say their TP Bonus "is not applied to weapon skills when it is wield[ed] in the off hand slot". No effect kind covers this, so it is noted in those entries only.
10. **Known spec 07 §10 items, applied as the spec says**:
    - C2: Nirvana's page formulas `floor(TP/10 + 20)` and `floor(TP*0.6 - 80)` are replaced by the standard formulas (A19).
    - C3: see Gaps.
    - C7: Fotia uses fTP, not WSD.
    - C8: the gorget/belt table is used, so only Light lists the Light property and only Shadow lists Darkness.
    - C11: Empyrean aftermath is static by TP band.
11. **Minor uncertainty marks quoted in the notes**:
    - Orpheus's Sash "+1~15" is marked {{verification}} on the page.
    - Ultio Grip "+10%" is marked {{Verification}} on Retribution (S22).
    - Hachirin-no-Obi's page adds "Magic accuracy is increased by an unknown amount" (not modelled).

## Request names vs export and page titles

All 227 request names exist as `Name2` in the stated export file, with `dataName` equal to the export `Name`. Spellings that differ between the export, the request and BG Wiki:

| Export `Name2` | Request text | BG Wiki title used in `url` |
|---|---|---|
| Long Mor IV / Long Mor V (export `Name` is "Lorg Mor") | "Lorg Mor" in the §4.6 list | Lorg Mor (Level 119 II) / Lorg Mor (Level 119 III) |
| Kusanagi-no-Tsurugi IV / V | Kusanagi-no-Tsurugi | Kusanagi (Level 119 II) / Kusanagi (Level 119 III); "Kusanagi-no-Tsurugi" does not exist |
| Fail-not / Fail-not R15 | Fail-not | Fail-Not |
| Demersal Degen +1 / Demersal Degen +1 R15 | Demersal Degen +1 | Demers. Degen +1 ("Demersal Degen +1" redirects) |

## Acceptance checks (request §6)

| Check | Result |
|---|---|
| Every `name` exists as `Name2` in the stated export file | PASS (227/227; `dataName` = export `Name` too) |
| Every `ws` exists in `data/rebuilt/weaponskills.json` (wsDamage `ws`, aftermath `ws`) | PASS |
| Every entry has `url` and `revid` | PASS (each `source` has both too) |
| Every effect value is a number or `null`, with a matching `gaps` line | PASS (entries with nulls have gap lines, and no entry has gap lines without a null) |
| Aftermath levels cover their TP range without overlap | PASS (every aftermath covers 1000–3000 contiguously) |
| Entry count 227; Blurred Knife +1 and both Demersal Degen +1 entries have empty `effects` | PASS |
| Extra: names equal the request §4 lists exactly; kinds, slots, stat names (§8.3), `when` keys and value forms valid; `replacesRawKeys` keys exist on the export entry | PASS |

The worked examples were spot-checked by hand against spec 07 §11:
- Nagi R15 equals the request's §5.2 example in every field except `notes`.
- Naegling equals the §5.1 example.
- Mandau R15 has +40, +20 augmented and `{3: 13}` on the first main-hand swing.
- Chango R15 has +10 augmented and the eight aeonic bands.
- Caliburnus V has PDL `0.003*TP + 3`.
