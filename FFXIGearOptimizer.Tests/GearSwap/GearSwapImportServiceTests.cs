using AwesomeAssertions;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.GearSwap.Models;
using FFXIGearOptimizer.Core.GearSwap.Services;
using FFXIGearOptimizer.Core.Models;
using Moq;
using Xunit;

namespace FFXIGearOptimizer.Tests.GearSwap;

public class GearSwapImportServiceTests
{
    private static GearSwapImportService CreateService(params GearItem[] items)
    {
        var gear = new Mock<IGearService>();
        gear.Setup(g => g.GetAllEquipment()).ReturnsAsync(items);
        return new GearSwapImportService(gear.Object);
    }

    private static GearSwapFile FileWith(Dictionary<string, GearSwapSlotItem?> slots) =>
        new() { Sets = [new GearSwapSet { Name = "sets.idle", Slots = slots }] };

    private static GearSwapSlotItem Slot(string name) => new() { ItemName = name };

    [Fact]
    public async Task ResolveStatsAsync_MarksFoundItems_ByNameOrAlias()
    {
        var service = CreateService(
            new GearItem { Name = "Ayanmo Corazza", HP = 10 },
            new GearItem { Name = "Ayanmo Corazza +2 Full", Aliases = ["Ayanmo Corazza +2"] });
        var file = FileWith(new()
        {
            ["body"] = Slot("Ayanmo Corazza"),
            ["head"] = Slot("Ayanmo Corazza +2"),
            ["legs"] = Slot("Nonexistent"),
        });

        await service.ResolveStatsAsync(file);

        var slots = file.Sets[0].Slots;
        slots["body"]!.FoundInDatabase.Should().BeTrue();
        slots["head"]!.FoundInDatabase.Should().BeTrue();
        slots["legs"]!.FoundInDatabase.Should().BeFalse();
    }

    [Fact]
    public async Task ResolveStatsAsync_TotalsStats_DropsZeros()
    {
        var service = CreateService(
            new GearItem { Name = "A", HP = 50, MP = 0 },
            new GearItem { Name = "B", HP = 20, DT = -3 });
        var file = FileWith(new() { ["head"] = Slot("A"), ["body"] = Slot("B") });

        await service.ResolveStatsAsync(file);

        file.Sets[0].StatTotals.Should().BeEquivalentTo(new Dictionary<string, int> { ["HP"] = 70, ["DT"] = -3 });
        file.Sets[0].StatTotals.Should().NotContainKey("MP");
    }

    [Fact]
    public async Task ResolveStatsAsync_NullSlot_Skipped()
    {
        var service = CreateService(new GearItem { Name = "A", HP = 5 });
        var file = FileWith(new() { ["head"] = null, ["body"] = Slot("A") });

        var act = () => service.ResolveStatsAsync(file);

        await act.Should().NotThrowAsync();
        file.Sets[0].StatTotals["HP"].Should().Be(5);
    }
}
