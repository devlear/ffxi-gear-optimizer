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
    public void ApplyScanResults_MarksNonSetKnownItem()
    {
        var state = MakeState(out _);
        var character = new Character { Name = "Test" };
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Moonshade Earring" };

        var added = state.ApplyScanResults(character, new[] { "moonshade earring" }, MakeSetDefs(), known);

        added.Should().Be(1);
        character.GearOwnership.Should().ContainSingle(o => o.ItemName == "moonshade earring" && o.Status == GearOwnershipStatus.Owned);
    }

    [Fact]
    public void ApplyScanResults_SkipsNameNotInKnownItems()
    {
        var state = MakeState(out _);
        var character = new Character { Name = "Test" };
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Moonshade Earring" };

        state.ApplyScanResults(character, new[] { "Not An Item" }, MakeSetDefs(), known).Should().Be(0);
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

    private static List<GearSetDefinition> LimbusDefs() => new()
    {
        new GearSetDefinition
        {
            SetName = "Clemency",
            OneRankOwned = true,
            Pieces = new()
            {
                new GearPieceDefinition { Slot = "hands", Variants = new() { "Clemency Kote", "Clemency Kote (R30)" } },
                new GearPieceDefinition { Slot = "head", Variants = new() { "Clemency Somen", "Clemency Somen (R30)" } }
            }
        }
    };

    private static GearOwnershipStatus? StatusOf(Character c, string name) =>
        c.GearOwnership.FirstOrDefault(o => string.Equals(o.ItemName, name, StringComparison.OrdinalIgnoreCase))?.Status;

    [Fact]
    public void CycleOwnership_UntrackedToWantedToWorkingOnToOwnedToUntracked()
    {
        var state = MakeState(out _);
        var character = new Character { Name = "Test" };
        var defs = MakeSetDefs();

        var seen = new List<GearOwnershipStatus?>();
        for (var i = 0; i < 4; i++)
        {
            state.CycleOwnership(character, "Boii Mask +1", defs);
            seen.Add(StatusOf(character, "Boii Mask +1"));
        }

        seen.Should().Equal(GearOwnershipStatus.Wanted, GearOwnershipStatus.WorkingOn, GearOwnershipStatus.Owned, null);
        character.GearOwnership.Should().BeEmpty();
    }

    [Fact]
    public void CycleOwnership_OwnedR30_ClearsOwnedR0_WhenOneRankOwned()
    {
        var state = MakeState(out _);
        var character = new Character
        {
            Name = "Test",
            GearOwnership = new()
            {
                new() { ItemName = "Clemency Kote", Status = GearOwnershipStatus.Owned },
                new() { ItemName = "Clemency Kote (R30)", Status = GearOwnershipStatus.WorkingOn },
                new() { ItemName = "Clemency Somen", Status = GearOwnershipStatus.Owned }
            }
        };

        state.CycleOwnership(character, "clemency kote (r30)", LimbusDefs());

        StatusOf(character, "Clemency Kote (R30)").Should().Be(GearOwnershipStatus.Owned);
        StatusOf(character, "Clemency Kote").Should().BeNull();
        StatusOf(character, "Clemency Somen").Should().Be(GearOwnershipStatus.Owned);
    }

    [Fact]
    public void CycleOwnership_OwnedR0_ClearsOwnedR30_WhenOneRankOwned()
    {
        var state = MakeState(out _);
        var character = new Character
        {
            Name = "Test",
            GearOwnership = new()
            {
                new() { ItemName = "Clemency Kote (R30)", Status = GearOwnershipStatus.Owned },
                new() { ItemName = "Clemency Kote", Status = GearOwnershipStatus.WorkingOn }
            }
        };

        state.CycleOwnership(character, "Clemency Kote", LimbusDefs());

        StatusOf(character, "Clemency Kote").Should().Be(GearOwnershipStatus.Owned);
        StatusOf(character, "Clemency Kote (R30)").Should().BeNull();
    }

    [Fact]
    public void CycleOwnership_KeepsOtherRankWantedOrWorkingOn()
    {
        var state = MakeState(out _);
        var character = new Character
        {
            Name = "Test",
            GearOwnership = new()
            {
                new() { ItemName = "Clemency Kote", Status = GearOwnershipStatus.WorkingOn },
                new() { ItemName = "Clemency Kote (R30)", Status = GearOwnershipStatus.WorkingOn }
            }
        };

        state.CycleOwnership(character, "Clemency Kote (R30)", LimbusDefs());

        StatusOf(character, "Clemency Kote (R30)").Should().Be(GearOwnershipStatus.Owned);
        StatusOf(character, "Clemency Kote").Should().Be(GearOwnershipStatus.WorkingOn);
    }

    [Fact]
    public void CycleOwnership_BothRanksOwned_AllowedWithoutFlag()
    {
        var state = MakeState(out _);
        var character = new Character
        {
            Name = "Test",
            GearOwnership = new()
            {
                new() { ItemName = "Boii Mask +1", Status = GearOwnershipStatus.Owned },
                new() { ItemName = "Boii Mask +2", Status = GearOwnershipStatus.WorkingOn }
            }
        };

        state.CycleOwnership(character, "Boii Mask +2", MakeSetDefs());

        StatusOf(character, "Boii Mask +1").Should().Be(GearOwnershipStatus.Owned);
        StatusOf(character, "Boii Mask +2").Should().Be(GearOwnershipStatus.Owned);
    }

    [Fact]
    public void ApplyScanResults_SkipsBaseRank_WhenAnotherRankOwned()
    {
        var state = MakeState(out _);
        var character = new Character
        {
            Name = "Test",
            GearOwnership = new() { new() { ItemName = "Clemency Kote (R30)", Status = GearOwnershipStatus.Owned } }
        };

        var added = state.ApplyScanResults(character, new[] { "Clemency Kote", "Clemency Somen" }, LimbusDefs());

        added.Should().Be(1);
        StatusOf(character, "Clemency Kote").Should().BeNull();
        StatusOf(character, "Clemency Somen").Should().Be(GearOwnershipStatus.Owned);
    }

    [Fact]
    public void ApplyScanResults_NeverOwnsTwoRanksOfOnePiece()
    {
        var state = MakeState(out _);
        var character = new Character { Name = "Test" };

        var added = state.ApplyScanResults(character, new[] { "Clemency Kote", "Clemency Kote (R30)" }, LimbusDefs());

        added.Should().Be(1);
        character.GearOwnership.Count(o => o.ItemName.StartsWith("Clemency Kote") && o.Status == GearOwnershipStatus.Owned)
            .Should().Be(1);
    }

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

    [Fact]
    public async Task IgnoredItems_AreSavedWithTheCharacter()
    {
        var store = new InMemoryUserDataStore();
        var state = MakeState(out _, store);
        await state.LoadAsync();
        state.Characters.Add(new Character { Name = "Saved", IgnoredItems = { "Clemency Kote (R30)" } });
        await state.SaveAsync();

        var reloaded = MakeState(out _, store);
        await reloaded.LoadAsync();

        reloaded.Characters.Single().IgnoredItems.Should().Equal("Clemency Kote (R30)");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("remove")]
    public async Task Load_OldCharacterWithoutIgnoredItems_HasEmptyList(string? mode)
    {
        var store = new InMemoryUserDataStore();
        var state = MakeState(out _, store);
        await state.LoadAsync();
        state.Characters.Add(new Character { Name = "Old" });
        await state.SaveAsync();

        foreach (var key in await store.ListKeysAsync(""))
        {
            var json = await store.GetAsync(key);
            if (json == null || !json.Contains("gnoredItems")) continue;
            var replaced = System.Text.RegularExpressions.Regex.Replace(json, "\"[iI]gnoredItems\"\\s*:\\s*\\[\\s*\\]",
                mode == null ? "\"IgnoredItems\":null" : "\"Unused\":0");
            await store.SetAsync(key, replaced);
        }

        var reloaded = MakeState(out _, store);
        await reloaded.LoadAsync();

        reloaded.Characters.Single().IgnoredItems.Should().NotBeNull().And.BeEmpty();
    }

    [Fact]
    public async Task CustomItems_AreSavedWithTheCharacter()
    {
        var store = new InMemoryUserDataStore();
        var state = MakeState(out _, store);
        await state.LoadAsync();
        var id = Guid.NewGuid();
        state.Characters.Add(new Character
        {
            Name = "Saved",
            CustomItems = { new FFXIGearOptimizer.Core.Gear.Custom.CustomItem
            {
                Id = id, Name = "Herculean Boots (custom 1)", BaseItem = "Herculean Boots",
                Augments = new() { ["Accuracy"] = 10 }, Unread = ["Pet: Accuracy+1"], Source = "invdump",
            } },
        });
        await state.SaveAsync();

        var reloaded = MakeState(out _, store);
        await reloaded.LoadAsync();

        var c = reloaded.Characters.Single().CustomItems.Should().ContainSingle().Which;
        c.Id.Should().Be(id);
        c.Name.Should().Be("Herculean Boots (custom 1)");
        c.BaseItem.Should().Be("Herculean Boots");
        c.Augments.Should().Equal(new Dictionary<string, double> { ["Accuracy"] = 10 });
        c.Unread.Should().Equal("Pet: Accuracy+1");
        c.Source.Should().Be("invdump");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("remove")]
    public async Task Load_OldCharacterWithoutCustomItems_HasEmptyList(string? mode)
    {
        var store = new InMemoryUserDataStore();
        var state = MakeState(out _, store);
        await state.LoadAsync();
        state.Characters.Add(new Character { Name = "Old" });
        await state.SaveAsync();

        foreach (var key in await store.ListKeysAsync(""))
        {
            var json = await store.GetAsync(key);
            if (json == null || !json.Contains("ustomItems")) continue;
            var replaced = System.Text.RegularExpressions.Regex.Replace(json, "\"[cC]ustomItems\"\\s*:\\s*\\[\\s*\\]",
                mode == null ? "\"CustomItems\":null" : "\"Unused\":0");
            await store.SetAsync(key, replaced);
        }

        var reloaded = MakeState(out _, store);
        await reloaded.LoadAsync();

        reloaded.Characters.Single().CustomItems.Should().NotBeNull().And.BeEmpty();
    }
}
