using System.Text.Json;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Gear.Custom;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Engine;

namespace FFXIGearOptimizer.Tests.EngineAdapter;

[Trait("Category", "Data")]
public class EngineHostCustomItemsTests
{
    private const string Base = "Herculean Boots";
    private const string Custom = "Herculean Boots (custom 1)";

    private static readonly Lazy<GearItem> ShippedBase = new(() =>
        JsonSerializer.Deserialize<List<GearItem>>(TestStaticData.Real().GetText("data/feet.json"),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!.Single(i => i.Name2 == Base));

    private static GearItem Make(string name, double da) =>
        CustomItems.ToGearItem(new CustomItem { Name = name, BaseItem = Base, Augments = { ["DA"] = da } }, ShippedBase.Value);

    private static (GearItem, string)[] One(double da = 1) => [(Make(Custom, da), Base)];

    [Fact]
    public void CustomItem_IsFoundByName_WithItsStats()
    {
        var host = new EngineHost(TestStaticData.Real());
        var calculator = new EngineCalculator(new EngineMapping(host));
        var setup = calculator.CreateSetup("WAR", "SAM", null);
        var custom = Make(Custom, 3);

        host.UseCustomItems([(custom, Base)]);

        var item = host.FindItem(Custom, GearSlot.Feet);
        item.Should().NotBeNull();
        item!.SourceFile.Should().Be("feet.json");
        item.GetStat("DA").Should().Be(3);
        var withBase = calculator.ComputePlayer(setup, [new("feet", ShippedBase.Value)]);
        var withCustom = calculator.ComputePlayer(setup, [new("feet", custom)]);
        withCustom.EmptiedSlots.Should().BeEmpty();
        (withCustom.Stats![Stat.DoubleAttack] - withBase.Stats![Stat.DoubleAttack]).Should().Be(3);
        withCustom.Gear!.Data.Should().BeSameAs(host.Data);
    }

    [Fact]
    public void SameList_DoesNotRebuild()
    {
        var host = new EngineHost(TestStaticData.Real());
        host.UseCustomItems(One());
        var builds = host.BuildCount;
        var data = host.Data;

        host.UseCustomItems(One());

        host.BuildCount.Should().Be(builds);
        host.Data.Should().BeSameAs(data);
    }

    [Fact]
    public void ChangedStats_Rebuild()
    {
        var host = new EngineHost(TestStaticData.Real());
        host.UseCustomItems(One(1));
        var builds = host.BuildCount;

        host.UseCustomItems(One(2));

        host.BuildCount.Should().Be(builds + 1);
        host.FindItem(Custom, GearSlot.Feet)!.GetStat("DA").Should().Be(2);
    }

    [Fact]
    public void EmptyList_RestoresShipped()
    {
        var host = new EngineHost(TestStaticData.Real());
        var shippedCount = host.Data.Items.Items.Count;
        host.UseCustomItems(One());

        host.UseCustomItems([]);

        host.FindItem(Custom, GearSlot.Feet).Should().BeNull();
        host.Data.Items.Items.Count.Should().Be(shippedCount);
    }

    [Fact]
    public void EmptyList_OnAFreshHost_DoesNotRebuild()
    {
        var host = new EngineHost(TestStaticData.Real());
        _ = host.Data;

        host.UseCustomItems([]);

        host.BuildCount.Should().Be(1);
    }

    [Fact]
    public void Rebuild_ClearsMissCache()
    {
        var host = new EngineHost(TestStaticData.Real());
        host.FindItem(Custom, GearSlot.Feet).Should().BeNull();

        host.UseCustomItems(One());

        host.FindItem(Custom, GearSlot.Feet).Should().NotBeNull();
    }

    [Fact]
    public void UnknownBase_IsSkipped()
    {
        var host = new EngineHost(TestStaticData.Real());

        host.UseCustomItems([(Make("Mystery (custom 1)", 1), "No Such Item")]);

        host.FindItem("Mystery (custom 1)", GearSlot.Feet).Should().BeNull();
    }

    [Fact]
    public void ShippedItems_KeepTheirItemEffects_AfterARebuild()
    {
        var host = new EngineHost(TestStaticData.Real());
        var withEffects = host.Data.Items.Items.Count(i => host.Data.ItemEffects!.For(i).Count > 0);

        host.UseCustomItems(One());

        host.Data.Items.Items.Count(i => host.Data.ItemEffects!.For(i).Count > 0).Should().Be(withEffects);
    }
}
