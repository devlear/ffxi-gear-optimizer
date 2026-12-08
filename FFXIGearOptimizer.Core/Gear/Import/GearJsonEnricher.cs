using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace FFXIGearOptimizer.Core.Gear.Import;

/// <summary>
/// A manual stat patch from <c>gear_overrides.json</c>. Without <paramref name="BaseItem"/> it patches the
/// named item; with it, it creates (or refreshes) a variant of the base item in the same slot file. With
/// <see cref="Slot"/> instead (and <see cref="Jobs"/>), it patches the named item in that slot file, creating it
/// there first when no export has it.
/// </summary>
public sealed record GearOverride(string Name, string? BaseItem, Dictionary<string, double> Stats)
{
    /// <summary>The gear file ("waist" or "waist.json") of an item the override may create. Not used with <see cref="BaseItem"/>.</summary>
    public string? Slot { get; init; }

    /// <summary>The item's jobs (e.g. ["all"]); required to create an item, and replaces the jobs of an existing one.</summary>
    public List<string>? Jobs { get; init; }

    /// <summary>
    /// With <see cref="BaseItem"/>: the stats are augments, added to the base item's own values (MP+80 on a base
    /// MP 38 gives 118) instead of replacing them. Stats the augment does not list keep the base value.
    /// </summary>
    public bool Add { get; init; }

    /// <summary>Keys removed from the item after the stats are patched (a variant cloned from an augmented entry drops that entry's augments).</summary>
    public List<string>? Remove { get; init; }

    /// <summary>Other names the item answers to (saved sets made under an old name); replaces the item's aliases.</summary>
    public List<string>? Aliases { get; init; }

    /// <summary>true marks the item main-hand only; false clears the flag; null leaves it as it is (or as cloned).</summary>
    public bool? MainHandOnly { get; init; }

    /// <summary>true marks the item off-hand only; false clears the flag; null leaves it as it is (or as cloned).</summary>
    public bool? SubHandOnly { get; init; }

    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    /// <summary>Reads an override file. A missing file means no overrides.</summary>
    public static IReadOnlyList<GearOverride> Load(string path)
    {
        if (!File.Exists(path))
            return [];

        var entries = JsonSerializer.Deserialize<List<GearOverride>>(File.ReadAllText(path), Options) ?? [];
        return entries.Select(e => e with { Stats = e.Stats ?? new() }).ToList();
    }
}

public sealed record EnrichmentReport(
    Dictionary<string, int> EnrichedPerFile,
    List<string> UnmatchedExportNames,
    int UnquantifiedCount,
    List<string> PositiveDamageTakenUnverified,
    List<string> ConflictingDescriptions)
{
    /// <summary>Matched items whose Unity Ranking line added a stat.</summary>
    public int UnityItemCount { get; init; }

    /// <summary>Matched items with weather stats, per storm element.</summary>
    public Dictionary<string, int> WeatherItemsPerElement { get; init; } = [];

    /// <summary>Matched items with ability-only stats, per ability ("Grimoire", "Jump", ...).</summary>
    public Dictionary<string, int> AbilityItemsPerAbility { get; init; } = [];

    /// <summary>Matched items with slot-only stats, per slot key ("ear2", "main", ...).</summary>
    public Dictionary<string, int> SlotItemsPerSlot { get; init; } = [];

    /// <summary>Unity stats left at a better existing value (augmented "R15" entries), as "file: item (stat kept, not computed)".</summary>
    public List<string> UnityKeptExisting { get; init; } = [];
}

/// <summary>
/// Writes the parsed description stats (see <see cref="ItemDescriptionParser"/>) into the gear JSON items
/// and applies the manual overrides. Only the keys the parser produces, plus <c>Unquantified</c>, <c>AbilityStats</c>, <c>SlotStats</c> and
/// <c>WeatherStats</c>, are added or replaced, and the keys the parser clears (a stat only a weather line
/// names) are removed; every other key and the key order are preserved. Reruns give the same result.
/// </summary>
public sealed class GearJsonEnricher
{
    private const string UnquantifiedKey = "Unquantified";
    public const string WeatherStatsKey = "WeatherStats";
    public const string AbilityStatsKey = "AbilityStats";
    public const string SlotStatsKey = "SlotStats";
    private static readonly string[] DamageTakenKeys = ["DT", "PDT", "MDT"];

