using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Gear;

/// <summary>
/// Weather stats (<see cref="GearItem.WeatherStats"/>): the stats an item's elemental weather line adds. They count
/// only while the player has Storm or Storm II on and its element (<see cref="BuffState.StormElement"/>) is the
/// weather's element. Klimaform alone makes no weather. The engine adapter's coverage check
/// (<c>EngineMapping</c>) and the gear builder (<c>GearStatReader</c>) read them through this class.
/// </summary>
public static class GearWeather
{
    /// <summary>No storm element chosen.</summary>
    public const string None = "None";

    /// <summary>The storm elements, named as the storm spells' elements, capitalised.</summary>
    public static IReadOnlyList<string> Elements { get; } = ["Fire", "Ice", "Wind", "Earth", "Thunder", "Water", "Light", "Dark"];

    /// <summary>The weather the player's storm makes: its element, or null when no storm is on or no element is chosen.</summary>
    public static string? ActiveElement(BuffState? buffs) =>
        buffs is { } b && (b.Storm || b.Storm2) ? Canonical(b.StormElement) : null;

    private static readonly Dictionary<string, string> StormSpellNames = new(StringComparer.Ordinal)
    {
        ["Fire"] = "Firestorm", ["Ice"] = "Hailstorm", ["Wind"] = "Windstorm", ["Earth"] = "Sandstorm",
        ["Thunder"] = "Thunderstorm", ["Water"] = "Rainstorm", ["Light"] = "Aurorastorm", ["Dark"] = "Voidstorm",
    };

    /// <summary>
    /// The storm spell the player's buffs cast, as the spell engine's "Storm spell" ability names it ("Sandstorm II", "Firestorm",
    /// ...; Storm II wins when both are on), or <see cref="None"/> when no storm is on or no element is chosen.
    /// </summary>
    public static string StormSpell(BuffState? buffs) =>
        ActiveElement(buffs) is { } element ? StormSpellNames[element] + (buffs!.Storm2 ? " II" : "") : None;

    /// <summary>The element name as <see cref="Elements"/> spells it, or null when it is not one of them.</summary>
    public static string? Canonical(string? element) =>
        element == null ? null : Elements.FirstOrDefault(e => string.Equals(e, element, StringComparison.OrdinalIgnoreCase));

    /// <summary>The stats <paramref name="item"/> gains under <paramref name="element"/>'s weather; null when none.</summary>
    public static IReadOnlyDictionary<string, double>? StatsFor(GearItem? item, string? element)
    {
        if (item?.WeatherStats is not { Count: > 0 } weather || element == null) return null;
        foreach (var (key, stats) in weather)
            if (string.Equals(key, element, StringComparison.OrdinalIgnoreCase))
                return stats is { Count: > 0 } ? stats : null;
        return null;
    }

    /// <summary>The weather value of one gear key (case-insensitive) under <paramref name="element"/>; 0 when none.</summary>
    public static double Get(GearItem? item, string key, string? element)
    {
        var stats = StatsFor(item, element);
        if (stats == null) return 0;
        double sum = 0;
        foreach (var (k, v) in stats)
            if (string.Equals(k, key, StringComparison.OrdinalIgnoreCase))
                sum += v;
        return sum;
    }

    /// <summary>
    /// <paramref name="item"/> with its <paramref name="element"/> weather stats added to its base stats, and no weather
    /// stats left (so nothing adds them twice). The same instance when the weather adds nothing. The copy keeps the
    /// item's runtime type, and each stat lands where loading the gear JSON puts that key: the typed property bound to it,
    /// or <see cref="GearItem.AdditionalData"/>.
    /// </summary>
    public static GearItem Fold(GearItem item, string? element)
    {
        var stats = StatsFor(item, element);
        return stats == null ? item : AddStats(item with { WeatherStats = null }, stats);
    }

    /// <summary>
    /// <paramref name="copy"/> (a fresh copy of an item) with <paramref name="stats"/> added to its base stats, each where
    /// loading the gear JSON puts that key (see <see cref="Fold(GearItem, string?)"/>). Shared with <see cref="GearSlotStats"/>.
    /// </summary>
    internal static GearItem AddStats(GearItem copy, IReadOnlyDictionary<string, double> stats)
    {
        var data = copy.AdditionalData == null
            ? new Dictionary<string, JsonElement>()
            : new Dictionary<string, JsonElement>(copy.AdditionalData);
        copy.AdditionalData = data;

        foreach (var (key, value) in stats)
        {
            if (TypedProperties.TryGetValue(key, out var property))
            {
                property.SetValue(copy, (int)Math.Round((int)property.GetValue(copy)! + value));
                continue;
            }

            var dataKey = data.Keys.FirstOrDefault(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase)) ?? key;
            double current = data.TryGetValue(dataKey, out var existing) && existing.ValueKind == JsonValueKind.Number
                ? existing.GetDouble()
                : 0;
            data[dataKey] = JsonSerializer.SerializeToElement(current + value);
        }
        return copy;
    }

    /// <summary><paramref name="buffs"/>' active weather folded into <paramref name="item"/> (see <see cref="Fold(GearItem, string?)"/>).</summary>
    public static GearItem Fold(GearItem item, BuffState? buffs) => Fold(item, ActiveElement(buffs));

    // The int properties the gear JSON binds by name (JsonPropertyName, else the property name; case-insensitive, as loaded).
    private static readonly Dictionary<string, PropertyInfo> TypedProperties = typeof(GearItem)
        .GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(p => p.PropertyType == typeof(int) && p.CanWrite && p.GetIndexParameters().Length == 0)
        .ToDictionary(p => p.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name ?? p.Name, StringComparer.OrdinalIgnoreCase);
}
