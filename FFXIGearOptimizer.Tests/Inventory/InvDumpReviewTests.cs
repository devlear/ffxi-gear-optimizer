using AwesomeAssertions;
using FFXIGearOptimizer.Core.Gear.Custom;
using FFXIGearOptimizer.Core.Inventory;
using FFXIGearOptimizer.Core.PlayerConfig;

namespace FFXIGearOptimizer.Tests.Inventory;

public class InvDumpReviewTests
{
    private static Character WithCustom()
    {
        var c = new Character { Name = "Staesse" };
        c.CustomItems.Add(new CustomItem { Name = "Hand Made", BaseItem = "Herculean Boots", Source = null });
        c.CustomItems.Add(new CustomItem { Name = "Imported", BaseItem = "Herculean Boots", Source = "STR+1" });
        return c;
    }

    [Fact]
    public void InitialRemovals_TicksEverything_ButHandMadeCustomItems()
    {
        var ticked = InvDumpReview.InitialRemovals(["Old Ring", "hand made", "Imported"], WithCustom(), equipOnly: false);

        ticked.Should().BeEquivalentTo(["Old Ring", "Imported"]);
    }

    [Fact]
    public void InitialRemovals_EquipOnlyFile_TicksNothing()
    {
        InvDumpReview.InitialRemovals(["Old Ring", "Imported"], WithCustom(), equipOnly: true).Should().BeEmpty();
    }

    [Fact]
    public void Result_KeepsPlanOrder_AndOnlyTheTickedEntries()
    {
        var a = new CustomItem { Name = "A" };
        var b = new CustomItem { Name = "B" };
        var plan = new InvDumpImportPlan([], ["X", "Y", "Z"], [new InvDumpNewCustom(a), new InvDumpNewCustom(b)], []);

        var result = InvDumpReviewResult.From(plan,
            new HashSet<string>(["z", "X"], StringComparer.OrdinalIgnoreCase), new HashSet<Guid> { b.Id });

        result.ToRemove.Should().Equal("X", "Z");
        result.NewCustom.Should().Equal(b);
    }
}
