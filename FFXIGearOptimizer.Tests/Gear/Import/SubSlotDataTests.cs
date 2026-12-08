using System.Text.Json.Nodes;
using AwesomeAssertions;
using FFXIGearOptimizer.Tests.Data.StaticData;

namespace FFXIGearOptimizer.Tests.Gear.Import;

/// <summary>
/// shields.json holds the sub slot's grips and shields. GearCompatibility tells them apart by Type (a grip needs a
/// two-handed weapon in main), so an untyped grip would be offered beside a one-handed weapon as if it were a shield.
/// </summary>
public class SubSlotDataTests
{
    [Fact]
    [Trait("Category", "Data")]
    public void EveryShieldsJsonItem_IsTypedGripOrShield_GripsBeingTheOnesWithDamageAndDelay()
    {
        var root = CsprojItemExpander.FindRepoRoot();
        root.Should().NotBeNull();
        var items = JsonNode.Parse(File.ReadAllText(Path.Combine(root!, "FFXIGearOptimizer.Data", "data", "shields.json")))!
            .AsArray().Select(i => i!.AsObject()).ToList();

        items.Where(i => (string?)i["Type"] is not ("Grip" or "Shield")).Select(i => (string?)i["Name"])
            .Should().BeEmpty("every sub-slot item needs a Type GearCompatibility understands");
        items.Where(i => (string?)i["Type"] == "Grip" && !i.ContainsKey("DMG") && !i.ContainsKey("Delay"))
            .Select(i => (string?)i["Name"]).Should().BeEmpty("grips come from the weapon exports, with DMG and Delay");
        items.Single(i => (string?)i["Name"] == "Pax Grip")["Type"]!.GetValue<string>().Should().Be("Grip");
        items.Single(i => (string?)i["Name"] == "Genmei Shield")["Type"]!.GetValue<string>().Should().Be("Shield");
    }
}
