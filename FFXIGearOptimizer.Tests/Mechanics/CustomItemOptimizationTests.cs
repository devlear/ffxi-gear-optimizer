using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Enemies.Models;
using FFXIGearOptimizer.Core.Gear.Custom;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Jobs.Services;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Mechanics.Services;
using FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.Core.Repositories;
using FFXIGearOptimizer.Engine;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace FFXIGearOptimizer.Tests.Mechanics;

[Trait("Category", "Data")]
public class CustomItemOptimizationTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private const string Boots = "Herculean Boots";

    private static readonly string[] AllSlots =
    [
        "main", "sub", "ranged", "ammo", "head", "neck", "ear1", "ear2",
        "body", "hands", "ring1", "ring2", "back", "waist", "legs", "feet",
    ];

    private IServiceProvider Sp => factory.Services;

    private async Task<GearItem> Shipped(string slot, string name2) =>
        (await Sp.GetRequiredService<IGearService>().GetEquipmentBySlot(slot)).First(i => (string.IsNullOrEmpty(i.Name2) ? i.Name : i.Name2) == name2);

    private async Task<CustomGearEntry> Custom(string name, string slot, string baseName, Dictionary<string, double> augments)
    {
        var baseItem = await Shipped(slot, baseName);
        var custom = new CustomItem { Name = name, BaseItem = baseName };
        foreach (var (k, v) in augments) custom.Augments[k] = v;
        return new CustomGearEntry(CustomItems.ToGearItem(custom, baseItem), baseName, slot);
    }

    private OptimizationService Service(Dictionary<string, List<GearItem>> gear)
    {
        var mock = new Mock<IGearService>();
        mock.Setup(m => m.GetEquipmentBySlot(It.IsAny<string>()))
            .ReturnsAsync((string slot) => gear.TryGetValue(slot, out var items) ? items.ToList() : new List<GearItem>());
        return new OptimizationService(mock.Object, Sp.GetRequiredService<ITraitService>(), new OptimizerState(),
            Sp.GetRequiredService<PlayerState>(), Sp.GetRequiredService<IHillClimbStatSource>(), Sp.GetRequiredService<IRepository<Enemy>>(),
            engineHost: Sp.GetRequiredService<EngineHost>()) { YieldAsync = () => Task.CompletedTask };
    }

    private async Task<OptimizationRequest> SavageBlade(List<string> unlocked, List<CustomGearEntry> custom, List<string>? included = null)
    {
        var toad = (await Sp.GetRequiredService<IRepository<Enemy>>().GetAllAsync()).First(e => e.Name == "Apex Knight Lugcrawler");
        return new OptimizationRequest([], AllSlots.Except(unlocked).ToList(), "COR", "NIN", 99, 0, 0,
            new Dictionary<string, GearItem?> { ["main"] = await Shipped("main", "Naegling") },
            SelectedWeaponSkill: "Savage Blade", SelectedTpLevel: 1500, SelectedEnemyId: toad.Id.ToString(),
            Goals: [new("WS Damage", StatGoalKind.Maximize)], IncludedItemNames: included, CustomItems: custom);
    }

    private async Task<T> WithReset<T>(Func<Task<T>> run)
    {
        try { return await run(); }
        finally { Sp.GetRequiredService<EngineHost>().UseCustomItems([]); }
    }

    [Fact]
    public async Task CustomItem_IsCandidate_AndIncludedFilterKeepsIt()
    {
        var custom = await Custom("Herculean Boots (custom 1)", "feet", Boots, new() { ["STR"] = 10 });
        var ring = await Custom("Chirich Ring (custom 1)", "ring1", "Chirich Ring", new() { ["STR"] = 5 });
        var gear = new Dictionary<string, List<GearItem>>
        {
            ["feet"] = [await Shipped("feet", Boots)],
            ["ring1"] = [await Shipped("ring1", "Chirich Ring")],
            ["ring2"] = [await Shipped("ring2", "Chirich Ring")],
        };
        var request = await SavageBlade(["feet", "ring1", "ring2"], [custom, ring], included: [custom.Item.Name, ring.Item.Name]);

        var result = await WithReset(() => Service(gear).OptimizeGoalsAsync(request, ct: TestContext.Current.CancellationToken));

        result.Stats.PoolSizeBefore["feet"].Should().Be(2, "the custom boots and the empty choice; the shipped boots are not included");
        result.Stats.PoolSizeBefore["ring1"].Should().Be(2);
        result.Stats.PoolSizeBefore["ring2"].Should().Be(2, "a ring base goes in both ring slots");
        result.BestSet["feet"]!.Name.Should().Be(custom.Item.Name);
    }

    [Fact]
    public async Task Optimizer_PicksBetterCustomItem()
    {
        var shipped = await Shipped("feet", Boots);
        var custom = await Custom("Herculean Boots (custom 1)", "feet", Boots, new() { ["Weapon Skill Damage"] = 30 });
        var gear = new Dictionary<string, List<GearItem>>
        {
            ["feet"] = (await Sp.GetRequiredService<IGearService>().GetEquipmentBySlot("feet"))
                .Where(i => i.Jobs.Contains("COR", StringComparer.OrdinalIgnoreCase)).ToList(),
        };
        gear["feet"].Should().Contain(shipped);
        var request = await SavageBlade(["feet"], [custom]);

        var result = await WithReset(() => Service(gear).OptimizeGoalsAsync(request, ct: TestContext.Current.CancellationToken));

        result.BestSet["feet"]!.Name.Should().Be(custom.Item.Name);
        result.Warnings.Should().NotContain(w => w.Contains(custom.Item.Name));
    }

    [Fact]
    public async Task WorkerHost_SecondRunWithDifferentCustomItems_UsesNewSet()
    {
        var a = await Custom("Herculean Boots (custom 1)", "feet", Boots, new() { ["STR"] = 3 });
        var b = await Custom("Herculean Boots (custom 2)", "feet", Boots, new() { ["DEX"] = 4 });
        var engine = new EngineHost(TestStaticData.Real());
        var host = new HillClimbWorkerHost(new HillClimbEvaluatorCore(new TestStatSource()), engine);
        HillClimbRunContext Ctx(OptimizationRequest r) => new(r, new BuffState(), new DebuffState(), "COR", "NIN", "Savage Blade", 1500,
            null, false, new Dictionary<string, IReadOnlyList<GearItem?>>());

        host.Start(HillClimbWire.SerializeStart(Guid.NewGuid(), Ctx(await SavageBlade(["feet"], [a]))));
        engine.FindItem(a.Item.Name, GearSlot.Feet).Should().NotBeNull();

        host.Start(HillClimbWire.SerializeStart(Guid.NewGuid(), Ctx(await SavageBlade(["feet"], [b]))));
        engine.FindItem(b.Item.Name, GearSlot.Feet).Should().NotBeNull();
        engine.FindItem(a.Item.Name, GearSlot.Feet).Should().BeNull();

        host.Start(HillClimbWire.SerializeStart(Guid.NewGuid(), Ctx(await SavageBlade(["feet"], []) with { CustomItems = null })));
        engine.FindItem(b.Item.Name, GearSlot.Feet).Should().BeNull("a run without custom items uses the shipped data");
    }
}
