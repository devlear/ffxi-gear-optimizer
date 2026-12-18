using System.Text.Json;
using FFXIGearOptimizer.Engine.ItemEffects;

namespace FFXIGearOptimizer.Engine.WeaponSkills;

/// <summary>A weapon as a weapon skill sees it (spec 04 §2.2). <paramref name="SkillType"/> is the item "Skill Type" ("Great Axe").</summary>
public sealed record WsWeapon(string SkillType, int Damage, int Delay)
{
    /// <summary>
    /// Erratum P2: the item kind that decides ammunition fit: <c>Bow</c>, <c>Gun</c>, <c>Crossbow</c> for a ranged weapon,
    /// <c>Arrow</c>, <c>Bullet</c>, <c>Bolt</c> for ammunition; null when unknown.
    /// </summary>
    public string? ItemType { get; init; }
}

/// <summary>The player as spec 04 sees it (§2.2). Build it with <see cref="From"/> or set the members directly.</summary>
public sealed record WsAttacker
{
    private static readonly IReadOnlyDictionary<string, decimal> EmptyWsc = new Dictionary<string, decimal>(StringComparer.Ordinal);

    public int Str { get; init; }
    public int Dex { get; init; }
    public int Vit { get; init; }
    public int Agi { get; init; }
    public int Int { get; init; }
    public int Mnd { get; init; }
    public int Chr { get; init; }

    /// <summary>Null = unarmed (Hand-to-Hand, DMG 0, Delay 0).</summary>
    public WsWeapon? MainWeapon { get; init; }
    /// <summary>The Sub weapon only when it counts as an off-hand weapon (spec 01 §5.3 + E8).</summary>
    public WsWeapon? OffWeapon { get; init; }
    public WsWeapon? RangedWeapon { get; init; }
    public WsWeapon? Ammo { get; init; }

    public int MainHandSkill { get; init; }
    public int Accuracy { get; init; }
    public int AccuracyOffHand { get; init; }
    public int RangedAccuracy { get; init; }
    public int Attack { get; init; }
    public int AttackOffHand { get; init; }
    public int RangedAttack { get; init; }

    public int CritRate { get; init; }
    public int CritRateOffHand { get; init; }
    public int RangedCritRate { get; init; }
    /// <summary>Percent.</summary>
    public int CritDamage { get; init; }

    /// <summary>Percent, first hit only.</summary>
    public int WeaponSkillDamage { get; init; }
    public int WeaponSkillAccuracy { get; init; }
    /// <summary>Percent.</summary>
    public int Pdl { get; init; }
    /// <summary>Numerator over 256.</summary>
    public int DamageLimitTrait { get; init; }

    public int TpBonusMelee { get; init; }
    public int TpBonusRanged { get; init; }
    public int DoubleAttack { get; init; }
    public int TripleAttack { get; init; }
    public int QuadAttack { get; init; }

    public int StoreTp { get; init; }
    public int ConserveTp { get; init; }
    public int TrueShot { get; init; }

    /// <summary>The delay TP gain uses: after Dual Wield and Martial Arts, before haste; halved for Hand-to-Hand.</summary>
    public decimal TpDelayMain { get; init; }
    /// <summary>Σ of the raw item key <c>ftp</c> over counted slots.</summary>
    public decimal FtpBonus { get; init; }
    /// <summary>Σ of the raw item key <c>WSC</c> [attr, pct] over counted slots, as attribute → pct/100.</summary>
    public IReadOnlyDictionary<string, decimal> WscBonus { get; init; } = EmptyWsc;

    /// <summary>
    /// Spec 07 X3: non-augmented "Weapon Skill Potency Bonus" from items as a fraction (0.15 = +15%). Added to
    /// <see cref="WsOptions.WeaponSkillPotencyPercent"/>/100 in the one potency term (spec 07 A3); ≥ 0.
    /// </summary>
    public decimal WsPotencyBonus { get; init; }

    /// <summary>Spec 07 X3: augmented "WS: DMG +x%" as a fraction, a separate multiplier after the potency term; ≥ 0.</summary>
    public decimal AugmentedWsPotencyBonus { get; init; }

    /// <summary>
    /// Spec 07 X4: an "occasionally attacks" table (attack count 2…8 → percent) that procs once per WS on the first main-hand
    /// swing (Mythic Aftermath Lv3), checked after Quadruple/Triple/Double Attack. Null = none.
    /// </summary>
    public IReadOnlyDictionary<int, decimal>? MainHandWsOccasionalAttacks { get; init; }

