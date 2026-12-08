using AwesomeAssertions;
using FFXIGearOptimizer.Core.Data.StaticData;

namespace FFXIGearOptimizer.Tests.Data.StaticData;

public class StaticDataStoreTests
{
    private sealed class FakeSource(Func<string, string>? read = null, ISet<string>? missing = null) : IStaticDataSource
    {
        public readonly System.Collections.Concurrent.ConcurrentDictionary<string, int> Calls = new();

        public async Task<string> ReadTextAsync(string relativePath, CancellationToken ct = default)
        {
            Calls.AddOrUpdate(relativePath, 1, (_, n) => n + 1);
            await Task.Yield();
            if (missing?.Contains(relativePath) == true) throw new FileNotFoundException(relativePath);
            return read?.Invoke(relativePath) ?? "x:" + relativePath;
        }
    }

    [Fact]
    public async Task EnsureLoaded_LoadsEveryManifestFile_FromFakeSource()
    {
        var store = new StaticDataStore();
        await store.EnsureLoadedAsync(new FakeSource());

        store.IsLoaded.Should().BeTrue();
        foreach (var f in StaticDataManifest.Files)
            store.GetText(f.Path).Should().Be("x:" + f.Path);
    }

    [Fact]
    public async Task EnsureLoaded_MissingRequired_ThrowsNamingFile()
    {
        var store = new StaticDataStore();
        var act = () => store.EnsureLoadedAsync(new FakeSource(missing: new HashSet<string> { "data/jobs.json" }));

        (await act.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("data/jobs.json");
        store.IsLoaded.Should().BeFalse();
    }

    [Fact]
    public async Task EnsureLoaded_ConcurrentCalls_LoadOnce()
    {
        var store = new StaticDataStore();
        var source = new FakeSource();
        await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => Task.Run(() => store.EnsureLoadedAsync(source))));

        source.Calls.Keys.Should().BeEquivalentTo(StaticDataManifest.Files.Select(f => f.Path));
        source.Calls.Values.Should().OnlyContain(n => n == 1);
    }

    [Fact]
    public async Task EnsureLoaded_AfterFailure_CanRetry()
    {
        var store = new StaticDataStore();
        var failing = new FakeSource(missing: new HashSet<string> { "data/jobs.json" });
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.EnsureLoadedAsync(failing));

        await store.EnsureLoadedAsync(new FakeSource());
        store.IsLoaded.Should().BeTrue();
    }

    [Fact]
    public void GetText_BeforeLoad_Throws()
    {
        var store = new StaticDataStore();
        store.Invoking(s => s.GetText("data/jobs.json")).Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void GetText_Absent_ThrowsKeyNotFoundNamingPath()
    {
        var store = StaticDataStore.FromDictionary(new Dictionary<string, string>());
        store.Invoking(s => s.GetText("data/nope.json")).Should().Throw<KeyNotFoundException>().WithMessage("*data/nope.json*");
    }

    [Fact]
    public void FromDictionary_IsLoaded()
    {
        var store = StaticDataStore.FromDictionary(new Dictionary<string, string> { ["a"] = "b" });
        store.IsLoaded.Should().BeTrue();
        store.GetText("a").Should().Be("b");
    }
}
