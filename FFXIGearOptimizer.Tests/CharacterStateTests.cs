using FFXIGearOptimizer.Core.Data;
using FFXIGearOptimizer.Core.Data.UserData;
using FFXIGearOptimizer.Core.GearSets;
using FFXIGearOptimizer.Core.PlayerConfig;
using Xunit;
using AwesomeAssertions;

namespace FFXIGearOptimizer.Tests;

public class CharacterStateTests
{
    private static CharacterState MakeState(out PlayerState playerState, IUserDataStore? store = null)
    {
        playerState = new PlayerState(TestStaticData.JobData());
        var repo = new CharacterRepository(store ?? new InMemoryUserDataStore());
        return new CharacterState(repo, playerState);
    }

    // ── SetActiveCharacter ──────────────────────────────────────────────

    [Fact]
    public void SetActiveCharacter_WithJob_SetsPlayerStateFields()
    {
        var state = MakeState(out var player);
        var character = new Character
        {
            Name = "Zandrik",
            Jobs = new() { new() { JobId = "WAR", Level = 99, JobPoints = 2100, MasterLevel = 50 } }
        };

        state.SetActiveCharacter(character);

        state.ActiveCharacter.Should().Be(character);
        // PlayerState normalises job IDs to lowercase internally
        player.MainJob.Should().BeEquivalentTo("WAR");
        player.MainJobLevel.Should().Be(99);
        player.JobPoints.Should().Be(2100);
        player.MasterLevel.Should().Be(50);
    }

    [Fact]
    public void SetActiveCharacter_WithJobId_SelectsMatchingJob()
    {
        var state = MakeState(out var player);
        var character = new Character
        {
            Name = "Dual",
            Jobs = new()
            {
                new() { JobId = "WAR", Level = 99, JobPoints = 2100, MasterLevel = 50 },
                new() { JobId = "BLM", Level = 90, JobPoints = 500, MasterLevel = 10 }
            }
        };

        state.SetActiveCharacter(character, "BLM");

        // PlayerState normalises job IDs to lowercase internally
        player.MainJob.Should().BeEquivalentTo("BLM");
        player.MainJobLevel.Should().Be(90);
        player.JobPoints.Should().Be(500);
        player.MasterLevel.Should().Be(10);
    }

    [Fact]
    public void SetActiveCharacter_Null_ClearsActiveCharacter_DoesNotResetPlayerState()
    {
        var state = MakeState(out var player);
        player.MainJob = "blm";
        player.MainJobLevel = 75;

        state.SetActiveCharacter(null);

        state.ActiveCharacter.Should().BeNull();
        player.MainJob.Should().Be("blm");
        player.MainJobLevel.Should().Be(75);
    }

    [Fact]
    public void SetActiveCharacter_CharacterWithNoJobs_SetsActiveButDoesNotTouchPlayerState()
    {
        var state = MakeState(out var player);
        player.MainJob = "rdm";
        var character = new Character { Name = "Empty" };

        state.SetActiveCharacter(character);

        state.ActiveCharacter.Should().Be(character);
        player.MainJob.Should().Be("rdm");
    }

    [Fact]
    public void SetActiveCharacter_RaisesOnChanged()
    {
        var state = MakeState(out _);
        var called = false;
        state.OnChanged += () => called = true;
        state.SetActiveCharacter(null);
        called.Should().BeTrue();
    }

    // ── ApplyScanResults ─────────────────────────────────────────────────

    private static List<GearSetDefinition> MakeSetDefs() => new()
    {
        new GearSetDefinition
        {
            SetName = "Boii",
            Pieces = new()
            {
                new GearPieceDefinition { Slot = "head", Variants = new() { "Boii Mask +1", "Boii Mask +2" } },
                new GearPieceDefinition { Slot = "body", Variants = new() { "Boii Lorica +1" } }
            }
        }
    };

    [Fact]
    public void ApplyScanResults_AddsOwnedEntries_ForKnownVariants()
    {
        var state = MakeState(out _);
        var character = new Character { Name = "Test" };
        var defs = MakeSetDefs();

        var added = state.ApplyScanResults(character, new[] { "Boii Mask +1", "Boii Lorica +1" }, defs);

        added.Should().Be(2);
        character.GearOwnership.Should().HaveCount(2);
        character.GearOwnership.Should().Contain(o => o.ItemName == "Boii Mask +1" && o.Status == GearOwnershipStatus.Owned);
        character.GearOwnership.Should().Contain(o => o.ItemName == "Boii Lorica +1" && o.Status == GearOwnershipStatus.Owned);
    }

    [Fact]
    public void ApplyScanResults_IgnoresUnknownItemNames()
    {
        var state = MakeState(out _);
        var character = new Character { Name = "Test" };

        var added = state.ApplyScanResults(character, new[] { "Some Random Item", "Another Unknown" }, MakeSetDefs());

        added.Should().Be(0);
        character.GearOwnership.Should().BeEmpty();
    }

    [Fact]
    public void ApplyScanResults_DoesNotOverwriteExistingEntry()
    {
        var state = MakeState(out _);
        var character = new Character
        {
            Name = "Test",
            GearOwnership = new() { new() { ItemName = "Boii Mask +1", Status = GearOwnershipStatus.Wanted } }
        };

        var added = state.ApplyScanResults(character, new[] { "Boii Mask +1" }, MakeSetDefs());

        added.Should().Be(0);
        character.GearOwnership[0].Status.Should().Be(GearOwnershipStatus.Wanted);
    }

    [Fact]
    public void ApplyScanResults_IsCaseInsensitive()
    {
        var state = MakeState(out _);
        var character = new Character { Name = "Test" };

        var added = state.ApplyScanResults(character, new[] { "boii mask +1", "BOII LORICA +1" }, MakeSetDefs());

        added.Should().Be(2);
    }

    // ── Saved data ──────────────────────────────────────────────────────

    private sealed class FailingStore : IUserDataStore
    {
        public Task<string?> GetAsync(string key, CancellationToken ct = default) => Task.FromResult<string?>(null);
        public Task SetAsync(string key, string json, CancellationToken ct = default) =>
            throw new UserDataStoreException("Your browser's storage is full.");
        public Task DeleteAsync(string key, CancellationToken ct = default) => Task.CompletedTask;
        public Task<IReadOnlyList<string>> ListKeysAsync(string prefix, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<string>>([]);
    }

    [Fact]
    public async Task SaveAsync_StoreFailure_SetsSaveError_AndKeepsInMemoryState()
    {
        var state = MakeState(out _, new FailingStore());
        await state.LoadAsync();
        state.Characters.Add(new Character { Name = "Kept" });
        var changed = 0;
        state.OnChanged += () => changed++;

        await state.SaveAsync();

        state.SaveError.Should().Be("Your browser's storage is full.");
        state.Characters.Should().ContainSingle().Which.Name.Should().Be("Kept");
        changed.Should().Be(1);
    }

    [Fact]
    public async Task SaveAsync_Success_ClearsSaveError_AndPersists()
    {
        var store = new InMemoryUserDataStore();
        var state = MakeState(out _, store);
        await state.LoadAsync();
        state.Characters.Add(new Character { Name = "Saved" });

        await state.SaveAsync();

        state.SaveError.Should().BeNull();
        state.IsLoaded.Should().BeTrue();
        var reloaded = MakeState(out _, store);
        await reloaded.LoadAsync();
        reloaded.Characters.Should().ContainSingle().Which.Name.Should().Be("Saved");
    }
}
