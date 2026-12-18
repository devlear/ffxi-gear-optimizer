using System.Text.Json;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Data;
using FFXIGearOptimizer.Core.Data.UserData;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Gear.Custom;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.GearSets;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.Tests.Builder;
using FFXIGearOptimizer.UI.Shared.Services;
using Moq;

namespace FFXIGearOptimizer.Tests.UI;

public class CharacterGearCatalogTests
{
    private static readonly GearItem Boots = new() { Name = "Herculean Boots", Name2 = "Herculean Boots", Type = "Feet", STR = 5, Jobs = ["WAR"] };
    private static readonly GearItem Helm = new() { Name = "Nyame Helm", Name2 = "Nyame Helm", Type = "Head", Jobs = ["WAR"] };
    private static readonly GearItem Ring = new() { Name = "Chirich Ring", Name2 = "Chirich Ring", Type = "Ring", Jobs = ["All"] };
    private static readonly GearItem Sword = new() { Name = "Naegling", Name2 = "Naegling", Type = "Weapon", Jobs = ["WAR"] };

    private static Dictionary<string, List<GearItem>> Shipped() => new()
    {
        ["main"] = [Sword], ["feet"] = [Boots], ["head"] = [Helm], ["ring"] = [Ring],
    };

    private static Mock<IGearService> Gear(Dictionary<string, List<GearItem>> bySlot)
    {
        static string Key(string slot) => slot switch { "ring1" or "ring2" => "ring", "ear1" or "ear2" => "ear", _ => slot };
        IEnumerable<GearItem> Of(string slot) => bySlot.TryGetValue(Key(slot), out var list) ? list : [];
        var gear = new Mock<IGearService>();
        gear.Setup(g => g.GetAllEquipment()).ReturnsAsync(() => bySlot.Values.SelectMany(l => l).ToList());
        gear.Setup(g => g.GetEquipmentBySlot(It.IsAny<string>())).ReturnsAsync((string s) => Of(s).ToList());
        gear.Setup(g => g.GetEquipmentBySlot(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<PlayerState?>()))
            .ReturnsAsync((string s, string job, PlayerState? _) => Of(s).Where(i => GearCandidates.JobCanWear(i, job)).ToList());
        return gear;
    }

    private static CharacterState State() =>
        new(new CharacterRepository(new InMemoryUserDataStore()), new PlayerState(TestStaticData.JobData()));

    private static Character WithCustom(params CustomItem[] items)
    {
        var c = new Character { Name = "Zandrik" };
        c.CustomItems.AddRange(items);
        return c;
    }

    private static CustomItem Custom(string name, string baseItem, string stat = "STR", double value = 10) =>
        new() { Name = name, BaseItem = baseItem, Augments = { [stat] = value } };

    private static (CharacterGearCatalog Catalog, CharacterState State) Make(Character? active, EngineHost? engine = null)
    {
        var state = State();
        if (active != null) state.SetActiveCharacter(active);
        return (new CharacterGearCatalog(Gear(Shipped()).Object, state, engine), state);
    }

    [Fact]
    public async Task All_IncludesActiveCharactersCustomItems()
    {
        var (catalog, _) = Make(WithCustom(Custom("My Boots", "Herculean Boots")));

        var all = await catalog.AllAsync();

        all.Select(i => i.Name).Should().Contain(["Herculean Boots", "Nyame Helm", "My Boots"]);
        all.Single(i => i.Name == "My Boots").STR.Should().Be(15);
    }

