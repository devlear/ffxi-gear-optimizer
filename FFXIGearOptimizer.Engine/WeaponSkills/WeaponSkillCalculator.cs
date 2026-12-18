using FFXIGearOptimizer.Engine.Enemies;

namespace FFXIGearOptimizer.Engine.WeaponSkills;

/// <summary>
/// Spec 04: expected damage of one physical melee or ranged weapon skill. Pure functions; every step in decimal,
/// integers only where the spec floors (§5).
/// </summary>
public static partial class WeaponSkillCalculator
{
    private static readonly IReadOnlyList<string> NoFields = [];
    private static readonly IReadOnlyList<WsHitGroup> NoGroups = [];
    private static readonly string[] Attributes = ["STR", "DEX", "VIT", "AGI", "INT", "MND", "CHR"];

    /// <summary>The weapon class that decides pDIF caps and hit-rate caps (spec 04 §2.2, §4.9.3).</summary>
    internal enum CapClass { OneHanded, TwoHanded, Scythe, GreatKatana, HandToHand, ArcheryOrThrowing, Marksmanship }

    /// <summary>= <c>Physical(WsAttacker.From(player, gear), enemy, ws, tp, options)</c>.</summary>
    public static WsResult Physical(PlayerStats player, GearSet gear, EnemyStats enemy, WeaponSkill ws, int tp, WsOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(gear);
        ArgumentNullException.ThrowIfNull(enemy);
        ArgumentNullException.ThrowIfNull(ws);
        Validate(tp, options);
        return Physical(WsAttacker.From(player, gear), enemy, ws, tp, options);
    }

    public static WsResult Physical(WsAttacker attacker, EnemyStats enemy, WeaponSkill ws, int tp, WsOptions? options = null) =>
        Run(attacker, enemy, ws, tp, options, hybridPart: false);

    /// <summary>
    /// Erratum P9: the physical hits of a <c>kind: hybrid</c> WS under every §4 rule (status Ok), for spec 05.
    /// Same gate as <see cref="Physical(WsAttacker, EnemyStats, WeaponSkill, int, WsOptions?)"/> except step 4:
    /// <c>kind: magical</c> and <c>kind: physical</c> return NotPhysical.
    /// = <c>PhysicalPartOfHybrid(WsAttacker.From(player, gear), enemy, ws, tp, options)</c>.
    /// </summary>
    public static WsResult PhysicalPartOfHybrid(PlayerStats player, GearSet gear, EnemyStats enemy, WeaponSkill ws, int tp, WsOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(gear);
        ArgumentNullException.ThrowIfNull(enemy);
        ArgumentNullException.ThrowIfNull(ws);
        Validate(tp, options);
        return PhysicalPartOfHybrid(WsAttacker.From(player, gear), enemy, ws, tp, options);
    }

    /// <inheritdoc cref="PhysicalPartOfHybrid(PlayerStats, GearSet, EnemyStats, WeaponSkill, int, WsOptions?)"/>
    public static WsResult PhysicalPartOfHybrid(WsAttacker attacker, EnemyStats enemy, WeaponSkill ws, int tp, WsOptions? options = null) =>
        Run(attacker, enemy, ws, tp, options, hybridPart: true);

