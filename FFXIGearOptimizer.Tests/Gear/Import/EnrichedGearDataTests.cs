using System.Text.Json;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Gear.Import;
using FFXIGearOptimizer.Core.Gear.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace FFXIGearOptimizer.Tests.Gear.Import;

/// <summary>
/// The shipped gear JSON after GearStatEnricher ran on it (WHM gear builder plan, Task 3): healing, defensive,
/// casting and resist stats come from the game's item descriptions, and damage-taken values keep their sign
/// (negative = less damage), where the old import stored absolute values.
/// </summary>
public class EnrichedGearDataTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly string[] GearFiles =
    [
        "ammo", "back", "body", "earrings", "feet", "grip", "hands", "head", "legs", "neck", "ranged", "rings",
        "shields", "waist", "weapons",
    ];

    private static readonly string[] ExportFiles =
        ["ArmorDatExport.xml", "Armor2DatExport.xml", "NewArmorExport.xml", "WeaponDatExport.xml", "NewWeaponExport.xml"];

    private static readonly string[] DamageTakenKeys = ["DT", "PDT", "MDT"];

    [Fact]
    [Trait("Category", "Data")]
    public async Task TheophanyMitts3_HasHealingStats()
    {
        var gear = factory.Services.GetRequiredService<IGearService>();
        var mitts = (await gear.GetEquipmentBySlot("hands")).Single(i => i.Name == "Theophany Mitts +3");

        Stat(mitts.AdditionalData, "Cure Potency II").Should().Be(4);
        Stat(mitts.AdditionalData, "Healing Magic Skill").Should().Be(21);
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task PetDamageTaken_IsAPetStat_NotThePlayers()
    {
        var gear = factory.Services.GetRequiredService<IGearService>();
        var cappa = (await gear.GetEquipmentBySlot("back")).Single(i => i.Name == "Oneiros Cappa");

        GearStatReader.Get(cappa, "PDT").Should().Be(0);
        GearStatReader.Get(cappa, "Pet PDT").Should().Be(-3);
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task FastCast_FromOverrides_ReplacesTheUnquantifiedFlag()
    {
        var gear = factory.Services.GetRequiredService<IGearService>();
        var earring = (await gear.GetEquipmentBySlot("ear1")).Single(i => i.Name == "Loquacious Earring");
        var piRing = (await gear.GetEquipmentBySlot("ring1")).Single(i => i.Name == "Pi Ring");

        GearStatReader.Get(earring, "Fast Cast").Should().Be(2);
        GearStatReader.IsUnquantified(earring, "Fast Cast").Should().BeFalse();
        GearStatReader.Get(piRing, "Fast Cast").Should().Be(0); // a Salvage latent: left unscored
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task PlatinumMoogleBelt_HasPercentHp()
    {
        var gear = factory.Services.GetRequiredService<IGearService>();
        var belt = (await gear.GetEquipmentBySlot("waist")).Single(i => i.Name == "Platinum Moogle Belt");

        GearStatReader.Get(belt, "DT").Should().Be(-3);
        GearStatReader.Get(belt, "HP%").Should().Be(10);
        GearStatReader.Get(belt, "HP").Should().Be(0); // "HP+10%" is not flat HP
        GearStatReader.Get(belt, "Magic Evasion").Should().Be(15);
        belt.Jobs.Should().Equal("all");
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task AugmentedVariants_AddTheirAugmentsToTheBaseItem()
    {
        var gear = factory.Services.GetRequiredService<IGearService>();
        var heads = (await gear.GetEquipmentBySlot("head")).ToList();
        var mitra = heads.Single(i => i.Name == "Kaykaus Mitra +1");
        var pathA = heads.Single(i => i.Name == "Kaykaus Mitra +1 (Path A)");
        var duty = heads.Single(i => i.Name == "Duty Crown (R30)");

        GearStatReader.Get(pathA, "MP").Should().Be(GearStatReader.Get(mitra, "MP") + 80);
        GearStatReader.Get(pathA, "MND").Should().Be(GearStatReader.Get(mitra, "MND") + 12);
        GearStatReader.Get(pathA, "Cure Potency").Should().Be(GearStatReader.Get(mitra, "Cure Potency"));
        GearStatReader.Get(heads.Single(i => i.Name == "Kaykaus Mitra +1 (Path B)"), "Cure Spellcasting Time%").Should().Be(-7);
        duty.StoreTP.Should().Be(7); // typed properties, not AdditionalData
        duty.TripleAttack.Should().Be(4);
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task SwornCrown_HasItsMagicStats()
    {
        // In-game: Magic Accuracy+42 "Magic Atk. Bonus"+35 Magic Damage+32 Magic Evasion+137 (the import dropped MAB and Magic Damage).
        var gear = factory.Services.GetRequiredService<IGearService>();
        var heads = (await gear.GetEquipmentBySlot("head")).ToList();
        var crown = heads.Single(i => i.Name == "Sworn Crown");
        var r30 = heads.Single(i => i.Name == "Sworn Crown (R30)");

        GearStatReader.Get(crown, "Magic Attack").Should().Be(35);
        crown.MagicDamage.Should().Be(32); // binds to the typed property, which GearStatReader does not read
        GearStatReader.Get(crown, "Magic Evasion").Should().Be(137);
        GearStatReader.Get(crown, "Magic Accuracy").Should().Be(42);

        GearStatReader.Get(r30, "Magic Attack").Should().Be(35);
        r30.MagicDamage.Should().Be(32);
        GearStatReader.Get(r30, "Magic Accuracy").Should().Be(72);
        r30.Accuracy.Should().Be(72);
        r30.TripleAttack.Should().Be(6);
        GearStatReader.Get(r30, "Phalanx Received").Should().Be(4);
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task ShadowRing_HasAnAnnulMagicChance()
    {
        var gear = factory.Services.GetRequiredService<IGearService>();
        var ring = (await gear.GetEquipmentBySlot("ring1")).Single(i => i.Name == "Shadow Ring");

        GearStatReader.Get(ring, "Annul Magic Chance").Should().Be(12);
    }

    [Fact]
    [Trait("Category", "Data")]
    public void NoItem_HasAnUnexplainedPositiveDamageTaken()
    {
        var root = RepoRoot();
        var dataDir = Path.Combine(root, "FFXIGearOptimizer.Data", "data");
        var report = File.ReadAllText(Path.Combine(root, "docs", "gear-enrichment-report.md"));
        // The enricher matches an export item by its name or its title-cased log name (e.g. the export's
        // "Ratri Plate +1" is the JSON's "Ratri Breastplate +1"), against JSON Name, Name2 or Aliases.
        var parsedByName = new Dictionary<string, ParsedItemStats>(StringComparer.OrdinalIgnoreCase);
        foreach (var export in ExportFiles.SelectMany(f => ExportItemReader.Read(Path.Combine(dataDir, f))))
        {
            var parsed = ItemDescriptionParser.Parse(export.Description);
            parsedByName.TryAdd(export.Name, parsed);
            parsedByName.TryAdd(GearJsonEnricher.ToTitleCase(export.LogNameSingular), parsed);
        }

        var unexplained = new List<string>();
        foreach (var file in GearFiles)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dataDir, file + ".json")));
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                var name = item.GetProperty("Name").GetString()!;
                foreach (var key in DamageTakenKeys)
                {
                    if (!item.TryGetProperty(key, out var v) || v.ValueKind != JsonValueKind.Number || v.GetDouble() <= 0)
                        continue;
                    var value = v.GetDouble();
                    // A positive value is fine when the game text says so ("Damage taken +14%") ...
                    // (an augmented copy, "Ajax +1 (Augmented)", carries its base item's text)
                    if (NamesOf(item).Append(SetBonusCatalog.BaseName(name)).Any(n => parsedByName.TryGetValue(n, out var parsed)
                                               && parsed.Stats.TryGetValue(key, out var p) && p == value))
                        continue;
                    // ... or when the enrichment report lists it for review.
                    if (report.Contains($"{file}.json: {name} ({key} +", StringComparison.Ordinal))
                        continue;
                    unexplained.Add($"{file}.json: {name} {key} = +{value}");
                }
            }
        }

        unexplained.Should().BeEmpty("damage taken is negative when the item reduces it");
    }

    [Theory]
    [Trait("Category", "Data")]
    [InlineData("Refresh")]
    [InlineData("Resist Silence")]
    [InlineData("Fire Resist")]
    [InlineData("SIRD")]
    [InlineData("Fast Cast")]
    [InlineData("Cure Potency")]
    public async Task SomeItems_CarryEnrichedKey(string key)
    {
        var gear = factory.Services.GetRequiredService<IGearService>();
        var items = await gear.GetAllEquipment();

        items.Should().Contain(i => Stat(i.AdditionalData, key) > 0 || HasProperty(i, key), $"some item has {key}");
    }

    private static IEnumerable<string> NamesOf(JsonElement item)
    {
        foreach (var key in new[] { "Name", "Name2" })
            if (item.TryGetProperty(key, out var n) && n.ValueKind == JsonValueKind.String)
                yield return n.GetString()!;
        if (item.TryGetProperty("Aliases", out var aliases) && aliases.ValueKind == JsonValueKind.Array)
            foreach (var a in aliases.EnumerateArray())
                if (a.ValueKind == JsonValueKind.String)
                    yield return a.GetString()!;
    }

    private static double Stat(Dictionary<string, JsonElement>? data, string key) =>
        data != null && data.TryGetValue(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;

    // Some enriched keys bind to typed GearItem properties (e.g. "Fast Cast"), not to AdditionalData.
    private static bool HasProperty(FFXIGearOptimizer.Core.Models.GearItem item, string key)
    {
        var json = JsonSerializer.SerializeToElement(item);
        foreach (var prop in json.EnumerateObject())
            if (string.Equals(prop.Name, key.Replace(" ", ""), StringComparison.OrdinalIgnoreCase)
                && prop.Value.ValueKind == JsonValueKind.Number && prop.Value.GetDouble() > 0)
                return true;
        return false;
    }

    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "FFXIGearOptimizer.sln"))) return dir.FullName;
        throw new InvalidOperationException("Repo root not found.");
    }
}
