using FFXIGearOptimizer.Core.Missions;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Gear;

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

    public static bool IsWeapon(GearItem item)
    {
        if (IsGrip(item) || IsShield(item)) return false;
        return Is1H(item) || Is2H(item) || IsHandToHand(item)
            || string.Equals(item.Type, "Weapon", StringComparison.OrdinalIgnoreCase);
    }

    public static bool CanEquipIn(GearItem? item, string slot)
    {
        if (item == null) return true;
        if (string.Equals(slot, "main", StringComparison.OrdinalIgnoreCase)) return !item.SubHandOnly;
        if (string.Equals(slot, "sub", StringComparison.OrdinalIgnoreCase)) return !item.MainHandOnly;
        return true;
    }

    public static bool IsWeaponPairValid(GearItem? main, GearItem? sub, bool hasDualWield)
    {
        if (!CanEquipIn(main, "main") || !CanEquipIn(sub, "sub")) return false;

        if (main != null && (IsGrip(main) || IsShield(main))) return false;
        if (sub == null) return true;

        if (main != null && IsHandToHand(main)) return false;

        if (IsGrip(sub)) return main != null && Is2H(main);
        if (main != null && Is2H(main)) return false;

        if (IsWeapon(sub))
        {
            return main != null && Is1H(main) && Is1H(sub) && hasDualWield;
        }

        return true;
    }

    public const int MaxRewardGroups = 64;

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

    public static bool AreExclusive(GearItem a, GearItem? b)
    {
        if (b == null) return false;
        string nameA = BaseName(a), nameB = BaseName(b);
        if (SameItemClash(a, b)) return true;

        if (MissionCatalog.GroupOf(nameA) is { } group && ReferenceEquals(group, MissionCatalog.GroupOf(nameB))) return true;

        if (JseEarrings.Contains(nameA) && string.Equals(nameB, BalderEarring, StringComparison.OrdinalIgnoreCase)) return true;
        if (string.Equals(nameA, BalderEarring, StringComparison.OrdinalIgnoreCase) && JseEarrings.Contains(nameB)) return true;

        return false;
    }

    private static string BaseName(GearItem item) => SetBonusCatalog.BaseName(item.Name);

    public static bool HasExclusivityGroup(GearItem item) =>
        MissionCatalog.GroupOf(item.Name) != null
        || JseEarrings.Contains(BaseName(item))
        || string.Equals(BaseName(item), BalderEarring, StringComparison.OrdinalIgnoreCase);

    public static bool ExclusiveAt(IReadOnlyDictionary<string, GearItem?> set, string slot)
    {
        ArgumentNullException.ThrowIfNull(set);
        return ExclusiveWith(set, slot, set.GetValueOrDefault(slot));
    }

    public static bool ExclusiveWith(IReadOnlyDictionary<string, GearItem?> set, string slot, GearItem? item)
    {
        ArgumentNullException.ThrowIfNull(set);
        if (item == null) return false;
        foreach (var (other, otherItem) in set)
            if (otherItem != null && !string.Equals(other, slot, StringComparison.OrdinalIgnoreCase) && AreExclusive(item, otherItem))
                return true;
        return false;
    }

    public static bool IsRare(GearItem item) => item.Rare;

    public static bool SameItemClash(GearItem a, GearItem b)
    {
        if (BaseName(a) != BaseName(b)) return false;
        if (IsRare(a) || IsRare(b)) return true;
        return IsAccessory(a) && IsAccessory(b) && string.Equals(a.Name2 ?? a.Name, b.Name2 ?? b.Name, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsAccessory(GearItem item) =>
        item.Type.ToLowerInvariant() is "ring" or "ear" or "earring";

    public static IReadOnlyList<string> BlockableSlots { get; } = ["head", "hands", "legs", "feet"];

    private const int Head = 1, Hands = 2, Legs = 4, Feet = 8;
    private const int HandsFeet = Hands | Feet, HeadHands = Head | Hands, HandsLegsFeet = Hands | Legs | Feet;

    private static readonly IReadOnlySet<string>[] SlotSets = Enumerable.Range(0, 16)
        .Select(mask => (IReadOnlySet<string>)new HashSet<string>(
            BlockableSlots.Where((_, i) => (mask & (1 << i)) != 0), StringComparer.OrdinalIgnoreCase))
        .ToArray();

    private static readonly Dictionary<string, int> BlockedSlotMasks = new(StringComparer.OrdinalIgnoreCase)
    {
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
        ["Goblin Suit"] = HandsFeet, ["G. Moogle Suit"] = HandsFeet, ["Chocobo Suit +1"] = HandsFeet,
        ["Chocobo Suit"] = HandsFeet,
        ["Moogle Suit"] = HandsLegsFeet, ["Adenium Suit"] = HandsLegsFeet, ["Boudox's Suit"] = HandsLegsFeet,
        ["Magh Bihu's Suit"] = HandsLegsFeet, ["Bl. Chocobo Suit"] = HandsLegsFeet, ["Onca Suit"] = HandsLegsFeet,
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
        ["Poroggo Cassock"] = Head, ["Poroggo Cass. +1"] = Head,
        ["Botulus Suit"] = HeadHands, ["Botulus Suit +1"] = HeadHands,
        ["Korrigan Suit"] = Legs, ["Kupo Suit"] = Legs, ["Wyrmking Suit"] = Legs, ["Wyrmking Suit +1"] = Legs,
        ["Behemoth Suit"] = Legs, ["Behemoth Suit +1"] = Legs, ["Mandra. Suit"] = Legs,
        ["Mandra. Suit +1"] = Legs, ["Overalls"] = Legs,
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

    public static IReadOnlyDictionary<string, IReadOnlySet<string>> SlotBlockingItems { get; } =
        BlockedSlotMasks.ToDictionary(kv => kv.Key, kv => SlotSets[kv.Value], StringComparer.OrdinalIgnoreCase);

    public static int SlotMask(string slot) => slot switch
    {
        "head" => Head,
        "hands" => Hands,
        "legs" => Legs,
        "feet" => Feet,
        _ => 0
    };

    public static int BlockedSlotMask(GearItem? item) =>
        item != null && BlockedSlotMasks.TryGetValue(BaseName(item), out var mask) ? mask : 0;

    public static IReadOnlySet<string> BlockedSlots(GearItem? item) => SlotSets[BlockedSlotMask(item)];

    public static bool BlocksAnySlot(GearItem? item) => BlockedSlotMask(item) != 0;

    public static bool BlocksSlot(GearItem? item, string slot) => (BlockedSlotMask(item) & SlotMask(slot)) != 0;

    public static bool BlocksHead(GearItem? body) => BlocksSlot(body, "head");

    public static bool Conflicts(IReadOnlyDictionary<string, GearItem?> set)
    {
        ArgumentNullException.ThrowIfNull(set);
        var blocked = 0;
        foreach (var item in set.Values) blocked |= BlockedSlotMask(item);
        return blocked != 0 && (blocked & OccupiedMask(set)) != 0;
    }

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

    private static int OccupiedMask(IReadOnlyDictionary<string, GearItem?> set)
    {
        var occupied = 0;
        foreach (var slot in BlockableSlots)
            if (set.GetValueOrDefault(slot) != null) occupied |= SlotMask(slot);
        return occupied;
    }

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
        if (Is(item.Type, "Throwing")) return RangedKind.Throwing;
        if (Is(item.Type, "Bow")) return RangedKind.Bow;
        if (Is(item.Type, "Crossbow")) return RangedKind.Crossbow;
        if (Is(item.Type, "Gun")) return RangedKind.Gun;
        if (Is(item.Type, "Instrument") || Is(item.Type, "Handbell") || Is(item.Type, "Animator")) return RangedKind.NotAWeapon;
        if (Is(item.SkillType, "Throwing")) return RangedKind.Throwing;
        if (Is(item.SkillType, "Archery")) return RangedKind.Bow;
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