    private static WsResult Run(WsAttacker attacker, EnemyStats enemy, WeaponSkill ws, int tp, WsOptions? options, bool hybridPart)
    {
        // ---- §3 status gate, in order.
        ArgumentNullException.ThrowIfNull(attacker);
        ArgumentNullException.ThrowIfNull(enemy);
        ArgumentNullException.ThrowIfNull(ws);
        Validate(tp, options);
        if (attacker.WsPotencyBonus < 0 || attacker.AugmentedWsPotencyBonus < 0)
            throw new ArgumentOutOfRangeException(nameof(attacker), "WsPotencyBonus and AugmentedWsPotencyBonus must be ≥ 0.");
        CheckWsOa(attacker.MainHandWsOccasionalAttacks, nameof(WsAttacker.MainHandWsOccasionalAttacks));
        CheckWsOa(attacker.OffHandWsOccasionalAttacks, nameof(WsAttacker.OffHandWsOccasionalAttacks));
        var o = options ?? WsOptions.Default;

        if (string.Equals(ws.Name, "Atonement", StringComparison.OrdinalIgnoreCase)
            || string.Equals(ws.Name, "Spirits Within", StringComparison.OrdinalIgnoreCase))
            return NoNumbers(WsStatus.Unsupported, $"{ws.Name} uses a special formula (enmity / HP) that this engine does not model.");
        if (ws.Kind == WsKind.None)
            return NoNumbers(WsStatus.NoDamage, $"{ws.Name} deals no damage.");
        if (!hybridPart && ws.Kind is WsKind.Magical or WsKind.Hybrid)
            return NoNumbers(WsStatus.NotPhysical, $"{ws.Name} is a {ws.Kind.ToString().ToLowerInvariant()} weapon skill.");
        if (hybridPart && ws.Kind != WsKind.Hybrid)
            return NoNumbers(WsStatus.NotPhysical,
                $"{ws.Name} is a {ws.Kind.ToString().ToLowerInvariant()} weapon skill, not hybrid; use {(ws.Kind == WsKind.Physical ? "Physical" : "the magical calculation")}.");

        bool ranged = IsRangedPath(ws.WeaponType);
        if (ranged)
        {
            if (attacker.RangedWeapon is null || !string.Equals(attacker.RangedWeapon.SkillType, ws.WeaponType, StringComparison.Ordinal))
                return NoNumbers(WsStatus.WeaponMismatch,
                    $"{ws.Name} needs a {ws.WeaponType} weapon in the Ranged slot (have: {attacker.RangedWeapon?.SkillType ?? "none"}).");
            if (attacker.Ammo is null)
                return NoNumbers(WsStatus.WeaponMismatch, $"{ws.Name} needs ammunition in the Ammo slot.");
            if (!AmmoFits(ws.WeaponType, attacker.RangedWeapon.ItemType, attacker.Ammo.ItemType))
                return NoNumbers(WsStatus.WeaponMismatch,
                    $"{ws.Name}: the Ammo item ({attacker.Ammo.ItemType ?? "unknown type"}) is not ammunition for the "
                    + $"{attacker.RangedWeapon.ItemType ?? ws.WeaponType} weapon.");
        }
        else
        {
            string mainType = attacker.MainWeapon?.SkillType ?? "Hand-to-Hand";
            if (!string.Equals(mainType, ws.WeaponType, StringComparison.Ordinal))
                return NoNumbers(WsStatus.WeaponMismatch, $"{ws.Name} needs a {ws.WeaponType} weapon in the Main slot (have: {mainType}).");
        }

        var missing = MissingFields(ws, out var unknownEffects);
        if (missing is not null)
            return new WsResult(WsStatus.MissingData, $"{ws.Name}: the data has no value for {string.Join(", ", missing)}.",
                missing, 0, 0, 0, 0, NoGroups, 0, 0, 0, 0);

        var result = ranged ? ComputeRanged(attacker, enemy, ws, tp, o) : ComputeMelee(attacker, enemy, ws, tp, o);
        // Erratum P11: an unknown effect value is computed at its neutral value and reported, not MissingData.
        return unknownEffects is null ? result : result with { Warnings = unknownEffects };
    }

    // ================================================================ status helpers

    private static void Validate(int tp, WsOptions? options)
    {
        if (tp < 1000 || tp > 3000)
            throw new ArgumentOutOfRangeException(nameof(tp), tp, "TP must be 1000…3000.");
        if (options is null) return;
        if (options.WeaponSkillPotencyPercent < 0)
            throw new ArgumentOutOfRangeException(nameof(options), options.WeaponSkillPotencyPercent, "WeaponSkillPotencyPercent must be ≥ 0.");
        if (options.SneakTrickStatMultiplier <= 0)
            throw new ArgumentOutOfRangeException(nameof(options), options.SneakTrickStatMultiplier, "SneakTrickStatMultiplier must be > 0.");
        if (options.AttackerLevel is { } lv && (lv < 1 || lv > 200))
            throw new ArgumentOutOfRangeException(nameof(options), lv, "AttackerLevel must be 1…200.");
        if (options.ClimacticDamagePercent < 0)
            throw new ArgumentOutOfRangeException(nameof(options), options.ClimacticDamagePercent, "ClimacticDamagePercent must be ≥ 0.");
        if (options.ClimacticFlourish && options.SneakAttack)
            throw new ArgumentException("Climactic Flourish cannot be combined with Sneak Attack.", nameof(options));
    }

    private static void CheckWsOa(IReadOnlyDictionary<int, decimal>? oa, string name)
    {
        if (oa is null) return;
        decimal sum = 0;
        foreach (var (n, pct) in oa)
        {
            if (n is < 2 or > 8 || pct < 0) throw new ArgumentException($"{name}: attack counts are 2…8 with percents ≥ 0.", name);
            sum += pct;
        }
        if (sum > 100) throw new ArgumentException($"{name}: the chances add up to {sum}%, over 100%.", name);
    }

    private static WsResult NoNumbers(WsStatus status, string message) =>
        new(status, message, NoFields, 0, 0, 0, 0, NoGroups, 0, 0, 0, 0);

    private static bool IsRangedPath(string weaponType) => weaponType is "Archery" or "Marksmanship";

    /// <summary>
    /// Erratum P2: ammunition must match the ranged weapon. Archery (bow) needs an <c>Arrow</c>; Marksmanship needs a
    /// <c>Bullet</c> for a gun and a <c>Bolt</c> for a crossbow (either when the weapon's own type is unknown).
    /// An ammo item of unknown or other type never fits.
    /// </summary>
    internal static bool AmmoFits(string weaponType, string? rangedItemType, string? ammoItemType) => weaponType switch
    {
        "Archery" => ammoItemType == "Arrow",
        "Marksmanship" => rangedItemType switch
        {
            "Gun" => ammoItemType == "Bullet",
            "Crossbow" => ammoItemType == "Bolt",
            _ => ammoItemType is "Bullet" or "Bolt",
        },
        _ => true,
    };