    /// <summary>As <see cref="MainHandWsOccasionalAttacks"/> for the off-hand proc point (Kenkonken "Offhand Only"). Hand-to-Hand has no off-hand WS proc point (spec 04 erratum P12).</summary>
    public IReadOnlyDictionary<int, decimal>? OffHandWsOccasionalAttacks { get; init; }

    /// <summary>
    /// Builds the attacker from a computed stat sheet and the gear it was computed with (spec 04 §2.2).
    /// Spec 07 item effects are not applied (erratum I9); callers that use item effects call
    /// <see cref="From(PlayerStats, GearSet, ItemEffectTotals)"/>.
    /// </summary>
    public static WsAttacker From(PlayerStats stats, GearSet gear)
    {
        ArgumentNullException.ThrowIfNull(stats);
        ArgumentNullException.ThrowIfNull(gear);
        return Build(stats, gear, null);
    }

    /// <summary>
    /// Spec 07 §10.1: as <see cref="From(PlayerStats, GearSet)"/>, with the item effects resolved for this WS. <c>FtpBonus</c>
    /// is spec 07's (plus raw <c>ftp</c> of items spec 07 does not replace), the potency terms, the once-per-WS
    /// occasional attacks and <see cref="ItemEffectTotals.TpBonusRemoved"/> come from <paramref name="itemEffects"/>.
    /// Stats (accuracy, attack, …) are read from <paramref name="stats"/>: compute them with
    /// <see cref="StatCalculator.Compute(CharacterBuild, GearSet, Buffs.BuffSelection, ItemEffectTotals)"/> and the same totals.
    /// WS-phase Accuracy (elemental gorgets and belts) is added to <see cref="WeaponSkillAccuracy"/> here (erratum I1).
    /// </summary>
    /// <exception cref="InvalidOperationException">The totals are not <see cref="ItemEffectTotals.None"/> and
    /// <c>gear.Data.ItemEffects</c> is null (erratum I6).</exception>
    public static WsAttacker From(PlayerStats stats, GearSet gear, ItemEffectTotals itemEffects)
    {
        ArgumentNullException.ThrowIfNull(stats);
        ArgumentNullException.ThrowIfNull(gear);
        ArgumentNullException.ThrowIfNull(itemEffects);
        if (!ReferenceEquals(itemEffects, ItemEffectTotals.None) && gear.Data.ItemEffects is null)
            throw new InvalidOperationException(
                "Item effect totals were given but the gear's GameData has no item effect catalog; raw keys spec 07 replaces would be counted twice (spec 07 erratum I6).");
        return Build(stats, gear, itemEffects);
    }

