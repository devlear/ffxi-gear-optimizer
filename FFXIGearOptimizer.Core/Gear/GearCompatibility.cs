using FFXIGearOptimizer.Core.Missions;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Gear;

/// <summary>
/// Gear compatibility rules shared by the hill-climb optimizer and the exact builder.
/// </summary>
public static class GearCompatibility
{
    private const string BalderEarring = "Balder Earring +1";

    public static bool Is2H(GearItem item)
    {
        string[] twoHanded = { "Great Sword", "Great Katana", "Great Axe", "Polearm", "Scythe", "Staff" };
        return twoHanded.Contains(item.SkillType, StringComparer.OrdinalIgnoreCase);
    }

    public static bool Is1H(GearItem item)
    {
        string[] oneHanded = { "Axe", "Club", "Dagger", "Sword", "Katana" };
        return oneHanded.Contains(item.SkillType, StringComparer.OrdinalIgnoreCase);
    }

    public static bool IsHandToHand(GearItem item) =>
        string.Equals(item.SkillType, "Hand-to-Hand", StringComparison.OrdinalIgnoreCase);

    public static bool IsGrip(GearItem item) => string.Equals(item.Type, "Grip", StringComparison.OrdinalIgnoreCase);

    public static bool IsShield(GearItem item) =>
        string.Equals(item.Type, "Shield", StringComparison.OrdinalIgnoreCase)
        || string.Equals(item.SkillType, "Shield", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// True for a melee weapon. Classified by SkillType first because weapons.json leaves "Type"
    /// unset for most weapons; Type == "Weapon" is honoured as a fallback.
    /// </summary>
    public static bool IsWeapon(GearItem item)
    {
        if (IsGrip(item) || IsShield(item)) return false;
        return Is1H(item) || Is2H(item) || IsHandToHand(item)
            || string.Equals(item.Type, "Weapon", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// False when the item's hand flag rules out <paramref name="slot"/>: a <see cref="GearItem.MainHandOnly"/> item
    /// (an augmented one-handed JSE weapon, whose augments work only in the main hand) never goes in "sub", and a
    /// <see cref="GearItem.SubHandOnly"/> item (its "(sub)" copy at base stats) never goes in "main". True for any other slot.
    /// </summary>
    public static bool CanEquipIn(GearItem? item, string slot)
    {
        if (item == null) return true;
        if (string.Equals(slot, "main", StringComparison.OrdinalIgnoreCase)) return !item.SubHandOnly;
        if (string.Equals(slot, "sub", StringComparison.OrdinalIgnoreCase)) return !item.MainHandOnly;
        return true;
    }

    public static bool IsWeaponPairValid(GearItem? main, GearItem? sub, bool hasDualWield)
    {
        // Hand flags: main-hand-only items never go in sub, sub-hand-only copies never go in main.
        if (!CanEquipIn(main, "main") || !CanEquipIn(sub, "sub")) return false;

        // Grips and Shields can only be in SUB
        if (main != null && (IsGrip(main) || IsShield(main))) return false;
        if (sub == null) return true;

        // H2H allows NOTHING in sub
        if (main != null && IsHandToHand(main)) return false;

        // Grip requires a 2H weapon in main; 2H weapons ONLY allow grips (or empty) in sub
        if (IsGrip(sub)) return main != null && Is2H(main);
        if (main != null && Is2H(main)) return false;

        if (IsWeapon(sub))
        {
            // A weapon in sub is dual wielding: 1H main + 1H sub + Dual Wield. 2H and H2H never go in sub.
            return main != null && Is1H(main) && Is1H(sub) && hasDualWield;
        }

        // Shields (and anything unclassified) are fine with an empty, 1H or unknown main.
        return true;
    }

    /// <summary>The most reward groups the builder's used-group mask (<see cref="RewardGroupMask"/>, a <c>ulong</c>) can hold.</summary>
    public const int MaxRewardGroups = 64;

    /// <summary>Reward group id -> its bit in <see cref="RewardGroupMask"/> (index in <see cref="MissionCatalog.Groups"/>).</summary>
    private static readonly Lazy<Dictionary<string, ulong>> RewardGroupBits = new(() =>
    {
        var groups = MissionCatalog.Groups;
        if (groups.Count > MaxRewardGroups)
            throw new InvalidOperationException(
                $"{groups.Count} reward groups exceed the {MaxRewardGroups} the used-group mask can hold.");
        var bits = new Dictionary<string, ulong>(StringComparer.Ordinal);
        for (var i = 0; i < groups.Count; i++) bits[groups[i].Id] = 1UL << i;
        return bits;
    });

    /// <summary>
    /// The item's exclusive reward group (<see cref="MissionCatalog.GroupOf"/>) as a one-bit mask, or 0 when it is in none.
    /// A set may hold at most one item of each group, across slots: two items conflict when their masks share a bit.
    /// </summary>
    public static ulong RewardGroupMask(GearItem? item) =>
        item != null && MissionCatalog.GroupOf(item.Name) is { } group ? RewardGroupBits.Value[group.Id] : 0;

    private static readonly HashSet<string> JseEarrings = new(StringComparer.OrdinalIgnoreCase)
    {
        "Hattori Earring +1", "Heathen's Earring +1", "Lethargy Earring +1", "Ebers Earring +1",
        "Wicce Earring +1", "Peltast's Earring +1", "Boii Earring +1", "Bhikku Earring +1",
        "Skulker's Earring +1", "Chevalier's Earring +1", "Nukumi Earring +1", "Fili Earring +1",
        "Amini Earring +1", "Kasuga Earring +1", "Beckoner's Earring +1", "Hashishin Earring +1",
        "Chasseur's Earring +1", "Karagoz Earring +1", "Maculele Earring +1", "Arbatel Earring +1",
        "Azimuth Earring +1", "Erilaz Earring +1",
        "Hattori Earring +2", "Heathen's Earring +2", "Lethargy Earring +2", "Ebers Earring +2",
        "Wicce Earring +2", "Peltast's Earring +2", "Boii Earring +2", "Bhikku Earring +2",
        "Skulker's Earring +2", "Chevalier's Earring +2", "Nukumi Earring +2", "Fili Earring +2",
        "Amini Earring +2", "Kasuga Earring +2", "Beckoner's Earring +2", "Hashishin Earring +2",
        "Chasseur's Earring +2", "Karagoz Earring +2", "Maculele Earring +2", "Arbatel Earring +2",
        "Azimuth Earring +2", "Erilaz Earring +2"
    };

    /// <summary>True when two items cannot be worn together (rare duplicates and exclusivity groups).</summary>
    public static bool AreExclusive(GearItem a, GearItem? b)
    {
        if (b == null) return false;
        // An augmented copy ("Gelatinous Ring +1 (Augmented)") is the same physical item as its base.
        string nameA = BaseName(a), nameB = BaseName(b);
        if (nameA == nameB && (IsRare(a) || IsRare(b))) return true;

        // Exclusive reward groups ("one of the following"): VR rings, Adoulin rings, Aesir torque/mantle/pendant, ...
        if (MissionCatalog.GroupOf(nameA) is { } group && ReferenceEquals(group, MissionCatalog.GroupOf(nameB))) return true;

        // JSE earrings and Balder Earring +1 both require the "right ear" slot to apply their effect.
        if (JseEarrings.Contains(nameA) && string.Equals(nameB, BalderEarring, StringComparison.OrdinalIgnoreCase)) return true;
        if (string.Equals(nameA, BalderEarring, StringComparison.OrdinalIgnoreCase) && JseEarrings.Contains(nameB)) return true;

        return false;
    }

    /// <summary>The item's base name: an override variant "Lugra Cloak +1 (Augmented)" is "Lugra Cloak +1" (<see cref="SetBonusCatalog.BaseName"/>).</summary>
    private static string BaseName(GearItem item) => SetBonusCatalog.BaseName(item.Name);

    /// <summary>True when the item belongs to an exclusive reward group (<see cref="MissionCatalog.Groups"/>), or the JSE earring / Balder group.</summary>
    public static bool HasExclusivityGroup(GearItem item) =>
        MissionCatalog.GroupOf(item.Name) != null
        || JseEarrings.Contains(BaseName(item))
        || string.Equals(BaseName(item), BalderEarring, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// True when the item in <paramref name="slot"/> can't be worn beside the item of another slot of <paramref name="set"/>
    /// (<see cref="AreExclusive"/>): a rare duplicate, the JSE earring / Balder pair, or two items of one reward group in
    /// any two slots (Aesir Torque in neck, Aesir Mantle in back). False when the slot is empty.
    /// </summary>
    public static bool ExclusiveAt(IReadOnlyDictionary<string, GearItem?> set, string slot)
    {
        ArgumentNullException.ThrowIfNull(set);
        return ExclusiveWith(set, slot, set.GetValueOrDefault(slot));
    }

    /// <summary>
    /// True when <paramref name="item"/>, put in <paramref name="slot"/>, can't be worn beside the item of any other slot of
    /// <paramref name="set"/> (<see cref="AreExclusive"/>, which is symmetric). The set's own item in that slot is ignored.
    /// </summary>
    public static bool ExclusiveWith(IReadOnlyDictionary<string, GearItem?> set, string slot, GearItem? item)
    {
        ArgumentNullException.ThrowIfNull(set);
        if (item == null) return false;
        foreach (var (other, otherItem) in set)
            if (otherItem != null && !string.Equals(other, slot, StringComparison.OrdinalIgnoreCase) && AreExclusive(item, otherItem))
                return true;
        return false;
    }

    public static bool IsRare(GearItem item)
    {
        if (item.Rare) return true;
        string type = item.Type.ToLowerInvariant();
        if (type == "ring" || type == "ear" || type == "earring") return true;
        return false;
    }

    // ---- slot blocking ---------------------------------------------------------------------------

    /// <summary>The slots an item can block, in slot order: a cloak blocks head, Onca Suit blocks legs, and so on.</summary>
    public static IReadOnlyList<string> BlockableSlots { get; } = ["head", "hands", "legs", "feet"];

    private const int Head = 1, Hands = 2, Legs = 4, Feet = 8;
    private const int HandsFeet = Hands | Feet, HeadHands = Head | Hands, HandsLegsFeet = Hands | Legs | Feet;

    /// <summary>The blocked-slot set for each mask (bit i = <see cref="BlockableSlots"/>[i]).</summary>
    private static readonly IReadOnlySet<string>[] SlotSets = Enumerable.Range(0, 16)
        .Select(mask => (IReadOnlySet<string>)new HashSet<string>(
            BlockableSlots.Where((_, i) => (mask & (1 << i)) != 0), StringComparer.OrdinalIgnoreCase))
        .ToArray();

    /// <summary>
    /// Every item whose description says "Cannot equip headgear / handgear / leggear / footgear" (or a
    /// combination) in the client exports (<c>ArmorDatExport.xml</c>, <c>Armor2DatExport.xml</c>,
    /// <c>NewArmorExport.xml</c>), by name, with the slots it blocks. The blockers are body or legs pieces.
    /// Items not in the gear data are listed too, so they work if they are ever added. Checked against the
    /// exports by <c>GearCompatibilityExportTests</c>.
    /// </summary>
    private static readonly Dictionary<string, int> BlockedSlotMasks = new(StringComparer.OrdinalIgnoreCase)
    {
        // Body pieces that block hands.
        ["Decennial Coat"] = Hands, ["Decennial Dress"] = Hands, ["Decennial Coat +1"] = Hands,
        ["Decennial Dress +1"] = Hands, ["Marine Gilet"] = Hands, ["Marine Top"] = Hands, ["Woodsy Gilet"] = Hands,
        ["Woodsy Top"] = Hands, ["Creek Maillot"] = Hands, ["Creek Top"] = Hands, ["River Top"] = Hands,
        ["Dune Gilet"] = Hands, ["Marine Gilet +1"] = Hands, ["Marine Top +1"] = Hands, ["Woodsy Gilet +1"] = Hands,
        ["Woodsy Top +1"] = Hands, ["Creek Maillot +1"] = Hands, ["Creek Top +1"] = Hands, ["River Top +1"] = Hands,
        ["Dune Gilet +1"] = Hands, ["Custom Gilet"] = Hands, ["Custom Top"] = Hands, ["Magna Gilet"] = Hands,
        ["Magna Top"] = Hands, ["Wonder Maillot"] = Hands, ["Wonder Top"] = Hands, ["Savage Top"] = Hands,
        ["Elder Gilet"] = Hands, ["Custom Gilet +1"] = Hands, ["Custom Top +1"] = Hands, ["Magna Gilet +1"] = Hands,
        ["Magna Top +1"] = Hands, ["Wonder Maillot +1"] = Hands, ["Wonder Top +1"] = Hands, ["Savage Top +1"] = Hands,
        ["Elder Gilet +1"] = Hands, ["Benedight Coat"] = Hands, ["Argent Coat"] = Hands, ["Platino Coat"] = Hands,
        ["Dinner Jacket"] = Hands, ["Novennial Coat"] = Hands, ["Novennial Dress"] = Hands, ["Opaline Dress"] = Hands,
        ["Ceremonial Dress"] = Hands, ["Wedding Dress"] = Hands, ["Hume Gilet"] = Hands, ["Hume Top"] = Hands,
        ["Elvaan Gilet"] = Hands, ["Elvaan Top"] = Hands, ["Tarutaru Maillot"] = Hands, ["Mithra Top"] = Hands,
        ["Galka Gilet"] = Hands, ["Hume Gilet +1"] = Hands, ["Hume Top +1"] = Hands, ["Elvaan Gilet +1"] = Hands,
        ["Elvaan Top +1"] = Hands, ["Taru. Maillot +1"] = Hands, ["Mithra Top +1"] = Hands, ["Galka Gilet +1"] = Hands,
        ["Tarutaru Top"] = Hands, ["Tarutaru Top +1"] = Hands, ["Esthete's Coat"] = Hands, ["Hebenus Gilet"] = Hands,
        ["Hebenus Top"] = Hands, ["Track Shirt"] = Hands, ["Track Shirt +1"] = Hands, ["Fancy Gilet"] = Hands,
        ["Fancy Top"] = Hands, ["Ta Moko"] = Hands, ["Ta Moko +1"] = Hands, ["Cossie Top"] = Hands,
        ["Cossie Top +1"] = Hands, ["Rustic Maillot"] = Hands, ["Shoal Maillot"] = Hands, ["Rustic Maillot +1"] = Hands,
        ["Shoal Maillot +1"] = Hands,
        // Body pieces that block hands, feet.
        ["Goblin Suit"] = HandsFeet, ["G. Moogle Suit"] = HandsFeet, ["Chocobo Suit +1"] = HandsFeet,
        ["Chocobo Suit"] = HandsFeet,
        // Body pieces that block hands, legs, feet.
        ["Moogle Suit"] = HandsLegsFeet, ["Adenium Suit"] = HandsLegsFeet, ["Boudox's Suit"] = HandsLegsFeet,
        ["Magh Bihu's Suit"] = HandsLegsFeet, ["Bl. Chocobo Suit"] = HandsLegsFeet, // "Unable to equip hand gear, leg gear, and footwear."
        // Body pieces that block head.
        ["Wikyo Cloak"] = Head, ["Ixion Cloak"] = Head, ["Eerie Cloak"] = Head, ["Eerie Cloak +1"] = Head,
        ["Rambler's Cloak"] = Head, ["Restorer Cloak"] = Head, ["Twilight Cloak"] = Head, ["Tunic"] = Head,
        ["Black Tunic"] = Head, ["Cloak"] = Head, ["White Cloak"] = Head, ["Silk Cloak"] = Head, ["Jurfu Cloak"] = Head,
        ["Cmb.Cst. Cloak"] = Head, ["Tunic +1"] = Head, ["White Cloak +1"] = Head, ["Cloak +1"] = Head,
        ["Ryl.Ftm. Tunic"] = Head, ["Ryl.Kgt. Cloak"] = Head, ["Mage's Tunic"] = Head, ["Faerie Tunic"] = Head,
        ["Vermillion Cloak"] = Head, ["Royal Cloak"] = Head, ["Silk Cloak +1"] = Head, ["Black Cloak"] = Head,
        ["Demon's Cloak"] = Head, ["Shaman's Cloak"] = Head, ["San d'Orian Tunic"] = Head, ["Kingdom Tunic"] = Head,
        ["C.C. Cloak +1"] = Head, ["C.C. Cloak +2"] = Head, ["R.K. Cloak +1"] = Head, ["R.K. Cloak +2"] = Head,
        ["Vampire Cloak"] = Head, ["Fomor Tunic"] = Head, ["Mana Tunic"] = Head, ["Mana Cloak"] = Head,
        ["High Mana Cloak"] = Head, ["Crepuscular Cloak"] = Head, ["Cohort Cloak"] = Head, ["Cohort Cloak +1"] = Head,
        ["Poroggo Fleece"] = Head, ["Poroggo Fleece +1"] = Head, ["Lugra Cloak"] = Head, ["Lugra Cloak +1"] = Head,
        ["Poroggo Coat"] = Head, ["Poroggo Coat +1"] = Head, ["Respite Cloak"] = Head, ["P. Spriggan Coat"] = Head,
        ["R. Spriggan Coat"] = Head, ["G. Spriggan Coat"] = Head,
        ["Poroggo Cassock"] = Head, ["Poroggo Cass. +1"] = Head, // "Unable to equip headgear"
        // Body pieces that block head, hands.
        ["Botulus Suit"] = HeadHands, ["Botulus Suit +1"] = HeadHands,
        // Body pieces that block legs.
        ["Korrigan Suit"] = Legs, ["Kupo Suit"] = Legs, ["Wyrmking Suit"] = Legs, ["Wyrmking Suit +1"] = Legs,
        ["Behemoth Suit"] = Legs, ["Behemoth Suit +1"] = Legs, ["Onca Suit"] = Legs, ["Mandra. Suit"] = Legs,
        ["Mandra. Suit +1"] = Legs, ["Overalls"] = Legs,
        // Legs pieces that block feet.
        ["Marine Boxers"] = Feet, ["Marine Shorts"] = Feet, ["Woodsy Boxers"] = Feet, ["Woodsy Shorts"] = Feet,
        ["Creek Boxers"] = Feet, ["Creek Shorts"] = Feet, ["River Shorts"] = Feet, ["Dune Boxers"] = Feet,
        ["Marine Boxers +1"] = Feet, ["Marine Shorts +1"] = Feet, ["Woodsy Boxers +1"] = Feet,
        ["Woodsy Shorts +1"] = Feet, ["Creek Boxers +1"] = Feet, ["Creek Shorts +1"] = Feet, ["River Shorts +1"] = Feet,
        ["Dune Boxers +1"] = Feet, ["Decennial Tights"] = Feet, ["Decennial Hose"] = Feet,
        ["Decennial Tights +1"] = Feet, ["Decennial Hose +1"] = Feet, ["Novennial Hose"] = Feet,
        ["Novennial Boots"] = Feet, ["Hume Trunks"] = Feet, ["Hume Shorts"] = Feet, ["Elvaan Trunks"] = Feet,
        ["Elvaan Shorts"] = Feet, ["Tarutaru Trunks"] = Feet, ["Mithra Shorts"] = Feet, ["Galka Trunks"] = Feet,
        ["Hume Trunks +1"] = Feet, ["Hume Shorts +1"] = Feet, ["Elvaan Trunks +1"] = Feet, ["Elvaan Shorts +1"] = Feet,
        ["Taru. Trunks +1"] = Feet, ["Mithra Shorts +1"] = Feet, ["Galka Trunks +1"] = Feet, ["Tarutaru Shorts"] = Feet,
        ["Taru. Shorts +1"] = Feet, ["Custom Trunks"] = Feet, ["Custom Shorts"] = Feet, ["Magna Trunks"] = Feet,
        ["Magna Shorts"] = Feet, ["Wonder Trunks"] = Feet, ["Wonder Shorts"] = Feet, ["Savage Shorts"] = Feet,
        ["Elder Trunks"] = Feet, ["Custom Trunks +1"] = Feet, ["Custom Shorts +1"] = Feet, ["Magna Trunks +1"] = Feet,
        ["Magna Shorts +1"] = Feet, ["Wonder Trunks +1"] = Feet, ["Wonder Shorts +1"] = Feet,
        ["Savage Shorts +1"] = Feet, ["Elder Trunks +1"] = Feet, ["Benedight Hose"] = Feet, ["Argent Hose"] = Feet,
        ["Platino Hose"] = Feet, ["Dinner Hose"] = Feet, ["Esthete's Hose"] = Feet, ["Hebenus Boxers"] = Feet,
        ["Hebenus Shorts"] = Feet, ["Fancy Trunks"] = Feet, ["Fancy Shorts"] = Feet, ["Swimming Togs"] = Feet,
        ["Swimming Togs +1"] = Feet, ["Cossie Bottom"] = Feet, ["Cossie Bottom +1"] = Feet, ["Track Pants"] = Feet,
        ["Track Pants +1"] = Feet, ["Rustic Trunks"] = Feet, ["Shoal Trunks"] = Feet, ["Rustic Trunks +1"] = Feet,
        ["Shoal Trunks +1"] = Feet,
    };

    /// <summary>The names of every item that blocks a slot, with the slots each blocks.</summary>
    public static IReadOnlyDictionary<string, IReadOnlySet<string>> SlotBlockingItems { get; } =
        BlockedSlotMasks.ToDictionary(kv => kv.Key, kv => SlotSets[kv.Value], StringComparer.OrdinalIgnoreCase);

    /// <summary>The bit of a blockable slot in a blocked-slot mask, or 0 for any other slot.</summary>
    public static int SlotMask(string slot) => slot switch
    {
        "head" => Head,
        "hands" => Hands,
        "legs" => Legs,
        "feet" => Feet,
        _ => 0
    };

    /// <summary>The slots <paramref name="item"/> blocks as a mask (bit i = <see cref="BlockableSlots"/>[i]); 0 for most items.</summary>
    public static int BlockedSlotMask(GearItem? item) =>
        item != null && BlockedSlotMasks.TryGetValue(BaseName(item), out var mask) ? mask : 0;

    /// <summary>The slots <paramref name="item"/> blocks ("head", "hands", "legs", "feet"); empty for most items.</summary>
    public static IReadOnlySet<string> BlockedSlots(GearItem? item) => SlotSets[BlockedSlotMask(item)];

    /// <summary>True when <paramref name="item"/> blocks any slot.</summary>
    public static bool BlocksAnySlot(GearItem? item) => BlockedSlotMask(item) != 0;

    /// <summary>True when <paramref name="item"/> blocks <paramref name="slot"/>.</summary>
    public static bool BlocksSlot(GearItem? item, string slot) => (BlockedSlotMask(item) & SlotMask(slot)) != 0;

    /// <summary>True when the body item (a cloak) blocks the head slot.</summary>
    public static bool BlocksHead(GearItem? body) => BlocksSlot(body, "head");

    /// <summary>True when an item in <paramref name="set"/> blocks a slot that holds an item.</summary>
    public static bool Conflicts(IReadOnlyDictionary<string, GearItem?> set)
    {
        ArgumentNullException.ThrowIfNull(set);
        var blocked = 0;
        foreach (var item in set.Values) blocked |= BlockedSlotMask(item);
        return blocked != 0 && (blocked & OccupiedMask(set)) != 0;
    }

    /// <summary>
    /// True when the item in <paramref name="slot"/> takes part in a conflict in <paramref name="set"/>: it blocks a
    /// slot that holds an item, or another item blocks <paramref name="slot"/> while it holds an item.
    /// </summary>
    public static bool ConflictsAt(IReadOnlyDictionary<string, GearItem?> set, string slot)
    {
        ArgumentNullException.ThrowIfNull(set);
        var item = set.GetValueOrDefault(slot);
        if (item == null) return false;
        var blocks = BlockedSlotMask(item);
        if (blocks != 0 && (blocks & OccupiedMask(set)) != 0) return true;
        var bit = SlotMask(slot);
        if (bit == 0) return false;
        foreach (var other in set.Values)
            if ((BlockedSlotMask(other) & bit) != 0) return true;
        return false;
    }

    /// <summary>The blockable slots of <paramref name="set"/> that hold an item, as a mask.</summary>
    private static int OccupiedMask(IReadOnlyDictionary<string, GearItem?> set)
    {
        var occupied = 0;
        foreach (var slot in BlockableSlots)
            if (set.GetValueOrDefault(slot) != null) occupied |= SlotMask(slot);
        return occupied;
    }

    /// <summary>
    /// Whether this ranged item and ammo can be worn together. A ranged weapon allows only its own
    /// ammunition (a bow: arrows; a gun: bullets; a crossbow: bolts) and never stat ammo such as a pebble;
    /// a throwing weapon blocks the ammo slot; any other ranged item (instrument, animator, bell) takes
    /// stat ammo but no ammunition. Empty slots always fit.
    /// </summary>
    /// <remarks>
    /// ranged.json and ammo.json leave "Type" (and often "Skill Type") unset for most items, so the kind is
    /// read from Type, then Skill Type, then the item name, and a ranged item with DMG is a weapon even when
    /// nothing else says which kind. Where the kind can't be told apart (a Marksmanship weapon could be a
    /// gun or a crossbow), the pairing is allowed rather than guessed.
    /// </remarks>
    public static bool IsRangedAmmoValid(GearItem? ranged, GearItem? ammo)
    {
        if (ranged == null || ammo == null) return true;

        var ammoKind = ClassifyAmmo(ammo);
        return ClassifyRanged(ranged) switch
        {
            RangedKind.Throwing => false,
            RangedKind.Bow => ammoKind == AmmoKind.Arrow,
            RangedKind.Gun => ammoKind is AmmoKind.Bullet or AmmoKind.BulletOrBolt,
            RangedKind.Crossbow => ammoKind is AmmoKind.Bolt or AmmoKind.BulletOrBolt,
            RangedKind.GunOrCrossbow => ammoKind is AmmoKind.Bullet or AmmoKind.Bolt or AmmoKind.BulletOrBolt,
            RangedKind.UnknownWeapon => ammoKind != AmmoKind.Stat,
            _ => ammoKind == AmmoKind.Stat,
        };
    }

    private enum RangedKind { NotAWeapon, Throwing, Bow, Gun, Crossbow, GunOrCrossbow, UnknownWeapon }

    private enum AmmoKind { Stat, Arrow, Bullet, Bolt, BulletOrBolt }

    private static RangedKind ClassifyRanged(GearItem item)
    {
        if (Is(item.Type, "Throwing") || Is(item.SkillType, "Throwing")) return RangedKind.Throwing;
        if (Is(item.Type, "Bow") || Is(item.SkillType, "Archery")) return RangedKind.Bow;
        if (Is(item.Type, "Crossbow")) return RangedKind.Crossbow;
        if (Is(item.Type, "Gun")) return RangedKind.Gun;
        // "Bowgun" is a crossbow, so it is checked before "Gun" and "Bow".
        if (NameHas(item, "Bowgun") || NameHas(item, "Crossbow")) return RangedKind.Crossbow;
        if (NameHas(item, "Gun")) return RangedKind.Gun;
        if (NameHas(item, "Bow")) return RangedKind.Bow;
        if (Is(item.SkillType, "Marksmanship")) return RangedKind.GunOrCrossbow;
        return item.DMG > 0 ? RangedKind.UnknownWeapon : RangedKind.NotAWeapon;
    }

    private static AmmoKind ClassifyAmmo(GearItem item)
    {
        if (Is(item.Type, "Arrow") || Is(item.SkillType, "Archery") || NameHas(item, "Arrow")) return AmmoKind.Arrow;
        if (Is(item.Type, "Bolt") || NameHas(item, "Bolt")) return AmmoKind.Bolt;
        if (Is(item.Type, "Bullet") || NameHas(item, "Bullet")) return AmmoKind.Bullet;
        if (Is(item.SkillType, "Marksmanship")) return AmmoKind.BulletOrBolt;
        return AmmoKind.Stat;
    }

    private static bool Is(string? value, string expected) =>
        string.Equals(value, expected, StringComparison.OrdinalIgnoreCase);

    private static bool NameHas(GearItem item, string word) =>
        item.Name.Contains(word, StringComparison.OrdinalIgnoreCase);
}