    /// <summary>
    /// §3 step 6 with erratum P11: every null in <c>ftp</c>, <c>ftpReplicates</c>, <c>hits</c>, <c>wsc</c> (or the effects list itself),
    /// or null when nothing is missing. A null effect value (<c>effects[type].byTp[i]</c>) is not missing data: it goes to
    /// <paramref name="unknownEffects"/> as <c>UnknownEffect:&lt;field&gt;</c> (null when there is none). Allocates nothing for complete data.
    /// </summary>
    private static List<string>? MissingFields(WeaponSkill ws, out List<string>? unknownEffects)
    {
        unknownEffects = null;
        // A hand-built WeaponSkill may carry null lists or a hit count below 1: report, never throw (F6).
        List<string>? missing = null;
        for (int i = 0; i < 3; i++)
            if (ws.Ftp is null || ws.Ftp.Count <= i || ws.Ftp[i] is null) (missing ??= []).Add($"ftp[{i}]");
        if (ws.FtpReplicates is null) (missing ??= []).Add("ftpReplicates");
        if (ws.Hits is null or < 1) (missing ??= []).Add("hits");
        if (ws.Wsc is null) (missing ??= []).Add("wsc");
        if (ws.Effects is null) (missing ??= []).Add("effects");
        else
        {
            for (int k = 0; k < ws.Effects.Count; k++)
            {
                var e = ws.Effects[k];
                if (e is null) { (missing ??= []).Add($"effects[{k}]"); continue; }
                if (e.Type == WsEffectType.Other) continue;
                for (int i = 0; i < 3; i++)
                    if (e.ByTp is null || e.ByTp.Count <= i || e.ByTp[i] is null)
                        (unknownEffects ??= []).Add($"UnknownEffect:effects[{EffectName(e.Type)}].byTp[{i}]");
            }
        }
        return missing;
    }

    private static string EffectName(WsEffectType t) => t switch
    {
        WsEffectType.CritRate => "critRate",
        WsEffectType.Accuracy => "accuracy",
        WsEffectType.AttackMultiplier => "attackMultiplier",
        WsEffectType.DefenseIgnored => "defenseIgnored",
        _ => "other",
    };

    // ================================================================ shared steps

    /// <summary>The parts of §4.1–§4.4 that both paths share.</summary>
    private readonly struct Common
    {
        public readonly int T;
        public readonly decimal FtpFirst, FtpOther;
        public readonly bool CanCrit;
        public readonly decimal WsCrit, AtkMult, DefIgn;
        public readonly int WsAcc, Wsc;

        public Common(WsAttacker a, WeaponSkill ws, int tp, int tpBonus)
        {
            // tp is 1000…3000 (checked); a negative TP Bonus must not push T below 1000 (F6).
            T = Math.Clamp(tp + tpBonus, 1000, 3000);
            decimal f = Interpolate(ws.Ftp[0]!.Value, ws.Ftp[1]!.Value, ws.Ftp[2]!.Value, T);
            FtpFirst = f + a.FtpBonus;
            FtpOther = ws.FtpReplicates!.Value ? FtpFirst : 1m;

            CanCrit = false; WsCrit = 0; AtkMult = 1; DefIgn = 0; WsAcc = 0;
            // Indexed loop: no enumerator allocation on the hot path (§7).
            for (int k = 0; k < ws.Effects.Count; k++)
            {
                var e = ws.Effects[k];
                if (e.Type == WsEffectType.Other) continue;
                // Erratum P11: an effect with an unknown value is taken at its neutral value (crit +0 — the WS still
                // crits —, accuracy +0, attack ×1.0, defense ignored 0); the caller reports UnknownEffect warnings.
                if (!Known(e.ByTp))
                {
                    if (e.Type == WsEffectType.CritRate) CanCrit = true;
                    continue;
                }
                decimal v = Interpolate(e.ByTp[0]!.Value, e.ByTp[1]!.Value, e.ByTp[2]!.Value, T);
                switch (e.Type)
                {
                    case WsEffectType.CritRate: CanCrit = true; WsCrit = v; break;
                    case WsEffectType.Accuracy: WsAcc = (int)Math.Floor(v); break;
                    case WsEffectType.AttackMultiplier: AtkMult = v; break;
                    case WsEffectType.DefenseIgnored: DefIgn = v; break;
                }
            }
            Wsc = ComputeWsc(ws.Wsc!, a);
        }
    }

    private static bool Known(IReadOnlyList<decimal?>? byTp) =>
        byTp is not null && byTp.Count >= 3 && byTp[0] is not null && byTp[1] is not null && byTp[2] is not null;

    /// <summary>§4.2 / S19 linear interpolation between the 1000, 2000 and 3000 TP values.</summary>
    internal static decimal Interpolate(decimal f1, decimal f2, decimal f3, int t) =>
        t <= 2000 ? f1 + (t - 1000) / 1000m * (f2 - f1) : f2 + (t - 2000) / 1000m * (f3 - f2);

    /// <summary>§4.4: WSC = floor(Σ attribute × (ws WSC + gear WSC)), one floor over the whole sum.</summary>
    internal static int ComputeWsc(IReadOnlyDictionary<string, decimal> wsc, WsAttacker a)
    {
        decimal sum = 0;
        foreach (var attr in Attributes)
        {
            decimal w = (wsc.TryGetValue(attr, out var x) ? x : 0) + (a.WscBonus.TryGetValue(attr, out var y) ? y : 0);
            if (w != 0) sum += AttributeOf(a, attr) * w;
        }
        return (int)Math.Floor(sum);
    }

