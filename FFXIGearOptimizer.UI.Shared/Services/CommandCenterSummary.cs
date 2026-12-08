namespace FFXIGearOptimizer.UI.Shared.Services;

using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Models;

/// <summary>Damage-taken reduction as the stats panel shows it: a positive percentage, capped flag at 50%.</summary>
public readonly record struct DamageReduction(int Physical, int Magic)
{
    public const int Cap = 50;

    public bool PhysicalCapped => Physical >= Cap;
    public bool MagicCapped => Magic >= Cap;

    /// <summary>From the summed PDT, MDT and DT (negative values reduce damage): physical is PDT+DT, magic is MDT+DT.</summary>
    public static DamageReduction From(int pdt, int mdt, int dt) => new(Math.Max(0, -(pdt + dt)), Math.Max(0, -(mdt + dt)));
}

/// <summary>Small read-outs for the Calculator's command center: the debuff count and gear-only stat sums.</summary>
public static class CommandCenterSummary
{
    /// <summary>How many debuffs are set on the target (Dia, Defense Down, Box Step, Evasion Down, Light Shot).</summary>
    public static int ActiveDebuffs(DebuffState d)
    {
        var n = 0;
        if (IsSet(d.DiaLevel)) n++;
        if (IsSet(d.DefenseDownEffect)) n++;
        if (d.BoxStepLevel > 0) n++;
        if (IsSet(d.EvasionDownEffect)) n++;
        if (d.LightShot) n++;
        return n;
    }

    /// <summary>The sum of one gear key over the equipped items (gear only; buffs and traits are not included).</summary>
    public static double GearSum(IEnumerable<GearItem?> equipped, string key) =>
        equipped.Where(i => i != null).Sum(i => GearStatReader.Get(i, key));

    /// <summary>
    /// The sum of one gear key over the equipped items by slot ("ear2" -> item), with each item's stats for its slot
    /// (a right-ear stat in ear2 only, see GearSlotStats) counted; gear only.
    /// </summary>
    public static double GearSum(IEnumerable<KeyValuePair<string, GearItem?>> equippedBySlot, string key) =>
        equippedBySlot.Where(p => p.Value != null).Sum(p => GearStatReader.Get(p.Value, key, null, p.Key));

    private static bool IsSet(string? value) => !string.IsNullOrEmpty(value) && !string.Equals(value, "None", StringComparison.OrdinalIgnoreCase);
}
