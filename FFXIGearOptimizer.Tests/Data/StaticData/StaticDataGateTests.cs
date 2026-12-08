using AwesomeAssertions;
using FFXIGearOptimizer.Core.Data.StaticData;
using FFXIGearOptimizer.UI.Shared.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Web.HtmlRendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace FFXIGearOptimizer.Tests.Data.StaticData;

public class StaticDataGateTests
{
    private const string Child = "<p>child-content</p>";

    /// <summary>Returns "x:&lt;path&gt;" for every file once released; files in <c>missing</c> are not found.</summary>
    private sealed class GatedSource(ISet<string>? missing = null) : IStaticDataSource
    {
        public readonly TaskCompletionSource Release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int Reads;

        public async Task<string> ReadTextAsync(string relativePath, CancellationToken ct = default)
        {
            Interlocked.Increment(ref Reads);
            await Release.Task.ConfigureAwait(false);
            if (missing?.Contains(relativePath) == true) throw new FileNotFoundException(relativePath);
            return "x:" + relativePath;
        }
    }

    private static (HtmlRenderer Renderer, ServiceProvider Services) CreateRenderer(StaticDataStore store, IStaticDataSource? source)
    {
        var services = new ServiceCollection();
        services.AddSingleton(store);
        if (source is not null) services.AddSingleton(source);
        var sp = services.BuildServiceProvider();
        return (new HtmlRenderer(sp, NullLoggerFactory.Instance), sp);
    }

    private static ParameterView Params() => ParameterView.FromDictionary(new Dictionary<string, object?>
    {
        [nameof(StaticDataGate.ChildContent)] = (RenderFragment)(b => b.AddMarkupContent(0, Child)),
    });

    [Fact]
    public async Task AlreadyLoaded_RendersChildrenOnFirstRender_WithoutReadingTheSource()
    {
        var store = StaticDataStore.FromDictionary(new Dictionary<string, string>());
        var source = new GatedSource();
        var (renderer, sp) = CreateRenderer(store, source);
        await using var _ = sp;
        await using var __ = renderer;

        var html = await renderer.Dispatcher.InvokeAsync(() =>
            renderer.BeginRenderingComponent<StaticDataGate>(Params()).ToHtmlString());

        html.Should().Contain(Child).And.NotContain("Loading data");
        source.Reads.Should().Be(0);
    }

    [Fact]
    public async Task AlreadyLoaded_DoesNotNeedASourceRegistered()
    {
        var store = StaticDataStore.FromDictionary(new Dictionary<string, string>());
        var (renderer, sp) = CreateRenderer(store, source: null);
        await using var _ = sp;
        await using var __ = renderer;

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<StaticDataGate>(Params())).ToHtmlString());

        html.Should().Contain(Child);
    }

    [Fact]
    public async Task NotLoaded_ShowsLoading_ThenChildrenOnceLoaded()
    {
        var store = new StaticDataStore();
        var source = new GatedSource();
        var (renderer, sp) = CreateRenderer(store, source);
        await using var _ = sp;
        await using var __ = renderer;

        var root = await renderer.Dispatcher.InvokeAsync(() => renderer.BeginRenderingComponent<StaticDataGate>(Params()));
        var first = await renderer.Dispatcher.InvokeAsync(root.ToHtmlString);
        first.Should().Contain("Loading data").And.NotContain(Child);

        source.Release.SetResult();
        await root.QuiescenceTask;

        var after = await renderer.Dispatcher.InvokeAsync(root.ToHtmlString);
        after.Should().Contain(Child).And.NotContain("Loading data");
        store.IsLoaded.Should().BeTrue();
    }

    [Fact]
    public async Task LoadFails_ShowsErrorNamingMissingFiles_AndNoChildren()
    {
        var store = new StaticDataStore();
        var source = new GatedSource(missing: new HashSet<string> { "data/jobs.json", "engine/traits.json" });
        source.Release.SetResult();
        var (renderer, sp) = CreateRenderer(store, source);
        await using var _ = sp;
        await using var __ = renderer;

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<StaticDataGate>(Params())).ToHtmlString());

        html.Should().Contain("data/jobs.json").And.Contain("engine/traits.json")
            .And.NotContain(Child).And.NotContain("Loading data");
    }
}
