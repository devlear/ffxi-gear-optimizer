using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Gear.Import;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace FFXIGearOptimizer.Tests.Gear.Import;

/// <summary>
/// The augment variants in gear_overrides.json: Superior JSE R25 routes, Ambuscade R15, Sworn/Indomitable/Clemency R30,
/// Telopanos, and Unity reward weapons, armor and accessories. An augmented entry is the game export's base item (its
/// Unity Ranking line at the top value, counted once) plus the augment.
/// </summary>
public class AugmentVariantDataTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly string[] OneHandedJse =
        ["Barfawc", "Crocea Mors", "Fudo Masamune", "Gandring", "Moralltach", "Pangu", "Rostam", "Setan Kober",
         "Zomorrodnegar", "Asclepius", "Bhima"];

    private static readonly string[] ExportFiles =
        ["ArmorDatExport.xml", "Armor2DatExport.xml", "NewArmorExport.xml", "WeaponDatExport.xml", "NewWeaponExport.xml"];

    private static readonly Lazy<List<ExportItem>> Exports = new(() =>
        ExportFiles.SelectMany(f => ExportItemReader.Read(Path.Combine(RepoRoot(), "FFXIGearOptimizer.Data", "data", f))).ToList());

    private async Task<List<GearItem>> AllGear()
    {
        var gear = factory.Services.GetRequiredService<IGearService>();
        var all = new List<GearItem>();
        foreach (var slot in new[] { "main", "ranged", "ammo", "head", "neck", "ear1", "body", "hands", "ring1", "back", "waist", "legs", "feet" })
            all.AddRange(await gear.GetEquipmentBySlot(slot));
        // "sub" adds shields and grips.
        all.AddRange((await gear.GetEquipmentBySlot("sub")).Where(i => GearCompatibility.IsShield(i) || GearCompatibility.IsGrip(i)));
        return all;
    }

    private static GearItem ByName2(List<GearItem> all, string name2) =>
        all.First(i => string.Equals(i.Name2, name2, StringComparison.OrdinalIgnoreCase));

    // The item's JSON: typed properties under their data keys ("DMG", "Accuracy", "Store TP") plus the extension data.
    private static double Get(GearItem item, string key) =>
        System.Text.Json.JsonSerializer.SerializeToNode(item)![key] is JsonValue v && v.TryGetValue<double>(out var d)
            ? d
            : GearStatReader.Get(item, key);

    [Fact]
    [Trait("Category", "Data")]
    public async Task Jse_RouteVariants_HaveTheirAugments()
    {
        var all = await AllGear();
        var asclepius = ByName2(all, "Asclepius");
        var ascC = ByName2(all, "Asclepius R25C");
        Get(ascC, "DT").Should().Be(Get(asclepius, "DT") - 15);
        Get(ascC, "DMG").Should().Be(Get(asclepius, "DMG"));

        var barfawcSub = ByName2(all, "Barfawc (sub)");
        var barfawcA = ByName2(all, "Barfawc R25A");
        Get(barfawcA, "Store TP").Should().Be(25);
        Get(barfawcA, "DMG").Should().Be(Get(barfawcSub, "DMG") + 5).And.Be(137);
        Get(barfawcA, "Double Damage%").Should().Be(50);
        Get(ByName2(all, "Barfawc R25B"), "FUA").Should().Be(50);
        Get(ByName2(all, "Barfawc R25C"), "DA").Should().Be(0, "the route C Double Attack is a song effect");

        foreach (var weapon in new[] { "Aram", "Labraunda", "Sharanga", "Xiucoatl", "Rostam" })
        foreach (var route in new[] { "A", "B", "C" })
            all.Should().Contain(i => i.Name2 == $"{weapon} R25{route}" || (i.Aliases ?? new List<string>()).Contains($"{weapon} R25{route}"),
                $"{weapon} has a route {route} variant");
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task Jse_OneHandedWeapons_HaveOneSubHandOnlyCopy_AndMainHandOnlyRoutes()
    {
        var all = await AllGear();
        foreach (var weapon in OneHandedJse)
        {
            var sub = all.Where(i => i.Name2 == $"{weapon} (sub)").ToList();
            sub.Should().ContainSingle($"{weapon} has one off-hand copy");
            sub[0].SubHandOnly.Should().BeTrue();
            sub[0].MainHandOnly.Should().BeFalse();

            var routes = all.Where(i => SetBonusCatalog.BaseName(i.Name2) == i.Name2
                && (i.Name2.StartsWith($"{weapon} R25") || i.Name2 is "Rostam A" or "Rostam B" && weapon == "Rostam")).ToList();
            routes.Should().HaveCount(3, weapon);
            routes.Should().OnlyContain(r => r.MainHandOnly && !r.SubHandOnly);
        }

        (ByName2(all, "Barfawc (sub)").Aliases ?? []).Should().Contain(["Barfawc R25B (sub)", "Barfawc R25C (sub)"]);
        all.Where(i => i.Name2.StartsWith("Aram R25")).Should().OnlyContain(i => !i.MainHandOnly && !i.SubHandOnly);
        all.Should().NotContain(i => i.Name2 == "Aram (sub)" || i.Name2 == "Sharanga (sub)" || i.Name2 == "Sagitta (sub)");
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task OtherAugmentBatches_AddTheirAugmentsToTheBaseItem()
    {
        var all = await AllGear();
        var sindri = ByName2(all, "Sindri");
        var sindriR15 = ByName2(all, "Sindri R15");
        Get(sindriR15, "Accuracy").Should().Be(Get(sindri, "Accuracy") + 50);
        Get(sindriR15, "DA").Should().Be(Get(sindri, "DA") + 5);

        Get(ByName2(all, "Sworn Crown (R30)"), "Phalanx Received").Should().Be(4);
        Get(ByName2(all, "Indomitable Coat (R30)"), "Blood Pact Damage").Should().Be(12);
        Get(ByName2(all, "Clemency Haramaki (R30)"), "QA").Should().Be(6);
        Get(ByName2(all, "Telopanos Axe (Augmented)"), "Pet Damage%").Should().Be(5);

        var ababinili = ByName2(all, "Ababinili +1");
        Get(ByName2(all, "Ababinili +1 (Augmented)"), "DT").Should().Be(Get(ababinili, "DT") - 10);
        var marin = ByName2(all, "Marin Staff +1");
        var marinAug = ByName2(all, "Marin Staff +1 R15");
        Get(marinAug, "INT").Should().Be(Get(marin, "INT") + 10);
        Get(marinAug, "MND").Should().Be(Get(marin, "MND") + 10);

        var hygieia = ByName2(all, "Hygieia Clogs +1");
        Get(ByName2(all, "Hygieia Clogs +1 (Augmented)"), "Cure Potency").Should().Be(Get(hygieia, "Cure Potency") + 15);
        var emet = ByName2(all, "Emet Harness +1");
        var emetAug = ByName2(all, "Emet Harness +1 (Augmented)");
        foreach (var stat in new[] { "STR", "DEX", "VIT", "AGI", "INT", "MND", "CHR" })
            Get(emetAug, stat).Should().Be(Get(emet, stat) + 10, stat);

        var odnowa = ByName2(all, "Odnowa Earring +1");
        Get(ByName2(all, "Odnowa Earring +1 R15"), "DT").Should().Be(Get(odnowa, "DT") - 3);
        var warder = ByName2(all, "Warder's Charm +1");
        Get(warder, "Absorb Magic Chance").Should().Be(5);
        Get(ByName2(all, "Warder's Charm +1 R15"), "Absorb Magic Chance").Should().Be(5);
    }

    /// <summary>One augmented item per batch: exactly the export base (Unity max once) plus the augment.</summary>
    [Theory]
    [Trait("Category", "Data")]
    [InlineData("Barfawc R25A", "Barfawc", "DMG=5;Store TP=25;Double Damage%=50;HP=0")]
    [InlineData("Minos R15", "Minos", "Accuracy=70;DA=6;Crit Rate=5;Attack=0")]
    [InlineData("Sworn Platemail (R30)", "Sworn Platemail", "Accuracy=30;Magic Accuracy=30;TA=8;Phalanx Received=6")]
    [InlineData("Telopanos Sword (Augmented)", "Telopanos Sword", "DMG=19;Attack=50;HP=150;Accuracy=0")]
    [InlineData("Anathema Harpe +1 (Augmented)", "Anathema Harpe +1", "DMG=20;Accuracy=40;Magic Accuracy=40;Crit Rate=10")]
    [InlineData("Cohort Cloak +1 R15", "Cohort Cloak +1", "Magic Accuracy=100;Magic Attack=100;STR=20;INT=20;CHR=20;HP=0;Defense=0")]
    [InlineData("Odnowa Earring +1 R15", "Odnowa Earring +1", "Defense=30;DT=-3;Accuracy=0;STR=0")]
    [InlineData("Adhemar Jacket +1 (Path A)", "Adhemar Jacket +1", "DEX=12;AGI=12;Accuracy=20;HP=0;Enmity=0;Attack=0")]
    [InlineData("Vanya Hood (Path D)", "Vanya Hood", "MP=50;Fast Cast=10;Gear Haste=2;HP=0;Cure Potency=0")]
    [InlineData("Nyame Helm R30B", "Nyame Helm", "Attack=35;Ranged Attack=35;Accuracy=10;Ranged Accuracy=10;Weapon Skill Damage=11;DA=5;HP=0;DT=0")]
    [InlineData("Mpaca's Gloves R30", "Mpaca's Gloves", "Attack=30;Accuracy=15;Magic Accuracy=15;DEX=5;TA Damage%=10;PDT=0")]
    [InlineData("Samnuha Tights (Best Roll)", "Samnuha Tights", "STR=10;DEX=10;DA=3;TA=3;HP=0")]
    [InlineData("Alaunus's Cape (Cure)", "Alaunus's Cape", "MND=30;Cure Potency=10;Evasion=20;Magic Evasion=20;PDT=-10;Defense=0")]
    [InlineData("Cichol's Mantle (TP)", "Cichol's Mantle", "DEX=20;Accuracy=30;Attack=20;DA=10;DT=-5")]
    [InlineData("Andartia's Mantle (WS AGI Crit, Blade: Hi)", "Andartia's Mantle", "AGI=30;Accuracy=20;Attack=20;Crit Rate=10;PDT=-10;Defense=0")]
    public async Task AugmentedEntry_IsExportBasePlusAugment(string name2, string exportName, string augment)
    {
        var item = ByName2(await AllGear(), name2);
        var baseStats = ExportBase(Exports.Value.First(e => string.Equals(e.Name, exportName, StringComparison.OrdinalIgnoreCase)));

        foreach (var part in augment.Split(';'))
        {
            var (key, value) = (part.Split('=')[0], double.Parse(part.Split('=')[1]));
            Get(item, key).Should().Be(baseStats.GetValueOrDefault(key) + value, $"{name2} {key}");
        }
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task AugmentedCopies_KeepTheBaseItemsRareAndSlotRules()
    {
        var all = await AllGear();
        var ring = ByName2(all, "Gelatinous Ring +1");
        var ringR15 = ByName2(all, "Gelatinous Ring +1 R15");
        GearCompatibility.AreExclusive(ring, ringR15).Should().BeTrue();
        var apeile = ByName2(all, "Apeile Ring +1");
        var apeileAug = ByName2(all, "Apeile Ring +1 (Augmented)");
        apeileAug.Rare.Should().BeTrue();
        GearCompatibility.AreExclusive(apeile, apeileAug).Should().BeTrue("the augmented copy is the same rare ring");
        GearCompatibility.AreExclusive(apeileAug, apeile).Should().BeTrue();

        var mantle = ByName2(all, "Grounded Mantle +1");
        var mantleAug = ByName2(all, "Grounded Mantle +1 (Augmented)");
        mantleAug.Rare.Should().Be(mantle.Rare);

        var lugra = ByName2(all, "Lugra Cloak +1 (Augmented)");
        GearCompatibility.BlocksHead(lugra).Should().BeTrue("an augmented cloak still blocks the head slot");
    }

    // Base stats as the import builds them from the description (conditional lines cut), with the enricher's parsed
    // stats (Unity Ranking at its top value) on top.
    private static readonly Regex Conditional = new(@"(Pet:|Avatar:|Automaton:|Wyvern:|Luopan:|Latent [Ee]ffect:|Dusk to dawn:|Unity [Rr]anking:|Set:|Samba:|Jump:|Additional effect|Occasionally|Converts|Song effects:)");

    private static Dictionary<string, double> ExportBase(ExportItem export)
    {
        var cut = Conditional.Match(export.Description) is { Success: true } m ? export.Description[..m.Index] : export.Description;
        var stats = new Dictionary<string, double>();
        foreach (var (key, node) in MissingGearImporter.BuildItem(export with { Description = cut }, export.Name, []))
            if (node is JsonValue v && v.TryGetValue<int>(out var n) && key != "IconId")
                stats[key] = n;
        foreach (var (key, value) in ItemDescriptionParser.Parse(export.Description).Stats)
            stats[key] = value;
        return stats;
    }

    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "FFXIGearOptimizer.sln"))) return dir.FullName;
        throw new InvalidOperationException("Repository root not found.");
    }
}
