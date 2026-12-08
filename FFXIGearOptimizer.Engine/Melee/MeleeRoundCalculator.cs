using FFXIGearOptimizer.Engine.Buffs;
using FFXIGearOptimizer.Engine.Enemies;
using FFXIGearOptimizer.Engine.ItemEffects;
using FFXIGearOptimizer.Engine.WeaponSkills;

namespace FFXIGearOptimizer.Engine.Melee;

/// <summary>
/// Spec 06: the expected result of one melee auto-attack round and TP gain. Pure. Damage and probabilities in double
/// (§4.2); the TP chain (delay → TpBase → TpPerHit) and the hand-to-hand skill term in decimal so their floors are exact.
/// </summary>
public static class MeleeRoundCalculator
{
    private const double Randomizer = 1.025; // mean of the 1.00–1.05 melee randomizer (S15)

    /// <summary>
    /// = <c>Compute(MeleeInputs.From(player, loadout, buffs), enemy, options ?? MeleeOptions.Default)</c>.
    /// Spec 07 item effects are not applied (erratum I9); callers that use item effects call the overload that takes
    /// <see cref="ItemEffectTotals"/>.
    /// </summary>
    /// <param name="buffs">The same effects that produced <paramref name="player"/> (from <c>BuffResolver.Resolve</c>).</param>
    public static MeleeRoundResult Compute(PlayerStats player, EnemyStats enemy, MeleeLoadout loadout, BuffEffects buffs,
        MeleeOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(enemy);
        ArgumentNullException.ThrowIfNull(loadout);
        ArgumentNullException.ThrowIfNull(buffs);
        var o = options ?? MeleeOptions.Default;
        Validate(enemy, o);
        return Compute(MeleeInputs.From(player, loadout, buffs), enemy, o);
    }

    /// <summary>
    /// Spec 07 X5: as <see cref="Compute(PlayerStats, EnemyStats, MeleeLoadout, BuffEffects, MeleeOptions?)"/> with the round's item
    /// effects: occasional attacks added to each hand's OA table, occasional k× damage, Hachimonji's Store TP conversion and
    /// Karambit's critical-hit Store TP. Resolve <paramref name="itemEffects"/> for a melee round (no WS) and compute
    /// <paramref name="player"/> with the same totals (aftermath and auto-attack stats come from the stat sheet).
    /// Erratum I6's catalog check is not made here: the loadout carries no <see cref="GameData"/>, and spec 06 reads neither of
    /// the raw keys spec 07 replaces (<c>ftp</c>, <c>Elemental Bonus</c>), so nothing can be counted twice.
    /// </summary>
    public static MeleeRoundResult Compute(PlayerStats player, EnemyStats enemy, MeleeLoadout loadout, BuffEffects buffs,
        ItemEffectTotals itemEffects, MeleeOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(enemy);
        ArgumentNullException.ThrowIfNull(loadout);
        ArgumentNullException.ThrowIfNull(buffs);
        ArgumentNullException.ThrowIfNull(itemEffects);
        var o = options ?? MeleeOptions.Default;
        Validate(enemy, o);
        return Compute(MeleeInputs.From(player, loadout, buffs).WithItemEffects(itemEffects), enemy, o);
    }

