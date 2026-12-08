using FFXIGearOptimizer.Core.Data;
using FFXIGearOptimizer.Core.Data.UserData;
using FFXIGearOptimizer.Core.PlayerConfig;
using Xunit;
using AwesomeAssertions;

namespace FFXIGearOptimizer.Tests;

public class CharacterRepositoryTests
{
    private readonly InMemoryUserDataStore _store = new();
    private readonly CharacterRepository _repo;

    public CharacterRepositoryTests()
    {
        _repo = new CharacterRepository(_store);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsEmptyList_WhenFileDoesNotExist()
    {
        var result = await _repo.GetAllAsync();
        result.Should().BeEmpty();
    }

    [Fact]
    public async Task SaveAsync_ThenGetAllAsync_RoundTrips()
    {
        var characters = new List<Character>
        {
            new() { Name = "Zandrik", Jobs = new() { new() { JobId = "WAR", Level = 99, JobPoints = 2100, MasterLevel = 50 } } },
            new() { Name = "Thalindra" }
        };

        await _repo.SaveAsync(characters);
        var loaded = await _repo.GetAllAsync();

        loaded.Should().HaveCount(2);
        loaded[0].Name.Should().Be("Zandrik");
        loaded[0].Jobs[0].JobId.Should().Be("WAR");
        loaded[1].Name.Should().Be("Thalindra");
    }

    [Fact]
    public async Task SaveAsync_Overwrites_ExistingFile()
    {
        await _repo.SaveAsync(new List<Character> { new() { Name = "First" } });
        await _repo.SaveAsync(new List<Character> { new() { Name = "Second" } });
        var loaded = await _repo.GetAllAsync();
        loaded.Should().HaveCount(1);
        loaded[0].Name.Should().Be("Second");
    }

    [Fact]
    public async Task CharacterRepository_UsesStore_KeyCharacters()
    {
        await _repo.SaveAsync(new List<Character> { new() { Name = "Zandrik" } });

        var raw = await _store.GetAsync("characters");
        raw.Should().NotBeNull();
        raw.Should().Contain("\"Name\": \"Zandrik\"", "the JSON format (indented, PascalCase) is unchanged");
        (await _store.ListKeysAsync("")).Should().BeEquivalentTo(["characters"]);

        // A document written by the old file-based repository (any casing) still reads.
        await _store.SetAsync("characters", "[{\"name\":\"Legacy\",\"jobs\":[{\"jobId\":\"WHM\",\"level\":99}]}]");
        var loaded = await _repo.GetAllAsync();
        loaded.Should().ContainSingle().Which.Name.Should().Be("Legacy");
        loaded[0].Jobs[0].JobId.Should().Be("WHM");
    }
}