    /// <param name="gearFiles">File name to parsed JSON array; mutated in place.</param>
    /// <param name="formatOnly">When true nothing is changed (the caller only re-serialises the JSON).</param>
    public EnrichmentReport Enrich(
        IReadOnlyDictionary<string, JsonArray> gearFiles,
        IEnumerable<ExportItem> exportItems,
        IReadOnlyList<GearOverride> overrides,
        bool formatOnly = false)
    {
        if (formatOnly)
            return new EnrichmentReport([], [], 0, [], []);

        Dictionary<string, int> enrichedPerFile = [];
        List<string> positiveDamageTaken = [];
        List<string> conflicts = [];
        var unquantifiedCount = 0;
        var unityCount = 0;
        List<string> unityKept = [];
        Dictionary<string, int> weatherPerElement = [];
        Dictionary<string, int> abilityPerAbility = [];
        Dictionary<string, int> slotPerSlot = [];

        var orderedFiles = gearFiles.OrderBy(f => f.Key, StringComparer.Ordinal).ToList();
        var index = new ItemIndex(orderedFiles);
        var matched = new Dictionary<JsonObject, ParsedItemStats>(ReferenceEqualityComparer.Instance);
        var unmatchedNames = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var export in exportItems)
        {
            var parsed = ItemDescriptionParser.Parse(export.Description);
            var hit = index.Find(export.Name, ToTitleCase(export.LogNameSingular));
            var hasContent = parsed.Stats.Count > 0 || parsed.Unquantified.Count > 0
                || parsed.Weather.Count > 0 || parsed.Ability.Count > 0 || parsed.Slot.Count > 0 || parsed.Cleared.Count > 0 || parsed.FillIfMissing.Count > 0;

            if (hit is null)
            {
                if (hasContent)
                    unmatchedNames.Add(export.Name);
                continue;
            }

            if (matched.TryGetValue(hit.Item, out var previous))
            {
                if (!SameResult(previous, parsed))
                    conflicts.Add(
                        $"{export.Name} ({hit.FileName}): kept the first description, ignored the one from {export.SourceFile}");
                continue;
            }

            matched[hit.Item] = parsed;
            foreach (var kept in Apply(hit.Item, parsed))
                unityKept.Add($"{hit.FileName}: {NameOf(hit.Item)} ({kept})");
            if (hasContent)
                enrichedPerFile[hit.FileName] = enrichedPerFile.GetValueOrDefault(hit.FileName) + 1;
            if (parsed.Unquantified.Count > 0)
                unquantifiedCount++;
            if (parsed.Unity.Count > 0)
                unityCount++;
            foreach (var element in parsed.Weather.Keys)
                weatherPerElement[element] = weatherPerElement.GetValueOrDefault(element) + 1;
            foreach (var ability in parsed.Ability.Keys)
                abilityPerAbility[ability] = abilityPerAbility.GetValueOrDefault(ability) + 1;
            foreach (var slot in parsed.Slot.Keys)
                slotPerSlot[slot] = slotPerSlot.GetValueOrDefault(slot) + 1;
        }

