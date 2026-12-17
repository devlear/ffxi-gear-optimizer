using AwesomeAssertions;
using FFXIGearOptimizer.Core.Data.UserData;
using FFXIGearOptimizer.Core.GearSets.Saved;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.UI.Shared.Services;
using Microsoft.Extensions.DependencyInjection;

namespace FFXIGearOptimizer.Tests.GearSets;

public class SavedGearSetTests
{
    private static readonly Guid Alice = Guid.NewGuid();
    private static readonly Guid Bob = Guid.NewGuid();
    private static readonly DateTimeOffset When = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    private static readonly GearItem Sword = new() { Name = "Naegling", Type = "Main" };
    private static readonly GearItem Helm = new() { Name = "Sakpata's Helm", Type = "Head" };
    private static readonly GearItem Ring = new() { Name = "Chirich Ring +1", Name2 = "Chirich Ring", Type = "Ring" };

    private static PlayerState NewState(string job = "war") => new(TestStaticData.JobData()) { MainJob = job };

    private static SavedGearSet Set(string name, Guid? character = null, string job = "war") =>
        new() { Name = name, MainJob = job, SubJob = "sam", CharacterId = character, SavedAt = When };

    [Fact]
    public void Capture_RecordsJobCharacterAndEverySlot()
    {
        var state = NewState();
        state.SubJob = "sam";
        state.Equipment["main"].EquippedItem = Sword;
        state.Equipment["head"].EquippedItem = Helm;

        var set = SavedGearSets.Capture("  TP set ", state, Alice, When);

        set.Name.Should().Be("TP set");
        set.MainJob.Should().Be("war");
        set.SubJob.Should().Be("sam");
        set.CharacterId.Should().Be(Alice);
        set.SavedAt.Should().Be(When);
        set.Slots.Should().HaveCount(16);
        set.Slots["main"].Should().Be("Naegling");
        set.Slots["head"].Should().Be("Sakpata's Helm");
        set.Slots["feet"].Should().BeNull();
    }

    [Fact]
    public void Apply_EquipsByName_EmptiesUnsetSlots_AndKeepsLockedSlots()
    {
        var state = NewState();
        state.Equipment["feet"].EquippedItem = Helm;
        state.Equipment["ring2"].EquippedItem = Ring;
        state.Equipment["ring2"].IsLocked = true;
        var set = Set("TP");
        set.Slots["main"] = "naegling";
        set.Slots["head"] = "Sakpata's Helm";
        set.Slots["ring1"] = "Chirich Ring";
        set.Slots["ring2"] = null;

        var missing = SavedGearSets.Apply(set, state, [Sword, Helm, Ring]);

        missing.Should().BeEmpty();
        state.Equipment["main"].EquippedItem.Should().BeSameAs(Sword);
        state.Equipment["head"].EquippedItem.Should().BeSameAs(Helm);
        state.Equipment["ring1"].EquippedItem.Should().BeSameAs(Ring, "an item is also found by its second name");
        state.Equipment["feet"].EquippedItem.Should().BeNull();
        state.Equipment["ring2"].EquippedItem.Should().BeSameAs(Ring, "a locked slot keeps its item");
    }

    [Fact]
    public void Apply_ItemNoLongerInCatalog_LeavesSlotEmptyAndReportsIt()
    {
        var state = NewState();
        state.Equipment["head"].EquippedItem = Helm;
        var set = Set("Old");
        set.Slots["head"] = "Retired Helm";

        var missing = SavedGearSets.Apply(set, state, [Sword, Helm]);

        missing.Should().Equal("Retired Helm");
        state.Equipment["head"].EquippedItem.Should().BeNull();
    }

    [Fact]
    public void CaptureThenApply_RestoresTheSameGear()
    {
        var source = NewState();
        source.Equipment["main"].EquippedItem = Sword;
        source.Equipment["ring1"].EquippedItem = Ring;
        var set = SavedGearSets.Capture("Round trip", source, null, When);

        var target = NewState();
        target.Equipment["head"].EquippedItem = Helm;
        SavedGearSets.Apply(set, target, [Sword, Helm, Ring]);

        target.Equipment.ToDictionary(kv => kv.Key, kv => kv.Value.EquippedItem?.Name)
            .Should().BeEquivalentTo(source.Equipment.ToDictionary(kv => kv.Key, kv => kv.Value.EquippedItem?.Name));
    }

    [Fact]
    public async Task Repository_SavesUnderGearSetsKey_AndLoadsBack()
    {
        var store = new InMemoryUserDataStore();
        var repo = new SavedGearSetRepository(store);
        var set = Set("TP", Alice);
        set.Slots["main"] = "Naegling";
        set.Slots["head"] = null;

        (await repo.SaveAsync(set)).Should().BeFalse();

        (await store.ListKeysAsync("")).Should().Equal("gear-sets");
        var loaded = await new SavedGearSetRepository(store).GetForAsync(Alice, "WAR");
        loaded.Should().ContainSingle();
        loaded[0].Name.Should().Be("TP");
        loaded[0].SubJob.Should().Be("sam");
        loaded[0].SavedAt.Should().Be(When);
        loaded[0].Slots["MAIN"].Should().Be("Naegling");
        loaded[0].Slots.Should().ContainKey("head");
        loaded[0].Slots["head"].Should().BeNull();
    }

