using AwesomeAssertions;
using FFXIGearOptimizer.Core.Data;
using FFXIGearOptimizer.Core.Data.UserData;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Gear.Custom;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.GearSets.Saved;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.UI.Shared.Services;
using Moq;

namespace FFXIGearOptimizer.Tests.UI;

public class CustomItemEditorTests
{
    private static readonly GearItem Boots = new() { Name = "Herculean Boots", Name2 = "Herculean Boots", Type = "Feet", STR = 5, Jobs = ["WAR"] };
    private static readonly GearItem Helm = new() { Name = "Nyame Helm", Name2 = "Nyame Helm", Type = "Head", Jobs = ["WAR"] };

    private sealed class SwitchableStore : IUserDataStore
    {
        private readonly InMemoryUserDataStore _inner = new();
        public bool Fail { get; set; }
        public string? FailKey { get; set; }

        public Task<string?> GetAsync(string key, CancellationToken ct = default) => _inner.GetAsync(key, ct);

        public Task SetAsync(string key, string json, CancellationToken ct = default) =>
            Fail || key == FailKey ? throw new UserDataStoreException("disk full") : _inner.SetAsync(key, json, ct);

        public Task DeleteAsync(string key, CancellationToken ct = default) => _inner.DeleteAsync(key, ct);

        public Task<IReadOnlyList<string>> ListKeysAsync(string prefix, CancellationToken ct = default) => _inner.ListKeysAsync(prefix, ct);
    }

    private sealed record Setup(
        CustomItemEditor Editor, Character Character, PlayerState Player, CharacterGearCatalog Catalog,
        SavedGearSetRepository Sets, SwitchableStore Store);

    private static async Task<Setup> MakeAsync()
    {
        var bySlot = new Dictionary<string, List<GearItem>> { ["feet"] = [Boots], ["head"] = [Helm] };
        var gear = new Mock<IGearService>();
        gear.Setup(g => g.GetAllEquipment()).ReturnsAsync(() => bySlot.Values.SelectMany(l => l).ToList());
        gear.Setup(g => g.GetEquipmentBySlot(It.IsAny<string>()))
            .ReturnsAsync((string s) => bySlot.TryGetValue(s, out var l) ? l.ToList() : []);
        gear.Setup(g => g.GetEquipmentBySlot(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<PlayerState?>()))
            .ReturnsAsync((string s, string _, PlayerState? _) => bySlot.TryGetValue(s, out var l) ? l.ToList() : []);

        var store = new SwitchableStore();
        var player = new PlayerState(TestStaticData.JobData());
        var characters = new CharacterState(new CharacterRepository(store), player);
        var character = new Character { Name = "Zandrik" };
        character.CustomItems.Add(new CustomItem { Name = "My Boots", BaseItem = "Herculean Boots", Augments = new() { ["STR"] = 10 } });
        character.GearOwnership.Add(new GearPieceOwnership { ItemName = "My Boots", Status = GearOwnershipStatus.Owned });
        characters.Characters.Add(character);
        characters.SetActiveCharacter(character);

        var catalog = new CharacterGearCatalog(gear.Object, characters, (FFXIGearOptimizer.Core.Engine.EngineHost?)null);
        var sets = new SavedGearSetRepository(store);
        await sets.SaveAsync(new SavedGearSet
        {
            Name = "TP", MainJob = "war", CharacterId = character.Id,
            Slots = new(StringComparer.OrdinalIgnoreCase) { ["feet"] = "My Boots" },
        });

        player.Equipment["feet"].EquippedItem = (await catalog.AllAsync()).Single(i => i.Name == "My Boots");
        player.Equipment["feet"].IsLocked = true;
        player.Equipment["head"].EquippedItem = Helm;

        return new Setup(new CustomItemEditor(characters, sets, catalog, player), character, player, catalog, sets, store);
    }

    private static CustomItem Edited(Character c, string name, double str)
    {
        var copy = CustomItemForm.Copy(c.CustomItems.Single());
        copy.Name = name;
        copy.Augments = new() { ["STR"] = str };
        return copy;
    }

