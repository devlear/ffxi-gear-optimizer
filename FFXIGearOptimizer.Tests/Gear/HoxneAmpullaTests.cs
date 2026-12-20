using System.Text.Json;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Engine;

namespace FFXIGearOptimizer.Tests.Gear;

[Trait("Category", "Data")]
public class HoxneAmpullaTests
{
    private static GearItem Ampulla() =>
        JsonSerializer.Deserialize<List<GearItem>>(TestStaticData.Real().GetText("data/ammo.json"),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!.Single(i => i.Name == "Hoxne Ampulla");

    [Fact]
    public void Equipped_ItGivesDoubleAttack100()
    {
        var calculator = new EngineCalculator(new EngineMapping(new EngineHost(TestStaticData.Real())));
        var setup = calculator.CreateSetup("THF", "NIN", null);

        var without = calculator.ComputePlayer(setup, []);
        var with = calculator.ComputePlayer(setup, [new("ammo", Ampulla())]);

        with.EmptiedSlots.Should().BeEmpty();
        (with.Stats![Stat.DoubleAttack] - without.Stats![Stat.DoubleAttack]).Should().Be(100);
    }

    [Fact]
    public void ItIsRare() => Ampulla().Rare.Should().BeTrue();
}
