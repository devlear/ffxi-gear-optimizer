using System.Text.Json;
using FFXIGearOptimizer.Engine.Buffs;
using FFXIGearOptimizer.Engine.ItemEffects;

namespace FFXIGearOptimizer.Engine.WeaponSkills;

/// <summary>
/// The player as a magical or hybrid weapon skill sees it (spec 05 §2.2, §6.2). Build it with <see cref="From"/>
/// or give the values directly.
/// </summary>
/// <param name="WeaponTypeSkill">Combat skill of the hand that performs the WS (Ranged for a ranged WS, else Main).</param>
/// <param name="TpBonus">TP Bonus that applies to this WS (§3.2.1).</param>
/// <param name="FtpBonus">Flat fTP from gear (Fotia Gorget/Belt, 25/256 each).</param>
/// <param name="AffinityPercent">Elemental affinity % per element; a missing key means 0.</param>
/// <param name="ObiElements">Elements whose day/weather procs are forced by the Waist item (§3.12.3).</param>
/// <param name="MagicCritRateII">% chance of Magic Critical Hit II, 0…100.</param>
/// <param name="WeaponLevel">Item level of the weapon that performs the WS (1…119), caller-supplied; null = unknown.</param>
public sealed record WsCaster(int Str, int Dex, int Vit, int Agi, int Int, int Mnd, int Chr,
    int MagicAttackBonus, int MagicAccuracy, int MagicAccuracySkill, int WeaponTypeSkill,
    int MagicDamage, int WeaponSkillDamage, int TpBonus, decimal FtpBonus,
    IReadOnlyDictionary<Element, int> AffinityPercent, IReadOnlySet<Element> ObiElements, bool TwilightCape,
    int MagicCritRateII, int? WeaponLevel, bool HasElementalWsDamageGear)
{
    private static readonly IReadOnlyDictionary<string, decimal> EmptyWsc = new Dictionary<string, decimal>(StringComparer.Ordinal);

    /// <summary>
    /// Erratum G3: gear WSC, Σ over counted slots of the raw key <c>WSC</c> [attr, pct] as attribute ("STR".."CHR") → pct/100,
    /// exactly as spec 04 [A24]. Added to the WS's own WSC inside the single floor (§3.3). Default empty.
    /// </summary>
    public IReadOnlyDictionary<string, decimal> WscBonus { get; init; } = EmptyWsc;

    /// <summary>
    /// Spec 07 X3: item "Weapon Skill Potency Bonus" as a fraction, added to <see cref="WsConditions.WsPotencyPercent"/>/100 in
    /// step 13 (spec 07 A3). Default 0; ≥ 0.
    /// </summary>
    public decimal WsPotencyBonus { get; init; }

    /// <summary>Spec 07 X3: augmented potency as a fraction, added to <see cref="WsConditions.AugmentedWsPotencyPercent"/>/100 in step 14.</summary>
    public decimal AugmentedWsPotencyBonus { get; init; }

    /// <summary>
    /// Erratum G7/G8: the TP delay of the hand that performs the WS: spec 04's <c>TpDelayMain</c> (after Dual Wield and Martial Arts,
    /// before haste; halved for Hand-to-Hand), or Ranged + Ammo delay for an Archery/Marksmanship WS. 0 = no weapon for that path,
    /// which returns 0 TP. Used only for <see cref="WsDamageResult.ExpectedTpReturn"/>. Default 0.
    /// </summary>
    public decimal TpDelay { get; init; }

    /// <summary>Erratum G7: Store TP for the TP return. Default 0.</summary>
    public int StoreTp { get; init; }

    private static readonly (string Name, Element Element)[] Obis =
    [
        ("Karin Obi", Element.Fire), ("Hyorin Obi", Element.Ice), ("Furin Obi", Element.Wind), ("Dorin Obi", Element.Earth),
        ("Rairin Obi", Element.Lightning), ("Suirin Obi", Element.Water), ("Korin Obi", Element.Light), ("Anrin Obi", Element.Dark),
    ];

    private static readonly (string Key, Element Element)[] AffinityKeys =
    [
        ("Fire Elemental Bonus", Element.Fire), ("Ice Elemental Bonus", Element.Ice), ("Wind Elemental Bonus", Element.Wind),
        ("Earth Elemental Bonus", Element.Earth), ("Thunder Elemental Bonus", Element.Lightning),
        ("Water Elemental Bonus", Element.Water), ("Light Elemental Bonus", Element.Light), ("Dark Elemental Bonus", Element.Dark),
    ];

    /// <summary>
    /// Builds the caster from a computed stat sheet and the gear it was computed with (spec 05 §6.4).
    /// Spec 07 item effects are not applied (erratum I9); callers that use item effects call the overload that takes
    /// <see cref="ItemEffectTotals"/>.
    /// </summary>
    public static WsCaster From(PlayerStats stats, GearSet gear, WeaponSkill ws, int? weaponLevel)
    {
        ArgumentNullException.ThrowIfNull(stats);
        ArgumentNullException.ThrowIfNull(gear);
        ArgumentNullException.ThrowIfNull(ws);
        return Build(stats, gear, ws, weaponLevel, null);
    }

    /// <summary>
    /// Spec 07 §5.1 and §10.1: as <see cref="From(PlayerStats, GearSet, WeaponSkill, int?)"/>, with the item effects resolved for
    /// this WS. <c>ObiElements</c>, <c>TwilightCape</c>, Orpheus's Sash affinity (X1), <c>FtpBonus</c> (X2), the potency terms (X3)
    /// and <see cref="ItemEffectTotals.TpBonusRemoved"/> come from <paramref name="itemEffects"/>; raw keys spec 07 replaces
    /// (Orpheus's <c>Elemental Bonus</c>, Fotia's <c>ftp</c>) are skipped. Compute <paramref name="stats"/> with the same totals.
    /// </summary>
    /// <exception cref="InvalidOperationException">The totals are not <see cref="ItemEffectTotals.None"/> and
    /// <c>gear.Data.ItemEffects</c> is null (erratum I6).</exception>
    public static WsCaster From(PlayerStats stats, GearSet gear, WeaponSkill ws, int? weaponLevel, ItemEffectTotals itemEffects)
    {
        ArgumentNullException.ThrowIfNull(stats);
        ArgumentNullException.ThrowIfNull(gear);
        ArgumentNullException.ThrowIfNull(ws);
        ArgumentNullException.ThrowIfNull(itemEffects);
        if (!ReferenceEquals(itemEffects, ItemEffectTotals.None) && gear.Data.ItemEffects is null)
            throw new InvalidOperationException(
                "Item effect totals were given but the gear's GameData has no item effect catalog; raw keys spec 07 replaces would be counted twice (spec 07 erratum I6).");
        return Build(stats, gear, ws, weaponLevel, itemEffects);
    }

    private static WsCaster Build(PlayerStats stats, GearSet gear, WeaponSkill ws, int? weaponLevel, ItemEffectTotals? ie)
    {
        var catalog = ie is null ? null : gear.Data.ItemEffects;

        var main = gear[GearSlot.Main];
        var ranged = gear[GearSlot.Ranged];
        bool subCounts = CountedSlots.SubCounts(main, gear[GearSlot.Sub], stats[Stat.DualWield] > 0);

        decimal ftpBonus = 0;
        Dictionary<string, decimal>? wscBonus = null;
        bool elementalWsDamage = false;
        for (int s = 0; s < GearSet.SlotCount; s++)
        {
            var slot = (GearSlot)s;
            var item = gear[slot];
            if (item is null || (slot == GearSlot.Sub && !subCounts)) continue;
            if (item.Raw.TryGetValue("ftp", out var f) && f.ValueKind == JsonValueKind.Number
                && (catalog is null || !catalog.Replaces(item, "ftp")))
                ftpBonus += f.GetDecimal();
            WsAttacker.AddGearWsc(item, ref wscBonus);
            if (item.Raw.ContainsKey("Elemental WS Damage%")) elementalWsDamage = true;
        }
        if (ie is not null) ftpBonus += ie.FtpBonus;
        var (affinity, obi, twilight, mcrit) = ElementalGear(gear, subCounts, ie);

        int tpBonus = I(stats[Stat.TPBonus]) - I((ws.Ranged ? main : ranged)?.GetStat("TP Bonus") ?? 0);
        // Spec 07 §3.11: the restricted TP Bonus is on the Ranged item, which only a ranged WS counts.
        if (ie is not null && ws.Ranged) tpBonus -= ie.TpBonusRemoved;

        return new WsCaster(
            I(stats[Stat.STR]), I(stats[Stat.DEX]), I(stats[Stat.VIT]), I(stats[Stat.AGI]),
            I(stats[Stat.INT]), I(stats[Stat.MND]), I(stats[Stat.CHR]),
            MagicAttackBonus: I(stats[Stat.MagicAttackBonus]),
            MagicAccuracy: I(stats[Stat.MagicAccuracy]),
            MagicAccuracySkill: I(stats[Stat.MagicAccuracySkill]),
            WeaponTypeSkill: I(stats[ws.Ranged ? Stat.RangedSkill : Stat.MainHandSkill]),
            MagicDamage: I(stats[Stat.MagicDamage]),
            WeaponSkillDamage: I(stats[Stat.WeaponSkillDamage]),
            TpBonus: tpBonus,
            FtpBonus: ftpBonus,
            AffinityPercent: affinity,
            ObiElements: obi,
            TwilightCape: twilight,
            MagicCritRateII: mcrit,
            WeaponLevel: weaponLevel,
            HasElementalWsDamageGear: elementalWsDamage)
        {
            WscBonus = wscBonus ?? EmptyWsc,
            WsPotencyBonus = ie?.WsPotencyBonus ?? 0,
            AugmentedWsPotencyBonus = ie?.AugmentedWsPotencyBonus ?? 0,
            // Erratum G8: a ranged (Archery/Marksmanship) WS uses Ranged + Ammo delay, 0 without a ranged weapon.
            TpDelay = ws.WeaponType is "Archery" or "Marksmanship"
                ? ranged is null ? 0 : (decimal)ranged.Delay + (decimal)(gear[GearSlot.Ammo]?.Delay ?? 0)
                : WsAttacker.TpDelayOf(stats, main is null ? WeaponClass.HandToHand : main.WeaponClass),
            StoreTp = I(stats[Stat.StoreTP]),
        };
    }

    /// <summary>
    /// Spec 05 §6.4 steps 4–5 with spec 07 §5 (shared with spec 08's <c>SpellCaster</c>): affinity per element (raw
    /// <c>&lt;Element&gt; Elemental Bonus</c> + <c>Elemental Bonus</c> over counted slots, plus the totals' Orpheus value in place of its
    /// replaced raw key), the obi elements and Twilight Cape (from the totals when given, else from item names), and
    /// Magic Crit Rate II (capped at 100).
    /// </summary>
    internal static (Dictionary<Element, int> Affinity, HashSet<Element> Obi, bool TwilightCape, int MagicCritRateII) ElementalGear(
        GearSet gear, bool subCounts, ItemEffectTotals? ie)
    {
        var catalog = ie is null ? null : gear.Data.ItemEffects;
        int mcrit = 0;
        int allElements = 0;
        var affinity = new Dictionary<Element, int>();
        for (int s = 0; s < GearSet.SlotCount; s++)
        {
            var slot = (GearSlot)s;
            var item = gear[slot];
            if (item is null || (slot == GearSlot.Sub && !subCounts)) continue;
            mcrit += I(item.GetStat("Magic Crit Rate II"));
            if (catalog is null || !catalog.Replaces(item, "Elemental Bonus")) allElements += I(item.GetStat("Elemental Bonus"));
            foreach (var (key, element) in AffinityKeys)
            {
                int v = I(item.GetStat(key));
                if (v != 0) affinity[element] = (affinity.TryGetValue(element, out var a) ? a : 0) + v;
            }
        }
        if (ie is not null) allElements += ie.AffinityPercent;
        if (allElements != 0)
            foreach (var element in Enum.GetValues<Element>())
                affinity[element] = (affinity.TryGetValue(element, out var a) ? a : 0) + allElements;

        var obi = new HashSet<Element>();
        var waist = gear[GearSlot.Waist];
        if (ie is not null) obi.UnionWith(ie.ForcedDayWeatherElements);
        else if (waist is not null)
        {
            if (IsNamed(waist, "Hachirin-no-Obi")) obi.UnionWith(Enum.GetValues<Element>());
            else
                foreach (var (name, element) in Obis)
                    if (IsNamed(waist, name)) obi.Add(element);
        }
        var back = gear[GearSlot.Back];
        bool twilight = ie is not null ? ie.DayWeatherBonusPercent > 0 : back is not null && IsNamed(back, "Twilight Cape");
        return (affinity, obi, twilight, Math.Min(100, mcrit));
    }

    /// <summary>The caster's value of a base attribute.</summary>
    internal int Attribute(BaseStat stat) => stat switch
    {
        BaseStat.STR => Str, BaseStat.DEX => Dex, BaseStat.VIT => Vit, BaseStat.AGI => Agi,
        BaseStat.INT => Int, BaseStat.MND => Mnd, BaseStat.CHR => Chr,
        _ => 0,
    };

    /// <summary>Affinity % for one element (missing key = 0).</summary>
    internal int Affinity(Element element) => AffinityPercent.TryGetValue(element, out var v) ? v : 0;

    private static bool IsNamed(Item item, string name) =>
        string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase) || string.Equals(item.Name2, name, StringComparison.OrdinalIgnoreCase);

    /// <summary>Spec 01 outputs are whole numbers stored as double; round to the nearest to absorb binary noise.</summary>
    private static int I(double v) => (int)Math.Round(v, MidpointRounding.AwayFromZero);
}

