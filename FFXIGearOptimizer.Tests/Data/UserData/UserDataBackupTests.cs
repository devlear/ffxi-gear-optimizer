using System.Text.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Data;
using FFXIGearOptimizer.Core.Data.UserData;
using FFXIGearOptimizer.Core.GearSets.Saved;
using FFXIGearOptimizer.Core.PlayerConfig;

namespace FFXIGearOptimizer.Tests.Data.UserData;

public class UserDataBackupTests
{
    private static readonly DateTimeOffset ExportTime = new(2026, 12, 9, 20, 0, 0, TimeSpan.Zero);

    private static async Task<InMemoryUserDataStore> FilledStoreAsync()
    {
        var store = new InMemoryUserDataStore();
        await new CharacterRepository(store).SaveAsync([
            new Character { Name = "Testchar", GeneralMerits = { ["STR"] = 5 } },
            new Character { Name = "Alt" },
        ]);
        await store.SetAsync("active-character", """{"CharacterId":"x","JobId":"war"}""");
        await store.SetAsync("settings", """{"Theme":"dark"}""");
        await store.SetAsync("profiles/Main", """{"MainJob":"sam"}""");
        await store.SetAsync("profiles/Alt", """{"MainJob":"nin"}""");
        await new SavedGearSetRepository(store).SaveAsync(new SavedGearSet
        {
            Name = "Savage TP", MainJob = "war", SubJob = "thf", SavedAt = ExportTime,
            Slots = { ["main"] = "Naegling", ["head"] = null },
        });
        return store;
    }

    [Fact]
    public async Task Export_WritesFormatVersionTimeAndEveryDocument()
    {
        var json = await new UserDataBackup(await FilledStoreAsync()).ExportAsync(ExportTime);

        var root = JsonNode.Parse(json)!.AsObject();
        root["format"]!.GetValue<string>().Should().Be(UserDataBackup.Format);
        root["version"]!.GetValue<int>().Should().Be(UserDataBackup.CurrentVersion);
        DateTimeOffset.Parse(root["exportedAt"]!.GetValue<string>()).Should().Be(ExportTime);
        root["documents"]!.AsObject().Select(d => d.Key).Should().BeEquivalentTo(
            ["characters", "active-character", "settings", "gear-sets", "profiles/Main", "profiles/Alt"]);
        root["documents"]!["characters"]!.AsArray().Should().HaveCount(2);
        root["documents"]!["settings"]!["Theme"]!.GetValue<string>().Should().Be("dark");
    }

    [Fact]
    public async Task Export_OfEmptyStore_HasNoDocuments()
    {
        var json = await new UserDataBackup(new InMemoryUserDataStore()).ExportAsync(ExportTime);

        JsonNode.Parse(json)!["documents"]!.AsObject().Should().BeEmpty();
        UserDataBackup.Read(json).Should().Be(new BackupSummary(1, ExportTime, 0, 0, false));
    }

    [Fact]
    public async Task Import_RoundTripsIntoAnotherStore()
    {
        var source = await FilledStoreAsync();
        var json = await new UserDataBackup(source).ExportAsync(ExportTime);
        var target = new InMemoryUserDataStore();

        var summary = await new UserDataBackup(target).ImportAsync(json);

        summary.Should().Be(new BackupSummary(1, ExportTime, 2, 2, true, 1));
        var characters = await new CharacterRepository(target).GetAllAsync();
        characters.Select(c => c.Name).Should().Equal("Testchar", "Alt");
        characters[0].GeneralMerits["STR"].Should().Be(5);
        var set = (await new SavedGearSetRepository(target).GetForAsync(null, "war")).Should().ContainSingle().Subject;
        set.Name.Should().Be("Savage TP");
        set.Slots["main"].Should().Be("Naegling");
        foreach (var key in new[] { "active-character", "settings", "profiles/Main", "profiles/Alt" })
            JsonNode.DeepEquals(JsonNode.Parse((await target.GetAsync(key))!), JsonNode.Parse((await source.GetAsync(key))!))
                .Should().BeTrue(key);
    }