    /// <summary>Test seam (§6.4).</summary>
    internal static MeleeRoundResult Compute(MeleeInputs x, EnemyStats enemy, MeleeOptions options)
    {
        // ---- 1. Validate (§2.5, §2.6, §3.4).
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(enemy);
        ArgumentNullException.ThrowIfNull(options);
        Validate(enemy, options);

        // ---- 2. Weapon class, dual wield, fists (§2.2, §3.2).
        var cls = x.WeaponClass;
        if (!Enum.IsDefined(cls)) throw new ArgumentException("Unknown weapon class.", nameof(x));
        bool h2h = cls == MeleeWeaponClass.HandToHand;
        if (x.DualWielding && cls != MeleeWeaponClass.OneHanded) throw new ArgumentException("Only one-handed weapons dual wield.", nameof(x));
        if (h2h && x.Fists is not (1 or 2)) throw new ArgumentException("Hand-to-hand has 1 or 2 fists.", nameof(x));
        bool dw = x.DualWielding;
        int fists = h2h ? x.Fists : 0;
        bool hasOff = dw || fists == 2;
        CheckOa(x.MainOA, nameof(MeleeInputs.MainOA));
        if (dw) CheckOa(x.SubOA, nameof(MeleeInputs.SubOA));
        if (x.SecondFistOA is not null) CheckOa(x.SecondFistOA, nameof(MeleeInputs.SecondFistOA));
        double storeTp = x.StoreTP;
        if (x.StoreTpMultiAttack is { } stm && storeTp > 0)
        {
            // Spec 07 §3.10 (Hachimonji): total Store TP converted to Double/Triple/Quadruple Attack for auto-attacks.
            decimal st = (decimal)storeTp;
            x = x with
            {
                DoubleAttack = x.DoubleAttack + (double)stm.Converted(ItemEffectStat.DoubleAttack, st),
                TripleAttack = x.TripleAttack + (double)stm.Converted(ItemEffectStat.TripleAttack, st),
                QuadAttack = x.QuadAttack + (double)stm.Converted(ItemEffectStat.QuadAttack, st),
            };
        }

        // ---- 3. Delay (§3.1), then TP per hit (§3.6).
        decimal dMain = (decimal)x.MainDelay;
        decimal b = x.BlitzerPct / 100m;
        decimal baseDelay, reduced, tpDelay;
        if (h2h)
        {
            baseDelay = 480 + dMain;
            reduced = baseDelay - (decimal)x.MartialArts;
            tpDelay = reduced * (1 - b) / 2;
        }
        else if (dw)
        {
            baseDelay = dMain + (decimal)x.SubDelay;
            reduced = baseDelay * (1 - (decimal)x.DualWield / 100);
            tpDelay = reduced / 2 * (1 - b);
        }
        else
        {
            baseDelay = dMain;
            reduced = dMain;
            tpDelay = dMain * (1 - b);
        }
        if (baseDelay <= 0) throw new ArgumentException("The weapon has no delay.", nameof(x));
        double baseD = (double)baseDelay;
        double roundRaw = (double)(reduced * (1 - b)) * (1 - x.HasteTotal / 100);
        double limit = 0.2 * baseD;
        double round = Math.Max(roundRaw, limit);
        double seconds = round / options.DelayPerSecond;
        int tpPerHit = TpPerHit(tpDelay, x.StoreTP);

        // ---- 4. Hit rates (§3.3) and crit rates (§3.9).
        int mainCap = cls is MeleeWeaponClass.OneHanded or MeleeWeaponClass.HandToHand ? 99 : 95;
        int eva = enemy.Evasion;
        int mainHit = HitRate(x.Accuracy, eva, mainCap);
        int offHit = dw ? HitRate(x.AccuracyOffHand, eva, 95) : mainHit; // second fist = main hand [M7]
        int dexBonus = WeaponSkillCalculator.DDexBonus(x.Dex - enemy.Agi);
        double mainCrit = x.AllMeleeHitsCritical ? 1 : P(x.CritRate + dexBonus);
        double offCrit = !dw ? mainCrit : x.AllMeleeHitsCritical ? 1 : P(x.CritRateOffHand + dexBonus);

        // ---- 6. Slot distributions (§3.4), Zanshin (§3.7), 8-attack limit → expected swings.
        var mainDist = Distribution(x, x.MainOA);
        double[] offDist = hasOff ? Distribution(x, dw ? x.SubOA : x.SecondFistOA ?? x.MainOA) : [];
        bool kicks = h2h && x.KickAttacks > 0;                 // R5: Kick is null when KickAttacks ≤ 0
        double kickChance = kicks ? P(x.KickAttacks) : 0;
        double eMain = 0, eOff = 0, eKick = 0;
        int jFrom = hasOff ? 1 : 0, jTo = hasOff ? 8 : 0;
        for (int i = 1; i <= 8; i++)
        {
            double pi = mainDist[i];
            if (pi == 0) continue;
            for (int j = jFrom; j <= jTo; j++)
            {
                double pij = hasOff ? pi * offDist[j] : pi;
                if (pij == 0) continue;
                int keptOff = Math.Min(j, 8 - i);                 // off hand dropped first [M9]
                int keptKick = Math.Min(1, 8 - i - keptOff);       // then the kick
                eMain += pij * i;
                eOff += pij * keptOff;
                eKick += pij * kickChance * keptKick;
            }
        }

        bool zanshin = !dw && !h2h && x.Zanshin > 0;              // [M11], [M11b]
        double eZanshin = 0;
        if (zanshin)
        {
            double z = P(x.Zanshin), h = mainHit / 100.0, p1 = mainDist[1];
            bool hassoZanshin = x.HassoActive && x.MainJob == Job.Sam
                                && cls is MeleeWeaponClass.TwoHanded or MeleeWeaponClass.GreatKatana or MeleeWeaponClass.Scythe;
            eZanshin = hassoZanshin ? p1 * ((1 - h) * Math.Min(1, 1.25 * z) + h * z / 4) : p1 * (1 - h) * z;
        }

        // ---- 5. Per-kind damage (§3.10; Daken §3.8).
        double capNc = cls switch
        {
            MeleeWeaponClass.OneHanded => 3.25,
            MeleeWeaponClass.HandToHand or MeleeWeaponClass.GreatKatana => 3.5,
            MeleeWeaponClass.TwoHanded => 3.75,
            _ => 4.0, // Scythe
        };
        double dl = x.DamageLimitTrait / 256, pdl = 1 + x.Pdl / 100;
        double cNc = (capNc + dl) * pdl, cC = (capNc + 1 + dl) * pdl;   // [M5], [M6]
        int deltaStr = x.Str - enemy.Vit;
        double def = enemy.Defense;
        int skillTerm = h2h ? (int)Math.Floor(x.MainHandSkill * 0.11m) : 0; // [M4b]

        decimal mainD = h2h ? (decimal)x.MainDamage + 3 + skillTerm : (decimal)x.MainDamage;
        int mainRank = WeaponSkillCalculator.WeaponRank((int)x.MainDamage, h2h);
        double w = x.Attack / def;
        var main = Melee(eMain, mainHit, mainCrit, mainD, mainRank, deltaStr, w, cNc, cC, x.CritDamage, tpPerHit);

        MeleeHitKind? off = null;
        if (dw)
        {
            // R5: a dual-wield off hand uses Main's (one-handed) caps.
            int offRank = WeaponSkillCalculator.WeaponRank((int)x.SubDamage, false);
            off = Melee(eOff, offHit, offCrit, (decimal)x.SubDamage, offRank, deltaStr, x.AttackOffHand / def, cNc, cC, x.CritDamage, tpPerHit);
        }
        else if (fists == 2)
        {
            off = Melee(eOff, offHit, offCrit, mainD, mainRank, deltaStr, w, cNc, cC, x.CritDamage, tpPerHit);
        }

        MeleeHitKind? kick = null;
        if (kicks)
        {
            decimal kickD = 3 + skillTerm + (decimal)x.KickAttacksDamage;
            int kickRank = WeaponSkillCalculator.WeaponRank((int)x.KickAttacksDamage, true); // floor((3 + KAD) / 9) [M10]
            kick = Melee(eKick, mainHit, mainCrit, kickD, kickRank, deltaStr, w, cNc, cC, x.CritDamage, tpPerHit);
        }

        MeleeHitKind? zan = null;
        if (zanshin)
        {
            int zHit = HitRate(x.Accuracy + 34, eva, mainCap);
            zan = Melee(eZanshin, zHit, mainCrit, mainD, mainRank, deltaStr, w, cNc, cC, x.CritDamage, tpPerHit);
        }

        MeleeHitKind? dak = x.HasShuriken && x.Daken > 0 ? Daken(x, enemy, dl, pdl, deltaStr) : null;

        // ---- Spec 07 X5: occasional k× damage, Hachimonji TP, Karambit critical-hit Store TP.
        main = Scale(main, x.MainAllHitsFactor, x.MainFirstSwingFactor);
        if (off is not null) off = Scale(off, dw ? x.OffAllHitsFactor : x.MainAllHitsFactor, 1);
        if (zan is not null) zan = Scale(zan, x.MainAllHitsFactor, 1);
        if (x.StoreTpMultiAttack is not null && x.StoreTP > 0 && !dw && !h2h)
        {
            // I9: during a multi-attack proc TP/hit is not modified by Store TP; single hits are (no off hand: two-handed).
            int tp0 = TpPerHit(tpDelay, 0);
            double single = mainDist[1], multi = 0;
            for (int i = 2; i <= 8; i++) multi += mainDist[i] * i;
            main = main with { TpPerRound = main.HitRate / 100.0 * (single * tpPerHit + multi * tp0) };
        }
        if (x.CritHitStoreTP != 0)
        {
            int tpCrit = TpPerHit(tpDelay, x.StoreTP + x.CritHitStoreTP);
            main = CritTp(main, tpCrit);
            if (off is not null) off = CritTp(off, tpCrit);
            if (kick is not null) kick = CritTp(kick, tpCrit);
            if (zan is not null) zan = CritTp(zan, tpCrit);
        }

        // ---- 7. Per round and time to TP (§3.11).
        double swings = main.ExpectedSwings, hits = main.ExpectedHits, dpr = main.DamagePerRound, tpr = main.TpPerRound;
        Add(off, ref swings, ref hits, ref dpr, ref tpr);
        Add(kick, ref swings, ref hits, ref dpr, ref tpr);
        Add(zan, ref swings, ref hits, ref dpr, ref tpr);
        Add(dak, ref swings, ref hits, ref dpr, ref tpr);

        // ---- Spec 09: enspell damage on the hits that carry it (TP unchanged).
        EnspellBreakdown? enspell = null;
        if (options.Enspell is { } es)
        {
            enspell = EnspellCalculator.Evaluate(es, enemy, dw, mainHit, main.ExpectedHits, off?.ExpectedHits ?? 0,
                kick?.ExpectedHits ?? 0, zan?.ExpectedHits ?? 0);
            dpr += enspell.DamagePerRound;
        }

        double need = Math.Max(0, options.TargetTP - options.StartTP);
        double rounds = need == 0 ? 0 : tpr > 0 ? need / tpr : double.PositiveInfinity;
        // Erratum R3: a whole number of rounds computed as n + ε in double counts as n.
        int whole = double.IsPositiveInfinity(rounds) ? int.MaxValue : (int)Math.Ceiling(rounds - 1e-9);

        return new MeleeRoundResult
        {
            WeaponClass = cls,
            DualWielding = dw,
            Fists = fists,
            BaseDelay = baseD,
            ReducedDelay = (double)reduced,
            TpDelay = (double)tpDelay,
            RoundDelayRaw = roundRaw,
            RoundDelay = round,
            AtDelayCap = roundRaw < limit,
            DelayReduction = 1 - round / baseD,
            DelayReductionUncapped = 1 - roundRaw / baseD,
            SecondsPerRound = seconds,
            TpPerHit = tpPerHit,
            MainSwingDistribution = mainDist,
            OffHandSwingDistribution = offDist,
            Main = main,
            OffHand = off,
            Kick = kick,
            Zanshin = zan,
            Daken = dak,
            ExpectedSwings = swings,
            ExpectedHits = hits,
            DamagePerRound = dpr,
            TpPerRound = tpr,
            DamagePerSecond = dpr / seconds,
            TpPerSecond = tpr / seconds,
            EnspellDamagePerRound = enspell?.DamagePerRound ?? 0,
            Enspell = enspell,
            RoundsToTarget = rounds,
            RoundsToTargetWhole = whole,
            SecondsToTarget = rounds * seconds,
        };
    }

