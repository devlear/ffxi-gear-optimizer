namespace FFXIGearOptimizer.Engine;

/// <summary>Spec 01 §5.3 + erratum E8: which items in a gear set count. One copy, shared by every caller.</summary>
internal static class CountedSlots
{
    /// <summary>
    /// Whether the Sub item counts: a Grip under a two-handed Main; a Shield, or a one-handed weapon while Dual Wield is
    /// active, under a one-handed Main; nothing under Hand-to-Hand (an empty Main is Hand-to-Hand).
    /// </summary>
    internal static bool SubCounts(Item? main, Item? sub, bool dualWieldActive)
    {
        if (sub is null) return false;
        var mainClass = main is null ? WeaponClass.HandToHand : main.WeaponClass;
        return mainClass switch
        {
            WeaponClass.TwoHanded => sub.Family == ItemFamily.Grip,
            // Erratum E8: an off-hand weapon must itself be one-handed (and Dual Wield must be active).
            WeaponClass.OneHanded => sub.Family == ItemFamily.Shield
                                     || (sub.Family == ItemFamily.Weapon && sub.WeaponClass == WeaponClass.OneHanded && dualWieldActive),
            _ => false,
        };
    }
}