    [Fact]
    public async Task Rename_EquippedLockedCopy_TakesNewNameAndStats()
    {
        var s = await MakeAsync();

        var error = await s.Editor.SaveAsync(s.Character, Edited(s.Character, "Your Boots", 20));

        error.Should().BeNull();
        var feet = s.Player.Equipment["feet"];
        feet.EquippedItem!.Name.Should().Be("Your Boots");
        feet.EquippedItem.STR.Should().Be(25);
        feet.IsLocked.Should().BeTrue();
        s.Player.Equipment["head"].EquippedItem.Should().BeSameAs(Helm);
    }

    [Fact]
    public async Task StatEdit_SameName_EquippedCopyTakesNewStats()
    {
        var s = await MakeAsync();

        await s.Editor.SaveAsync(s.Character, Edited(s.Character, "My Boots", 30));

        s.Player.Equipment["feet"].EquippedItem!.STR.Should().Be(35);
    }

    [Fact]
    public async Task Rename_ThenCaptureCurrentSet_WritesNewName()
    {
        var s = await MakeAsync();

        await s.Editor.SaveAsync(s.Character, Edited(s.Character, "Your Boots", 10));
        var set = SavedGearSets.Capture("Now", s.Player, s.Character.Id, DateTimeOffset.Now);

        set.Slots["feet"].Should().Be("Your Boots");
        (await s.Sets.SetsUsingAsync(s.Character.Id, "Your Boots")).Should().Be(1);
    }

    [Fact]
    public void RefreshEquipped_NonCustomItems_AreLeftAlone()
    {
        var player = new PlayerState(TestStaticData.JobData());
        player.Equipment["head"].EquippedItem = Helm;

        var changed = CustomItemEditor.RefreshEquipped(player, new Dictionary<string, string>(), ["My Boots"], []);

        changed.Should().Be(0);
        player.Equipment["head"].EquippedItem.Should().BeSameAs(Helm);
    }

    [Fact]
    public async Task Save_WhenStoreFails_ReportsError_AndLeavesItemUnchanged()
    {
        var s = await MakeAsync();
        s.Store.Fail = true;

        var error = await s.Editor.SaveAsync(s.Character, Edited(s.Character, "Your Boots", 20));

        error.Should().Contain("disk full");
        var item = s.Character.CustomItems.Should().ContainSingle().Subject;
        item.Name.Should().Be("My Boots");
        item.Augments["STR"].Should().Be(10);
        s.Character.GearOwnership.Should().ContainSingle(o => o.ItemName == "My Boots");
        s.Player.Equipment["feet"].EquippedItem!.Name.Should().Be("My Boots");
        s.Store.Fail = false;
        (await s.Sets.SetsUsingAsync(s.Character.Id, "My Boots")).Should().Be(1);
    }

    [Fact]
    public async Task Rename_WhenCharacterSaveFails_PutsSavedSetsBack()
    {
        var s = await MakeAsync();
        s.Store.FailKey = CharacterRepository.Key;

        var error = await s.Editor.SaveAsync(s.Character, Edited(s.Character, "Your Boots", 20));

        error.Should().Contain("disk full");
        s.Character.CustomItems.Single().Name.Should().Be("My Boots");
        s.Store.FailKey = null;
        (await s.Sets.SetsUsingAsync(s.Character.Id, "My Boots")).Should().Be(1);
        (await s.Sets.SetsUsingAsync(s.Character.Id, "Your Boots")).Should().Be(0);
    }

    [Fact]
    public async Task Delete_WhenStoreFails_ReportsError_AndKeepsItem()
    {
        var s = await MakeAsync();
        s.Store.Fail = true;

        var error = await s.Editor.DeleteAsync(s.Character, s.Character.CustomItems.Single().Id);

        error.Should().Contain("disk full");
        s.Character.CustomItems.Should().ContainSingle(c => c.Name == "My Boots");
        s.Character.GearOwnership.Should().ContainSingle(o => o.ItemName == "My Boots");
    }

    [Fact]
    public async Task Delete_RemovesItem()
    {
        var s = await MakeAsync();

        var error = await s.Editor.DeleteAsync(s.Character, s.Character.CustomItems.Single().Id);

        error.Should().BeNull();
        s.Character.CustomItems.Should().BeEmpty();
    }
}
