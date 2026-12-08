using System.Text.RegularExpressions;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Missions;

/// <summary>
/// Reads an Odyssey item's family and rank (R0/R15/R20/R25/R30) from its name, so gear can be capped by the character's
/// Odyssey rank. Static and pure: it also runs in the Web Worker app.
/// </summary>
public static partial class OdysseyCatalog
{
    public const string Nyame = "Nyame";

    /// <summary>The Odyssey item families.</summary>
    public static IReadOnlyList<string> Families { get; } =
    [
        "Hesperiidae", "Epitaph", "Neo Animator", "Coiste Bodhar", "Acrontica", "Beithir Ring", "Tsuru", "Schere Earring",
        "Tellen Belt", "Obstinate Sash", "Ikenga's", "Gleti's", "Sakpata's", "Agwu's", "Bunzi's", "Mpaca's", Nyame,
    ];

    private static readonly string[] ByLength = [.. Families.OrderByDescending(f => f.Length)];

    [GeneratedRegex(@"\sR(0|15|20|25|30)[A-D]?$")]
    private static partial Regex RankSuffix();

    /// <summary>
    /// The item's Odyssey family and rank (no rank suffix is rank 0). A family matches the whole base name or a whole leading
    /// word run ("Tsuru" matches "Tsuru R20" but not "Tsurumaru"). Many variants keep the plain base name in
    /// <see cref="GearItem.Name"/> and carry the rank in <see cref="GearItem.Name2"/> ("Schere Earring" / "Schere Earring R30"),
    /// so a name without a suffix takes the rank from Name2. A trailing parenthesised suffix ("Nyame Mail R30B (Augmented)")
    /// is dropped first (<see cref="SetBonusCatalog.BaseName"/>), so it doesn't hide the rank.
    /// </summary>
    public static bool TryGetRank(GearItem item, out string family, out int rank)
    {
        family = string.Empty;
        rank = 0;
        var name = SetBonusCatalog.BaseName(item.Name);
        var m = RankSuffix().Match(name);
        var baseName = m.Success ? name[..m.Index] : name;
        if (!m.Success && !string.IsNullOrEmpty(item.Name2)) m = RankSuffix().Match(SetBonusCatalog.BaseName(item.Name2));
        foreach (var f in ByLength)
        {
            if (baseName.Equals(f, StringComparison.Ordinal) || baseName.StartsWith(f + " ", StringComparison.Ordinal))
            {
                family = f;
                rank = m.Success ? int.Parse(m.Groups[1].Value) : 0;
                return true;
            }
        }
        return false;
    }
}