    private static WsAttacker Build(PlayerStats stats, GearSet gear, ItemEffectTotals? ie)
    {
        var catalog = ie is null ? null : gear.Data.ItemEffects;

        var main = gear[GearSlot.Main];
        var sub = gear[GearSlot.Sub];
        var ranged = gear[GearSlot.Ranged];
        var ammo = gear[GearSlot.Ammo];

        // Spec 01 §5.3 + E8: which Sub item counts. Dual Wield is active exactly when the DualWield output is above 0:
        // T(DualWield) > 0 ⇔ stats[DualWield] > 0, because spec 01 §5.4 zeroes the gear part without the trait, and
        // no item in the data carries negative Dual Wield (F11).
        var mainClass = main is null ? WeaponClass.HandToHand : main.WeaponClass;
        bool dwActive = stats[Stat.DualWield] > 0;
        bool subCounts = CountedSlots.SubCounts(main, sub, dwActive);
        bool offHandWeapon = subCounts && sub!.Family == ItemFamily.Weapon;

        decimal ftpBonus = 0;
        Dictionary<string, decimal>? wscBonus = null;
        for (int s = 0; s < GearSet.SlotCount; s++)
        {
            var slot = (GearSlot)s;
            var item = gear[slot];
            if (item is null || (slot == GearSlot.Sub && !subCounts)) continue;
            if (item.Raw.TryGetValue("ftp", out var f) && f.ValueKind == JsonValueKind.Number
                && (catalog is null || !catalog.Replaces(item, "ftp")))
                ftpBonus += f.GetDecimal();
            AddGearWsc(item, ref wscBonus);
        }
        if (ie is not null) ftpBonus += ie.FtpBonus;

        decimal tpDelay = TpDelayOf(stats, mainClass);

        int tpBonus = I(stats[Stat.TPBonus]);
        int critRate = I(stats[Stat.CritRate]);

        return new WsAttacker
        {
            Str = I(stats[Stat.STR]), Dex = I(stats[Stat.DEX]), Vit = I(stats[Stat.VIT]), Agi = I(stats[Stat.AGI]),
            Int = I(stats[Stat.INT]), Mnd = I(stats[Stat.MND]), Chr = I(stats[Stat.CHR]),
            MainWeapon = main is null ? null : Weapon(main),
            OffWeapon = offHandWeapon ? Weapon(sub!) : null,
            RangedWeapon = ranged is null ? null : Weapon(ranged),
            Ammo = ammo is null ? null : Weapon(ammo),
            MainHandSkill = I(stats[Stat.MainHandSkill]),
            Accuracy = I(stats[Stat.Accuracy]),
            AccuracyOffHand = I(stats[Stat.AccuracyOffHand]),
            RangedAccuracy = I(stats[Stat.RangedAccuracy]),
            Attack = I(stats[Stat.Attack]),
            AttackOffHand = I(stats[Stat.AttackOffHand]),
            RangedAttack = I(stats[Stat.RangedAttack]),
            CritRate = critRate,
            CritRateOffHand = I(stats[Stat.CritRateOffHand]),
            RangedCritRate = critRate - I(main?.GetStat("Crit Rate") ?? 0),
            CritDamage = I(stats[Stat.CritDamage]),
            WeaponSkillDamage = I(stats[Stat.WeaponSkillDamage]),
            WeaponSkillAccuracy = I(stats[Stat.WeaponSkillAccuracy]) + (int)Math.Floor(ie?.WeaponSkillPhaseAccuracy ?? 0), // erratum I1
            Pdl = I(stats[Stat.PDL]),
            DamageLimitTrait = I(stats[Stat.DamageLimitTrait]),
            TpBonusMelee = tpBonus - OwnWsOnlyTpBonus(ranged),
            // Spec 07 §3.11: a restricted TP Bonus sits on the Ranged item, so only the ranged figure carries it.
            TpBonusRanged = tpBonus - OwnWsOnlyTpBonus(main) - (ie?.TpBonusRemoved ?? 0),
            DoubleAttack = I(stats[Stat.DoubleAttack]),
            TripleAttack = I(stats[Stat.TripleAttack]),
            QuadAttack = I(stats[Stat.QuadAttack]),
            StoreTp = I(stats[Stat.StoreTP]),
            ConserveTp = I(stats[Stat.ConserveTP]),
            TrueShot = I(stats[Stat.TrueShot]),
            TpDelayMain = tpDelay,
            FtpBonus = ftpBonus,
            WscBonus = wscBonus ?? EmptyWsc,
            WsPotencyBonus = ie?.WsPotencyBonus ?? 0,
            AugmentedWsPotencyBonus = ie?.AugmentedWsPotencyBonus ?? 0,
            MainHandWsOccasionalAttacks = OnWs(ie?.MainHandOccasionalAttacks),
            OffHandWsOccasionalAttacks = OnWs(ie?.OffHandOccasionalAttacks),
        };
    }

    private static IReadOnlyDictionary<int, decimal>? OnWs(OccasionalAttacks? oa) =>
        oa is { WeaponSkills: OaOnWs.OncePerWeaponSkill } && oa.Distribution.Count > 0 ? oa.Distribution : null;

    internal static int OwnWsOnlyTpBonus(Item? weapon) =>
        weapon is null || weapon.TpBonusAnyHand ? 0 : I(weapon.GetStat("TP Bonus"));

    /// <summary>Spec 04 [A24]: adds an item's raw <c>WSC</c> [attr, pct] key as attr → pct/100 (shared with <see cref="WsCaster.From"/>).</summary>
    internal static void AddGearWsc(Item item, ref Dictionary<string, decimal>? wscBonus)
    {
        if (item.Raw.TryGetValue("WSC", out var w) && w.ValueKind == JsonValueKind.Array && w.GetArrayLength() == 2
            && w[0].ValueKind == JsonValueKind.String && w[1].ValueKind == JsonValueKind.Number)
        {
            wscBonus ??= new Dictionary<string, decimal>(StringComparer.Ordinal);
            string attr = w[0].GetString()!;
            wscBonus[attr] = (wscBonus.TryGetValue(attr, out var v) ? v : 0) + w[1].GetDecimal() / 100m;
        }
    }

    private static WsWeapon Weapon(Item item) =>
        new(item.WeaponSkill is { } s ? SkillTypeName(s) : item.SkillType ?? "", I(item.Damage), I(item.Delay))
        {
            ItemType = ItemTypeOf(item),
        };

