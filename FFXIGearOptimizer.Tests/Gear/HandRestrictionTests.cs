using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Tests.Gear;

/// <summary>
/// Augmented one-handed JSE weapons ("Barfawc R25A") go only in the main hand, since their augments work only there;
/// their "(sub)" copies at base stats go only in the off hand.
/// </summary>
public class HandRestrictionTests
{
    private static readonly GearItem R25 = new() { Name = "Barfawc R25A", Name2 = "Barfawc R25A", SkillType = "Dagger", MainHandOnly = true, DMG = 137, HP = 10 };
    private static readonly GearItem SubCopy = new() { Name = "Barfawc (sub)", Name2 = "Barfawc (sub)", SkillType = "Dagger", SubHandOnly = true, DMG = 132, HP = 5 };
    private static readonly GearItem Plain = new() { Name = "Dagger", Name2 = "Dagger", SkillType = "Dagger", DMG = 100, HP = 1 };

    [Fact]
    public void CanEquipIn_RespectsTheHandFlags()
    {
        GearCompatibility.CanEquipIn(R25, "main").Should().BeTrue();
        GearCompatibility.CanEquipIn(R25, "sub").Should().BeFalse();
        GearCompatibility.CanEquipIn(SubCopy, "main").Should().BeFalse();
        GearCompatibility.CanEquipIn(SubCopy, "sub").Should().BeTrue();
        GearCompatibility.CanEquipIn(Plain, "sub").Should().BeTrue();
        GearCompatibility.CanEquipIn(R25, "head").Should().BeTrue();
    }

    [Fact]
    public void IsWeaponPairValid_RejectsAnR25VariantInSub_AndASubCopyInMain()
    {
        GearCompatibility.IsWeaponPairValid(R25, SubCopy, hasDualWield: true).Should().BeTrue();
        GearCompatibility.IsWeaponPairValid(Plain, R25, hasDualWield: true).Should().BeFalse();
        GearCompatibility.IsWeaponPairValid(SubCopy, Plain, hasDualWield: true).Should().BeFalse();
        GearCompatibility.IsWeaponPairValid(SubCopy, null, hasDualWield: true).Should().BeFalse();
        GearCompatibility.IsWeaponPairValid(R25, null, hasDualWield: false).Should().BeTrue();
    }

    [Fact]
    public void Builder_DualWield_NeverPutsAnR25VariantInSub()
    {
        var items = new Dictionary<string, IReadOnlyList<GearItem>>
        {
            ["main"] = [R25, SubCopy, Plain],
            ["sub"] = [R25, SubCopy, Plain],
        };
        var evaluator = new GoalEvaluator([new StatGoal("HP", StatGoalKind.Maximize)]);

        var weapons = CandidatePools.Build(items, new Dictionary<string, GearItem?>(), hasDualWield: true, evaluator, prune: false)
            .Single(p => p.Name == "weapons");
        var choices = weapons.Candidates.SelectMany(c => new[] { c.Items }.Concat(c.Equivalents)).ToList();

        choices.Should().NotBeEmpty();
        choices.Should().NotContain(c => c["sub"] != null && c["sub"]!.MainHandOnly);
        choices.Should().NotContain(c => c["main"] != null && c["main"]!.SubHandOnly);
        choices.Should().Contain(c => c["main"] == R25 && c["sub"] == SubCopy);
    }

    [Fact]
    public void AreExclusive_TreatsAnAugmentedCopyAsItsBaseItem()
    {
        var ring = new GearItem { Name = "Gelatinous Ring +1", Type = "Ring", Rare = true };
        var augmented = ring with { Name = "Gelatinous Ring +1 (Augmented)", Name2 = "Gelatinous Ring +1 (Augmented)" };
        var other = new GearItem { Name = "Defending Ring", Type = "Ring", Rare = true };

        GearCompatibility.AreExclusive(ring, augmented).Should().BeTrue();
        GearCompatibility.AreExclusive(augmented, ring).Should().BeTrue();
        GearCompatibility.AreExclusive(augmented, other).Should().BeFalse();
        GearCompatibility.BlocksHead(new GearItem { Name = "Lugra Cloak +1 (Augmented)" }).Should().BeTrue();
    }

    [Fact]
    public void Wire_CarriesTheHandFlags()
    {
        var bestSet = new Dictionary<string, GearItem?> { ["main"] = R25 };
        var json = HillClimbWire.SerializeCandidates(Guid.NewGuid(), HillClimbItemIndex.Empty, bestSet, "sub", [SubCopy]);

        var decoded = HillClimbWire.DecodeCandidates(json);
        decoded.BestSet["main"]!.MainHandOnly.Should().BeTrue();
        decoded.Items.Single()!.SubHandOnly.Should().BeTrue();
        decoded.Items.Single()!.MainHandOnly.Should().BeFalse();
    }
}
