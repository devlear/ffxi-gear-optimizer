namespace FFXIGearOptimizer.Engine;

/// <summary>
/// Slot → item (null = empty). Validates where an item may go (spec 01 §2.2) but not the item's job list;
/// whether a Sub item counts is decided at compute time (§5.3).
/// </summary>
public sealed class GearSet
{
    internal const int SlotCount = 16;
    private readonly Item?[] _slots = new Item?[SlotCount];

    /// <summary>An empty gear set computed against <paramref name="data"/>.</summary>
    public GearSet(GameData data) => Data = data ?? throw new ArgumentNullException(nameof(data));

    /// <summary>The data this set is computed against (job tables, traits, skill caps, gifts).</summary>
    public GameData Data { get; }

    /// <summary>Gets or sets a slot. Throws <see cref="ArgumentException"/> when the item may not go in that slot.</summary>
    public Item? this[GearSlot slot]
    {
        get => _slots[(int)slot];
        set
        {
            if (value is not null && !Fits(value, slot))
                throw new ArgumentException($"{value.Name2} ({value.SourceFile}) cannot be equipped in {slot}.", nameof(slot));
            _slots[(int)slot] = value;
        }
    }

    /// <summary>A copy with one slot changed.</summary>
    public GearSet With(GearSlot slot, Item? item)
    {
        var copy = new GearSet(Data);
        Array.Copy(_slots, copy._slots, SlotCount);
        copy[slot] = item;
        return copy;
    }

    internal Item? Get(GearSlot slot) => _slots[(int)slot];

    /// <summary>Spec 01 §2.2 slot rules.</summary>
    public static bool Fits(Item item, GearSlot slot) => slot switch
    {
        GearSlot.Main => item.Family == ItemFamily.Weapon && !item.SubHandOnly,
        // Erratum E8: hand-to-hand weapons occupy Main only. A two-handed weapon may sit in Sub but never counts (§5.3).
        GearSlot.Sub => (item.Family == ItemFamily.Weapon && !item.MainHandOnly && item.WeaponClass != WeaponClass.HandToHand)
                        || item.Family is ItemFamily.Grip or ItemFamily.Shield,
        _ => FamilyFitsSlotFamily(item.Family, slot),
    };

    internal static bool FamilyFitsSlotFamily(ItemFamily family, GearSlot slot) => slot switch
    {
        GearSlot.Main => family == ItemFamily.Weapon,
        GearSlot.Sub => family is ItemFamily.Weapon or ItemFamily.Grip or ItemFamily.Shield,
        GearSlot.Ranged => family == ItemFamily.Ranged,
        GearSlot.Ammo => family == ItemFamily.Ammo,
        GearSlot.Head => family == ItemFamily.Head,
        GearSlot.Neck => family == ItemFamily.Neck,
        GearSlot.Ear1 or GearSlot.Ear2 => family == ItemFamily.Earring,
        GearSlot.Body => family == ItemFamily.Body,
        GearSlot.Hands => family == ItemFamily.Hands,
        GearSlot.Ring1 or GearSlot.Ring2 => family == ItemFamily.Ring,
        GearSlot.Back => family == ItemFamily.Back,
        GearSlot.Waist => family == ItemFamily.Waist,
        GearSlot.Legs => family == ItemFamily.Legs,
        GearSlot.Feet => family == ItemFamily.Feet,
        _ => false,
    };
}
