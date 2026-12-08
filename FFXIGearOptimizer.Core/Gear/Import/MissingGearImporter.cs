using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace FFXIGearOptimizer.Core.Gear.Import;

/// <summary>What <see cref="MissingGearImporter.Import"/> added, per gear file.</summary>
public sealed record ImportReport(Dictionary<string, int> AddedPerFile, List<string> AddedNames);

/// <summary>
/// Appends level-99 equipment that the gear data does not have yet. A port of <c>Build-NewItem</c> and
/// <c>Parse-Stats</c> in <c>import-xml-gear.ps1</c>, so new items get the same keys and values the script gives
/// (slot file from the <c>slots</c> bits, jobs from the <c>jobs</c> mask, the description stats, and for weapon
/// exports Skill Type, DMG and Delay). Append-only: existing items are never touched. The builder stats
/// (DT, Refresh, resists and so on) come from <see cref="GearJsonEnricher"/>, which runs afterwards.
/// </summary>
public static class MissingGearImporter
{
    /// <summary>The sub slot's equip-slot bits: shields and grips (shields.json).</summary>
    private const string SubSlot = "0002";

    /// <summary>Equip-slot bits (the export's <c>slots</c> field) to gear file; the table in import-xml-gear.ps1.</summary>
    public static IReadOnlyDictionary<string, string> SlotFiles { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["0001"] = "weapons.json",
        ["0002"] = "shields.json",
        ["0003"] = "weapons.json",
        ["0004"] = "ranged.json",
        ["0008"] = "ammo.json",
        ["0010"] = "head.json",
        ["0020"] = "body.json",
        ["0040"] = "hands.json",
        ["0080"] = "legs.json",
        ["0100"] = "feet.json",
        ["0200"] = "neck.json",
        ["0400"] = "waist.json",
        ["1800"] = "earrings.json",
        ["6000"] = "rings.json",
        ["8000"] = "back.json",
    };

    private static readonly string[] WeaponExports = ["WeaponDatExport.xml", "NewWeaponExport.xml"];

    // Bit i (1..22) of the jobs mask; bit 0 is unused.
    private static readonly string[] JobsByBit =
    [
        "", "war", "mnk", "whm", "blm", "rdm", "thf", "pld", "drk", "bst", "brd", "rng", "sam", "nin", "drg", "smn", "blu",
        "cor", "pup", "dnc", "sch", "geo", "run",
    ];