    [Fact]
    public async Task Import_ReplacesExistingData_IncludingProfilesNotInTheFile()
    {
        var json = await new UserDataBackup(new InMemoryUserDataStore()).ExportAsync(ExportTime);
        var target = await FilledStoreAsync();

        await new UserDataBackup(target).ImportAsync(json);

        (await target.GetAsync("characters")).Should().BeNull();
        (await target.GetAsync("settings")).Should().BeNull();
        (await target.GetAsync("gear-sets")).Should().BeNull();
        (await target.ListKeysAsync("profiles/")).Should().BeEmpty();
    }

    [Theory]
    [InlineData("not json", "isn't valid JSON")]
    [InlineData("[]", "isn't a backup")]
    [InlineData("""{"format":"something-else","version":1,"documents":{}}""", "isn't a backup")]
    [InlineData("""{"format":"ffxi-gear-optimizer-backup","documents":{}}""", "no valid version")]
    [InlineData("""{"format":"ffxi-gear-optimizer-backup","version":"1","documents":{}}""", "no valid version")]
    [InlineData("""{"format":"ffxi-gear-optimizer-backup","version":0,"documents":{}}""", "no valid version")]
    [InlineData("""{"format":"ffxi-gear-optimizer-backup","version":2,"documents":{}}""", "newer version")]
    [InlineData("""{"format":"ffxi-gear-optimizer-backup","version":1}""", "no saved data")]
    [InlineData("""{"format":"ffxi-gear-optimizer-backup","version":1,"documents":{"gear":[]}}""", "unknown entry \"gear\"")]
    [InlineData("""{"format":"ffxi-gear-optimizer-backup","version":1,"documents":{"profiles/":{}}}""", "unknown entry")]
    [InlineData("""{"format":"ffxi-gear-optimizer-backup","version":1,"documents":{"settings":null}}""", "is empty")]
    [InlineData("""{"format":"ffxi-gear-optimizer-backup","version":1,"documents":{"characters":{}}}""", "aren't a list")]
    [InlineData("""{"format":"ffxi-gear-optimizer-backup","version":1,"documents":{"gear-sets":{}}}""", "gear sets in this backup aren't a list")]
    public async Task Import_RejectsBadFiles_AndLeavesSavedDataAlone(string file, string message)
    {
        var target = await FilledStoreAsync();
        var before = await target.GetAsync("characters");

        var act = () => new UserDataBackup(target).ImportAsync(file);

        (await act.Should().ThrowAsync<BackupFormatException>()).Which.Message.Should().Contain(message);
        (await target.GetAsync("characters")).Should().Be(before);
        (await target.ListKeysAsync("profiles/")).Should().HaveCount(2);
    }

    [Fact]
    public void Read_WithoutExportTime_StillSummarizes()
    {
        var summary = UserDataBackup.Read("""{"format":"ffxi-gear-optimizer-backup","version":1,"documents":{"characters":[{},{}]}}""");

        summary.Should().Be(new BackupSummary(1, null, 2, 0, false));
    }

    [Fact]
    public async Task Import_OfOldUnversionedCharacters_StillMigratesOnLoad()
    {
        var file = """
            {"format":"ffxi-gear-optimizer-backup","version":1,
             "documents":{"characters":[{"Name":"Old","Jobs":[]}]}}
            """;
        var target = new InMemoryUserDataStore();

        await new UserDataBackup(target).ImportAsync(file);

        var characters = await new CharacterRepository(target).GetAllAsync();
        characters.Should().ContainSingle().Which.Name.Should().Be("Old");
        JsonSerializer.Deserialize<JsonElement>((await target.GetAsync("characters"))!)[0]
            .TryGetProperty("SchemaVersion", out _).Should().BeFalse();
    }
}