        var variantNames = overrides.Where(o => o.BaseItem is not null)
            .Select(o => o.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var candidates = orderedFiles
            .SelectMany(f => f.Value.OfType<JsonObject>().Select(item => (File: f.Key, Item: item)))
            .Where(x => !variantNames.Contains(NameOf(x.Item) ?? ""))
            .ToList();

        foreach (var overrideEntry in overrides)
            ApplyOverride(orderedFiles, overrideEntry);

        // A positive value is only trusted when this run re-derived it, with its sign, from the description.
        foreach (var (file, item) in candidates)
        foreach (var key in DamageTakenKeys)
        {
            var verified = matched.TryGetValue(item, out var parsedStats) && parsedStats.Stats.ContainsKey(key);
            if (!verified && TryNumber(item[key], out var number) && number > 0)
                positiveDamageTaken.Add($"{file}: {NameOf(item)} ({key} +{number.ToString(CultureInfo.InvariantCulture)})");
        }

        return new EnrichmentReport(enrichedPerFile, [.. unmatchedNames], unquantifiedCount, positiveDamageTaken, conflicts)
        {
            UnityItemCount = unityCount,
            WeatherItemsPerElement = weatherPerElement,
            AbilityItemsPerAbility = abilityPerAbility,
            SlotItemsPerSlot = slotPerSlot,
            UnityKeptExisting = unityKept,
        };
    }

    /// <summary>Port of <c>Get-TitleCase</c> in import-xml-gear.ps1 (<c>TextInfo.ToTitleCase</c>).</summary>
    public static string ToTitleCase(string logName) =>
        string.IsNullOrWhiteSpace(logName) ? logName : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(logName);

    public static string RenderReport(EnrichmentReport report)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Gear enrichment report").AppendLine();
        sb.AppendLine("Generated by `tools/GearStatEnricher`. Rerunning the tool regenerates this file.").AppendLine();

        sb.AppendLine("## Items enriched per file").AppendLine();
        sb.AppendLine("| File | Items |").AppendLine("|---|---:|");
        foreach (var (file, count) in report.EnrichedPerFile.OrderBy(p => p.Key, StringComparer.Ordinal))
            sb.AppendLine($"| {file} | {count} |");
        sb.AppendLine($"| **Total** | **{report.EnrichedPerFile.Values.Sum()}** |").AppendLine();

        sb.AppendLine("## Unquantified stats").AppendLine();
        sb.AppendLine($"{report.UnquantifiedCount} matched items mention a stat without a number.").AppendLine();

        sb.AppendLine("## Unity Ranking and weather stats").AppendLine();
        sb.AppendLine($"{report.UnityItemCount} matched items add their top Unity Ranking value to their base stats.").AppendLine();
        sb.AppendLine("Items with weather stats (they count only under the player's storm of that element):").AppendLine();
        sb.AppendLine("| Element | Items |").AppendLine("|---|---:|");
        foreach (var (element, count) in report.WeatherItemsPerElement.OrderBy(p => p.Key, StringComparer.Ordinal))
            sb.AppendLine($"| {element} | {count} |");
        sb.AppendLine();

        sb.AppendLine("## Ability-only and slot-only stats").AppendLine();
        sb.AppendLine("Items with stats that count only while a job ability is in use (never base stats):").AppendLine();
        sb.AppendLine("| Ability | Items |").AppendLine("|---|---:|");
        foreach (var (ability, count) in report.AbilityItemsPerAbility.OrderBy(p => p.Key, StringComparer.Ordinal))
            sb.AppendLine($"| {ability} | {count} |");
        sb.AppendLine();
        sb.AppendLine("Items with stats that count only in one slot (ear1 = left ear, ear2 = right ear, main = main hand):").AppendLine();
        sb.AppendLine("| Slot | Items |").AppendLine("|---|---:|");
        foreach (var (slot, count) in report.SlotItemsPerSlot.OrderBy(p => p.Key, StringComparer.Ordinal))
            sb.AppendLine($"| {slot} | {count} |");
        sb.AppendLine();