    private static int AttributeOf(WsAttacker a, string attr) => attr switch
    {
        "STR" => a.Str, "DEX" => a.Dex, "VIT" => a.Vit, "AGI" => a.Agi, "INT" => a.Int, "MND" => a.Mnd, "CHR" => a.Chr,
        _ => 0,
    };

    /// <summary>S23: Weapon Rank from DMG (Hand-to-Hand: DMG + 3).</summary>
    internal static int WeaponRank(int damage, bool handToHand) => (int)Math.Floor((handToHand ? damage + 3 : damage) / 9m);

    /// <summary>§4.5 melee fSTR table (S8), exact, capped to [−R, R + 8] (R = 0 → lower cap −1).</summary>
    internal static decimal FStr(int deltaStr, int rank)
    {
        decimal v = (deltaStr + FStrOffset(deltaStr)) / 4m;
        decimal lo = rank == 0 ? -1 : -rank, hi = rank + 8;
        return Math.Clamp(v, lo, hi);
    }

    /// <summary>§4.5 ranged fSTR2 (S8), exact, capped to [−2R, 2(R + 8)] (R = 0 → −2, R = 1 → −3).</summary>
    internal static decimal FStr2(int deltaStr, int rank)
    {
        decimal v = (deltaStr + FStrOffset(deltaStr)) / 2m;
        decimal lo = rank switch { 0 => -2, 1 => -3, _ => -2 * rank };
        decimal hi = 2 * (rank + 8);
        return Math.Clamp(v, lo, hi);
    }

    private static int FStrOffset(int d) => d switch
    {
        >= 12 => 4,
        >= 6 => 6,
        >= 1 => 7,
        >= -2 => 8,
        >= -7 => 9,
        >= -15 => 10,
        >= -21 => 12,
        _ => 13,
    };

    /// <summary>§4.7: clamp(75 + floor((acc − eva)/2) − 2·dLVL, 20, cap).</summary>
    internal static int HitRate(int accuracy, int evasion, int dLvl, int cap)
    {
        int v = 75 + (int)Math.Floor((accuracy - evasion) / 2m) - 2 * dLvl;
        return Math.Clamp(v, 20, cap);
    }

    /// <summary>§4.8 / S4 dDEX crit bonus (percent).</summary>
    internal static int DDexBonus(int dDex) => dDex switch
    {
        <= 6 => 0,
        <= 13 => 1,
        <= 19 => 2,
        <= 29 => 3,
        <= 39 => 4,
        <= 50 => dDex - 35,
        _ => 15,
    };

    /// <summary>§4.8 / S4 dAGI ranged crit bonus: floor(max(0, dAGI)/10).</summary>
    internal static int DAgiBonus(int dAgi) => Math.Max(0, dAgi) / 10;

    private static int CritRate(decimal sum) => Math.Clamp((int)Math.Floor(sum), 0, 100);

    /// <summary>§4.9.3: (base cap + DL/256) × (1 + PDL/100).</summary>
    internal static decimal PdifCap(CapClass cls, bool crit, int damageLimitTrait, int pdl)
    {
        decimal baseCap = cls switch
        {
            CapClass.OneHanded => 3.25m,
            CapClass.HandToHand or CapClass.GreatKatana => 3.5m,
            CapClass.TwoHanded => 3.75m,
            CapClass.Scythe => 4.0m,
            CapClass.ArcheryOrThrowing => 3.25m,
            CapClass.Marksmanship => 3.5m,
            _ => 3.25m,
        };
        if (crit) baseCap += 1m;
        return (baseCap + damageLimitTrait / 256m) * (1 + pdl / 100m);
    }

    internal static CapClass ClassOf(string? skillType) => skillType switch
    {
        null or "Hand-to-Hand" => CapClass.HandToHand,
        "Great Sword" or "Great Axe" or "Polearm" or "Staff" => CapClass.TwoHanded,
        "Scythe" => CapClass.Scythe,
        "Great Katana" => CapClass.GreatKatana,
        "Archery" or "Throwing" => CapClass.ArcheryOrThrowing,
        "Marksmanship" => CapClass.Marksmanship,
        _ => CapClass.OneHanded,
    };

    /// <summary>§4.9.4 / S3 clamped uniform mean of a draw on [a, b] clamped to [0, C].</summary>
    internal static decimal ClampedMean(decimal a, decimal b, decimal cap)
    {
        if (a == b) return Math.Clamp(a, 0, cap);
        decimal width = b - a;
        decimal pHigh = Math.Clamp((b - cap) / width, 0, 1);
        decimal lo = Math.Max(a, 0), hi = Math.Min(b, cap);
        decimal pMid = lo < hi ? (hi - lo) / width : 0;
        return pHigh * cap + pMid * (lo + hi) / 2;
    }

