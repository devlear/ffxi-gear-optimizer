using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using FFXIGearOptimizer.Core.Gear.Import;

// dotnet run --project tools/GearStatEnricher -- --data <data dir> [--format-only] [--import-missing] [--import-names "A;B"] [--report <markdown path>]
// --import-missing first appends level-99 export items missing from the gear data (see MissingGearImporter).
// --import-names "A;B" also imports those named export items whatever their level (needs --import-missing).

string[] gearFileNames =
[
    "ammo", "back", "body", "earrings", "feet", "grip", "hands", "head",
    "legs", "neck", "ranged", "rings", "shields", "waist", "weapons",
];
string[] exportFileNames =
[
    "ArmorDatExport.xml", "Armor2DatExport.xml", "NewArmorExport.xml", "WeaponDatExport.xml", "NewWeaponExport.xml",
];

string? dataDir = null;
string? reportPath = null;
var formatOnly = false;
var importMissing = false;
HashSet<string>? anyLevelNames = null;

for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--data" when i + 1 < args.Length: dataDir = args[++i]; break;
        case "--report" when i + 1 < args.Length: reportPath = args[++i]; break;
        case "--format-only": formatOnly = true; break;
        case "--import-missing": importMissing = true; break;
        case "--import-names" when i + 1 < args.Length:
            anyLevelNames = new HashSet<string>(args[++i].Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), StringComparer.OrdinalIgnoreCase);
            break;
        default:
            Console.Error.WriteLine($"Unknown or incomplete argument: {args[i]}");
            return Usage();
    }
}

if (dataDir is null || (formatOnly && importMissing))
    return Usage();
if (!Directory.Exists(dataDir))
{
    Console.Error.WriteLine($"Data directory not found: {dataDir}");
    return 1;
}

var gearFiles = new Dictionary<string, JsonArray>();
foreach (var name in gearFileNames)
{
    var path = Path.Combine(dataDir, name + ".json");
    if (!File.Exists(path))
    {
        Console.Error.WriteLine($"Missing gear file: {path}");
        return 1;
    }

    var array = JsonNode.Parse(File.ReadAllText(path)) as JsonArray
        ?? throw new InvalidOperationException($"{path} is not a JSON array.");
    gearFiles[name + ".json"] = array;
    Console.WriteLine($"Loaded {name}.json: {array.Count} items");
}

var exportItems = new List<ExportItem>();
if (!formatOnly)
{
    foreach (var exportName in exportFileNames)
    {
        var path = Path.Combine(dataDir, exportName);
        if (!File.Exists(path))
        {
            Console.Error.WriteLine($"Missing export file: {path}");
            return 1;
        }

        exportItems.AddRange(ExportItemReader.Read(path));
    }
}

if (importMissing)
{
    var imported = MissingGearImporter.Import(gearFiles, exportItems, anyLevelNames);
    foreach (var (file, count) in imported.AddedPerFile.OrderBy(p => p.Key, StringComparer.Ordinal))
        Console.WriteLine($"Imported into {file}: {count} items");
    Console.WriteLine($"Imported items: {imported.AddedNames.Count}");
}

var overrides = GearOverride.Load(Path.Combine(dataDir, "gear_overrides.json"));

EnrichmentReport report;
try
{
    report = new GearJsonEnricher().Enrich(gearFiles, exportItems, overrides, formatOnly);
}
catch (InvalidOperationException ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

var writeOptions = new JsonSerializerOptions
{
    WriteIndented = true,
    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
};
var utf8WithBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
foreach (var (file, array) in gearFiles)
    File.WriteAllText(Path.Combine(dataDir, file), array.ToJsonString(writeOptions) + Environment.NewLine, utf8WithBom);

if (formatOnly)
{
    Console.WriteLine("Format-only run: files re-serialised, no values changed.");
    return 0;
}

Console.WriteLine($"Enriched items: {report.EnrichedPerFile.Values.Sum()} across {report.EnrichedPerFile.Count} files");
Console.WriteLine($"Unmatched export items with stats: {report.UnmatchedExportNames.Count}");
Console.WriteLine($"Unquantified items: {report.UnquantifiedCount}");
Console.WriteLine($"Positive damage-taken values not confirmed by a description: {report.PositiveDamageTakenUnverified.Count}");
Console.WriteLine($"Conflicting descriptions: {report.ConflictingDescriptions.Count}");
Console.WriteLine($"Items with Unity Ranking stats: {report.UnityItemCount}");
Console.WriteLine("Items with weather stats: " + string.Join(", ",
    report.WeatherItemsPerElement.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Key} {p.Value}")));
Console.WriteLine("Items with ability-only stats: " + string.Join(", ",
    report.AbilityItemsPerAbility.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Key} {p.Value}")));
Console.WriteLine("Items with slot-only stats: " + string.Join(", ",
    report.SlotItemsPerSlot.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Key} {p.Value}")));

if (reportPath is not null)
{
    var directory = Path.GetDirectoryName(Path.GetFullPath(reportPath));
    if (directory is not null)
        Directory.CreateDirectory(directory);
    File.WriteAllText(reportPath, GearJsonEnricher.RenderReport(report));
    Console.WriteLine($"Report written to {reportPath}");
}

return 0;

static int Usage()
{
    Console.Error.WriteLine("Usage: GearStatEnricher --data <data dir> [--format-only | --import-missing] [--report <markdown path>]");
    return 2;
}
