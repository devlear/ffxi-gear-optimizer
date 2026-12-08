using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Gear;

/// <summary>
/// Ability stats (<see cref="GearItem.AbilityStats"/>): stats that count only while a job ability is in use. They are
/// never base stats. Each one gets its own key, "Ability: stat" ("Grimoire: Spellcasting Time%"), so a
/// player's totals carry them apart from the base stats; only the goals that model the ability read them
/// (<c>SpellTiming</c> for Arts and Grimoire casting time).
/// </summary>
public static class GearAbilityStats
{
    public const string Arts = "Arts";
    public const string Grimoire = "Grimoire";

    /// <summary>The stat key of an ability stat: "Grimoire: Spellcasting Time%".</summary>
    public static string Key(string ability, string stat) => $"{ability}: {stat}";

    /// <summary>The item's ability stats under their keys (<see cref="Key"/>), non-zero values only.</summary>
    public static IEnumerable<KeyValuePair<string, double>> KeyedStats(GearItem item)
    {
        if (item.AbilityStats is not { Count: > 0 } abilities) yield break;
        foreach (var (ability, stats) in abilities)
        {
            if (stats == null) continue;
            foreach (var (stat, value) in stats)
                if (value != 0)
                    yield return new(Key(ability, stat), value);
        }
    }
}
