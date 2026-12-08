namespace FFXIGearOptimizer.UI.Shared.Services;

using FFXIGearOptimizer.Core.Models;
using System.Globalization;
using System.Text;
using System.Text.Json;

/// <summary>
/// Writes every stat an item has, one per line ("Haste+5%"). Stats come from the typed <see cref="GearItem"/>
/// properties and from <see cref="GearItem.AdditionalData"/> (the enriched and newer keys: resists, Refresh, SIRD,
/// chance stats, HP% and so on); a key in both counts once, the AdditionalData value first, as GearStatReader reads it.
/// Known keys get a label and a percent sign; any other key is shown by its own name, never dropped.
/// </summary>
public class GearStatFormatter
{
    // Typed properties, by the gear-data key each one stands for. Some properties bind to that key in the JSON
    // ("Gear Haste"); others do not ("MagicAccuracy", whose data key "Magic Accuracy" lands in AdditionalData),
    // so the data key names the stat either way. DMG, Delay and Skill Type are shown in the card header.
    private static readonly (string Key, Func<GearItem, int> Get)[] Typed =
    [
        ("HP", i => i.HP), ("MP", i => i.MP),
        ("STR", i => i.STR), ("DEX", i => i.DEX), ("VIT", i => i.VIT), ("AGI", i => i.AGI),
        ("INT", i => i.INT), ("MND", i => i.MND), ("CHR", i => i.CHR),
        ("Accuracy", i => i.Accuracy), ("Attack", i => i.Attack),
        ("Ranged Accuracy", i => i.RangedAccuracy), ("Ranged Attack", i => i.RangedAttack),
        ("Magic Accuracy", i => i.MagicAccuracy), ("Magic Attack", i => i.MagicAttack),
        ("Magic Damage", i => i.MagicDamage),
        ("Gear Haste", i => i.Haste), ("Dual Wield", i => i.DualWield), ("Store TP", i => i.StoreTP),
        ("DA", i => i.DoubleAttack), ("TA", i => i.TripleAttack), ("QA", i => i.QuadrupleAttack),
        ("Crit Rate", i => i.CriticalHitRate), ("Crit Damage", i => i.CriticalHitDamage),
        ("Weapon Skill Damage", i => i.WeaponSkillDamage), ("PDL", i => i.PDL), ("TP Bonus", i => i.TPBonus),
        ("Subtle Blow", i => i.SubtleBlow), ("Skillchain Bonus", i => i.SkillchainBonus),
        ("Magic Burst Damage", i => i.MagicBurstDamage),
        ("Defense", i => i.Defense), ("Evasion", i => i.Evasion), ("Magic Evasion", i => i.MagicEvasion),
        ("Magic Defense", i => i.MagicDefense),
        ("PDT", i => i.PDT), ("MDT", i => i.MDT), ("DT", i => i.DT), ("SIRD", i => i.SIRD),
        ("Enhancing Magic Skill", i => i.EnhancingMagicSkill), ("Elemental Magic Skill", i => i.ElementalMagicSkill),
        ("Dark Magic Skill", i => i.DarkMagicSkill), ("Divine Magic Skill", i => i.DivineMagicSkill),
        ("Enfeebling Magic Skill", i => i.EnfeeblingMagicSkill),
        ("Enhancing Magic Duration", i => i.EnhancingMagicDuration),
    ];

    // Display order of the common stats; every other key follows in the item's own order.
    private static readonly string[] Order =
    [
        "HP", "HP%", "MP", "MP%", "STR", "DEX", "VIT", "AGI", "INT", "MND", "CHR",
        "Accuracy", "Attack", "Ranged Accuracy", "Ranged Attack", "Magic Accuracy", "Magic Attack", "Magic Damage",
        "Gear Haste", "Dual Wield", "Store TP", "DA", "TA", "QA", "Crit Rate", "Crit Damage", "Weapon Skill Damage",
        "PDL", "TP Bonus", "Subtle Blow", "Subtle Blow II", "Skillchain Bonus", "Magic Burst Damage", "Magic Burst Damage II",
        "Fast Cast", "Defense", "Evasion", "Magic Evasion", "Magic Defense", "PDT", "PDT2", "MDT", "MDT2", "BDT", "DT",
    ];

    private static readonly Dictionary<string, int> Rank =
        Order.Select((key, index) => (key, index)).ToDictionary(p => p.key, p => p.index, StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, string> Labels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Gear Haste"] = "Haste",
        ["DA"] = "Double Attack",
        ["TA"] = "Triple Attack",
        ["QA"] = "Quadruple Attack",
        ["Crit Rate"] = "Critical hit rate",
        ["Crit Damage"] = "Critical hit damage",
        ["Weapon Skill Damage"] = "Weapon skill damage",
        ["DT"] = "Damage taken",
        ["PDT2"] = "PDT II",
        ["MDT2"] = "MDT II",
        ["SIRD"] = "Spell interruption rate down",
        ["FUA"] = "Follow-up attack",
    };

