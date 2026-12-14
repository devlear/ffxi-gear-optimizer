using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.WeaponSkills.Services;

namespace FFXIGearOptimizer.UI.Shared.Services;

/// <summary>The header's weapon skill list and the rule for keeping a pick that is still available.</summary>
public static class RunPicksLogic
{
    /// <summary>The weapon skills usable with the main and ranged weapons, plus hand-to-hand for MNK, PUP or DNC with an empty main hand.</summary>
    public static IReadOnlyList<string> AvailableWeaponSkills(WeaponSkillAccess access, GearItem? main, GearItem? ranged, string mainJob)
    {
        var list = new List<string>();
        list.AddRange(access.ForWeapon(main));
        list.AddRange(access.ForWeapon(ranged));
        if (main == null && mainJob.ToLowerInvariant() is "mnk" or "pup" or "dnc")
            list.AddRange(access.UnrestrictedForType("Hand-to-Hand"));
        return list.Distinct().ToList();
    }

    /// <summary>The pick when the available list holds it (ignoring case), otherwise null.</summary>
    public static string? KeepIfAvailable(string? picked, IEnumerable<string> available)
    {
        if (string.IsNullOrWhiteSpace(picked)) return null;
        return available.Any(a => string.Equals(a, picked, StringComparison.OrdinalIgnoreCase)) ? picked : null;
    }
}
