using System.Globalization;
using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Engine;

namespace FFXIGearOptimizer.Core.Engine;

public sealed partial class EngineMapping
{
    /// <summary>
    /// Warnings for the conditional stats the app keeps on <see cref="GearItem"/> that the engine does not compute, for the items
    /// as they sit in <paramref name="slots"/> with <paramref name="buffs"/>:
    /// <list type="bullet">
    /// <item>Weather stats (<see cref="GearItem.WeatherStats"/>): the engine turns the export's weather Accuracy, Attack, Ranged
    /// Accuracy/Attack, Magic Accuracy, Magic Attack Bonus and Store TP into weather item effects (ItemEffectCatalog §2.3, e.g.
    /// Shigure Tekko's water-weather Accuracy and Attack), so those count. Any other weather key (PDT, Gear Haste, Regen) is
    /// warned while the player's storm makes that weather (<see cref="GearWeather.ActiveElement"/>).</item>
    /// <item>Slot stats (<see cref="GearItem.SlotStats"/>): the engine reads the "ear2" block itself (an earring in the right
    /// ear); any other slot's stats, with the item in that slot, are warned.</item>
    /// <item>Ability stats (<see cref="GearItem.AbilityStats"/>): the engine has no input for them. Arts and Grimoire
    /// "Spellcasting Time%" are read by the app (<c>SpellTiming</c>), and Climactic Flourish's by the weapon skill (its forced
    /// first hit), so they are not warned; every other one is (jumps, Striking Flourish, Parry, Grimoire magic accuracy).</item>
    /// </list>
    /// The checks read the app item, so an item the catalog does not know is checked too (<see cref="MapGear"/> warns that it
    /// counts as empty).
    /// </summary>
    public static IReadOnlyList<EngineWarning> GearCoverageWarnings(IEnumerable<KeyValuePair<string, GearItem?>> slots, BuffState? buffs)
    {
        ArgumentNullException.ThrowIfNull(slots);
        List<EngineWarning>? warnings = null;
        string? weather = GearWeather.ActiveElement(buffs);

        foreach (var (key, item) in slots)
        {
            if (item is null) continue;
            string shown = string.IsNullOrWhiteSpace(item.Name2) ? item.Name : item.Name2;
            string subject = $"{key}: {shown}";

            if (weather is not null && GearWeather.StatsFor(item, weather) is { } weatherStats
                && weatherStats.Where(s => !EngineWeatherKeys.Contains(s.Key)).ToList() is { Count: > 0 } skipped)
                (warnings ??= []).Add(new(subject,
                    $"its {weather} weather stats ({Describe(skipped)}) are not computed by the engine; the item counts without them."));

            if (ToSlot(key) is { } slot && item.SlotStats is { Count: > 0 } slotStats)
                foreach (var (slotKey, stats) in slotStats)
                    if (stats is { Count: > 0 } && ToSlot(slotKey) == slot && slot != GearSlot.Ear2)
                        (warnings ??= []).Add(new(subject,
                            $"its {slotKey}-only stats ({Describe(stats)}) are not computed by the engine; the item counts without them."));

            if (item.AbilityStats is { Count: > 0 } abilities)
                foreach (var (ability, stats) in abilities)
                {
                    if (stats is not { Count: > 0 }) continue;
                    var uncovered = stats.Where(s => s.Value != 0 && !ReadByApp(ability, s.Key)).ToList();
                    if (uncovered.Count > 0)
                        (warnings ??= []).Add(new(subject,
                            $"its {ability} stats ({Describe(uncovered)}) are not computed by the engine; results do not include them."));
                }
        }
        return (IReadOnlyList<EngineWarning>?)warnings ?? [];
    }

    /// <summary>The export weather keys the engine computes (ItemEffectCatalog's <c>WeatherStatKey</c>, spec 07 §2.3).</summary>
    private static readonly HashSet<string> EngineWeatherKeys = new(StringComparer.Ordinal)
    {
        "Accuracy", "Attack", "Ranged Accuracy", "Ranged Attack", "Magic Accuracy", "Magic Attack Bonus", "Store TP",
    };

    private static bool ReadByApp(string ability, string stat) =>
        ((ability == GearAbilityStats.Arts || ability == GearAbilityStats.Grimoire)
         && string.Equals(stat, "Spellcasting Time%", StringComparison.OrdinalIgnoreCase))
        || ability == EngineCalculator.ClimacticFlourishAbility;

    private static string Describe(IEnumerable<KeyValuePair<string, double>> stats) =>
        string.Join(", ", stats.Select(s => $"{s.Key} {(s.Value >= 0 ? "+" : "")}{s.Value.ToString("0.##", CultureInfo.InvariantCulture)}"));
}
