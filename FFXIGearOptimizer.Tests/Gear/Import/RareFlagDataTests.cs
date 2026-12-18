using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Gear.Import;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace FFXIGearOptimizer.Tests.Gear.Import;

public class RareFlagDataTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private const int RareFlag = 0x8000;

    private static readonly string[] ExportFiles =
        ["ArmorDatExport.xml", "Armor2DatExport.xml", "NewArmorExport.xml", "WeaponDatExport.xml", "NewWeaponExport.xml"];

    private async Task<List<GearItem>> Accessories()
    {
        var gear = factory.Services.GetRequiredService<IGearService>();
        return [.. await gear.GetEquipmentBySlot("ring1"), .. await gear.GetEquipmentBySlot("ear1"), .. await gear.GetEquipmentBySlot("main")];
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task RingsEarringsAndWeapons_AreRare_ExactlyWhenTheGameSaysSo()
    {
        var flags = ExportFiles
            .SelectMany(f => ExportItemReader.Read(Path.Combine(RepoRoot(), "FFXIGearOptimizer.Data", "data", f)))
            .Where(e => int.TryParse(e.Id, out _) && e.Flags != null)
            .GroupBy(e => int.Parse(e.Id!))
            .ToDictionary(g => g.Key, g => int.Parse(g.First().Flags!, System.Globalization.NumberStyles.HexNumber));

        var wrong = (await Accessories())
            .Where(i => flags.TryGetValue(i.IconId, out var f) && i.Rare != ((f & RareFlag) != 0))
            .Select(i => i.Name2 ?? i.Name)
            .ToList();

        wrong.Should().BeEmpty();
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task ChirichRingPlusOne_IsNotRare()
    {
        (await Accessories()).Where(i => i.Name == "Chirich Ring +1").Should().AllSatisfy(i => i.Rare.Should().BeFalse());
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task MalignanceSword_IsRare_SoItCannotBeInBothHands()
    {
        var sword = (await Accessories()).First(i => i.Name == "Malignance Sword");
        sword.Rare.Should().BeTrue();
        FFXIGearOptimizer.Core.Gear.GearCompatibility.AreExclusive(sword, sword with { Name2 = "Malignance Sword (sub)" }).Should().BeTrue();
    }

    [Theory]
    [Trait("Category", "Data")]
    [InlineData("Varar Ring", 7, 5, 3)]
    [InlineData("Varar Ring +1", 10, 6, 4)]
    public async Task VararRing_GivesThePetItsStats(string name, int acc, int storeTp, int bloodPact)
    {
        var ring = (await Accessories()).Single(i => i.Name == name);
        GearStatReader.Get(ring, "Accuracy").Should().Be(acc);
        GearStatReader.Get(ring, "Pet Accuracy").Should().Be(acc);
        GearStatReader.Get(ring, "Pet Ranged Accuracy").Should().Be(acc);
        GearStatReader.Get(ring, "Pet Store TP").Should().Be(storeTp);
        GearStatReader.Get(ring, "Blood Pact Damage").Should().Be(bloodPact);
        GearStatReader.Get(ring, "Ranged Accuracy").Should().Be(0);
        GearStatReader.Get(ring, "Store TP").Should().Be(0);
    }

    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "FFXIGearOptimizer.sln"))) return dir.FullName;
        throw new InvalidOperationException("Repository root not found.");
    }
}
