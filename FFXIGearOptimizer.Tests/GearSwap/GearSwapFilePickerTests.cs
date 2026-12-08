using System.Text;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using FFXIGearOptimizer.UI.Shared.Components.GearSwap;
using FFXIGearOptimizer.UI.Shared.Services.GearSwap;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;
using MudBlazor.Services;
using Xunit;

namespace FFXIGearOptimizer.Tests.GearSwap;

public class GearSwapPickReaderTests
{
    /// <summary>An <see cref="IBrowserFile"/> over a byte array. Like the real one, opening a file larger than the allowed size throws.</summary>
    private sealed class FakeBrowserFile(string name, byte[] content) : IBrowserFile
    {
        public FakeBrowserFile(string name, long size) : this(name, new byte[size]) { }

        public FakeBrowserFile(string name, string text) : this(name, Encoding.UTF8.GetBytes(text)) { }

        public string Name => name;
        public DateTimeOffset LastModified => DateTimeOffset.UnixEpoch;
        public long Size => content.LongLength;
        public string ContentType => "";

        public Stream OpenReadStream(long maxAllowedSize = 512000, CancellationToken cancellationToken = default)
        {
            if (Size > maxAllowedSize)
                throw new IOException($"Supplied file with size {Size} bytes exceeds the maximum of {maxAllowedSize} bytes.");
            return new MemoryStream(content, writable: false);
        }
    }

    [Fact]
    public async Task ReadAsync_SkipsOversizedAndNonLua()
    {
        IBrowserFile[] picked =
        [
            new FakeBrowserFile("a.lua", "sets.a={}\n"),
            new FakeBrowserFile("big.lua", PickedFilesGearSwapSource.MaxFileBytes + 1),
            new FakeBrowserFile("n.txt", "not lua"),
        ];

        var (files, skipped) = await GearSwapPickReader.ReadAsync(picked, PickedFilesGearSwapSource.MaxFileBytes);

        files.Select(f => f.Name).Should().Equal("a.lua");
        files[0].Content.Should().Be("sets.a={}\n");
        skipped.Should().Equal("big.lua");
    }

    [Fact]
    public async Task Picker_RendersFilesAndFolderInputs_WebkitdirectoryOnTheFolderInputOnly()
    {
        var gear = new Moq.Mock<FFXIGearOptimizer.Core.Gear.Services.IGearService>();
        var services = new ServiceCollection();
        services.AddMudServices();
        services.AddSingleton<Microsoft.Extensions.Logging.ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton(typeof(Microsoft.Extensions.Logging.ILogger<>), typeof(NullLogger<>));
        services.AddSingleton<IJSRuntime>(new Moq.Mock<IJSRuntime>().Object);
        services.AddSingleton<IGearSwapSource>(new PickedFilesGearSwapSource(
            new FFXIGearOptimizer.Core.GearSwap.Services.GearSwapParser(),
            new FFXIGearOptimizer.Core.GearSwap.Services.GearSwapImportService(gear.Object)));
        await using var sp = services.BuildServiceProvider();
        await using var renderer = new HtmlRenderer(sp, NullLoggerFactory.Instance);

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<GearSwapFilePicker>()).ToHtmlString());

        var inputs = Regex.Matches(html, "<input[^>]*>").Select(m => m.Value).ToList();
        inputs.Should().HaveCount(2);
        inputs.Should().OnlyContain(i => i.Contains("multiple") && i.Contains("type=\"file\""));
        inputs.Count(i => i.Contains("webkitdirectory")).Should().Be(1);
        html.Should().Contain("Choose files…").And.Contain("Choose folder…");
    }

    [Fact]
    public async Task GearSwapPage_PickedFilesMode_OffersPasteBelowThePicker()
    {
        var gear = new Moq.Mock<FFXIGearOptimizer.Core.Gear.Services.IGearService>();
        var folderPicker = new Moq.Mock<FFXIGearOptimizer.UI.Shared.Services.IGearSwapFolderPicker>();
        folderPicker.SetupGet(p => p.SupportsFolderPicker).Returns(false);
        var services = new ServiceCollection();
        services.AddMudServices();
        services.AddSingleton<Microsoft.Extensions.Logging.ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton(typeof(Microsoft.Extensions.Logging.ILogger<>), typeof(NullLogger<>));
        services.AddSingleton<IJSRuntime>(new Moq.Mock<IJSRuntime>().Object);
        services.AddSingleton(folderPicker.Object);
        services.AddSingleton<IGearSwapSource>(new PickedFilesGearSwapSource(
            new FFXIGearOptimizer.Core.GearSwap.Services.GearSwapParser(),
            new FFXIGearOptimizer.Core.GearSwap.Services.GearSwapImportService(gear.Object)));
        await using var sp = services.BuildServiceProvider();
        await using var renderer = new HtmlRenderer(sp, NullLoggerFactory.Instance);

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<FFXIGearOptimizer.UI.Shared.Pages.GearSwap>()).ToHtmlString());

        html.Should().Contain("Load GearSwap Files")
            .And.Contain("Choose or drop your GearSwap .lua files, or paste a file")
            .And.NotContain("Configure GearSwap Folder");
        html.IndexOf("Choose files…", StringComparison.Ordinal).Should().BeGreaterThan(-1);
        html.IndexOf("Paste Lua file contents", StringComparison.Ordinal)
            .Should().BeGreaterThan(html.IndexOf("Choose files…", StringComparison.Ordinal));
        html.Should().Contain("Parse File");
    }

    [Fact]
    public async Task ReadAsync_FileExactlyAtTheLimit_IsRead()
    {
        IBrowserFile[] picked = [new FakeBrowserFile("edge.LUA", 16)];

        var (files, skipped) = await GearSwapPickReader.ReadAsync(picked, 16);

        files.Select(f => f.Name).Should().Equal("edge.LUA");
        skipped.Should().BeEmpty();
    }
}