    // The script's map, plus the ranged skills as the exports write them (0x19-0x1B; the script's 0d-0f never occur).
    private static readonly Dictionary<string, string> SkillTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["01"] = "Hand-to-Hand", ["02"] = "Dagger", ["03"] = "Sword", ["04"] = "Great Sword", ["05"] = "Axe",
        ["06"] = "Great Axe", ["07"] = "Scythe", ["08"] = "Polearm", ["09"] = "Katana", ["0a"] = "Great Katana",
        ["0b"] = "Club", ["0c"] = "Staff", ["0d"] = "Archery", ["0e"] = "Marksmanship", ["0f"] = "Throwing",
        ["19"] = "Archery", ["1a"] = "Marksmanship", ["1b"] = "Throwing",
    };

    private const int RareFlag = 0x8000;

    /// <param name="gearFiles">File name (e.g. "ammo.json") to parsed JSON array; new items are appended in place.</param>
    /// <param name="exportItems">Export items in file order; the first item with a given name wins.</param>
    /// <param name="anyLevelNames">Item names (the export name or the canonical name) imported whatever their level, for gear below level 99 that is still wanted (mission rewards).</param>
    public static ImportReport Import(
        IReadOnlyDictionary<string, JsonArray> gearFiles, IEnumerable<ExportItem> exportItems, IReadOnlySet<string>? anyLevelNames = null)
    {
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var array in gearFiles.Values)
        foreach (var item in array.OfType<JsonObject>())
        {
            AddName(known, item["Name"]);
            AddName(known, item["Name2"]);
            if (item["Aliases"] is JsonArray aliases)
                foreach (var alias in aliases)
                    AddName(known, alias);
        }

        var added = new Dictionary<string, int>();
        var addedNames = new List<string>();
        foreach (var export in exportItems)
        {
            var canonName = GearJsonEnricher.ToTitleCase(export.LogNameSingular);
            if (export.Level != "99"
                && !(anyLevelNames is not null && (anyLevelNames.Contains(canonName) || anyLevelNames.Contains(export.Name))))
                continue;
            if (export.Slots is null || !SlotFiles.TryGetValue(export.Slots, out var file)) continue;
            if (!gearFiles.TryGetValue(file, out var target)) continue;

            var jobs = DecodeJobs(export.Jobs);
            if (jobs.Count == 0) continue;

            if (known.Contains(export.Name) || known.Contains(canonName)) continue;

            target.Add(BuildItem(export, canonName, jobs));
            known.Add(export.Name);
            known.Add(canonName);
            added[file] = added.GetValueOrDefault(file) + 1;
            addedNames.Add($"{file}: {canonName}");
        }

        return new ImportReport(added, addedNames);
    }

    /// <summary>Port of <c>Build-NewItem</c>, plus <c>Rare</c> from the item flags.</summary>
    public static JsonObject BuildItem(ExportItem export, string canonName, IReadOnlyList<string> jobs)
    {
        var item = new JsonObject { ["Name"] = canonName };
        // The sub slot (shields.json) holds grips (weapon exports) and shields (armor exports); GearCompatibility
        // tells them apart by Type, since a grip needs a two-handed weapon in main.
        if (export.Slots == SubSlot)
            item["Type"] = WeaponExports.Contains(export.SourceFile, StringComparer.OrdinalIgnoreCase) ? "Grip" : "Shield";

        if (int.TryParse(export.Id, NumberStyles.Integer, CultureInfo.InvariantCulture, out var iconId) && iconId > 0)
            item["IconId"] = iconId;

        if (WeaponExports.Contains(export.SourceFile, StringComparer.OrdinalIgnoreCase))
        {
            if (export.Skill is not null && SkillTypes.TryGetValue(export.Skill, out var skillType))
                item["Skill Type"] = skillType;
            if (!string.IsNullOrEmpty(export.Damage))
                item["DMG"] = int.Parse(export.Damage, CultureInfo.InvariantCulture);
            if (!string.IsNullOrEmpty(export.Delay))
                item["Delay"] = int.Parse(export.Delay, CultureInfo.InvariantCulture);
        }

        foreach (var (key, value) in ParseStats(export.Description))
            item[key] = value;

        item["Jobs"] = new JsonArray(jobs.Select(j => (JsonNode?)JsonValue.Create(j)).ToArray());
        item["Name2"] = canonName;
        // The script compares with PowerShell's case-insensitive -ne.
        item["Aliases"] = string.Equals(export.Name, canonName, StringComparison.OrdinalIgnoreCase)
            ? new JsonArray()
            : new JsonArray(JsonValue.Create(export.Name));

        if (int.TryParse(export.Flags, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var flags) && (flags & RareFlag) != 0)
            item["Rare"] = true;

        return item;
    }

    /// <summary>Port of <c>Decode-Jobs</c>: job abbreviations, or ["all"] when 20 or more of the 22 job bits are set.</summary>
    public static IReadOnlyList<string> DecodeJobs(string? jobsHex)
    {
        if (string.IsNullOrWhiteSpace(jobsHex)
            || !int.TryParse(jobsHex.Trim(), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var mask)
            || mask == 0)
            return [];

        var jobs = Enumerable.Range(1, 22).Where(i => (mask & (1 << i)) != 0).Select(i => JobsByBit[i]).ToList();
        return jobs.Count >= 20 ? ["all"] : jobs;
    }

    // PowerShell's -match ignores case; [regex]::Matches does not.
    private const RegexOptions Ci = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private const RegexOptions Cs = RegexOptions.CultureInvariant;

    private static readonly (string Key, Regex Pattern, bool Abs)[] StatPatterns =
    [
        ("Defense", new(@"DEF:(\d+)", Ci), false),
        // Flat HP/MP only: "HP+10%" is percent max HP (HP%), not HP 10.
        ("HP", new(@"HP([+-]\d+)(?!\d|%)", Ci), false),
        ("MP", new(@"MP([+-]\d+)(?!\d|%)", Ci), false),
        ("HP%", new(@"HP([+-]\d+)%", Ci), false),
        ("MP%", new(@"MP([+-]\d+)%", Ci), false),
        ("STR", new(@"STR([+-]\d+)", Ci), false),
        ("DEX", new(@"DEX([+-]\d+)", Ci), false),
        ("VIT", new(@"VIT([+-]\d+)", Ci), false),
        ("AGI", new(@"AGI([+-]\d+)", Ci), false),
        ("INT", new(@"INT([+-]\d+)", Ci), false),
        ("MND", new(@"MND([+-]\d+)", Ci), false),
        ("CHR", new(@"CHR([+-]\d+)", Ci), false),
        ("Magic Accuracy", new(@"Magic Accuracy([+-]\d+)", Ci), false),
        ("Magic Evasion", new(@"Magic Evasion([+-]\d+)", Ci), false),
        ("Ranged Accuracy", new(@"Ranged Accuracy([+-]\d+)", Ci), false),
        ("Ranged Attack", new(@"Ranged Attack([+-]\d+)", Ci), false),
        ("Accuracy", new(@"(?<!Magic |Ranged )Accuracy([+-]\d+)", Cs), false),
        ("Attack", new(@"(?<!Ranged )Attack([+-]\d+)", Cs), false),
        ("Evasion", new(@"(?<!Magic )Evasion([+-]\d+)", Cs), false),
        ("Magic Attack", new(@"""Magic Atk\. Bonus""([+-]\d+)", Ci), false),
        ("Magic Defense", new(@"""Magic Def\. Bonus""([+-]\d+)", Ci), false),
        ("Store TP", new(@"""Store TP""([+-]\d+)", Ci), false),
        ("Dual Wield", new(@"""Dual Wield""([+-]\d+)", Ci), false),
        ("DA", new(@"""Double Attack""([+-]\d+)%", Ci), false),
        ("TA", new(@"""Triple Attack""([+-]\d+)%", Ci), false),
        ("QA", new(@"""Quadruple Attack""([+-]\d+)%", Ci), false),
        ("Gear Haste", new(@"Haste([+-]\d+)%", Ci), true),
        ("PDT", new(@"Physical Damage taken([+-]\d+)%", Ci), false),
        ("MDT", new(@"Magic Damage taken([+-]\d+)%", Ci), false),
        ("Subtle Blow", new(@"""Subtle Blow""([+-]\d+)", Ci), false),
        ("Crit Rate", new(@"Critical hit rate([+-]\d+)%", Ci), false),
        ("Crit Damage", new(@"Critical hit damage([+-]\d+)%", Ci), false),
        ("Weapon Skill Damage", new(@"Weapon skill damage([+-]\d+)%", Ci), false),
    ];

    /// <summary>Port of <c>Parse-Stats</c>: the stat keys the script reads from a description, in the script's order.</summary>
    public static IReadOnlyList<KeyValuePair<string, int>> ParseStats(string? description)
    {
        var stats = new List<KeyValuePair<string, int>>();
        if (string.IsNullOrWhiteSpace(description) || description == ".")
            return stats;

        var desc = description.Replace("\r\n", " ").Replace("\n", " ").Replace("\r", " ");
        foreach (var (key, pattern, abs) in StatPatterns)
        {
            var match = pattern.Match(desc);
            if (!match.Success) continue;
            var value = int.Parse(match.Groups[1].Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
            stats.Add(new(key, abs ? Math.Abs(value) : value));
        }
        return stats;
    }

    private static void AddName(HashSet<string> names, JsonNode? node)
    {
        if (node is JsonValue v && v.TryGetValue<string>(out var s) && !string.IsNullOrEmpty(s))
            names.Add(s);
    }
}