    /// <summary>
    /// Spec 07 §3.5: every hit of the kind × <paramref name="all"/>; the round's first swing (one per round, given it lands)
    /// × <paramref name="first"/> in addition. Per-hit damage becomes the average over the kind's hits.
    /// </summary>
    private static MeleeHitKind Scale(MeleeHitKind k, double all, double first)
    {
        if (all == 1 && first == 1) return k;
        double dph = k.DamagePerHit * all;
        double dpr = k.ExpectedHits * dph + (first != 1 ? k.HitRate / 100.0 * dph * (first - 1) : 0);
        return k with { DamagePerHit = k.ExpectedHits > 0 ? dpr / k.ExpectedHits : dph, DamagePerRound = dpr };
    }

    /// <summary>Karambit: a landed critical hit gains <paramref name="tpCrit"/> instead of the kind's TP per hit.</summary>
    private static MeleeHitKind CritTp(MeleeHitKind k, int tpCrit) =>
        k with { TpPerRound = k.ExpectedHits * ((1 - k.CritRate) * k.TpPerHit + k.CritRate * tpCrit) };

    private static void Validate(EnemyStats enemy, MeleeOptions o)
    {
        if (enemy.Defense < 1)
            throw new ArgumentOutOfRangeException(nameof(enemy), enemy.Defense, "Enemy Defense must be at least 1.");
        if (!(o.TargetTP > 0 && o.TargetTP <= 3000))
            throw new ArgumentOutOfRangeException(nameof(o), o.TargetTP, "TargetTP must be in (0, 3000].");
        if (!(o.StartTP >= 0) || double.IsPositiveInfinity(o.StartTP))
            throw new ArgumentOutOfRangeException(nameof(o), o.StartTP, "StartTP must be at least 0.");
        if (!(o.DelayPerSecond > 0) || double.IsPositiveInfinity(o.DelayPerSecond))
            throw new ArgumentOutOfRangeException(nameof(o), o.DelayPerSecond, "DelayPerSecond must be above 0.");
    }