    /// <summary>§4.9.4 melee expected qRatio Q(w, C) = s + (1 − s)·M(LL, UL, C).</summary>
    internal static decimal MeleeQ(decimal w, decimal cap)
    {
        decimal ul = w < 0.5m ? w + 0.5m
                   : w < 0.7m ? 1m
                   : w < 1.2m ? w + 0.3m
                   : w < 1.5m ? 1.25m * w
                   : w + 0.375m;
        decimal ll = MeleeLL(w);
        decimal s = MeleeSpike(w);
        return s + (1 - s) * ClampedMean(ll, ul, cap);
    }

    /// <summary>§4.9.4 S3 LL table.</summary>
    private static decimal MeleeLL(decimal w) =>
        w < 1.25m ? w * 1176m / 1024m - 448m / 1024m
        : w < 1.51m ? 1m
        : w < 2.44m ? w * 1176m / 1024m - 755m / 1024m
        : w - 0.375m;

    /// <summary>§4.9.4 S3 sRatio.</summary>
    private static decimal MeleeSpike(decimal w) => Math.Clamp((0.5m - Math.Abs(w - 1m)) * 1.2m, 0m, 0.333m);

    /// <summary>
    /// Erratum P14 (melee): more attack cannot raise the group's damage when the spike is 0 and both draws sit at their caps:
    /// LL(cRatio) ≥ capNonCrit and LL(cRatio + 1) ≥ capCrit.
    /// </summary>
    internal static bool MeleeAttackCapped(decimal cRatio, decimal capNonCrit, decimal capCrit) =>
        MeleeSpike(cRatio) == 0 && MeleeSpike(cRatio + 1) == 0
        && MeleeLL(cRatio) >= capNonCrit && MeleeLL(cRatio + 1) >= capCrit;

    /// <summary>§4.9.5 ranged expected qRatio (non-crit).</summary>
    internal static decimal RangedQ(decimal c, decimal cap)
    {
        decimal ul, ll;
        if (c < 0.9m) { ul = c * 10m / 9m; ll = c; }
        else if (c < 1.1m) { ul = 1m; ll = 1m; }
        else { ul = c; ll = c * 20m / 19m - 3m / 19m; }
        return ClampedMean(Math.Min(ll, ul), Math.Max(ll, ul), cap);
    }

    /// <summary>Erratum P14 (ranged): min(LL, UL) ≥ cap (§4.9.5). Crits are Qn × 1.25, so they cap with Qn.</summary>
    internal static bool RangedAttackCapped(decimal c, decimal cap)
    {
        decimal ul, ll;
        if (c < 0.9m) { ul = c * 10m / 9m; ll = c; }
        else if (c < 1.1m) { ul = 1m; ll = 1m; }
        else { ul = c; ll = c * 20m / 19m - 3m / 19m; }
        return Math.Min(ll, ul) >= cap;
    }

    /// <summary>§4.12 / S13 base TP for a delay, before the floor.</summary>
    internal static decimal TpFromDelay(decimal delay) => delay switch
    {
        <= 180 => 61 + (delay - 180) * 63m / 360m,
        <= 540 => 61 + (delay - 180) * 88m / 360m,
        <= 630 => 149 + (delay - 540) * 20m / 360m,
        <= 720 => 154 + (delay - 630) * 28m / 360m,
        <= 900 => 161 + (delay - 720) * 24m / 360m,
        _ => 173 + (delay - 900) * 28m / 360m,
    };

    /// <summary>§4.12: full TP for a first hit, with Store TP.</summary>
    internal static int FirstHitTp(decimal delay, int storeTp)
    {
        int b = (int)Math.Floor(TpFromDelay(delay));
        return b + (int)Math.Floor(b * storeTp / 100m);
    }

    /// <summary>§4.12: TP for every other landed swing, with Store TP.</summary>
    internal static int OtherHitTp(int storeTp) => 10 + (int)Math.Floor(10 * storeTp / 100m);

    /// <summary>§4.9.1–2: ratio and level-corrected cRatio. Returns false when defense' ≤ 0 (pDIF = cap).</summary>
    private static bool CRatio(int attack, decimal atkMult, int defense, decimal defIgn, int dLvl, decimal perLevel, out decimal cRatio)
    {
        decimal atk = Math.Floor(attack * atkMult);
        decimal def = Math.Floor(defense * (1 - defIgn));
        if (def <= 0) { cRatio = decimal.MaxValue; return false; }
        cRatio = Math.Max(0, atk / def - dLvl * perLevel);
        return true;
    }

    private static int DLvl(EnemyStats enemy, WsOptions o) =>
        o.AttackerLevel is { } lv ? Math.Max(0, enemy.Level - lv - 1) : 0;

    // ================================================================ melee path

