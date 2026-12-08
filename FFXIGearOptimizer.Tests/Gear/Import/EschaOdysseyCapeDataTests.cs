using System.Text.Json.Nodes;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace FFXIGearOptimizer.Tests.Gear.Import;

/// <summary>
/// Escha path variants, Odyssey rank variants, Sinister Reign best rolls and Ambuscade cape builds in
/// gear_overrides.json, plus the Escha +1 set bonus tiers. The exact base + augment formula is checked in
/// <see cref="AugmentVariantDataTests.AugmentedEntry_IsExportBasePlusAugment"/>.
/// </summary>
public class EschaOdysseyCapeDataTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly string[] Capes =
        ["Cichol's Mantle", "Segomo's Mantle", "Alaunus's Cape", "Taranus's Cape", "Sucellos's Cape", "Toutatis's Cape",
         "Rudianos's Mantle", "Ankou's Mantle", "Artio's Mantle", "Intarabus's Cape", "Belenus's Cape", "Smertrios's Mantle",
         "Andartia's Mantle", "Brigantia's Mantle", "Campestres's Cape", "Rosmerta's Cape", "Camulus's Mantle",
         "Visucius's Mantle", "Senuna's Mantle", "Lugh's Cape", "Nantosuelta's Cape", "Ogma's Cape"];

    private async Task<List<GearItem>> AllGear()
    {
        var gear = factory.Services.GetRequiredService<IGearService>();
        var all = new List<GearItem>();
        foreach (var slot in new[] { "main", "ranged", "ammo", "head", "neck", "ear1", "body", "hands", "ring1", "back", "waist", "legs", "feet" })
            all.AddRange(await gear.GetEquipmentBySlot(slot));
        all.AddRange((await gear.GetEquipmentBySlot("sub")).Where(i => GearCompatibility.IsShield(i) || GearCompatibility.IsGrip(i)));
        return all;
    }

    private static GearItem ByName2(List<GearItem> all, string name2) =>
        all.First(i => string.Equals(i.Name2, name2, StringComparison.OrdinalIgnoreCase));

    private static double Get(GearItem item, string key) =>
        System.Text.Json.JsonSerializer.SerializeToNode(item)![key] is JsonValue v && v.TryGetValue<double>(out var d)
            ? d
            : GearStatReader.Get(item, key);

    [Fact]
    [Trait("Category", "Data")]
    public async Task EschaItems_HaveFourPaths_AndOldAugmentedEntriesBecameTheirPath()
    {
        var all = await AllGear();
        foreach (var item in new[] { "Ryuo Somen +1", "Adhemar Jacket +1", "Kali", "Vanya Hood", "Nibiru Faussar", "Souveran Cuirass" })
        foreach (var path in new[] { "A", "B", "C", "D" })
            all.Should().ContainSingle(i => i.Name2 == $"{item} (Path {path})", $"{item} path {path}");

        // The older data's augmented entries are now the path variants, answering to their old names; a true base exists.
        var jacketA = ByName2(all, "Adhemar Jacket +1 (Path A)");
        (jacketA.Aliases ?? []).Should().Contain("Adhemar Jacket +1 A");
        all.Should().ContainSingle(i => i.Name2 == "Adhemar Jacket +1");
        all.Should().NotContain(i => i.Name2 == "Adhemar Jacket +1 A" || i.Name2 == "MalevolenceB");
        Get(jacketA, "DEX").Should().Be(Get(ByName2(all, "Adhemar Jacket +1"), "DEX") + 12);
        (ByName2(all, "Carmine Scale Mail +1 (Path D)").Aliases ?? []).Should().Contain("Carmine Scale Mail +1 R15");

        // Pet stats are pet keys, never the player's.
        var rao = ByName2(all, "Rao Sune-Ate +1 (Path C)");
        Get(rao, "Pet HP").Should().Be(125);
        Get(rao, "HP").Should().Be(Get(ByName2(all, "Rao Sune-Ate +1"), "HP"));
        var despair = ByName2(all, "Despair Helm");
        Get(despair, "Ranged Attack").Should().Be(0, "Despair Helm's Ranged Attack+20 is the pet's");
        Get(despair, "Pet Ranged Attack").Should().Be(20);
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task EschaSetBonus_CountsPathVariantsAsTheirPiece()
    {
        var catalog = factory.Services.GetRequiredService<ISetBonusService>().Catalog;
        catalog.BonusFor(["Ryuo Somen +1 (Path A)"]).Should().BeNull("one piece gives nothing");
        catalog.BonusFor(["Ryuo Somen +1 (Path A)", "Ryuo Domaru +1 (Path C)"])!["Attack"].Should().Be(20);
        catalog.BonusFor(["Ryuo Somen +1", "Ryuo Domaru +1 (Path B)", "Ryuo Tekko +1 (Path D)"])!["Attack"].Should().Be(30);
        catalog.BonusFor(["Ryuo Somen +1", "Ryuo Domaru +1", "Ryuo Tekko +1", "Ryuo Hakama +1"])!["Attack"].Should().Be(40);
        catalog.BonusFor(["Ryuo Somen +1", "Ryuo Domaru +1", "Ryuo Tekko +1", "Ryuo Hakama +1", "Ryuo Sune-Ate +1 (Path A)"])!["Attack"].Should().Be(50);
        catalog.BonusFor(["Ryuo Somen", "Ryuo Domaru"]).Should().BeNull("the bonus is for the +1 set only");
        catalog.BonusFor(["Souveran Schaller +1", "Souveran Cuirass +1 (Path C)"])!["DT"].Should().Be(-4);
    }

    [Theory]
    [Trait("Category", "Data")]
    // Values the older gear data and the research agree on (augment over the R0 / base entry).
    [InlineData("Mpaca's Gloves R30", "Mpaca's Gloves", "Attack=30;Accuracy=15;Magic Accuracy=15;DEX=5")]
    [InlineData("Nyame Helm R25A", "Nyame Helm", "Accuracy=25;Ranged Accuracy=25;Magic Accuracy=25")]
    [InlineData("Nyame Mail R30C", "Nyame Mail", "Magic Attack=35;Magic Damage=40;Magic Burst Damage II=7;INT=10;MND=10;CHR=10")]
    [InlineData("Sakpata's Breastplate R30", "Sakpata's Breastplate", "Attack=30;Accuracy=15;Magic Accuracy=15;Crit Rate=5")]
    [InlineData("Bunzi's Chopper R25", "Bunzi's Chopper R0", "DMG=24;Attack=40;Accuracy=10;STR=3;VIT=3")]
    [InlineData("Gekkei R30", "Gekkei R0", "DMG=24;Attack=45;Accuracy=15;STR=5")]
    [InlineData("Bunzi's Rod R30", "Bunzi's Rod R0", "DMG=11;Magic Attack=30;Accuracy=15;Enmity=-5")]
    public async Task OdysseyRanks_MatchTheAgreedAugments(string name2, string baseName2, string augment)
    {
        var all = await AllGear();
        var item = ByName2(all, name2);
        var baseItem = ByName2(all, baseName2);
        foreach (var part in augment.Split(';'))
        {
            var (key, value) = (part.Split('=')[0], double.Parse(part.Split('=')[1]));
            Get(item, key).Should().Be(Get(baseItem, key) + value, $"{name2} {key}");
        }
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task OdysseyDisputedRanks_AreNotAdded()
    {
        var all = await AllGear();
        foreach (var name in new[] { "Nyame Flanchard R15B", "Nyame Sollerets R15B", "Gleti's Boots R30", "Mpaca's Hose R15" })
            all.Should().NotContain(i => i.Name2 == name, $"{name}: the older gear data and the research disagree");
        all.Should().Contain(i => i.Name2 == "Mpaca's Hose R30");
        Get(ByName2(all, "Bunzi's Rod R0"), "DMG").Should().Be(144, "the export's base DMG; the older R0 entry had the R15 +8");
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task SinisterReign_BestRolls_AndAlreadyAugmentedEntries()
    {
        var all = await AllGear();
        all.Count(i => i.Name2.EndsWith(" (Best Roll)")).Should().Be(37);
        var tam = ByName2(all, "Dampening Tam");
        var tamBest = ByName2(all, "Dampening Tam (Best Roll)");
        Get(tamBest, "DEX").Should().Be(Get(tam, "DEX") + 10);
        Get(tamBest, "QA").Should().Be(3);
        Get(tam, "QA").Should().Be(0, "the true base has no augment");
        var mal = ByName2(all, "Malevolence (Augmented)");
        (mal.Aliases ?? []).Should().Contain(["MalevolenceA", "MalevolenceB"]);
        Get(ByName2(all, "Malevolence (Best Roll)"), "Fast Cast").Should().Be(5);
        Get(ByName2(all, "Enticer's Pants (Best Roll)"), "Pet Accuracy").Should().Be(15);
        Get(ByName2(all, "Enticer's Pants (Best Roll)"), "Accuracy").Should().Be(0);
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task CapeBuilds_ShareTheirCapesBaseName()
    {
        var all = await AllGear();
        var builds = all.Where(i => Capes.Any(c => i.Name2.StartsWith(c + " (", StringComparison.Ordinal))).ToList();
        builds.Should().HaveCount(123);
        foreach (var build in builds)
        {
            var cape = Capes.First(c => build.Name2.StartsWith(c + " (", StringComparison.Ordinal));
            SetBonusCatalog.BaseName(build.Name).Should().Be(cape, $"{build.Name2} counts as {cape}");
            GearCompatibility.AreExclusive(build, ByName2(all, cape)).Should().Be(GearCompatibility.IsRare(ByName2(all, cape)));
        }
        foreach (var cape in Capes)
            all.Should().ContainSingle(i => i.Name2 == cape, $"{cape} has a true base entry");
        (ByName2(all, "Andartia's Mantle (WS AGI Crit, Blade: Hi)").Aliases ?? []).Should().Contain("Andartia's Mantle AGI Crit Rate");
        Get(ByName2(all, "Campestres's Cape (BP Magical)"), "Pet Magic Accuracy").Should().Be(20, "pet options are pet keys");
        Get(ByName2(all, "Campestres's Cape (BP Magical)"), "Magic Accuracy").Should().Be(0);
    }
}