    private static void CheckOa(double[] oa, string name)
    {
        ArgumentNullException.ThrowIfNull(oa, name);
        if (oa.Length != 9) throw new ArgumentException("An OA table has 9 entries (index = attack count).", name);
        double sum = 0;
        for (int k = 2; k <= 8; k++)
        {
            if (oa[k] < 0) throw new ArgumentException($"OA{k} is negative.", name);
            sum += oa[k];
        }
        if (sum > 100) throw new ArgumentException($"The OA2…OA8 chances add up to {sum}%, over 100%.", name);
    }

    private static void Add(MeleeHitKind? k, ref double swings, ref double hits, ref double dpr, ref double tpr)
    {
        if (k is null) return;
        swings += k.ExpectedSwings;
        hits += k.ExpectedHits;
        dpr += k.DamagePerRound;
        tpr += k.TpPerRound;
    }

    /// <summary>§3.3 (S17): min(cap, max(20, 75 + floor((acc − Evasion) / 2))); the same rule as spec 04 with dLVL = 0 [M2].</summary>
    private static int HitRate(int accuracy, int evasion, int cap) => WeaponSkillCalculator.HitRate(accuracy, evasion, 0, cap);

    /// <summary>p(x) = min(max(x, 0), 100) / 100.</summary>
    private static double P(double pct) => Math.Min(Math.Max(pct, 0), 100) / 100;

