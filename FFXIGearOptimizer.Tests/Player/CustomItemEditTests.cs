using AwesomeAssertions;
using FFXIGearOptimizer.Core.Gear.Custom;
using FFXIGearOptimizer.Core.GearSets.Saved;
using FFXIGearOptimizer.Core.PlayerConfig;

namespace FFXIGearOptimizer.Tests.Player;

public class CustomItemEditTests
{
    private static readonly IReadOnlySet<string> Shipped = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Herculean Boots" };

    private static CustomItem Item(string name, Guid? id = null) =>
        new() { Id = id ?? Guid.NewGuid(), Name = name, BaseItem = "Herculean Boots" };

    [Fact]
    public void Validate_RejectsShippedName()
    {
        var result = CharacterState.ValidateCustomItem(new Character(), Item("herculean boots"), Shipped);
        result.Result.Should().Be(CustomItemValidationResult.NameIsShipped);
    }

    [Fact]
    public void Validate_RejectsDuplicateName()
    {
        var c = new Character();
        var existing = Item("Boots A");
        c.CustomItems.Add(existing);

        CharacterState.ValidateCustomItem(c, Item(" boots a "), Shipped).Result.Should().Be(CustomItemValidationResult.NameTaken);
        CharacterState.ValidateCustomItem(c, Item("BOOTS A", existing.Id), Shipped).Result.Should().Be(CustomItemValidationResult.Ok);
    }

    [Fact]
    public void Validate_RejectsEmpty()
    {
        CharacterState.ValidateCustomItem(new Character(), Item("  "), Shipped).Result.Should().Be(CustomItemValidationResult.NameEmpty);
    }

    [Fact]
    public void Save_Rename_MovesOwnershipAndIgnored()
    {
        var c = new Character();
        var item = Item("A");
        CharacterState.SaveCustomItem(c, item);
        c.GearOwnership.Add(new GearPieceOwnership { ItemName = "a", Status = GearOwnershipStatus.Owned });
        c.IgnoredItems.Add("A");

        CharacterState.SaveCustomItem(c, Item("B", item.Id));

        c.CustomItems.Should().ContainSingle().Which.Name.Should().Be("B");
        c.GearOwnership.Should().ContainSingle().Which.ItemName.Should().Be("B");
        c.IgnoredItems.Should().BeEquivalentTo("B");
    }

    [Fact]
    public void Delete_RemovesOwnershipAndIgnored()
    {
        var c = new Character();
        var item = Item("A");
        CharacterState.SaveCustomItem(c, item);
        c.GearOwnership.Add(new GearPieceOwnership { ItemName = "A", Status = GearOwnershipStatus.Owned });
        c.IgnoredItems.Add("a");

        CharacterState.DeleteCustomItem(c, item.Id);

        c.CustomItems.Should().BeEmpty();
        c.GearOwnership.Should().BeEmpty();
        c.IgnoredItems.Should().BeEmpty();
    }

    private static SavedGearSet[] Sets() =>
    [
        new() { Name = "s1", Slots = new(StringComparer.OrdinalIgnoreCase) { ["Feet"] = "A", ["Head"] = "X" } },
        new() { Name = "s2", Slots = new(StringComparer.OrdinalIgnoreCase) { ["Feet"] = "Y", ["Head"] = null } },
    ];

    [Fact]
    public void RenameItem_UpdatesSavedSetSlots()
    {
        var sets = Sets();
        SavedGearSet.RenameItem(sets, "a", "B").Should().Be(1);
        sets[0].Slots["Feet"].Should().Be("B");
        sets[1].Slots["Feet"].Should().Be("Y");
    }

    [Fact]
    public void CountUses()
    {
        SavedGearSet.CountUses(Sets(), "A").Should().Be(1);
        SavedGearSet.CountUses(Sets(), "Z").Should().Be(0);
    }
}
