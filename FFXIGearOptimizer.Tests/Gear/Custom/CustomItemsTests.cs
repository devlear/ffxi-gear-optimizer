using AwesomeAssertions;
using FFXIGearOptimizer.Core.Gear.Custom;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;

namespace FFXIGearOptimizer.Tests.Gear.Custom;

public class CustomItemsTests
{
    private static GearItem Plain() => new() { Name = "Herculean Boots", Name2 = "Herculean Boots", Accuracy = 10, Aliases = ["HercBoots"] };
    private static GearItem Preset() => new() { Name = "Herculean Boots", Name2 = "Herculean Boots QA", Accuracy = 10, QuadrupleAttack = 2 };

    [Fact]
    public void ToGearItem_AddsAugmentsToBase()
    {
        var custom = new CustomItem
        {
            Name = "Herculean Boots (custom 1)", BaseItem = "Herculean Boots",
            Augments = new() { ["Accuracy"] = 10, ["DA"] = 1, ["Store TP"] = 7, ["INT"] = 10 },
        };
        var item = CustomItems.ToGearItem(custom, Plain());
        item.Accuracy.Should().Be(20);
        item.DoubleAttack.Should().Be(1);
        item.StoreTP.Should().Be(7);
        item.INT.Should().Be(10);
        item.Name.Should().Be(custom.Name);
        item.Name2.Should().Be(custom.Name);
        item.Aliases.Should().BeEmpty();
    }

    [Fact]
    public void ToGearItem_DoesNotChangeBase()
    {
        var b = Plain();
        CustomItems.ToGearItem(new CustomItem { Name = "x", Augments = new() { ["Accuracy"] = 10 } }, b);
        b.Accuracy.Should().Be(10);
    }

    [Fact]
    public void NextName_SmallestFree()
    {
        var c = new Character();
        c.CustomItems.Add(new CustomItem { Name = "Herculean Boots (custom 1)" });
        c.CustomItems.Add(new CustomItem { Name = "Herculean Boots (custom 3)" });
        CustomItems.NextName(c, "Herculean Boots").Should().Be("Herculean Boots (custom 2)");
    }

    [Fact]
    public void FindBase_PicksPlainEntry_NotPreset()
    {
        CustomItems.FindBase([Preset(), Plain()], "Herculean Boots")!.Name2.Should().Be("Herculean Boots");
    }

    [Fact]
    public void StatsEqual_TreatsMissingAsZero()
    {
        CustomItems.StatsEqual(new Dictionary<string, double> { ["A"] = 1, ["B"] = 0 }, new Dictionary<string, double> { ["A"] = 1 }).Should().BeTrue();
        CustomItems.StatsEqual(new Dictionary<string, double> { ["A"] = 1 }, new Dictionary<string, double> { ["A"] = 2 }).Should().BeFalse();
        CustomItems.StatsOf(Plain())["Accuracy"].Should().Be(10);
    }

    [Fact]
    public void StatsOf_SkipsIdentityFields()
    {
        var stats = CustomItems.StatsOf(Plain() with { Id = 7, IconId = 26261 });
        stats.Should().NotContainKey("Id").And.NotContainKey("IconId");
    }

    [Fact]
    public void ToGearItem_FractionalValueForIntStat_RoundsInsteadOfThrowing()
    {
        var custom = new CustomItem
        {
            Name = "My Boots", BaseItem = "Herculean Boots",
            Augments = new() { ["DA"] = 1.5, ["Accuracy"] = 2.4, ["Store TP"] = -2.5 },
        };

        var item = CustomItems.ToGearItem(custom, Plain());

        item.DoubleAttack.Should().Be(2);
        item.Accuracy.Should().Be(12);
        item.StoreTP.Should().Be(-3);
    }

    [Theory]
    [InlineData(1.5)]
    [InlineData(-0.25)]
    public void ValidateCustomItem_RejectsFractionalValue(double value)
    {
        var c = new Character { Name = "Zandrik" };
        var item = new CustomItem { Name = "My Boots", BaseItem = "Herculean Boots", Augments = new() { ["STR"] = 5, ["DA"] = value } };

        var check = CharacterState.ValidateCustomItem(c, item, new HashSet<string>());

        check.Result.Should().Be(CustomItemValidationResult.ValueNotWhole);
        check.Message.Should().Contain("DA").And.Contain("whole number");
    }

    [Fact]
    public void ValidateCustomItem_WholeValues_Ok()
    {
        var c = new Character { Name = "Zandrik" };
        var item = new CustomItem { Name = "My Boots", BaseItem = "Herculean Boots", Augments = new() { ["STR"] = 5, ["DT"] = -3 } };

        CharacterState.ValidateCustomItem(c, item, new HashSet<string>()).IsOk.Should().BeTrue();
    }
}