/// <summary>Area weather (spec 05 §2.4): its element and whether it is double weather.</summary>
public sealed record WeatherCondition(Element Element, bool Double);

/// <summary>Battle conditions for a magical or hybrid WS (spec 05 §2.4). <see cref="None"/> has every default.</summary>
public sealed record WsConditions
{
    public static WsConditions None { get; } = new();

    /// <summary>The current day's element; null = ignore the day.</summary>
    public Element? Day { get; init; }
    /// <summary>Area weather; null = no elemental weather.</summary>
    public WeatherCondition? Weather { get; init; }
    /// <summary>A SCH storm on the player; replaces <see cref="Weather"/> as single weather of its element.</summary>
    public Element? Storm { get; init; }
    /// <summary>Enemy resistance rank % for the WS element: one of 150, 130, 115, 100, 85, 70, 60, 50, 40, 30, 25, 20, 15, 10, 5.</summary>
    public int ResistanceRankPercent { get; init; } = 100;
    /// <summary>Starburst/Sunburst only: Light or Dark to fix the element; null = average of both.</summary>
    public Element? RandomElement { get; init; }
    /// <summary>Starburst/Sunburst only: enemy Blunt damage taken %, used instead of magic damage taken.</summary>
    public int BluntDamageTakenPercent { get; init; }
    /// <summary>DRG WS Damage Boost / Overwhelm / Building Flourish, one combined multiplier %.</summary>
    public int WsDamageBoostPercent { get; init; }
    /// <summary>"<i>WS</i> damage +x%" from an item.</summary>
    public int WsPotencyPercent { get; init; }
    /// <summary>Augmented "<i>WS</i>: DMG +x%".</summary>
    public int AugmentedWsPotencyPercent { get; init; }
}