    private static WsResult ComputeMelee(WsAttacker a, EnemyStats enemy, WeaponSkill ws, int tp, WsOptions o)
    {
        var c = new Common(a, ws, tp, a.TpBonusMelee);
        int wsc = c.Wsc;
        int dLvl = DLvl(enemy, o);

        // Main hand (unarmed = Hand-to-Hand with DMG 0).
        var mainW = a.MainWeapon;
        bool h2h = mainW is null || mainW.SkillType == "Hand-to-Hand";
        int mainDmg = mainW?.Damage ?? 0;
        int mainD = h2h ? mainDmg + 3 + (int)Math.Floor(a.MainHandSkill * 0.11m) : mainDmg;
        int mainR = WeaponRank(mainDmg, h2h);
        var mainCls = ClassOf(h2h ? "Hand-to-Hand" : mainW!.SkillType);
        int mainHitCap = mainCls is CapClass.OneHanded or CapClass.HandToHand ? 99 : 95;
        int deltaStr = a.Str - enemy.Vit;
        decimal mainFStr = FStr(deltaStr, mainR);

        // Off hand: Dual Wield's extra hit from the off-hand weapon only. Erratum P12: Hand-to-Hand gets no extra hit; the
        // listed hits already include the second fist (they use the main weapon's numbers, i.e. the main-hand groups).
        bool hasOff = !h2h && a.OffWeapon is not null;
        int offD = 0, offR = 0, offHitCap = 0, offAcc = 0, offAtk = 0, offCritBase = 0;
        CapClass offCls = mainCls;
        if (hasOff && a.OffWeapon is { } ow)
        {
            offD = ow.Damage; offR = WeaponRank(ow.Damage, false); offCls = ClassOf(ow.SkillType); offHitCap = 95;
            offAcc = a.AccuracyOffHand; offAtk = a.AttackOffHand; offCritBase = a.CritRateOffHand;
        }
        decimal offFStr = hasOff ? FStr(deltaStr, offR) : 0;

        // §4.5 base damage per group.
        int saTa = 0;
        if (o.ThiefMainJob)
        {
            if (o.SneakAttack) saTa += (int)Math.Floor(a.Dex * o.SneakTrickStatMultiplier);
            if (o.TrickAttack) saTa += (int)Math.Floor(a.Agi * o.SneakTrickStatMultiplier);
        }
        if (o.ClimacticFlourish) saTa += (int)Math.Floor(a.Chr * 0.5m); // P15: + floor(CHR × 0.5) after the fTP floor
        int baseMainFirst = (int)Math.Floor((mainD + mainFStr + wsc) * c.FtpFirst) + saTa;
        int baseMainOther = (int)Math.Floor((mainD + mainFStr + wsc) * c.FtpOther);
        int baseOff = hasOff ? (int)Math.Floor((offD + offFStr + wsc) * c.FtpOther) : 0;

        // §4.6 expected counts.
        int n = ws.Hits!.Value;
        int wsAdmitted = Math.Min(n, 8);
        int offAdmitted = hasOff && wsAdmitted < 8 ? 1 : 0;
        // Extras 0…7: QA/TA/DA give up to +3; a spec 07 once-per-WS occasional-attack table up to +7 (X4).
        Span<decimal> pm = stackalloc decimal[8];
        Span<decimal> po = stackalloc decimal[8];
        ProcProbabilities(a, pm, a.MainHandWsOccasionalAttacks);
        if (offAdmitted == 1) ProcProbabilities(a, po, a.OffHandWsOccasionalAttacks); else { po.Clear(); po[0] = 1; }
        int room = 8 - wsAdmitted - offAdmitted;
        decimal mainExtras = 0, offExtras = 0;
        for (int em = 0; em < 8; em++)
        {
            if (pm[em] == 0) continue;
            int ma = Math.Min(em, room);
            for (int eo = 0; eo < 8; eo++)
            {
                if (po[eo] == 0) continue;
                decimal p = pm[em] * po[eo];
                int oa = offAdmitted == 1 ? Math.Min(eo, room - ma) : 0;
                mainExtras += p * ma;
                offExtras += p * oa;
            }
        }
        decimal countMainOther = wsAdmitted - 1 + mainExtras;

        // §4.7 hit rates.
        int accCommon = a.WeaponSkillAccuracy + c.WsAcc;
        int hitMainFirst = HitRate(a.Accuracy + 100 + accCommon, enemy.Evasion, dLvl, mainHitCap);
        int hitMainOther = HitRate(a.Accuracy + accCommon, enemy.Evasion, dLvl, mainHitCap);
        int hitOff = hasOff ? HitRate(offAcc + accCommon, enemy.Evasion, dLvl, offHitCap) : 0;
        int hitOffFirst = hitOff;
        if (o.SneakAttack || o.TrickAttack) { hitMainFirst = 100; hitOffFirst = 100; }

        // §4.8 crit rates.
        int dDexBonus = DDexBonus(a.Dex - enemy.Agi);
        int critMain = c.CanCrit ? CritRate(a.CritRate + dDexBonus + c.WsCrit) : 0;
        int critOff = c.CanCrit && hasOff ? CritRate(offCritBase + dDexBonus + c.WsCrit) : 0;
        int critMainFirst = critMain;
        if (o.MightyStrikes) { critMain = 100; critOff = 100; critMainFirst = 100; }
        if (o.SneakAttack || (o.TrickAttack && o.Assassin) || o.ClimacticFlourish) critMainFirst = 100;
        decimal cdf = 1 + a.CritDamage / 100m;

        // §4.9 pDIF per hand.
        decimal capN = PdifCap(mainCls, false, a.DamageLimitTrait, a.Pdl), capC = PdifCap(mainCls, true, a.DamageLimitTrait, a.Pdl);
        decimal mainRatio, mainQn, mainQc;
        bool mainCapped, offCapped = false;
        if (CRatio(a.Attack, c.AtkMult, enemy.Defense, c.DefIgn, dLvl, 0.05m, out mainRatio))
        {
            mainQn = MeleeQ(mainRatio, capN); mainQc = MeleeQ(mainRatio + 1, capC);
            mainCapped = MeleeAttackCapped(mainRatio, capN, capC);
        }
        else { mainQn = capN; mainQc = capC; mainCapped = true; } // P14: defense' ≤ 0

        decimal offRatio = 0, offQn = 0, offQc = 0;
        if (hasOff)
        {
            decimal offCapN = PdifCap(offCls, false, a.DamageLimitTrait, a.Pdl), offCapC = PdifCap(offCls, true, a.DamageLimitTrait, a.Pdl);
            if (CRatio(offAtk, c.AtkMult, enemy.Defense, c.DefIgn, dLvl, 0.05m, out offRatio))
            {
                offQn = MeleeQ(offRatio, offCapN); offQc = MeleeQ(offRatio + 1, offCapC);
                offCapped = MeleeAttackCapped(offRatio, offCapN, offCapC);
            }
            else { offQn = offCapN; offQc = offCapC; offCapped = true; }
        }

        // §4.10–4.12 damage and TP.
        const decimal env = 1.025m;
        decimal wsd = 1 + a.WeaponSkillDamage / 100m;
        decimal climactic = o.ClimacticFlourish ? 1 + o.ClimacticDamagePercent / 100m : 1; // P15: × (1 + gear%/100), MainFirst only
        decimal pot = Potency(a, o);
        int tpFirst = FirstHitTp(Math.Max(a.TpDelayMain, 0), a.StoreTp); // a hand-built delay below 0 is treated as 0 (F6)
        int tpOther = OtherHitTp(a.StoreTp);

        var groups = new List<WsHitGroup>(4);
        decimal total = 0, swings = 0, tpReturn = 0;
        Add(groups, WsHitGroupKind.MainFirst, 1, c.FtpFirst, baseMainFirst, hitMainFirst, critMainFirst, mainRatio, mainQn, mainQc, mainCapped,
            cdf, env, wsd * climactic, pot, tpFirst, ref total, ref swings, ref tpReturn);
        Add(groups, WsHitGroupKind.MainOther, countMainOther, c.FtpOther, baseMainOther, hitMainOther, critMain, mainRatio, mainQn, mainQc, mainCapped,
            cdf, env, 1, pot, tpOther, ref total, ref swings, ref tpReturn);
        if (hasOff)
        {
            Add(groups, WsHitGroupKind.OffHandFirst, offAdmitted, c.FtpOther, baseOff, hitOffFirst, critOff, offRatio, offQn, offQc, offCapped,
                cdf, env, 1, pot, tpFirst, ref total, ref swings, ref tpReturn);
            Add(groups, WsHitGroupKind.OffHandOther, offExtras, c.FtpOther, baseOff, hitOff, critOff, offRatio, offQn, offQc, offCapped,
                cdf, env, 1, pot, tpOther, ref total, ref swings, ref tpReturn);
        }

        return new WsResult(WsStatus.Ok, null, NoFields, c.T, c.FtpFirst, c.FtpOther, wsc, groups, swings, total, tpReturn,
            a.ConserveTp / 100m * 105m)
        {
            FirstHitRate = groups[0].HitRate / 100m,
            FirstHitBaseTimesPdif = FirstHitBaseTimesPdif(groups[0], cdf),
        };
    }

