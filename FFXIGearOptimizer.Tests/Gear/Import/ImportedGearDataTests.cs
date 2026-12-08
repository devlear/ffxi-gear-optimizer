using System.Text.Json;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace FFXIGearOptimizer.Tests.Gear.Import;

/// <summary>
/// The level-99 items that <c>GearStatEnricher --import-missing</c> appended (any item level, from all five
/// client exports), read through the gear service the app uses, with the builder stats the enricher derived.
/// </summary>
public class ImportedGearDataTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly string[] GearFiles =
    [
        "ammo", "back", "body", "earrings", "feet", "grip", "hands", "head", "legs", "neck", "ranged", "rings",
        "shields", "waist", "weapons",
    ];

    // Names that were already in two files, or twice with the same Name2, before the level-99 import.
    private static readonly string[] PreexistingDuplicates =
    [
        "Neo Animator", "Seki Shuriken", "Date Shuriken", // ranged and ammo
        "Alber Strap", "Rigorous Grip +1", "Utu Grip", "Niobid Strap", "Enki Strap", "Khonsu", "Refined Grip +1", // grip and shields
        "Stikini Ring +1", // twice in rings
    ];

    [Fact]
    [Trait("Category", "Data")]
    public async Task AnwigSalade_IsTheAugmentedMissionReward()
    {
        var item = await Find("head", "Anwig Salade");

        item.Defense.Should().Be(21, "the export base");
        item.HP.Should().Be(10);
        Stat(item, "Subtle Blow").Should().Be(3);
        Stat(item, "Attack").Should().Be(6, "the augment");
        Stat(item, "Pet DT").Should().Be(-10);
        Stat(item, "Pet Regen").Should().Be(1);
        item.Rare.Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task TatsumakiSitagoromo_IsImported_UnderItsFullName()
    {
        var item = await Find("legs", "Tatsu. Sitagoromo");

        item.Name.Should().Be("Tatsumaki Sitagoromo");
        item.Defense.Should().Be(31);
        item.INT.Should().Be(2);
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task StaunchTathlum1_IsAmmo_WithDefensiveStats()
    {
        var item = await Find("ammo", "Staunch Tathlum +1");

        item.DT.Should().Be(-3);
        item.SIRD.Should().Be(11);
        Stat(item, "Resist All Status").Should().Be(11);
        item.Jobs.Should().Equal("all");
    }

    [Theory]
    [Trait("Category", "Data")]
    [InlineData("ear1", "Arete del Luna +1", "Resist Stun", 20)]
    [InlineData("ear1", "Arete del Luna +1", "Resist Gravity", 20)]
    [InlineData("ring1", "Shneddick Ring +1", "Resist Petrify", 17)]
    [InlineData("ring1", "Shneddick Ring +1", "Resist Bind", 17)]
    [InlineData("ring1", "Shneddick Ring", "Resist Gravity", 15)]
    [InlineData("back", "Tantalic Cape", "Resist Poison", 15)]
    [InlineData("back", "Tantalic Cape", "Resist Stun", 15)]
    public async Task ImportedItem_HasItsResists(string slot, string name, string key, double value)
    {
        var item = await Find(slot, name);

        Stat(item, key).Should().Be(value);
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task AreteDelLuna1_HasTheTopUnityRankingLightResist()
    {
        var item = await Find("ear1", "Arete del Luna +1");

        // "Unity Ranking:≺Element: Light≻+15～25": the Unity rank is assumed to be the best.
        Stat(item, "Light Resist").Should().Be(25);
        item.Rare.Should().BeTrue("the export flags it Rare, so both ears cannot hold it");
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task WardersCharm1_HasTheSixElementalResists()
    {
        var item = await Find("neck", "Warder's Charm +1", name2Only: true);

        foreach (var element in new[] { "Fire", "Ice", "Wind", "Earth", "Lightning", "Water" })
            Stat(item, $"{element} Resist").Should().Be(20, element);
        Stat(item, "Light Resist").Should().Be(0);
        Stat(item, "Dark Resist").Should().Be(0);
        Stat(item, "Enmity").Should().Be(8, "\"Unity Ranking: Enmity+1～8\" counts its top value");
    }

    [Theory]
    [Trait("Category", "Data")]
    [InlineData("Shigure Tekko +1", 30)]
    [InlineData("Shigure Tekko", 25)]
    public async Task ShigureTekko_RainyWeatherStats_AreWaterWeatherStats_NotBaseStats(string name, double value)
    {
        var item = await Find("hands", name);

        // "Rainy weather: Accuracy+30 Attack+30" counts only under a water storm.
        item.WeatherStats.Should().NotBeNull();
        item.WeatherStats!.Keys.Should().Equal("Water");
        item.WeatherStats["Water"].Should().BeEquivalentTo(new Dictionary<string, double> { ["Accuracy"] = value, ["Attack"] = value });
        item.Accuracy.Should().Be(0, "the weather line is not a base stat");
        item.Attack.Should().Be(0);
        Stat(item, "Subtle Blow").Should().Be(7, "\"Unity Ranking: \"Subtle Blow\"+1～7\" counts its top value");
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task TempestBelt_WindyWeatherHaste_IsAWindWeatherStat()
    {
        var item = await Find("waist", "Tempest Belt");

        item.Haste.Should().Be(0);
        item.WeatherStats!["Wind"]["Gear Haste"].Should().Be(6);
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task CohortCloak1_KeepsItsAugmentedMagicAccuracy()
    {
        // The R15 entry holds more than the description's Magic Accuracy+20 (Unity), so it is not lowered: Unity max 20 + augment 100.
        var item = await Find("body", "Cohort Cloak +1 R15");
        Stat(item, "Magic Accuracy").Should().Be(120);

        // The plain base entry, made from it, has the Unity value alone.
        var plain = await Find("body", "Cohort Cloak +1", name2Only: true);
        Stat(plain, "Magic Accuracy").Should().Be(20);
    }

    [Fact]
    [Trait("Category", "Data")]
    public void NoDuplicateNames_WereIntroduced()
    {
        var dataDir = Path.Combine(RepoRoot(), "FFXIGearOptimizer.Data", "data");
        var filesByName = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        var countByNames = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in GearFiles)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dataDir, file + ".json")));
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                var name = item.GetProperty("Name").GetString()!;
                var name2 = item.TryGetProperty("Name2", out var n2) ? n2.GetString() : null;
                if (!filesByName.TryGetValue(name, out var files))
                    filesByName[name] = files = [];
                files.Add(file);
                // Augmented variants share a Name and differ by Name2 ("... R15").
                var key = $"{name}\u0001{name2}";
                countByNames[key] = countByNames.GetValueOrDefault(key) + 1;
            }
        }

        filesByName.Where(p => p.Value.Count > 1).Select(p => p.Key)
            .Concat(countByNames.Where(p => p.Value > 1).Select(p => p.Key.Split('\u0001')[0]))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Except(PreexistingDuplicates, StringComparer.OrdinalIgnoreCase)
            .Should().BeEmpty();
    }

    /// <param name="name2Only">Match Name2 alone: a plain base entry shares its Name with its augmented ("R15") entry.</param>
    private async Task<GearItem> Find(string slot, string name, bool name2Only = false)
    {
        var gear = factory.Services.GetRequiredService<IGearService>();
        var matches = (await gear.GetEquipmentBySlot(slot))
            .Where(i => string.Equals(i.Name2, name, StringComparison.OrdinalIgnoreCase)
                        || !name2Only && string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase)
                        || (i.Aliases?.Contains(name, StringComparer.OrdinalIgnoreCase) ?? false))
            .ToList();
        matches.Should().ContainSingle($"{name} is in the {slot} data once");
        return matches[0];
    }

    // Stats that bind to typed GearItem properties are read from the serialised item, the rest from AdditionalData.
    private static double Stat(GearItem item, string key)
    {
        var json = JsonSerializer.SerializeToElement(item);
        return json.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;
    }

    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "FFXIGearOptimizer.sln"))) return dir.FullName;
        throw new InvalidOperationException("Repo root not found.");
    }
}
