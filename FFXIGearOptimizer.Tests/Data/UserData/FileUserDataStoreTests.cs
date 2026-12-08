using AwesomeAssertions;
using FFXIGearOptimizer.Core.Data.UserData;

namespace FFXIGearOptimizer.Tests.Data.UserData;

public class FileUserDataStoreTests : IDisposable
{
    private readonly string _temp = Path.Combine(Path.GetTempPath(), $"ffxigo-userdata-{Guid.NewGuid():N}");
    private readonly string _root;
    private readonly string _legacyDir;

    public FileUserDataStoreTests()
    {
        _root = Path.Combine(_temp, "root");
        _legacyDir = Path.Combine(_temp, "legacy");
        Directory.CreateDirectory(_legacyDir);
    }

    public void Dispose()
    {
        try { if (Directory.Exists(_temp)) Directory.Delete(_temp, recursive: true); } catch { /* best effort */ }
    }

    private FileUserDataStore Store(params LegacyLocation[] legacy) => new(_root, legacy);

    [Fact]
    public async Task FileStore_RoundTrip_AndListKeysByPrefix()
    {
        var store = Store();

        await store.SetAsync("profiles/a", "{\"n\":1}");
        await store.SetAsync("profiles/b", "{\"n\":2}");
        await store.SetAsync("characters", "[]");

        (await store.GetAsync("profiles/a")).Should().Be("{\"n\":1}");
        (await store.GetAsync("profiles/b")).Should().Be("{\"n\":2}");
        (await store.GetAsync("missing")).Should().BeNull();
        File.Exists(Path.Combine(_root, "profiles", "a.json")).Should().BeTrue();
        File.Exists(Path.Combine(_root, "characters.json")).Should().BeTrue();

        var keys = await store.ListKeysAsync("profiles/");
        keys.Should().BeEquivalentTo(["profiles/a", "profiles/b"]);

        await store.DeleteAsync("profiles/a");
        (await store.GetAsync("profiles/a")).Should().BeNull();
        (await store.ListKeysAsync("profiles/")).Should().BeEquivalentTo(["profiles/b"]);
    }

    [Fact]
    public async Task FileStore_WriteIsAtomic_OldFileSurvivesFailedWrite()
    {
        var store = Store();
        await store.SetAsync("characters", "old");

        store.AfterTempFileWritten = _ => throw new IOException("simulated crash after temp write");

        var act = () => store.SetAsync("characters", "new");
        await act.Should().ThrowAsync<UserDataStoreException>();

        store.AfterTempFileWritten = null;
        (await store.GetAsync("characters")).Should().Be("old");
        Directory.GetFiles(_root).Select(Path.GetFileName).Should().BeEquivalentTo(["characters.json"]);
    }

    [Fact]
    public async Task FileStore_ImportsLegacyKey_Once_AndLeavesLegacyFile()
    {
        var legacyFile = Path.Combine(_legacyDir, "characters.json");
        await File.WriteAllTextAsync(legacyFile, "[{\"Name\":\"Old\"}]");
        var store = Store(new LegacyLocation("characters", legacyFile));

        (await store.GetAsync("characters")).Should().Be("[{\"Name\":\"Old\"}]");

        File.Exists(Path.Combine(_root, "characters.json")).Should().BeTrue();
        File.ReadAllText(Path.Combine(_root, "characters.json")).Should().Be("[{\"Name\":\"Old\"}]");
        File.Exists(legacyFile).Should().BeTrue();

        // Once: deleting the imported value must not resurrect it from the legacy file,
        // even through a fresh store instance (a restart).
        await store.DeleteAsync("characters");
        (await store.GetAsync("characters")).Should().BeNull();
        (await Store(new LegacyLocation("characters", legacyFile)).GetAsync("characters")).Should().BeNull();
        File.Exists(legacyFile).Should().BeTrue();
    }