    // Stats the game writes as a percentage (keys ending in "%" carry their own).
    private static readonly HashSet<string> Percent = new(StringComparer.OrdinalIgnoreCase)
    {
        "Gear Haste", "Dual Wield", "DA", "TA", "QA", "Crit Rate", "Crit Damage", "Weapon Skill Damage", "PDL",
        "Magic Burst Damage", "Magic Burst Damage II", "Fast Cast", "Cure Potency", "Cure Potency II",
        "Cure Potency Received", "Cure MP Conversion", "PDT", "PDT2", "MDT", "MDT2", "BDT",
        "DT", "SIRD", "Enhancing Magic Duration", "Enhancing Magic Received Duration", "Counter", "Snapshot",
        "Rapid Shot", "Double Shot", "Triple Shot", "Barrage", "Recycle", "Kick Attacks", "Treasure Hunter",
        "Shield Block Rate", "Parrying Rate", "Pet DT", "Pet PDT", "Pet MDT", "Pet:DT", "Pet:PDT", "Pet:MDT",
        "Pet:Gear Haste", "Pet:DA", "Pet Crit Rate", "Occ. Resist Status Ailments", "Zanshin", "Daken",
        "Martial Arts", "OA2", "OA3", "OA4", "OA5", "OA6", "OA7", "OA8", "Zanshin OA2", "FUA", "Fencer",
        "Regen Potency", "Regen Duration",
    };

    // Item data that is not a stat: names, flags, the card header's weapon values and the keys handled below.
    private static readonly HashSet<string> NotStats = new(StringComparer.OrdinalIgnoreCase)
    {
        "Id", "IconId", "Name", "Name2", "Type", "Jobs", "Aliases", "Rare", "MainHandOnly", "SubHandOnly",
        "DMG", "Delay", "Skill Type", "WSC", "ftp", "WeatherStats", "SlotStats", "AbilityStats", "Unquantified",
    };

    private const string UnquantifiedKey = "Unquantified";

    public string FormatDescription(GearItem item)
    {
        var lines = ReadStats(item).Select(p => FormatStat(p.Key, p.Value)).ToList();

        foreach (var key in Unquantified(item))
            lines.Add($"{Label(key)} (amount unknown)");

        if (item.WeatherStats is { } weather)
        {
            foreach (var (element, elementStats) in weather)
            foreach (var (key, value) in elementStats)
                if (value != 0)
                    lines.Add($"{element} weather: {FormatStat(key, value)}");
        }

        // Stats that count only in one slot ("Right ear: Double Attack+9%") or while a job ability is in use.
        if (item.SlotStats is { } slots)
        {
            foreach (var (slot, slotStats) in slots)
            foreach (var (key, value) in slotStats)
                if (value != 0)
                    lines.Add($"{SlotLabel(slot)}: {FormatStat(key, value)}");
        }

        if (item.AbilityStats is { } abilities)
        {
            foreach (var (ability, abilityStats) in abilities)
            foreach (var (key, value) in abilityStats)
                if (value != 0)
                    lines.Add($"{ability}: {FormatStat(key, value)}");
        }

        return string.Join("\n", lines);
    }

    /// <summary>How the item text names a slot-stat slot: ear1 is the left ear, ear2 the right ear.</summary>
    private static string SlotLabel(string slot) => slot.ToLowerInvariant() switch
    {
        "ear1" => "Left ear",
        "ear2" => "Right ear",
        "main" => "Main hand",
        _ => slot,
    };

    /// <summary>
    /// The item's non-zero stats in display order (the common stats first, then the rest in the item's own order).
    /// A key in both the typed properties and AdditionalData counts once, with the AdditionalData value.
    /// </summary>
    public static IReadOnlyList<KeyValuePair<string, double>> ReadStats(GearItem item)
    {
        var stats = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        var keyOrder = new List<string>();

        void Put(string key, double value)
        {
            if (!stats.ContainsKey(key)) keyOrder.Add(key);
            stats[key] = value;
        }

        foreach (var (key, get) in Typed)
        {
            var value = get(item);
            if (value != 0) Put(key, value);
        }

        if (item.AdditionalData is { } data)
        {
            foreach (var (key, element) in data)
            {
                if (NotStats.Contains(key) || string.Equals(key, UnquantifiedKey, StringComparison.OrdinalIgnoreCase)) continue;
                if (element.ValueKind == JsonValueKind.Number && element.TryGetDouble(out var number))
                    Put(key, number); // AdditionalData first, as GearStatReader reads it
            }
        }

        return keyOrder
            .Where(key => stats[key] != 0)
            .Select((key, position) => (key, position))
            .OrderBy(p => SortRank(p.key))
            .ThenBy(p => p.position)
            .Select(p => new KeyValuePair<string, double>(p.key, stats[p.key]))
            .ToList();
    }

    /// <summary>Where a stat key sorts in the card: its place in the common order, or after all of them.</summary>
    public static int SortRank(string key) => Rank.TryGetValue(key, out var rank) ? rank : Order.Length;

    /// <summary>The keys the item has without a known amount ("Unquantified").</summary>
    private static string[] Unquantified(GearItem item)
    {
        if (item.AdditionalData is not { } data) return [];
        foreach (var (key, element) in data)
            if (string.Equals(key, UnquantifiedKey, StringComparison.OrdinalIgnoreCase) && element.ValueKind == JsonValueKind.Array)
                return element.EnumerateArray()
                    .Where(e => e.ValueKind == JsonValueKind.String)
                    .Select(e => e.GetString()!)
                    .ToArray();
        return [];
    }

    /// <summary>One stat as the card writes it: "Haste+5%", "DT-7%", "Refresh+1".</summary>
    public static string FormatStat(string key, double value)
    {
        var sb = new StringBuilder(Label(key));
        if (value > 0) sb.Append('+');
        sb.Append(value.ToString("0.##", CultureInfo.InvariantCulture));
        if (Percent.Contains(key) || key.EndsWith('%')) sb.Append('%');
        return sb.ToString();
    }

    private static string Label(string key)
    {
        if (Labels.TryGetValue(key, out var label)) return label;
        return key.EndsWith('%') ? key[..^1] : key;
    }
}
