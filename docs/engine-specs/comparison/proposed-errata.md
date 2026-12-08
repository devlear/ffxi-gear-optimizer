# Proposed errata from the side-by-side check

These are root causes where BG Wiki shows that the **new** engine, its spec or its data is wrong or incomplete. Nothing here has
been applied: the specs (`docs/engine-specs/0*.md`), the rebuilt data and `FFXIGearOptimizer.Engine*` are changed only by the
clean process, after owner review. Causes where the old engine is wrong are in `../differences.md`; `summary.md` maps every
flagged row to these ids.

All pages were read on 2026-12-06 through `https://www.bg-wiki.com/api.php?action=query&prop=revisions&rvprop=ids|content`.
Merit Points tables give the effect **per merit level** (column header "Effect/Merit").

## E1

**Target.** Spec 01 §3.2 (RDM row) and §8 A16.
**Replace** the RDM row's Group 2 cell with:
"Magic Accuracy 5 and Accuracy 5: **+25 Magic Accuracy and +25 Accuracy** ([Merit Points] Red Mage, Effect/Merit: "Magic Accuracy +5", "Accuracy +5")."
**Replace** A16 with: "RDM Group 2 "Magic Accuracy"/"Accuracy" are +5 per merit level, +25 at 5 levels ([Merit Points] gives the value per merit)."
Worked example (f) and any test that uses a capped RDM's Accuracy/MagicAccuracy change by +20.
**Citation.** [Merit Points](https://www.bg-wiki.com/ffxi/Merit_Points), rev 777664, Red Mage Group 2: "Magic Accuracy | Magic Accuracy +5" under "Effect/Merit".
**Fixes.** 12 rows (RDM Accuracy/AccuracyOffHand) and 6 rows (RDM MagicAccuracy) move by +20; with D8 the MagicAccuracy gap becomes −15 (all of it D8).

## E2

**Target.** Spec 01 §3.2 (BLM row, now under "every other job") and spec 08 §3.6.
**Add** a BLM row: Group 1 "none applied by default (the potency merits are per element, see below)"; Group 2 "Elemental Magic
Accuracy 5: **+25 magic accuracy for Elemental Magic** (Nuke, Ja, Helix, Impact)". In spec 08 §3.6, add to the Nuke/Ja/Helix/Impact
"Extra terms": "`+ 25` when the main job is BLM (Group 2 merit, capped default)". Optionally add a `SpellConditions.ElementPotencyMerits`
(0–5, default 0) giving `+2 × levels` MAB for the spell's element (Group 1 "Fire Magic Potency +2 MAB", …).
**Citation.** [Merit Points](https://www.bg-wiki.com/ffxi/Merit_Points), rev 777664, Black Mage Group 2: "Elemental Magic Magic Accuracy | M.Acc +5".
**Fixes.** 6 rows (BLM MagicAccuracy, with D7). No damage row moves at enemy Magic Evasion 0; it matters for resist rates.

## E3

**Target.** Spec 01 §3.2 (NIN row) and spec 08 §3.6, §5.1.
**Replace** the NIN Group 2 cell "none with a stat effect" with: "Ninjutsu Magic Accuracy 5 and Ninjutsu Magic Attack 5: **+25
ninjutsu magic accuracy, +20 Ninjutsu Magic Attack**". In spec 08 §5.1, `NinjutsuMagicAttack = G[Ninjutsu Magic Attack] + 20` when
the main job is NIN; in §3.6 the Ninjutsu row's "Extra terms" becomes "`+ 25` when the main job is NIN".
**Citation.** [Category:Ninjutsu](https://www.bg-wiki.com/ffxi/Category:Ninjutsu), rev 777033: "Group 2 Merits can increase magic attack by 4 and accuracy by 5".
**Fixes.** 48 NIN San rows: the new MAB ratio goes from 1.48 to 1.68 (+13.5%).

## E4

**Target.** Spec 01 §3.4 (passive JP table) and spec 08 §3.4.
**Add** a NIN row to §3.4: "Elemental Ninjutsu Effect: magic damage +2 per level, **+40** at 20 | elemental ninjutsu only (spec 08)".
In spec 08 §3.4, the base damage becomes `D = V + mDMG + 40 (NIN main, capped JP; 2 × category level otherwise) + dINT × M`.
**Citation.** [Ninja](https://www.bg-wiki.com/ffxi/Ninja), rev 697034, Job Points: "Elemental Ninjutsu Effect … Increase magic damage by 2."
**Fixes.** 48 NIN San rows: D 501 → 541 (+8%). With E3 the unresisted San becomes 541 × 2.0 → × 1.68 = 1817; the old 2176 is
then 1817 × 1.066 (D16, old D 577) × 1.06 (D17, potency 2.12) × 1.06 (D18, MAB 1.78), and D19 (hit-rate cap) gives the rest of the
expected-value gap (old 2176 vs new 1444 at Apex Bat; see `../differences.md`).

## E5

**Target.** Spec 04 §3 item 6 (status gate) and §8 A34.
**Replace** item 6 with: "Missing data. If `ftp[i]`, `ftpReplicates`, `hits` or `wsc` is null → `MissingData` as before. If only an
effect value (`effects[<type>].byTp[i]` of type `critRate`, `accuracy`, `attackMultiplier`, `defenseIgnored`) is null, compute with
that effect at its neutral value (crit rate +0, accuracy +0, attack ×1.0, defense ignored 0), set `Status = Ok`, and add a warning
`UnknownEffect:<field>` listing the null fields." This reverses the "no numbers" ruling for effect values only; it needs the owner.
**Data.** No change; the 20 WSs keep `null` where BG Wiki shows `?`.
**Citation.** [Vorpal Blade](https://www.bg-wiki.com/ffxi/Vorpal_Blade), rev 741021: "|100TP=+{{question}}%" (also [Swift Blade](https://www.bg-wiki.com/ffxi/Swift_Blade), rev 740966: "|100TP={{question}}").
**Fixes.** 1008 uncomputed rows, 34 metrics: Asuran Fists, Backhand Blow, Blade: Jin, Blade: Ku, Blade: Rin, Blast Shot, Dancing Edge,
Heavy Shot, Keen Edge, Slug Shot, Sniper Shot, Stringing Pummel, Swift Blade, Tachi: Rana, Ukko's Fury, Vorpal Blade and the
other WSs listed under E5 in `summary.md`.

## E6

**Target.** Spec 05 §7 (API) and §3 (the magical part's TP).
**Add** `decimal TpReturn` to `WsDamageResult`, computed as spec 04 §4.12 for the first hit only (a magical WS lands one "hit"
for TP: base TP from the main weapon's delay × (100 + Store TP)/100); for hybrid WSs, the physical part's TP return.
**Citation.** [Tactical Points](https://www.bg-wiki.com/ffxi/Tactical_Points), rev 781912: "during a Weapon Skill the first hit … will grant full TP".
**Fixes.** 1026 uncomputed tp_return rows (28 magical/hybrid metrics). This is an API gap, not a wrong number; the optimiser
needs the TP return to rank WS sets that chain.

## E7

**Target.** Spec 01 §4.6.
**Replace** "Haste is kept in percent (double), as gear lists it." and the `GearHaste` row with: "Gear haste is stored by the game
as n/1024 where n = 10 × the listed percent (a listed 5% is 50/1024). `GearHaste = min(G[Gear Haste] × 1000 / 1024, 25)` (cap
256/1024), so 26% listed is needed to reach the 25% cap. Magic and job-ability haste are unchanged."
**Citation.** [Attack Speed](https://www.bg-wiki.com/ffxi/Attack_Speed) (Gear Haste redirects here), rev 782546: "people often claim you need 26% gear Haste to hit the 25% Haste cap."
**Fixes.** 12 rows (THF, DNC HasteTotal: new 22% → 21.48%, the old value); small effects on their round damage and TP.

## E8

**Target.** Spec 04 §4.5 step 2 (off-hand hit) and [A21].
**Replace** "and also for Hand-to-Hand (the second fist, using the main weapon's numbers)" with: "Hand-to-Hand gets no extra hit:
the listed number of hits already includes the second fist (one of the listed hits after the first is the off-hand fist, using
the main weapon's numbers). Dual Wield's extra off-hand hit applies only when `OffWeapon != null`." Mark [A21]'s fist clause resolved.
**Citation.** [Asuran Fists](https://www.bg-wiki.com/ffxi/Asuran_Fists), rev 740989: "Delivers an attack comprised of eight hits";
[Dual Wield](https://www.bg-wiki.com/ffxi/Dual_Wield), rev 753673: "subject to the global limit of 8 hits per attack round";
[Category:FTP Replicating WS](https://www.bg-wiki.com/ffxi/Category:FTP_Replicating_WS), rev 599806: Asuran Fists "Base Number of Hits" 8.
An eight-hit WS plus a fist hit would be nine, over the 8-hit limit, so the fist is one of the eight.
**Hand check.** MNK Howling Fist @2000 vs Apex Bat: both engines have base damage 244 (158 + 3 + floor(759 × 0.11)) and fTP 4.638;
the first divergence is the swing count: old 1 main + 1 fist (+ multi-attacks), new 2 main + 1 fist (+ multi-attacks), 4.57 vs
about 3.4 expected swings. The rest is D1, D12 and the hit rate after the first hit (old 52.5%, new 63%).
**Fixes.** All MNK H2H WS rows (new +27% to +118%); expected to drop to the D1/D12/D25 size.