    [Fact]
    public async Task Repository_GetFor_OnlyThatCharactersSetsForThatJob_SortedByName()
    {
        var repo = new SavedGearSetRepository(new InMemoryUserDataStore());
        await repo.SaveAsync(Set("WS", Alice));
        await repo.SaveAsync(Set("Idle", Alice));
        await repo.SaveAsync(Set("Nuke", Alice, "blm"));
        await repo.SaveAsync(Set("Bob TP", Bob));
        await repo.SaveAsync(Set("No character"));

        (await repo.GetForAsync(Alice, "war")).Select(s => s.Name).Should().Equal("Idle", "WS");
        (await repo.GetForAsync(Alice, "blm")).Select(s => s.Name).Should().Equal("Nuke");
        (await repo.GetForAsync(Bob, "war")).Select(s => s.Name).Should().Equal("Bob TP");
        (await repo.GetForAsync(null, "war")).Select(s => s.Name).Should().Equal("No character");
    }

    [Fact]
    public async Task Repository_SameNameForSameCharacterAndJob_Replaces_OtherwiseAdds()
    {
        var repo = new SavedGearSetRepository(new InMemoryUserDataStore());
        await repo.SaveAsync(Set("TP", Alice));
        var updated = Set("tp", Alice);
        updated.Slots["main"] = "Naegling";

        (await repo.SaveAsync(updated)).Should().BeTrue();
        (await repo.SaveAsync(Set("TP", Bob))).Should().BeFalse();
        (await repo.SaveAsync(Set("TP", Alice, "drk"))).Should().BeFalse();

        var alice = await repo.GetForAsync(Alice, "war");
        alice.Should().ContainSingle();
        alice[0].Slots["main"].Should().Be("Naegling");
        (await repo.GetAllAsync()).Should().HaveCount(3);
    }

    [Fact]
    public async Task Repository_RenameItemFor_RenamesOnlyThatCharactersSets_EveryJob_AndSaves()
    {
        var store = new InMemoryUserDataStore();
        var repo = new SavedGearSetRepository(store);
        foreach (var set in new[] { Set("TP", Alice), Set("Nuke", Alice, "blm"), Set("Bob TP", Bob) })
        {
            set.Slots["back"] = "Cape (custom 1)";
            await repo.SaveAsync(set);
        }

        (await repo.RenameItemForAsync(Alice, "cape (custom 1)", "Cape TP")).Should().Be(2);

        var reloaded = new SavedGearSetRepository(store);
        (await reloaded.GetForAsync(Alice, "war"))[0].Slots["back"].Should().Be("Cape TP");
        (await reloaded.GetForAsync(Alice, "blm"))[0].Slots["back"].Should().Be("Cape TP");
        (await reloaded.GetForAsync(Bob, "war"))[0].Slots["back"].Should().Be("Cape (custom 1)");
    }

    [Fact]
    public async Task Repository_SetsUsing_CountsThatCharactersSetsHoldingTheItem()
    {
        var repo = new SavedGearSetRepository(new InMemoryUserDataStore());
        var both = Set("Both rings", Alice);
        both.Slots["ring1"] = "My Ring";
        both.Slots["ring2"] = "my ring";
        var one = Set("One", Alice, "blm");
        one.Slots["ring1"] = "My Ring";
        var bob = Set("Bob", Bob);
        bob.Slots["ring1"] = "My Ring";
        foreach (var set in new[] { both, one, bob, Set("None", Alice, "drk") })
            await repo.SaveAsync(set);

        (await repo.SetsUsingAsync(Alice, "My Ring")).Should().Be(2);
        (await repo.SetsUsingAsync(Alice, "Other")).Should().Be(0);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Repository_BlankName_Throws(string name)
    {
        var repo = new SavedGearSetRepository(new InMemoryUserDataStore());
        var save = () => repo.SaveAsync(Set(name));
        await save.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Repository_Delete_RemovesOnlyThatSet()
    {
        var repo = new SavedGearSetRepository(new InMemoryUserDataStore());
        await repo.SaveAsync(Set("TP", Alice));
        await repo.SaveAsync(Set("TP", Bob));
        await repo.SaveAsync(Set("WS", Alice));

        (await repo.DeleteAsync(Alice, "war", "tp")).Should().BeTrue();
        (await repo.DeleteAsync(Alice, "war", "tp")).Should().BeFalse();

        (await repo.GetForAsync(Alice, "war")).Select(s => s.Name).Should().Equal("WS");
        (await repo.GetForAsync(Bob, "war")).Select(s => s.Name).Should().Equal("TP");
    }

    [Fact]
    public async Task Repository_NothingSaved_IsEmpty()
    {
        var repo = new SavedGearSetRepository(new InMemoryUserDataStore());
        (await repo.GetAllAsync()).Should().BeEmpty();
    }

    [Fact]
    public void SharedUiServices_RegisterTheRepositoryAsOneSingleton()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IUserDataStore>(new InMemoryUserDataStore());
        services.AddSharedUiServices();

        using var provider = services.BuildServiceProvider();
        var repo = provider.GetRequiredService<SavedGearSetRepository>();
        repo.Should().BeSameAs(provider.GetRequiredService<SavedGearSetRepository>());
    }
}