    [Fact]
    public async Task All_NoCharacter_ShippedOnly()
    {
        var (catalog, _) = Make(null);

        var all = await catalog.AllAsync();

        all.Select(i => i.Name).Should().BeEquivalentTo(["Naegling", "Herculean Boots", "Nyame Helm", "Chirich Ring"]);
        (await catalog.CustomEntriesAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task All_ForAnotherCharacter_UsesThatCharactersCustomItems()
    {
        var (catalog, _) = Make(WithCustom(Custom("Active Boots", "Herculean Boots")));
        var other = WithCustom(Custom("Other Boots", "Herculean Boots"));

        var names = (await catalog.AllAsync(other)).Select(i => i.Name).ToList();

        names.Should().Contain("Other Boots").And.NotContain("Active Boots");
        (await catalog.BySlotForAsync(other, "feet")).Select(i => i.Name).Should().Equal("Herculean Boots", "Other Boots");
    }

    [Fact]
    public async Task CustomEntries_SlotIsTheBaseItemsSlotKey()
    {
        var (catalog, _) = Make(WithCustom(Custom("My Boots", "Herculean Boots"), Custom("My Ring", "Chirich Ring"),
            Custom("My Sword", "Naegling"), Custom("Lost", "No Such Item")));

        var entries = await catalog.CustomEntriesAsync();

        entries.Select(e => (e.Item.Name, e.BaseItem, e.Slot)).Should().BeEquivalentTo(
            [("My Boots", "Herculean Boots", "feet"), ("My Ring", "Chirich Ring", "ring"), ("My Sword", "Naegling", "main")]);
        entries.Single(e => e.Slot == "ring").Fits("ring2").Should().BeTrue();
        entries.Single(e => e.Slot == "main").Fits("sub").Should().BeTrue();
    }

    [Fact]
    public async Task BySlot_AddsCustomItemsWhoseBaseIsListed()
    {
        var (catalog, _) = Make(WithCustom(Custom("My Boots", "Herculean Boots"), Custom("My Ring", "Chirich Ring")));

        (await catalog.BySlotAsync("feet")).Select(i => i.Name).Should().Equal("Herculean Boots", "My Boots");
        (await catalog.BySlotAsync("ring2", "WAR")).Select(i => i.Name).Should().Equal("Chirich Ring", "My Ring");
        (await catalog.BySlotAsync("feet", "BLM")).Should().BeEmpty();
    }

    [Fact]
    public async Task Changed_OnActiveCharacterChange_AndOnCustomItemSave()
    {
        var character = WithCustom(Custom("My Boots", "Herculean Boots"));
        var (catalog, state) = Make(null);
        var raised = 0;
        catalog.Changed += () => raised++;

        state.SetActiveCharacter(character);
        raised.Should().Be(1);
        (await catalog.AllAsync()).Select(i => i.Name).Should().Contain("My Boots");

        CharacterState.SaveCustomItem(character, Custom("Other Boots", "Herculean Boots"));
        await state.SaveCharacterAsync(character);
        raised.Should().Be(2);
        (await catalog.AllAsync()).Select(i => i.Name).Should().Contain("Other Boots");

        state.SetActiveCharacter(character);
        raised.Should().Be(2);

        state.SetActiveCharacter(null);
        raised.Should().Be(3);
        (await catalog.CustomEntriesAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Refresh_RaisesChanged_AfterAnInPlaceEdit()
    {
        var character = WithCustom();
        var (catalog, _) = Make(character);
        (await catalog.CustomEntriesAsync()).Should().BeEmpty();
        var raised = 0;
        catalog.Changed += () => raised++;

        CharacterState.SaveCustomItem(character, Custom("My Boots", "Herculean Boots"));
        catalog.Refresh();

        raised.Should().Be(1);
        (await catalog.CustomEntriesAsync()).Should().ContainSingle();
    }

    [Fact]
    public async Task EngineFailure_IsSurfaced_AndTheNextCallRetries()
    {
        var state = State();
        state.SetActiveCharacter(WithCustom(Custom("My Boots", "Herculean Boots")));
        var fail = true;
        var pushed = new List<int>();
        var catalog = new CharacterGearCatalog(Gear(Shipped()).Object, state, items =>
        {
            if (fail) throw new InvalidDataException("boom");
            pushed.Add(items.Count);
        });

        (await catalog.CustomEntriesAsync()).Should().ContainSingle();
        catalog.LastEngineError.Should().Contain("boom");

        fail = false;
        (await catalog.CustomEntriesAsync()).Should().ContainSingle();
        pushed.Should().Equal(1);
        catalog.LastEngineError.Should().BeNull();
    }

    [Fact]
    public async Task EngineFailure_ListingsStillReturnShippedAndCustomItems()
    {
        var state = State();
        state.SetActiveCharacter(WithCustom(Custom("My Boots", "Herculean Boots")));
        var catalog = new CharacterGearCatalog(Gear(Shipped()).Object, state, _ => throw new InvalidDataException("boom"));

        (await catalog.AllAsync()).Select(i => i.Name).Should().Contain(["Herculean Boots", "My Boots"]);
        (await catalog.BySlotAsync("feet")).Select(i => i.Name).Should().Equal("Herculean Boots", "My Boots");
        (await catalog.BySlotAsync("feet", "WAR", null)).Select(i => i.Name).Should().Equal("Herculean Boots", "My Boots");
        catalog.LastEngineError.Should().Contain("boom");
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task UnknownBase_DoesNotStopAnotherCustomItemReachingTheEngine()
    {
        var realBoots = JsonSerializer.Deserialize<List<GearItem>>(TestStaticData.Real().GetText("data/feet.json"),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!.Single(i => i.Name2 == "Herculean Boots");
        var host = new EngineHost(TestStaticData.Real());
        var state = State();
        var catalog = new CharacterGearCatalog(Gear(new() { ["feet"] = [realBoots] }).Object, state, host);
        state.SetActiveCharacter(WithCustom(Custom("Lost", "No Such Item"), Custom("My Boots", "Herculean Boots", "DA", 3)));

        (await catalog.CustomEntriesAsync()).Select(e => e.Item.Name).Should().Equal("My Boots");

        host.FindItem("My Boots", FFXIGearOptimizer.Engine.GearSlot.Feet).Should().NotBeNull();
        catalog.LastEngineError.Should().BeNull();
    }

    [Fact]
    public async Task Refresh_EngineFailure_IsSurfaced_NotThrown()
    {
        var state = State();
        var catalog = new CharacterGearCatalog(Gear(Shipped()).Object, state, _ => throw new InvalidDataException("boom"));

        state.SetActiveCharacter(WithCustom(Custom("My Boots", "Herculean Boots")));
        await Task.Yield();

        catalog.LastEngineError.Should().Contain("boom");
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task CustomEntries_RestoresTheEngine_AfterAnotherWriterClearedIt()
    {
        var realBoots = JsonSerializer.Deserialize<List<GearItem>>(TestStaticData.Real().GetText("data/feet.json"),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!.Single(i => i.Name2 == "Herculean Boots");
        var host = new EngineHost(TestStaticData.Real());
        var state = State();
        var catalog = new CharacterGearCatalog(Gear(new() { ["feet"] = [realBoots] }).Object, state, host);
        state.SetActiveCharacter(WithCustom(Custom("My Boots", "Herculean Boots", "DA", 3)));
        await catalog.CustomEntriesAsync();

        host.UseCustomItems([]);
        host.FindItem("My Boots", FFXIGearOptimizer.Engine.GearSlot.Feet).Should().BeNull();
        await catalog.CustomEntriesAsync();

        host.FindItem("My Boots", FFXIGearOptimizer.Engine.GearSlot.Feet).Should().NotBeNull();
    }

    [Fact]
    public void AllItemsIndex_CustomItem_InBaseRow()
    {
        var custom = CustomItems.ToGearItem(Custom("My Boots", "Herculean Boots"), Boots);
        var items = new List<(string, GearItem)> { ("Feet", Boots), ("Feet", custom), ("Head", Helm) };

        var rows = AllItemsIndex.Build(items, i => i.Name == "My Boots" ? "Herculean Boots" : null);

        rows.Should().HaveCount(2);
        rows.Single(r => r.BaseName == "Herculean Boots").Variants.Should().Equal("Herculean Boots", "My Boots");
    }

    [Fact]
    public async Task Builder_CustomItemIsCandidate_AndIncludeFilterKeepsIt()
    {
        var shipped = GearBuilderSearchTests.Item("H1", "Head", meva: 50);
        var custom = CustomItems.ToGearItem(Custom("H1 Custom", "H1", "MagicEvasion", 40), shipped);
        var service = GearBuilderSearchTests.Service(new() { ["head"] = [shipped] });
        var request = new BuilderRequest("WHM", "SCH", 99, 0, [new("Magic Evasion", StatGoalKind.Maximize)],
            new Dictionary<string, GearItem?>(), TimeBudgetMs: 10_000,
            IncludedItemNames: ["H1 Custom"], CustomItems: [new CustomGearEntry(custom, "H1", "head")]);

        var result = await service.BuildAsync(request, ct: TestContext.Current.CancellationToken);

        result.BestSet.GetValueOrDefault("head")?.Name.Should().Be("H1 Custom");
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task Catalog_PutsCustomItemsInTheEngine_SoAnEquippedOneIsNotWarned()
    {
        var realBoots = JsonSerializer.Deserialize<List<GearItem>>(TestStaticData.Real().GetText("data/feet.json"),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!.Single(i => i.Name2 == "Herculean Boots");
        var host = new EngineHost(TestStaticData.Real());
        var calculator = new EngineCalculator(new EngineMapping(host));
        var state = State();
        var catalog = new CharacterGearCatalog(Gear(new() { ["feet"] = [realBoots] }).Object, state, host);

        state.SetActiveCharacter(WithCustom(Custom("My Boots", "Herculean Boots", "DA", 3)));
        var custom = (await catalog.CustomEntriesAsync()).Single().Item;
        var player = calculator.ComputePlayer(calculator.CreateSetup("WAR", "SAM", null), [new("feet", custom)]);

        player.EmptiedSlots.Should().BeEmpty();
        player.Warnings.Should().NotContain(w => w.ToString().Contains("item catalog"));
        host.FindItem("My Boots", FFXIGearOptimizer.Engine.GearSlot.Feet).Should().NotBeNull();
    }

    [Fact]
    public async Task SwitchingCharacter_RecalculatesAfterTheNewCharactersItemsReachTheEngine()
    {
        var state = State();
        state.SetActiveCharacter(WithCustom(Custom("Main Boots", "Herculean Boots")));
        var events = new List<string>();
        var optimizer = new OptimizerState();
        optimizer.StateChanged += () => events.Add("recalculate");
        var catalog = new CharacterGearCatalog(Gear(Shipped()).Object, state,
            items => events.Add("push " + string.Join(",", items.Select(i => i.Item.Name))), optimizer.NotifyChanged);
        await catalog.CustomEntriesAsync();
        events.Clear();

        state.SetActiveCharacter(new Character { Name = "Alt" });
        await WaitFor(() => events.Contains("recalculate"));

        events.Should().Equal("push ", "recalculate");
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task PublicConstructor_RecalculatesTheOptimizerStateOnASwitch()
    {
        var state = State();
        state.SetActiveCharacter(WithCustom(Custom("Main Boots", "Herculean Boots")));
        var optimizer = new OptimizerState();
        var recalculated = 0;
        optimizer.StateChanged += () => recalculated++;
        _ = new CharacterGearCatalog(Gear(Shipped()).Object, state, new EngineHost(TestStaticData.Real()), optimizer);

        state.SetActiveCharacter(new Character { Name = "Alt" });
        await WaitFor(() => recalculated > 0);

        recalculated.Should().Be(1);
    }

    private static async Task WaitFor(Func<bool> done)
    {
        for (var i = 0; i < 100 && !done(); i++) await Task.Delay(10);
    }

    [Fact]
    public async Task FractionalStoredValue_DoesNotBreakTheLists()
    {
        var (catalog, _) = Make(WithCustom(Custom("My Boots", "Herculean Boots", "DA", 1.5)));

        var all = await catalog.AllAsync();
        var feet = await catalog.BySlotAsync("feet");

        all.Single(i => i.Name == "My Boots").DoubleAttack.Should().Be(2);
        feet.Select(i => i.Name).Should().Contain("My Boots");
    }
}
