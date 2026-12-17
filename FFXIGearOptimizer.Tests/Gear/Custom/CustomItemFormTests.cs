using AwesomeAssertions;
using FFXIGearOptimizer.Core.Gear.Custom;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Tests.Gear.Custom;

public class CustomItemFormTests
{
    [Fact]
    public void Summary_ListsEachStatWithItsSign_InOrder()
    {
        var augments = new Dictionary<string, double> { ["STR"] = 20, ["Accuracy"] = 20, ["DT"] = -5, ["Store TP"] = 1.5 };

        CustomItemForm.Summary(augments).Should().Be("STR+20, Accuracy+20, DT-5, Store TP+1.5");
    }

    [Fact]
    public void Summary_NoStats_IsEmpty()
    {
        CustomItemForm.Summary(new Dictionary<string, double>()).Should().BeEmpty();
    }

    [Theory]
    [InlineData(0, "Delete \"Rosmerta's Cape (custom 1)\"?")]
    [InlineData(1, "Delete \"Rosmerta's Cape (custom 1)\"? It is used in 1 saved sets.")]
    [InlineData(3, "Delete \"Rosmerta's Cape (custom 1)\"? It is used in 3 saved sets.")]
    public void DeleteConfirm_NamesTheItem_AndTheSavedSetUses(int uses, string expected)
    {
        CustomItemForm.DeleteConfirm("Rosmerta's Cape (custom 1)", uses).Should().Be(expected);
    }

    [Fact]
    public void StatKeys_CoverTheParserKeys_PlusExtras_SortedWithoutDuplicates()
    {
        var keys = CustomItemForm.StatKeys;

        keys.Should().Contain(AugmentParser.StatKeys);
        keys.Should().Contain(["PDL", "Enhancing Magic Skill"]);
        keys.Should().OnlyHaveUniqueItems();
        keys.Should().BeInAscendingOrder(StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void ShippedNames_HoldNameName2AndAliases_IgnoringCase()
    {
        var items = new[]
        {
            new GearItem { Name = "Herculean Boots", Name2 = "Herculean Boots", Aliases = ["Herc. Boots"] },
            new GearItem { Name = "Chirich Ring +1", Name2 = "Chirich Ring" },
        };

        var names = CustomItemForm.ShippedNames(items);

        names.Should().BeEquivalentTo(["Herculean Boots", "Herc. Boots", "Chirich Ring +1", "Chirich Ring"]);
        names.Contains("herc. boots").Should().BeTrue();
    }

    [Fact]
    public void ToAugments_SkipsBlankKeysAndZeros_AndAddsUpRepeats()
    {
        var lines = new (string? Key, double? Value)[]
        {
            ("STR", 10), ("", 5), (null, 3), ("Accuracy", 0), ("Attack", null), ("STR", 5), ("DT", -4),
        };

        CustomItemForm.ToAugments(lines).Should().BeEquivalentTo(new Dictionary<string, double> { ["STR"] = 15, ["DT"] = -4 });
    }

    [Fact]
    public void Copy_IsIndependentOfTheOriginal()
    {
        var item = new CustomItem
        {
            Name = "A", BaseItem = "Herculean Boots", Augments = new() { ["STR"] = 1 }, Unread = ["Pet: STR+1"], Source = "x",
        };

        var copy = CustomItemForm.Copy(item);
        copy.Augments["STR"] = 9;
        copy.Unread.Clear();

        copy.Should().NotBeSameAs(item);
        copy.Id.Should().Be(item.Id);
        copy.Source.Should().Be("x");
        item.Augments["STR"].Should().Be(1);
        item.Unread.Should().ContainSingle();
    }
}