    /// <summary>§3.4: one slot's swing distribution before the 8-attack limit; index 1…8, [0] = 0.</summary>
    private static double[] Distribution(MeleeInputs x, double[] oa)
    {
        var p = new double[9];
        double q = P(x.QuadAttack), t = P(x.TripleAttack), d = P(x.DoubleAttack);
        p[4] += q;
        p[3] += (1 - q) * t;
        p[2] += (1 - q) * (1 - t) * d;
        double r = (1 - q) * (1 - t) * (1 - d);
        double sum = 0;
        for (int k = 2; k <= 8; k++)
        {
            double o = oa[k] / 100;
            p[k] += r * o;
            sum += o;
        }
        p[1] += r * (1 - sum);
        return p;
    }

    /// <summary>§3.10 for one melee hit kind (fists, weapons, kicks, Zanshin).</summary>
    private static MeleeHitKind Melee(double swings, int hitRate, double crit, decimal d, int rank, int deltaStr, double w,
        double capNc, double capC, double critDamage, int tpPerHit)
    {
        decimal fStr = WeaponSkillCalculator.FStr(deltaStr, rank);
        int @base = (int)Math.Floor(d + fStr);
        double enc = ExpectedPdif(w, capNc);
        double ec = ExpectedPdif(w + 1, capC);
        double dph = @base * Randomizer * ((1 - crit) * enc + crit * ec * (1 + critDamage / 100));
        double hits = swings * hitRate / 100;
        return new MeleeHitKind
        {
            ExpectedSwings = swings,
            HitRate = hitRate,
            ExpectedHits = hits,
            CritRate = crit,
            WeaponDamage = (double)d,
            WeaponRank = rank,
            FStr = (double)fStr,
            BaseDamage = @base,
            Ratio = w,
            PdifCap = capNc,
            CritPdifCap = capC,
            PdifNonCrit = enc,
            PdifCrit = ec,
            DamagePerHit = dph,
            DamagePerRound = hits * dph,
            TpPerHit = tpPerHit,
            TpPerRound = hits * tpPerHit,
        };
    }