    /// <summary>
    /// §4.6 step 3: P(+0..+7) at one proc point, priority Quadruple &gt; Triple &gt; Double. Spec 07 X4: an occasional-attack
    /// table (N attacks → percent) is checked last, on the remainder r = (1 − q)(1 − t)(1 − d) (S8 "processed after Quadruple
    /// Attack, Triple Attack, and Double Attack checks"): P(+N−1) += r × pct/100.
    /// </summary>
    private static void ProcProbabilities(WsAttacker a, Span<decimal> p, IReadOnlyDictionary<int, decimal>? oa)
    {
        p.Clear();
        decimal q = Math.Clamp(a.QuadAttack / 100m, 0, 1);
        decimal t = Math.Clamp(a.TripleAttack / 100m, 0, 1);
        decimal d = Math.Clamp(a.DoubleAttack / 100m, 0, 1);
        p[3] = q;
        p[2] = (1 - q) * t;
        p[1] = (1 - q) * (1 - t) * d;
        if (oa is not null && oa.Count > 0)
        {
            decimal r = (1 - q) * (1 - t) * (1 - d);
            foreach (var (n, pct) in oa)
                if (n is >= 2 and <= 8) p[n - 1] += r * pct / 100m;
        }
        p[0] = 1 - p[1] - p[2] - p[3] - p[4] - p[5] - p[6] - p[7];
    }

    // ================================================================ ranged path

