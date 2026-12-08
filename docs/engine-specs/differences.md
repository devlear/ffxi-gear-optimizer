# Known differences: where the old engine is wrong

> Historical: `tools/EngineComparison` and the old engine it compared against were removed in step 6 (the switch-over), so this run can no longer be repeated.

The side-by-side check (`tools/EngineComparison`, output in `comparison/`) compares the old engine
(`FFXIGearOptimizer.Core/StrictConversion`) with the clean-room engine (`FFXIGearOptimizer.Engine`). This file lists every
root cause where BG Wiki shows that the **old** engine is wrong, so the new engine is expected to differ. Causes where the new
engine or its data is wrong are in `comparison/proposed-errata.md`. `comparison/summary.md` maps every flagged row to these ids.

All pages were read on 2026-12-06 through `https://www.bg-wiki.com/api.php?action=query&prop=revisions&rvprop=ids|content`.
"Cases" are the harness matrix: 12 job sets x 3 enemies x 2 buff passes = 72 cases. Old and new values are from the final run.

## Stats

### D1
**Cause.** The old player has no attribute merits. The new capped build has 15 levels in each attribute (spec 01 §3.1).
**Cases.** All 72 cases: STR..CHR +15 each. The extra STR/DEX/AGI also give Attack +15 (more under attack-percent buffs),
Accuracy +11/+12 (floor 0.75 DEX), Ranged Attack/Accuracy, off-hand +7/+8, and more WSC, fSTR and dINT in every damage number.
**Hand check (WAR/SAM Naegling, no buffs).** Old STR = WAR base 97 + SAM sub bonus 12 + ML 50 + gear 194 = **353**.
New STR = 97 + 12 + 50 + merits 15 + gear 194 = **368** (spec 01 example a–d baseline "ML + merits 65").
**Citation.** [Merit Points](https://www.bg-wiki.com/ffxi/Merit_Points), rev 777664: "Increases any Base Stat of your choice by +1 per merit level."
**Why the old engine is wrong.** The category allows 105 levels (15 per attribute); a capped character has them.

### D2
**Cause.** The old WAR gift table has Accuracy 26; the Warrior gifts add up to 36.
**Cases.** 12 (both WAR sets): Accuracy +22 = 11 (D1) + 10.
**Citation.** [Warrior](https://www.bg-wiki.com/ffxi/Warrior), rev 678043: "Increases physical and ranged accuracy by 10." (Physical Accuracy Bonus gifts 5 + 8 + 10 + 13 = 36).

### D3
**Cause.** The old engine adds the off-hand weapon's Crit Rate (Gleti's Knife R25: Crit Rate 5) to the main hand.
**Cases.** 18 (THF, DNC, COR): CritRate −5 in the new engine (the new engine applies it to the off hand only, spec 01 §5.3).
**Citation.** [Dual Wield](https://www.bg-wiki.com/ffxi/Dual_Wield), rev 753673, "Regarding Offhand Stats": "Derived stats (Accuracy, Attack, Evasion) except for Critical Hit Rate" have full effect on both hands.

### D4
**Cause.** The old THF merit table gives Accuracy +15 and Ranged Accuracy +15 at all times (the Ambush merit).
**Cases.** 12 (THF): Accuracy and off-hand Accuracy −4 = +11 (D1) − 15.
**Citation.** [Ambush](https://www.bg-wiki.com/ffxi/Ambush), rev 734995: "Adds 3 Accuracy and Ranged Accuracy per merit level when behind the monster."
**Why.** It is positional; the new engine models no position, so it is not part of the default stat sheet.

### D5
**Cause.** The old engine builds hand-to-hand attack from STR x 1.0; the new one uses floor(STR x 0.75) (spec 01 E12).
**Cases.** 6 (MNK): Attack −91 (old STR ~365 x 0.25).
**Citation.** [Strength](https://www.bg-wiki.com/ffxi/Strength), rev 717082, "History of STR to Attack" table, latest column: "H2H … 0.75".

### D6
**Cause.** The old SAM and RNG gift tables have no Magic Accuracy (BG Wiki: 36 each).
**Cases.** 12 (SAM, RNG): MagicAccuracy +36.
**Citation.** [Samurai](https://www.bg-wiki.com/ffxi/Samurai), rev 696531, and [Ranger](https://www.bg-wiki.com/ffxi/Ranger), rev 752364: "Magic Accuracy Bonus … Increases magic accuracy by 5." (gifts 5 + 8 + 10 + 13 = 36).

### D7
**Cause.** The old BLM table has Magic Accuracy 52 = gift 42 + 10; BLM's "Magic Accuracy Bonus" job points give +1 per level, +20 at 20.
**Cases.** 6 (BLM): with E2, MagicAccuracy −15 = +10 (this) − 25 (E2).
**Citation.** [Job Points](https://www.bg-wiki.com/ffxi/Job_Points), rev 781447, Black Mage: "Increase magic accuracy by 1."

### D8
**Cause.** The old RDM merit table gives Magic Accuracy 40 to every spell. RDM's Group 2 merit is +5 per level (25 at 5) and the
Group 1 merits are per element ("Fire Magic Accuracy" +2 per level, fire spells only).
**Cases.** 6 (RDM): with E1, MagicAccuracy −35 (old 90 + 40; new 70 + 20 + 5).
**Citation.** [Merit Points](https://www.bg-wiki.com/ffxi/Merit_Points), rev 777664, Red Mage: "Fire Magic Accuracy | +2 M.Acc".

### D9
**Cause.** The old BLM merit table gives Magic Attack +10 to every spell. BLM's Group 1 potency merits are per element.
**Cases.** 6 (BLM): MagicAttackBonus −10; every BLM nuke, -ja and helix is about 2% lower in the new engine for this reason.
**Citation.** [Merit Points](https://www.bg-wiki.com/ffxi/Merit_Points), rev 777664, Black Mage: "Fire Magic Potency | +2 MAB".
**Note.** A capped BLM would put 5 levels into one element; the new engine has no option for that yet (proposed-errata E2).

### D10
**Cause.** The old player adds Store TP +10 (and Subtle Blow +10) whenever NIN is the main job. No NIN trait, gift, merit or job
point gives Store TP.
**Cases.** 6 (NIN): StoreTP −10; NIN round TP and WS TP return (about −5%).
**Citation.** [Store TP](https://www.bg-wiki.com/ffxi/Store_TP), rev 746863, trait levels: "jlevels=SAM10, BLU69*" (only SAM and BLU have the trait).

### D11
**Cause.** In the melee round, the old engine gives every hit after the first of each hand a flat 10 TP x (1 + Store TP). That is the
weapon skill rule; in a melee round every hit gets the full TP.
**Cases.** All 72 round:tp rows (67 flagged); the new engine is up to 161 TP per round higher (one RDM case 1 TP lower), most with DA/TA/QA.
**Citation.** [Tactical Points](https://www.bg-wiki.com/ffxi/Tactical_Points), rev 781912: "the TP return of each hit is identical for each consecutive hit".

## Physical damage

### D12
**Cause.** The old average pDIF is the plain mean of the lower and upper limits. BG Wiki's average adds the pDIF = 1 "spike" for
wRatio 0.5–1.5 (up to 33%), which the new engine models (spec 04 §4.9.4).
**Size.** At ratio 1.10 the old mean is 1.1139 and the new 1.0759 (both × 1.025): new −3.4% per non-critical hit.
**Cases.** All melee rounds and physical WSs; together with D1 it moves most physical WSs by −5% to +25%. The rest is not
decomposed (U4 in `summary.md`).
**Citation.** [PDIF](https://www.bg-wiki.com/ffxi/PDIF), rev 758336: "requires accounting for the "spike" frequency(%) of the pDIF=1 occurance".

### D13
**Cause.** For magical WSs (and the magical part of hybrid WSs) the old engine returns only the dSTAT term (−17 to +11, or 0).
**Cases.** 828 rows (28 magical/hybrid WS metrics, 11 of the 12 job sets); the new engine gives thousands.
**Citation.** [Category:Weapon Skills](https://www.bg-wiki.com/ffxi/Category:Weapon_Skills), rev 766547: "Magic Weapon Skills - Base their damage on an element and never miss."

### D14
**Cause.** The old engine's ranged WS path returns about 0 damage and TP for every ranged WS (physical and magical).
**Cases.** 468 rows (COR, RNG; 13 metrics), plus the uncomputed ranged rows.
**Citation.** [Last Stand](https://www.bg-wiki.com/ffxi/Last_Stand), rev 741164: "Damage varies with TP. Delivers a twofold attack, ammunition permitting."

### D15
**Cause.** (a) The old `WeaponSkillInfo` has no branch for some low-tier melee WSs (Flat Blade, Sturmwind, Tachi: Hobaku,
Shoulder Tackle, Shadowstitch, Spirit Taker, Vorpal Blade, …): it returns fTP = the gear's fTP bonus and no WSC. The harness now
marks those old rows as not computed. (b) Non-standard WSs (Atonement, Spirits Within, Energy Drain/Steal, Myrkr) are
`Unsupported`/`NoDamage` in the new engine by design (spec 04 scope).
**Cases.** 684 rows, 20 metrics; no number on at least one side.
**Citation.** [Atonement](https://www.bg-wiki.com/ffxi/Atonement), rev 741075: "|class=Breath" (enmity-based damage, outside the physical/magical formulas).

## Spells

### D16
**Cause.** The old engine clamps dINT at 0 for every spell. NIN's INT (243 new / 228 old) is below the Apex mobs' INT (267), so
the old San base damage ignores the negative dINT (old D 577 vs new 501).
**Cases.** 48 NIN San rows (with D17, D18, E3, E4).
**Citation.** [Magic Damage](https://www.bg-wiki.com/ffxi/Magic_Damage), rev 777379: "For dINT < 0, reduced M values apply."

### D17
**Cause.** The old San skill potency uses the range 276–500 and caps at 2.12. BG Wiki: range 275–475, so at most 2.0.
**Cases.** 48 NIN San rows: old ×2.12 vs new ×2.0 (+6% in the old engine).
**Citation.** [Category:Ninjutsu](https://www.bg-wiki.com/ffxi/Category:Ninjutsu), rev 777033: San "(Ninjutsu Skill - 275) × 0.5" with skill maximum "475".

### D18
**Cause.** The old NIN merit table gives Ninjutsu Magic Attack +30; the Group 2 merit gives at most +20.
**Cases.** 48 NIN San rows (old MAB ratio 1.78 vs new 1.48; the new engine lacks the merit entirely, E3).
**Citation.** [Category:Ninjutsu](https://www.bg-wiki.com/ffxi/Category:Ninjutsu), rev 777033: "to a maximum of +20 Magic Attack Bonus and/or +25 Magic Accuracy".

### D19
**Cause.** With enemy Magic Evasion 0 the old engine uses a magic hit rate of 1.0. Magic hit rate is capped at 95%, so the new
engine expects 5% of casts to be at least half resisted.
**Cases.** 232 flagged spell rows: about −2.6% in the new engine. After the harness fixes this is the whole difference for
Stone V, Thunder V (BLM) and all Quick Draw shots.
**Citation.** [Magic Hit Rate](https://www.bg-wiki.com/ffxi/Magic_Hit_Rate), rev 722157: "Magic Hit Rate, like normal hit rate, is capped at 95%."

### D20
**Cause.** Several old dINT band values differ from BG Wiki's Magic Damage tables. The -ja table drops the 1387/3.75 band, so
every later band is one step early (old Thundaja D at dINT 204 = 2465, BG Wiki/new at dINT 219 = 2222). The V tables have
1200/1140/1170 for the 50–99 band of Thunder/Fire/Blizzard V (BG Wiki 1100/1040/1070); the VI tables have 2100 for the 200–299
band (BG Wiki Fire VI 2160, Thunder VI 2200).
**Cases.** -ja: 36 rows, new −14%; RDM V nukes: new −5% to −8%; BLM VI: new +1%.
**Citation.** [Magic Damage](https://www.bg-wiki.com/ffxi/Magic_Damage), rev 777379, Thundaja row: "1000 4 1200 3.75 1387 3.75 1762 2.9 2052 2".

### D21
**Cause.** The old ammo data for Seki Shuriken has no `Type`/`Skill Type`, so the old player zeroes the NIN's throwing ranged
attack and accuracy.
**Cases.** 12 (NIN): RangedAttack +880..+2125, RangedAccuracy +1088..+1146 in the new engine.
**Citation.** [Seki Shuriken](https://www.bg-wiki.com/ffxi/Seki_Shuriken), rev 748501: "|weapon skill=Throwing".

### D22
**Cause.** The old engine gives Naegling a fixed +13% WS attack. BG Wiki: the bonus is Attack +1% per buff on the player, so it
is +0% in the `buffs:none` pass.
**Cases.** All Naegling WSs (WAR, COR, RNG Savage Blade etc.): new about −9% to −11% after D1/D12 in the `none` pass.
**Citation.** [Naegling](https://www.bg-wiki.com/ffxi/Naegling), rev 766319: "Attack +1% per buff effect."

### D23
**Cause.** The old engine ignores the Utu Grip WSC bonus (old Tachi: Fudo WSC 301.6, new 346 = +0.1 × DEX).
**Cases.** Every 2H set with Utu Grip (SAM, DRK, WAR Ukonvasara): new about +5% to +9% after D1/D12.
**Citation.** [Utu Grip](https://www.bg-wiki.com/ffxi/Utu_Grip), rev 706796: "Adds a 10% DEX Modifier to any WS".

### D24
**Cause.** The old engine has no WS accuracy stat, so Fotia Gorget / Fotia Belt "Weapon Skill Accuracy+10" is ignored. The gap
grows as hit rate falls (WAR Savage Blade vs Lugcrawler: old first-hit 20.5%, new 36%).
**Cases.** All WS rows with Fotia gear; small at Apex Bat (hit rates near cap), large against Lugcrawler and Archaic Cog.
Hand check, WAR Ukonvasara King's Justice @2000 vs Archaic Cog (row +36%): old first-hit accuracy 1352 + 100 vs evasion 1551
gives 25.5%; new 1373 (D1: +21) + 10 (Fotia) + 100 gives 41%, so D1 and D24 each add about 5 points of hit rate on a hit
that carries most of the damage. WSC 231.5 vs 275 (D23 + D1) and D12 make up the rest.
**Citation.** [Fotia Gorget](https://www.bg-wiki.com/ffxi/Fotia_Gorget), rev 670641: "Latent effect: Weapon Skill Accuracy+10".

### D25
**Cause.** The old WS data has values that differ from the current BG Wiki pages (which the new data copies):
Fast Blade fTP 1/1.5/2 (wiki 1/3/5), Slice 1.5/1.75/2 (1/2.5/4.125), Tachi: Enpi 1/1.5/2 (1/2/4), Tachi: Shoha fTP
1.375/2.1875/2.6875 (1.375/3.25/4.625) and attack ×2.375 (×1.375), Full Swing 1/3/5 (1/3/9), Heavy Swing 1/1.25/2.25 (1/2/3),
Retribution 2/2.5/3 (2/3/5), Blade: Retsu 0.5/1.5/2.5 (1), Exenterator fTP 1.0 (1.1875), Combo 1/2.4/3.4 (1/3.75/5.5),
Viper Bite 2 hits (1), Blade: Kamu attack ×2.25 (×3.0), Iron Tempest attack ×2/2.2/2.5 (×1/2/3.5), Quietus defense ignored
0.1/0.3/0.5 (0.125/0.375/0.625), and one hit fewer for Dragon Kick, Howling Fist, Spinning Attack and Tornado Kick.
**Cases.** Those WSs only; size follows the fTP/attack ratio (e.g. Exenterator new +12%, Fast Blade new up to +150% at 3000 TP).
**Citation.** [Fast Blade](https://www.bg-wiki.com/ffxi/Fast_Blade), rev 741012: "|200TP=3.0"; [Tachi: Shoha](https://www.bg-wiki.com/ffxi/Tachi:_Shoha),
rev 741115: "|atkmod=1.35~1.45 (1.375)" and "|300TP=4.625"; other values from each WS page's revid in the new data.

### D26
**Cause.** The old `Pdif.GetAvgPdifMelee` adds the crit rate twice: once to wRatio (`wratio = cratio + critRate`) and again to the
result (`pdif += critRate`), so an average crit is worth about +2 pDIF instead of +1. The new engine adds 1 to wRatio for crits only.
Hand check, THF Evisceration @2000 vs Apex Bat: ratio 1.12, crit 0.8875; old pDIF = (1.975 + 0.8875) × 1.025 = 2.934;
with the crit counted once it would be 2.024 (−31%), against a −29% row difference.
**Cases.** All WSs whose crit rate varies with TP (Evisceration, Chant du Cygne, Blade: Hi, Raging Rush, Victory Smite:
new −10% to −29%), every WS used with crit-rate gear, and melee round damage (smaller, base crit rate only).
**Citation.** [PDIF](https://www.bg-wiki.com/ffxi/PDIF), rev 758336: "If you critical hit: wRatio = (cRatio + 1)" (added once, before the limits).

### D27
**Cause.** Smite with percentage attack buffs (Berserk, Warcry, Chaos Roll). The old engine adds Smite into Attack% with the
buffs, `(base + flat) × (1 + smite + Σbuffs)`; the new engine applies Smite first, `floor(pre × (256 + smite)/256)`, then the buffs
multiply (spec 01 [A21]). With WAR Smite 51/256 and +60% of buffs the new engine is about +12% attack.
**Cases.** DRK, SAM, WAR (2H) `stat:Attack` rows in buff passes with differences over 30.
**Verdict.** Not decided by BG Wiki: the pages give the values in different units (Smite and Berserk out of 256, Chaos Roll out of
1024) but none says how they stack. Owner's call; the new engine keeps spec 01 [A21].
**Citation.** [Smite](https://www.bg-wiki.com/ffxi/Smite), rev 569256: "+19.9% [51/256]"; [Chaos Roll](https://www.bg-wiki.com/ffxi/Chaos_Roll),
rev 766792: "9.76% (100/1024)"; [Berserk](https://www.bg-wiki.com/ffxi/Berserk), rev 775019; [Attack](https://www.bg-wiki.com/ffxi/Attack), rev 587629 (no stacking rule).

### D28
**Cause.** The old engine adds the ranged weapon's TP Bonus to melee WSs. RNG with Fomalhaut (TP Bonus +500) gets effective TP
2050 for Savage Blade at 1000 TP (old) against 1550 (new: Fomalhaut only counts for Marksmanship WSs).
**Cases.** RNG-WAR Fomalhaut melee WSs: Savage Blade @1000 vs Apex Bat old fTP 10.425 vs new 7.4375, row −18% (−34% after D1/D12);
at 2000+ the old TP is capped at 3000, so the gap shrinks and turns positive at 3000. The rest at Lugcrawler/Archaic Cog is D24 + D1
(first-hit rate 35.5% old vs 41% new at Apex Bat).
**Citation.** [TP Bonus](https://www.bg-wiki.com/ffxi/TP_Bonus), rev 774982: Fomalhaut in the ranged slot "will grant TP Bonus to Marksmanship Weapon Skills only".