    /// <summary>
    /// Erratum P2 item kind. The item <c>Type</c> when it is one of the six kinds; otherwise (the export leaves
    /// <c>Type</c> empty for most ammunition and many ranged weapons) the last word of the name for ammunition
    /// ("Divine Arrow" → Arrow), and Bow for an Archery ranged weapon. A Marksmanship weapon without a Type stays
    /// null (gun or crossbow unknown); the calculator then accepts a Bullet or a Bolt.
    /// </summary>
    internal static string? ItemTypeOf(Item item)
    {
        if (item.Type is "Bow" or "Gun" or "Crossbow" or "Arrow" or "Bullet" or "Bolt") return item.Type;
        if (item.Type is not null && item.Type != "") return null;  // "Ammo", "Shuriken", "Instrument", …: not ammunition kinds
        if (item.Family == ItemFamily.Ammo)
        {
            string name = item.BaseName;
            if (name.EndsWith(" Arrow", StringComparison.Ordinal)) return "Arrow";
            if (name.EndsWith(" Bullet", StringComparison.Ordinal)) return "Bullet";
            if (name.EndsWith(" Bolt", StringComparison.Ordinal)) return "Bolt";
            return null;
        }
        if (item.Family == ItemFamily.Ranged && item.WeaponSkill == Skill.Archery) return "Bow";
        return null;
    }

    /// <summary>The item "Skill Type" spelling of a combat skill.</summary>
    internal static string SkillTypeName(Skill skill) => skill switch
    {
        Skill.HandToHand => "Hand-to-Hand", Skill.Dagger => "Dagger", Skill.Sword => "Sword", Skill.GreatSword => "Great Sword",
        Skill.Axe => "Axe", Skill.GreatAxe => "Great Axe", Skill.Scythe => "Scythe", Skill.Polearm => "Polearm",
        Skill.Katana => "Katana", Skill.GreatKatana => "Great Katana", Skill.Club => "Club", Skill.Staff => "Staff",
        Skill.Archery => "Archery", Skill.Marksmanship => "Marksmanship", Skill.Throwing => "Throwing",
        _ => skill.ToString(),
    };

    /// <summary>Spec 01 outputs are whole numbers stored as double; round to the nearest to absorb binary noise.</summary>
    private static int I(double v) => (int)Math.Round(v, MidpointRounding.AwayFromZero);

    /// <summary>double → decimal keeps at most 15 significant digits, which removes binary noise (408/0.85 → 480).</summary>
    private static decimal Dec(double v) => (decimal)v;

    /// <summary>
    /// Spec 04 §2.2 <c>TpDelayMain</c>: <c>Uncapped(DelayMain) / (1 − HasteTotal/100)</c>, halved for Hand-to-Hand (incl. unarmed).
    /// Shared with spec 05's <see cref="WsCaster"/> (erratum G7).
    /// </summary>
    internal static decimal TpDelayOf(PlayerStats stats, WeaponClass mainClass)
    {
        decimal haste = Dec(stats[Stat.HasteTotal]);
        decimal tpDelay = Dec(stats.Uncapped(Stat.DelayMain)) / (1 - haste / 100);
        return mainClass == WeaponClass.HandToHand ? tpDelay / 2 : tpDelay;
    }
}

/// <summary>Weapon skill options (spec 04 §2.5). <see cref="Default"/> has every default.</summary>
public sealed record WsOptions
{
    public static WsOptions Default { get; } = new();

    /// <summary>Sneak Attack active and its condition met.</summary>
    public bool SneakAttack { get; init; }
    /// <summary>Trick Attack active and its condition met.</summary>
    public bool TrickAttack { get; init; }
    /// <summary>THF is the main job (SA/TA base damage bonus).</summary>
    public bool ThiefMainJob { get; init; }
    /// <summary>THF Assassin: Trick Attack forces a critical hit.</summary>
    public bool Assassin { get; init; }
    /// <summary>Every melee hit crits.</summary>
    public bool MightyStrikes { get; init; }
    /// <summary>Ranged hit-rate cap 99 instead of 95.</summary>
    public bool Sharpshot { get; init; }
    /// <summary>Multiplier on DEX (SA) / AGI (TA) for the THF bonus; &gt; 0.</summary>
    public decimal SneakTrickStatMultiplier { get; init; } = 1.0m;
    /// <summary>Null = no level correction; otherwise 1…200.</summary>
    public int? AttackerLevel { get; init; }
    /// <summary>Named weapon skill damage bonus in percent (e.g. 15 for Naegling + Savage Blade); ≥ 0.</summary>
    public decimal WeaponSkillPotencyPercent { get; init; }
    /// <summary>Climactic Flourish active (erratum P15); not with Sneak Attack.</summary>
    public bool ClimacticFlourish { get; init; }
    /// <summary>Climactic Flourish gear bonus in percent on the forced first hit (e.g. 31 for Maculele Tiara +3); ≥ 0.</summary>
    public decimal ClimacticDamagePercent { get; init; }
}