/// <summary>The physical part of a hybrid WS, from spec 04 (spec 05 §2.6).</summary>
/// <param name="ExpectedDamage">Expected physical damage of the whole WS (all hits, with its own WSD and potency).</param>
/// <param name="FirstHitRate">Probability (0…1) that the first hit lands.</param>
/// <param name="FirstHitBaseTimesPdif">Expected Base Damage × pDIF of the first hit given it lands, before WSD.</param>
public sealed record HybridPhysicalPart(decimal ExpectedDamage, decimal FirstHitRate, decimal FirstHitBaseTimesPdif)
{
    /// <summary>Erratum G7: spec 04's <see cref="WsResult.ExpectedTpReturn"/> of the physical part (the hybrid's whole TP return). Default 0.</summary>
    public decimal ExpectedTpReturn { get; init; }

    /// <summary>
    /// Erratum G2: the three numbers from a spec 04 result (<see cref="WeaponSkillCalculator.PhysicalPartOfHybrid(WsAttacker, Enemies.EnemyStats, WeaponSkill, int, WsOptions?)"/>).
    /// Throws <see cref="ArgumentException"/> unless the result's status is <see cref="WsStatus.Ok"/>.
    /// </summary>
    public static HybridPhysicalPart From(WsResult physical)
    {
        ArgumentNullException.ThrowIfNull(physical);
        if (physical.Status != WsStatus.Ok)
            throw new ArgumentException($"The physical part has status {physical.Status} ({physical.Message}); only Ok can be used.", nameof(physical));
        return new HybridPhysicalPart(physical.ExpectedDamage, physical.FirstHitRate, physical.FirstHitBaseTimesPdif)
        {
            ExpectedTpReturn = physical.ExpectedTpReturn,
        };
    }
}
