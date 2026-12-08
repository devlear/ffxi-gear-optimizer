using AwesomeAssertions;
using FFXIGearOptimizer.Core.Data.UserData;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.GearSwap.Services;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.Settings;
using FFXIGearOptimizer.UI.Shared.Services.GearSwap;
using Moq;
using Xunit;

namespace FFXIGearOptimizer.Tests.GearSwap;

public class FolderGearSwapSourceTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("gsfolder").FullName;

    public void Dispose() => Directory.Delete(_dir, true);

    private static FolderGearSwapSource CreateSource()
    {
        var gear = new Mock<IGearService>();
        gear.Setup(g => g.GetAllEquipment()).ReturnsAsync(Array.Empty<GearItem>());
        return new FolderGearSwapSource(
            new AppSettingsService(new InMemoryUserDataStore()), new GearSwapParser(), new GearSwapImportService(gear.Object));
    }

    [Fact]
    public async Task ListFilesAsync_ReturnsLuaNamesSorted()
    {
        File.WriteAllText(Path.Combine(_dir, "b.lua"), "");
        File.WriteAllText(Path.Combine(_dir, "A.lua"), "");
        File.WriteAllText(Path.Combine(_dir, "x.txt"), "");

        var names = await CreateSource().ListFilesAsync(_dir);

        names.Should().Equal("A.lua", "b.lua");
    }

    [Fact]
    public async Task ReadFileAsync_PathEscape_Throws()
    {
        var act = () => CreateSource().ReadFileAsync("..\\evil.lua", _dir);

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task ReadFileAsync_Missing_ReturnsNull()
    {
        var file = await CreateSource().ReadFileAsync("missing.lua", _dir);

        file.Should().BeNull();
    }

    [Fact]
    public async Task ReadFileAsync_ParsesFile()
    {
        File.WriteAllText(Path.Combine(_dir, "Test_WHM.lua"), "sets.idle = { head=\"Nyame Helm\" }");

        var file = await CreateSource().ReadFileAsync("Test_WHM.lua", _dir);

        file!.Sets.Should().ContainSingle().Which.Slots["head"]!.ItemName.Should().Be("Nyame Helm");
    }

    [Fact]
    public async Task SetDefaultFolderAsync_MissingFolder_Throws()
    {
        var act = () => CreateSource().SetDefaultFolderAsync(Path.Combine(_dir, "nope"));

        await act.Should().ThrowAsync<DirectoryNotFoundException>();
    }

    [Fact]
    public async Task GetDefaultFolderAsync_RoundTrips()
    {
        var source = CreateSource();

        await source.SetDefaultFolderAsync(_dir);

        (await source.GetDefaultFolderAsync()).Should().Be(_dir);
    }
}