    [Fact]
    public async Task FileStore_ImportsLegacyProfilesFolder_OnListKeys()
    {
        var legacyProfiles = Path.Combine(_legacyDir, "profiles");
        Directory.CreateDirectory(legacyProfiles);
        await File.WriteAllTextAsync(Path.Combine(legacyProfiles, "war.json"), "{\"MainJob\":\"war\"}");
        await File.WriteAllTextAsync(Path.Combine(legacyProfiles, "sam.json"), "{\"MainJob\":\"sam\"}");
        var store = Store(new LegacyLocation("profiles/", legacyProfiles));

        var keys = await store.ListKeysAsync("profiles/");

        keys.Should().BeEquivalentTo(["profiles/war", "profiles/sam"]);
        File.Exists(Path.Combine(_root, "profiles", "war.json")).Should().BeTrue();
        (await store.GetAsync("profiles/sam")).Should().Be("{\"MainJob\":\"sam\"}");
        File.Exists(Path.Combine(legacyProfiles, "war.json")).Should().BeTrue();
        File.Exists(Path.Combine(legacyProfiles, "sam.json")).Should().BeTrue();
    }

    [Fact]
    public async Task FileStore_ImportsLegacyProfile_OnGet()
    {
        var legacyProfiles = Path.Combine(_legacyDir, "profiles");
        Directory.CreateDirectory(legacyProfiles);
        await File.WriteAllTextAsync(Path.Combine(legacyProfiles, "war.json"), "{\"MainJob\":\"war\"}");
        var store = Store(new LegacyLocation("profiles/", legacyProfiles));

        (await store.GetAsync("profiles/war")).Should().Be("{\"MainJob\":\"war\"}");
        File.Exists(Path.Combine(_root, "profiles", "war.json")).Should().BeTrue();
    }

    [Fact]
    public async Task FileStore_NewValueWins_OverLegacy()
    {
        var legacyFile = Path.Combine(_legacyDir, "user-settings.json");
        await File.WriteAllTextAsync(legacyFile, "{\"GearSwapFolder\":\"legacy\"}");
        var store = Store(new LegacyLocation("settings", legacyFile));

        await store.SetAsync("settings", "{\"GearSwapFolder\":\"new\"}");

        (await store.GetAsync("settings")).Should().Be("{\"GearSwapFolder\":\"new\"}");
        File.ReadAllText(legacyFile).Should().Be("{\"GearSwapFolder\":\"legacy\"}");
    }

    [Theory]
    [InlineData("con")]
    [InlineData("profiles/NUL")]
    [InlineData("profiles/com1")]
    [InlineData("LPT9")]
    [InlineData("aux.backup")]
    [InlineData("prn/x")]
    public async Task FileStore_RejectsWindowsReservedDeviceNames(string key)
    {
        var act = () => Store().SetAsync(key, "{}");
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task FileStore_ListKeys_OnlyEnumeratesFolderOfPrefix()
    {
        var store = Store();
        await store.SetAsync("profiles/a", "{}");
        await store.SetAsync("other/deep/b", "{}");
        await store.SetAsync("characters", "[]");

        (await store.ListKeysAsync("profiles/")).Should().Equal("profiles/a");
        (await store.ListKeysAsync("missing/")).Should().BeEmpty();
        (await store.ListKeysAsync("")).Should().Equal("characters", "other/deep/b", "profiles/a");
    }

    [Theory]
    [InlineData("")]
    [InlineData("../escape")]
    [InlineData("profiles/../../escape")]
    [InlineData("C:/abs")]
    public async Task FileStore_RejectsUnsafeKeys(string key)
    {
        var act = () => Store().SetAsync(key, "{}");
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task InMemoryStore_RoundTrip_AndListKeysByPrefix()
    {
        var store = new InMemoryUserDataStore();
        await store.SetAsync("profiles/a", "1");
        await store.SetAsync("profiles/b", "2");
        await store.SetAsync("characters", "[]");

        (await store.GetAsync("profiles/a")).Should().Be("1");
        (await store.ListKeysAsync("profiles/")).Should().BeEquivalentTo(["profiles/a", "profiles/b"]);
        await store.DeleteAsync("profiles/a");
        (await store.GetAsync("profiles/a")).Should().BeNull();
    }
}
