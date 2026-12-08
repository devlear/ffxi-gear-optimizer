using AwesomeAssertions;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.GearSwap.Services;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.UI.Shared.Services.GearSwap;
using Moq;
using Xunit;

namespace FFXIGearOptimizer.Tests.GearSwap;

public class PickedFilesGearSwapSourceTests
{
    private const string Idle = "sets.idle = { head=\"Nyame Helm\" }";

    private static PickedFilesGearSwapSource CreateSource()
    {
        var gear = new Mock<IGearService>();
        gear.Setup(g => g.GetAllEquipment()).ReturnsAsync(Array.Empty<GearItem>());
        return new PickedFilesGearSwapSource(new GearSwapParser(), new GearSwapImportService(gear.Object));
    }

    [Fact]
    public async Task SetPickedFiles_KeepsLuaOnly_DisambiguatesDuplicates()
    {
        var source = CreateSource();

        source.SetPickedFiles(
        [
            new("Staesse_WHM.lua", Idle),
            new("staesse_whm.lua", "sets.idle = { head=\"Other Helm\" }"),
            new("notes.txt", "x"),
            new("X.LUA", Idle),
        ]);

        (await source.ListFilesAsync()).Should().Equal("Staesse_WHM.lua", "staesse_whm (2).lua", "X.LUA");
        source.Count.Should().Be(3);
        var second = await source.ReadFileAsync("staesse_whm (2).lua");
        second!.Sets.Single().Slots["head"]!.ItemName.Should().Be("Other Helm");
    }

    [Fact]
    public async Task ReadFileAsync_ParsesPickedContent()
    {
        var source = CreateSource();
        source.SetPickedFiles([new("Test_WHM.lua", Idle)]);

        var file = await source.ReadFileAsync("Test_WHM.lua");

        file!.Sets.Should().ContainSingle().Which.Slots["head"]!.ItemName.Should().Be("Nyame Helm");
    }

    [Fact]
    public async Task ReadFileAsync_Unknown_ReturnsNull()
    {
        var source = CreateSource();

        (await source.ReadFileAsync("nope.lua")).Should().BeNull();
    }

    [Fact]
    public async Task ReadFileAsync_BadContent_YieldsNoSets_OthersStillRead()
    {
        var source = CreateSource();
        source.SetPickedFiles([new("Bad_WHM.lua", "this is not lua {{{ sets.idle = {"), new("Good_WHM.lua", Idle)]);

        var bad = await source.ReadFileAsync("Bad_WHM.lua");
        var good = await source.ReadFileAsync("Good_WHM.lua");

        bad!.Sets.Should().BeEmpty();
        good!.Sets.Should().ContainSingle();
    }

    [Fact]
    public async Task Mode_IsPickedFiles_DefaultFolderNull()
    {
        var source = CreateSource();

        source.Mode.Should().Be(GearSwapSourceMode.PickedFiles);
        (await source.GetDefaultFolderAsync()).Should().BeNull();
    }

    [Fact]
    public async Task SetDefaultFolderAsync_NotSupported()
    {
        var act = () => CreateSource().SetDefaultFolderAsync("C:\\x");

        await act.Should().ThrowAsync<NotSupportedException>();
    }

    [Fact]
    public void FilesForCharacter_MatchesNamePrefix()
    {
        var names = new[] { "Staesse_WHM.lua", "Staesse_BLM (2).lua", "Other_WHM.lua", "Staesse.lua" };

        GearSwapFiles.FilesForCharacter(names, "Staesse").Should().Equal("Staesse_WHM.lua", "Staesse_BLM (2).lua");
    }
}