    private static WsResult ComputeRanged(WsAttacker a, EnemyStats enemy, WeaponSkill ws, int tp, WsOptions o)
    {
        var c = new Common(a, ws, tp, a.TpBonusRanged);
        int wsc = c.Wsc;
        int dLvl = DLvl(enemy, o);
        var rw = a.RangedWeapon!;
        var ammo = a.Ammo!;

        int d = rw.Damage + ammo.Damage;
        int rank = WeaponRank(rw.Damage, false);
        decimal fstr2 = FStr2(a.Str - enemy.Vit, rank);
        int baseFirst = (int)Math.Floor((d + fstr2 + wsc) * c.FtpFirst);
        int baseOther = (int)Math.Floor((d + fstr2 + wsc) * c.FtpOther);

        int hit = HitRate(a.RangedAccuracy + a.WeaponSkillAccuracy + c.WsAcc, enemy.Evasion, dLvl, o.Sharpshot ? 99 : 95);
        int crit = c.CanCrit ? CritRate(a.RangedCritRate + DAgiBonus(a.Agi - enemy.Agi) + c.WsCrit) : 0;
        decimal cdf = 1 + a.CritDamage / 100m;

        var cls = ClassOf(rw.SkillType);
        decimal cap = PdifCap(cls, false, a.DamageLimitTrait, a.Pdl);
        bool defensePositive = CRatio(a.RangedAttack, c.AtkMult, enemy.Defense, c.DefIgn, dLvl, 0.025m, out var ratio);
        decimal qn = defensePositive ? RangedQ(ratio, cap) : cap;
        bool capped = !defensePositive || RangedAttackCapped(ratio, cap); // P14
        decimal qc = qn * 1.25m;

        decimal env = 1 + a.TrueShot / 100m;
        decimal wsd = 1 + a.WeaponSkillDamage / 100m;
        decimal pot = Potency(a, o);
        decimal delay = Math.Max(rw.Delay + ammo.Delay, 0);
        int tpFirst = FirstHitTp(delay, a.StoreTp);
        int tpOther = OtherHitTp(a.StoreTp);

        var groups = new List<WsHitGroup>(2);
        decimal total = 0, swings = 0, tpReturn = 0;
        Add(groups, WsHitGroupKind.RangedFirst, 1, c.FtpFirst, baseFirst, hit, crit, ratio, qn, qc, capped, cdf, env, wsd, pot, tpFirst,
            ref total, ref swings, ref tpReturn);
        Add(groups, WsHitGroupKind.RangedOther, ws.Hits!.Value - 1, c.FtpOther, baseOther, hit, crit, ratio, qn, qc, capped, cdf, env, 1, pot, tpOther,
            ref total, ref swings, ref tpReturn);

        return new WsResult(WsStatus.Ok, null, NoFields, c.T, c.FtpFirst, c.FtpOther, wsc, groups, swings, total, tpReturn,
            a.ConserveTp / 100m * 105m)
        {
            FirstHitRate = groups[0].HitRate / 100m,
            FirstHitBaseTimesPdif = FirstHitBaseTimesPdif(groups[0], cdf),
        };
    }

    /// <summary>
    /// Erratum P9: expected base × pDIF of the first hit given it lands, crit-weighted (Qc includes Crit Damage, as in
    /// §4.11 critMix), before the randomizer / True Shot, WSD and potency.
    /// </summary>
    private static decimal FirstHitBaseTimesPdif(WsHitGroup first, decimal cdf)
    {
        decimal cr = first.CritRate / 100m;
        return first.BaseDamage * ((1 - cr) * first.PdifNonCrit + cr * first.PdifCrit * cdf);
    }

    /// <summary>
    /// §4.10 potency with spec 07 X3: <c>(1 + pot/100 + WsPotencyBonus) × (1 + AugmentedWsPotencyBonus)</c>. Spec 04 takes no
    /// floors on expected values (A1), so the two S1 terms are multiplied without the floor between them.
    /// </summary>
    private static decimal Potency(WsAttacker a, WsOptions o)
    {
        decimal pot = 1 + o.WeaponSkillPotencyPercent / 100m;
        if (a.WsPotencyBonus != 0) pot += a.WsPotencyBonus;
        if (a.AugmentedWsPotencyBonus != 0) pot *= 1 + a.AugmentedWsPotencyBonus;
        return pot;
    }

    // ================================================================ §4.11 one group

    private static void Add(List<WsHitGroup> groups, WsHitGroupKind kind, decimal count, decimal ftp, int baseDamage, int hitRate,
        int critRate, decimal ratio, decimal qn, decimal qc, bool attackCapped, decimal cdf, decimal env, decimal wsd, decimal pot, int tpPerSwing,
        ref decimal total, ref decimal swings, ref decimal tpReturn)
    {
        if (count <= 0) return;
        decimal cr = critRate / 100m;
        decimal critMix = (1 - cr) * qn + cr * qc * cdf;
        decimal landed = baseDamage * critMix * env * wsd * pot;
        decimal perSwing = landed * hitRate / 100m;
        decimal expected = count * perSwing;
        groups.Add(new WsHitGroup(kind, count, ftp, baseDamage, hitRate, critRate, ratio, qn, qc, landed, perSwing, expected, attackCapped));
        total += expected;
        swings += count;
        tpReturn += count * hitRate / 100m * tpPerSwing;
    }
}