    /// <summary>§3.8 Daken: one throw per round with chance p(Daken), ranged pDIF, fSTR2, dAGI crit, shuriken-delay TP.</summary>
    private static MeleeHitKind Daken(MeleeInputs x, EnemyStats enemy, double dl, double pdl, int deltaStr)
    {
        double swings = P(x.Daken);
        int hitRate = Math.Min(95, Math.Max(20, 75 + (int)Math.Floor((x.RangedAccuracy + 100 - enemy.Evasion) / 2m))); // [M12]
        decimal d = (decimal)x.ShurikenDamage;
        int rank = WeaponSkillCalculator.WeaponRank((int)x.ShurikenDamage, false);
        decimal fStr2 = WeaponSkillCalculator.FStr2(deltaStr, rank);
        int @base = (int)Math.Floor(d + fStr2);

        double r = x.RangedAttack / enemy.Defense;
        double ul = r < 0.9 ? r * 10 / 9 : r < 1.1 ? 1 : r;
        double ll = r < 0.9 ? r : r < 1.1 ? 1 : r * 20 / 19 - 3.0 / 19;
        double cap = (3.25 + dl) * pdl; // Throwing qRatio cap [M5]
        double er = EClamp(ll, ul, cap);
        double crit = P(x.CritRate + WeaponSkillCalculator.DAgiBonus(x.Agi - enemy.Agi)); // no Mighty Strikes [M12]
        double dph = @base * er * (1 + 0.25 * crit);
        double hits = swings * hitRate / 100;
        int tp = TpPerHit((decimal)x.ShurikenDelay, x.StoreTP); // [M12], [M19]
        return new MeleeHitKind
        {
            ExpectedSwings = swings,
            HitRate = hitRate,
            ExpectedHits = hits,
            CritRate = crit,
            WeaponDamage = (double)d,
            WeaponRank = rank,
            FStr = (double)fStr2,
            BaseDamage = @base,
            Ratio = r,
            PdifCap = cap,
            CritPdifCap = cap * 1.25,
            PdifNonCrit = er,
            PdifCrit = 1.25 * er,
            DamagePerHit = dph,
            DamagePerRound = hits * dph,
            TpPerHit = tp,
            TpPerRound = hits * tp,
        };
    }

    /// <summary>
    /// §3.6 (S14, S13): TpBase = floor(TpBaseRaw(D)); TpPerHit = max(0, floor(TpBase × (100 + StoreTP) / 100)).
    /// Exact in decimal: each segment multiplies before it divides.
    /// </summary>
    internal static int TpPerHit(decimal tpDelay, double storeTp)
    {
        decimal d = tpDelay;
        decimal raw = d switch
        {
            <= 180 => 61 + (d - 180) * 63 / 360,
            <= 540 => 61 + (d - 180) * 88 / 360,
            <= 630 => 149 + (d - 540) * 20 / 360,
            <= 720 => 154 + (d - 630) * 28 / 360,
            <= 900 => 161 + (d - 720) * 24 / 360,
            _ => 173 + (d - 900) * 28 / 360,
        };
        decimal tpBase = Math.Floor(raw);
        return Math.Max(0, (int)Math.Floor(tpBase * (100 + (decimal)storeTp) / 100));
    }

    /// <summary>§4.3: EP(w, C) = s + (1 − s) × EClamp(LL(w), UL(w), C), melee limits.</summary>
    internal static double ExpectedPdif(double w, double cap)
    {
        double ul = w < 0.5 ? w + 0.5 : w < 0.7 ? 1 : w < 1.2 ? w + 0.3 : w < 1.5 ? 1.25 * w : w + 0.375;
        double ll = w < 0.38 ? 0                                         // [M1b]
            : w < 1.25 ? w * 1176 / 1024 - 448.0 / 1024
            : w < 1.51 ? 1
            : w < 2.44 ? w * 1176 / 1024 - 755.0 / 1024
            : w - 0.375;
        double s = Math.Min(0.333, Math.Max(0, (0.5 - Math.Abs(w - 1)) * 1.2)); // [M1c]
        return s + (1 - s) * EClamp(ll, ul, cap);
    }

    /// <summary>§4.3: the expected value of min(max(U, 0), C) for U ~ Uniform(a, b).</summary>
    internal static double EClamp(double a, double b, double cap)
    {
        if (b <= a) return Math.Min(Math.Max(a, 0), cap);
        double lo = Math.Max(a, 0), hi = Math.Min(b, cap), top = Math.Max(a, cap);
        double inside = hi > lo ? (hi * hi - lo * lo) / 2 : 0;
        double above = b > top ? cap * (b - top) : 0;
        return (inside + above) / (b - a);
    }
}
