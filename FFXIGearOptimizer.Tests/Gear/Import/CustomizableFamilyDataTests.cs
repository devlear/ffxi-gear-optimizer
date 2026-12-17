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

public class CustomizableFamilyDataTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly string[] ExportFiles =
        ["ArmorDatExport.xml", "Armor2DatExport.xml", "NewArmorExport.xml", "WeaponDatExport.xml", "NewWeaponExport.xml"];

    private static readonly Lazy<List<ExportItem>> Exports = new(() =>
        ExportFiles.SelectMany(f => ExportItemReader.Read(Path.Combine(RepoRoot(), "FFXIGearOptimizer.Data", "data", f))).ToList());

    private static readonly Regex Conditional = new(@"(All Jumps:|Pet:|Avatar:|Automaton:|Wyvern:|Luopan:|Latent [Ee]ffect:|Dusk to dawn:|Unity [Rr]anking:|Set:|Samba:|Jump:|Additional effect|Occasionally|Converts|Song effects:)");

    private async Task<List<GearItem>> AllGear()
    {
        var gear = factory.Services.GetRequiredService<IGearService>();
        var all = new List<GearItem>();
        foreach (var slot in new[] { "main", "ranged", "ammo", "head", "neck", "ear1", "body", "hands", "ring1", "back", "waist", "legs", "feet" })
            all.AddRange(await gear.GetEquipmentBySlot(slot));
        return all;
    }

    private static double Get(GearItem item, string key) =>
        System.Text.Json.JsonSerializer.SerializeToNode(item)![key] is JsonValue v && v.TryGetValue<double>(out var d)
            ? d
            : GearStatReader.Get(item, key);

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

    [Fact]
    [Trait("Category", "Data")]
    public async Task EveryFamilyPiece_HasPlainEntryEqualToExportBase()
    {
        var all = await AllGear();
        var problems = new List<string>();
        foreach (var piece in CustomizableFamilies.Pieces)
        {
            var item = all.FirstOrDefault(i => string.Equals(i.Name2, piece, StringComparison.OrdinalIgnoreCase))
                ?? all.FirstOrDefault(i => string.IsNullOrEmpty(i.Name2) && string.Equals(i.Name, piece, StringComparison.OrdinalIgnoreCase));
            if (item is null)
            {
                problems.Add($"{piece}: no plain entry");
                continue;
            }

            var export = Exports.Value.FirstOrDefault(e => string.Equals(e.Name, piece, StringComparison.OrdinalIgnoreCase)
                || string.Equals(e.LogNameSingular, piece, StringComparison.OrdinalIgnoreCase));
            if (export is null)
            {
                problems.Add($"{piece}: not in the export");
                continue;
            }

            foreach (var (key, value) in ExportBase(export))
                if (Get(item, key) != value)
                    problems.Add($"{piece} {key}: entry {Get(item, key)}, export {value}");
        }

        string.Join("\n", problems).Should().BeEmpty();
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task MerlinicDastanas_PlainEntry_HasNoAvatarEnmity()
    {
        var all = await AllGear();
        var item = all.Single(i => string.Equals(i.Name2, "Merlinic Dastanas", StringComparison.OrdinalIgnoreCase));

        GearStatReader.Get(item, "Enmity").Should().Be(0);
    }

    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "FFXIGearOptimizer.sln"))) return dir.FullName;
        throw new InvalidOperationException("Repository root not found.");
    }
}