        AppendList(sb, "Export items with stats but no JSON match", report.UnmatchedExportNames);
        AppendList(sb, "Positive damage-taken values not confirmed by an export description (review)", report.PositiveDamageTakenUnverified);
        AppendList(sb, "Conflicting descriptions", report.ConflictingDescriptions);
        AppendList(sb, "Unity stats kept at a better existing value (augmented entries; review)", report.UnityKeptExisting);
        return sb.ToString();
    }

    private static void AppendList(StringBuilder sb, string title, List<string> entries)
    {
        sb.AppendLine($"## {title} ({entries.Count})").AppendLine();
        if (entries.Count == 0)
            sb.AppendLine("None.");
        foreach (var entry in entries)
            sb.AppendLine($"- {entry}");
        sb.AppendLine();
    }

    /// <summary>
    /// Writes <paramref name="parsed"/> into <paramref name="item"/>. A stat the Unity line adds to is only raised, never
    /// lowered: entries for augmented items ("Cohort Cloak +1 R15") already hold more than the description gives.
    /// Returns those kept stats.
    /// </summary>
    private static List<string> Apply(JsonObject item, ParsedItemStats parsed)
    {
        List<string> kept = [];
        foreach (var (key, value) in parsed.Stats)
        {
            if (parsed.Unity.TryGetValue(key, out var unity) && TryNumber(item[key], out var existing)
                && (unity > 0 ? existing > value : existing < value))
            {
                kept.Add($"{key} {existing.ToString(CultureInfo.InvariantCulture)}, not {value.ToString(CultureInfo.InvariantCulture)}");
                continue;
            }
            item[key] = ToNode(value);
        }

        foreach (var key in parsed.Cleared)
            item.Remove(key);

        // Stats the imports dropped: added where the item has none, never over a value already there.
        foreach (var (key, value) in parsed.FillIfMissing)
            if (item[key] is null)
                item[key] = ToNode(value);

        // A flat value the old import misread from a percent ("HP+10%" as HP 10) goes, unless the text also has a flat one.
        foreach (var (key, wrong) in parsed.Misread)
            if (!parsed.Stats.ContainsKey(key) && TryNumber(item[key], out var existing) && existing == wrong)
                item.Remove(key);

        WriteGrouped(item, WeatherStatsKey, parsed.Weather);
        WriteGrouped(item, AbilityStatsKey, parsed.Ability);
        WriteGrouped(item, SlotStatsKey, parsed.Slot);

        if (parsed.Unquantified.Count > 0)
            item[UnquantifiedKey] = new JsonArray(parsed.Unquantified.Select(s => (JsonNode?)JsonValue.Create(s)).ToArray());
        else
            item.Remove(UnquantifiedKey);
    
        return kept;
    }

    /// <summary>Writes grouped stats (group to key to value) under <paramref name="key"/>, or removes the key when there are none.</summary>
    private static void WriteGrouped(JsonObject item, string key,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>> groups)
    {
        if (groups.Count == 0)
        {
            item.Remove(key);
            return;
        }

        var node = new JsonObject();
        foreach (var (group, stats) in groups)
        {
            var forGroup = new JsonObject();
            foreach (var (stat, value) in stats)
                forGroup[stat] = ToNode(value);
            node[group] = forGroup;
        }
        item[key] = node;
    }

    private static void ApplyOverride(IReadOnlyList<KeyValuePair<string, JsonArray>> files, GearOverride entry)
    {
        var index = new ItemIndex(files);

        if (entry.Slot is not null)
        {
            ApplySlotOverride(files, entry);
            return;
        }

        if (entry.BaseItem is null)
        {
            var target = index.FindByName(entry.Name)
                ?? throw new InvalidOperationException($"gear_overrides.json: item '{entry.Name}' was not found in any gear file.");
            PatchStats(target.Item, entry.Stats);
            PatchExtras(target.Item, entry);
            return;
        }

        var baseHit = index.FindByName(entry.BaseItem)
            ?? throw new InvalidOperationException(
                $"gear_overrides.json: base item '{entry.BaseItem}' for '{entry.Name}' was not found in any gear file.");

        var variant = (JsonObject)baseHit.Item.DeepClone();
        variant["Name"] = entry.Name;
        variant["Name2"] = entry.Name;
        variant["Aliases"] = new JsonArray();
        PatchStats(variant, entry.Add ? AddedTo(variant, entry.Stats) : entry.Stats);
        PatchExtras(variant, entry);

        // A rerun refreshes the existing variant in place rather than adding a duplicate.
        var array = files.First(f => f.Key == baseHit.FileName).Value;
        // Matched on Name2: a plain base entry made from an augmented one ("Sindri" from "Sindri R15") shares its Name.
        var existing = array.OfType<JsonObject>().FirstOrDefault(
            o => string.Equals(Name2Of(o) ?? NameOf(o), entry.Name, StringComparison.OrdinalIgnoreCase));
        if (existing is null)
            array.Add(variant);
        else
            array[array.IndexOf(existing)] = variant;
    }

    /// <summary>Patches the named item in the override's slot file, appending it first when it is not there.</summary>
    private static void ApplySlotOverride(IReadOnlyList<KeyValuePair<string, JsonArray>> files, GearOverride entry)
    {
        if (entry.BaseItem is not null)
            throw new InvalidOperationException(
                $"gear_overrides.json: '{entry.Name}' gives both a base item and a slot; give one.");

        var fileName = entry.Slot!.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? entry.Slot : entry.Slot + ".json";
        var array = files.FirstOrDefault(f => string.Equals(f.Key, fileName, StringComparison.OrdinalIgnoreCase)).Value
            ?? throw new InvalidOperationException(
                $"gear_overrides.json: slot file '{fileName}' for '{entry.Name}' was not found.");

        var item = new ItemIndex([new(fileName, array)]).FindByName(entry.Name)?.Item;
        if (item is null)
        {
            if (entry.Jobs is not { Count: > 0 })
                throw new InvalidOperationException(
                    $"gear_overrides.json: '{entry.Name}' is not in '{fileName}', and creating it needs its jobs.");
            item = new JsonObject { ["Name"] = entry.Name, ["Name2"] = entry.Name, ["Aliases"] = new JsonArray() };
            array.Add(item);
        }

        if (entry.Jobs is { Count: > 0 })
            item["Jobs"] = new JsonArray(entry.Jobs.Select(j => (JsonNode?)JsonValue.Create(j)).ToArray());
        PatchStats(item, entry.Stats);
        PatchExtras(item, entry);
    }

    /// <summary>Each stat as the item's own value plus <paramref name="augments"/>' value.</summary>
    private static Dictionary<string, double> AddedTo(JsonObject item, Dictionary<string, double> augments) =>
        augments.ToDictionary(p => p.Key, p => (TryNumber(item[p.Key], out var own) ? own : 0) + p.Value);

    private static void PatchStats(JsonObject item, Dictionary<string, double> stats)
    {
        foreach (var (key, value) in stats)
            item[key] = ToNode(value);

        // A supplied number resolves an "unknown value" flag.
        if (item[UnquantifiedKey] is JsonArray flags)
        {
            for (var i = flags.Count - 1; i >= 0; i--)
                if (flags[i] is JsonValue flag && flag.TryGetValue<string>(out var s) && stats.ContainsKey(s))
                    flags.RemoveAt(i);
            if (flags.Count == 0)
                item.Remove(UnquantifiedKey);
        }
    }

    /// <summary>Applies an override's removed keys, aliases and hand flags.</summary>
    private static void PatchExtras(JsonObject item, GearOverride entry)
    {
        foreach (var key in entry.Remove ?? [])
            item.Remove(key);
        if (entry.Aliases is not null)
            item["Aliases"] = new JsonArray(entry.Aliases.Select(a => (JsonNode?)JsonValue.Create(a)).ToArray());
        SetFlag(item, "MainHandOnly", entry.MainHandOnly);
        SetFlag(item, "SubHandOnly", entry.SubHandOnly);
    }

    private static void SetFlag(JsonObject item, string key, bool? value)
    {
        if (value == true) item[key] = true;
        else if (value == false) item.Remove(key);
    }

    private static JsonNode ToNode(double value) =>
        value == Math.Floor(value) && Math.Abs(value) < int.MaxValue
            ? JsonValue.Create((int)value)
            : JsonValue.Create(value);

    private static bool SameResult(ParsedItemStats a, ParsedItemStats b) =>
        SameStats(a.Stats, b.Stats)
        && SameStats(a.FillIfMissing, b.FillIfMissing)
        && a.Unquantified.SequenceEqual(b.Unquantified)
        && a.Cleared.SequenceEqual(b.Cleared)
        && SameGroups(a.Weather, b.Weather)
        && SameGroups(a.Ability, b.Ability)
        && SameGroups(a.Slot, b.Slot);

    private static bool SameGroups(IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>> a,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>> b) =>
        a.Count == b.Count && a.All(p => b.TryGetValue(p.Key, out var other) && SameStats(p.Value, other));

    private static bool SameStats(IReadOnlyDictionary<string, double> a, IReadOnlyDictionary<string, double> b) =>
        a.Count == b.Count && a.All(p => b.TryGetValue(p.Key, out var v) && v == p.Value);

    // Int-backed nodes reject GetValue<double>, so read the numeric text instead.
    private static bool TryNumber(JsonNode? node, out double number)
    {
        number = 0;
        return node is JsonValue
            && double.TryParse(node.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture, out number);
    }

    private static string? NameOf(JsonObject item) => item["Name"] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    private static string? Name2Of(JsonObject item) => item["Name2"] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    private sealed record Hit(string FileName, JsonObject Item);

    /// <summary>Case-insensitive Name / Name2 / Alias lookups across the gear files, first item wins.</summary>
    private sealed class ItemIndex
    {
        private readonly List<(string File, Dictionary<string, JsonObject> ByName, Dictionary<string, JsonObject> ByName2, Dictionary<string, JsonObject> ByAlias)> _files = [];

        public ItemIndex(IEnumerable<KeyValuePair<string, JsonArray>> files)
        {
            foreach (var (file, array) in files)
            {
                var byName = new Dictionary<string, JsonObject>(StringComparer.OrdinalIgnoreCase);
                var byName2 = new Dictionary<string, JsonObject>(StringComparer.OrdinalIgnoreCase);
                var byAlias = new Dictionary<string, JsonObject>(StringComparer.OrdinalIgnoreCase);

                foreach (var item in array.OfType<JsonObject>())
                {
                    AddKey(byName, item["Name"], item);
                    AddKey(byName2, item["Name2"], item);
                    if (item["Aliases"] is JsonArray aliases)
                        foreach (var alias in aliases)
                            AddKey(byAlias, alias, item);
                }

                _files.Add((file, byName, byName2, byAlias));
            }
        }

        /// <summary>Mirrors Process-Item: every search key against Name, then Name2, then Aliases.</summary>
        public Hit? Find(string name, string titleCasedLogName)
        {
            string[] keys = name.Equals(titleCasedLogName, StringComparison.OrdinalIgnoreCase)
                ? [name]
                : [name, titleCasedLogName];

            foreach (var selector in new Func<(string File, Dictionary<string, JsonObject> ByName, Dictionary<string, JsonObject> ByName2, Dictionary<string, JsonObject> ByAlias), Dictionary<string, JsonObject>>[]
                     { f => f.ByName, f => f.ByName2, f => f.ByAlias })
            foreach (var key in keys)
            foreach (var file in _files)
                if (selector(file).TryGetValue(key, out var item))
                    return new Hit(file.File, item);

            return null;
        }

        public Hit? FindByName(string name)
        {
            foreach (var file in _files)
                if (file.ByName.TryGetValue(name, out var item))
                    return new Hit(file.File, item);
            foreach (var file in _files)
                if (file.ByName2.TryGetValue(name, out var item))
                    return new Hit(file.File, item);
            return null;
        }

        private static void AddKey(Dictionary<string, JsonObject> map, JsonNode? key, JsonObject item)
        {
            if (key is JsonValue v && v.TryGetValue<string>(out var s) && !string.IsNullOrEmpty(s))
                map.TryAdd(s, item);
        }
    }
}
