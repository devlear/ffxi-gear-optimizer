using AwesomeAssertions;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace FFXIGearOptimizer.Tests.Gear;

[Trait("Category", "Data")]
public class RangedAmmoTypeDataTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly string[] RangedTypes = ["Bow", "Crossbow", "Gun", "Throwing", "Instrument", "Handbell", "Animator"];

    private async Task<List<GearItem>> Slot(string slot) => [..
        await factory.Services.GetRequiredService<IGearService>().GetEquipmentBySlot(slot)];

    [Fact]
    public async Task EveryRangedItem_HasAKnownType()
    {
        var untyped = (await Slot("ranged"))
            .Where(i => !RangedTypes.Contains(i.Type) && !(i.Type == "Equipment" && i.SkillType == "Throwing"))
            .Select(i => $"{i.Name} ({i.Type})");

        untyped.Should().BeEmpty();
    }

    [Fact]
    public async Task EveryArcheryOrMarksmanshipAmmo_IsAnArrowBoltOrBullet()
    {
        var untyped = (await Slot("ammo"))
            .Where(i => i.SkillType is "Archery" or "Marksmanship" && i.Type is not ("Arrow" or "Bolt" or "Bullet"))
            .Select(i => i.Name);

        untyped.Should().BeEmpty();
    }

    [Fact]
    public async Task AmmoSlotItems_AreNotInTheRangedData()
    {
        var names = (await Slot("ranged")).Select(i => i.Name).ToList();

        names.Should().NotContain(["Date Shuriken", "Happo Shuriken", "Seki Shuriken"]);
        (await Slot("ammo")).Select(i => i.Name).Should().Contain("Happo Shuriken").And.NotContain("Neo Animator");
    }

    [Theory]
    [InlineData("Raetic Bow +1", "Bow")]
    [InlineData("Guglielmo's Bow", "Crossbow")]
    [InlineData("Illapa", "Crossbow")]
    [InlineData("Exeter", "Gun")]
    [InlineData("Homestead Bowgun", "Crossbow")]
    [InlineData("Wingcutter +1", "Throwing")]
    [InlineData("Marsyas", "Instrument")]
    public async Task RangedItem_HasItsGameType(string name, string type)
    {
        (await Slot("ranged")).First(i => i.Name == name).Type.Should().Be(type);
    }

    [Theory]
    [InlineData("Raetic Bow +1", "Chapuli Arrow", true)]
    [InlineData("Raetic Bow +1", "Crepuscular Pebble", false)]
    [InlineData("Guglielmo's Bow", "Midrium Bolt", true)]
    [InlineData("Guglielmo's Bow", "Chapuli Arrow", false)]
    [InlineData("Exeter", "Midrium Bullet", true)]
    [InlineData("Exeter", "Midrium Bolt", false)]
    [InlineData("Wingcutter +1", "Chapuli Arrow", false)]
    [InlineData("Marsyas", "Crepuscular Pebble", true)]
    public async Task RealItems_PairAsInGame(string rangedName, string ammoName, bool valid)
    {
        var ranged = (await Slot("ranged")).First(i => i.Name == rangedName);
        var ammo = (await Slot("ammo")).First(i => i.Name == ammoName);

        GearCompatibility.IsRangedAmmoValid(ranged, ammo).Should().Be(valid);
    }
}
