using AwesomeAssertions;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;
using Xunit;

namespace FFXIGearOptimizer.Tests.Player;

/// <summary>
/// Main/sub validation must classify the sub item by SkillType: weapons.json leaves "Type" unset
/// for most weapons (e.g. Reikikon).
/// </summary>
[Collection("PlayerState")]
public class PlayerStateWeaponValidationTests
{
    private static readonly GearItem UntypedClub = new() { Name = "Gada", SkillType = "Club" };
    private static readonly GearItem UntypedStaff = new() { Name = "Reikikon", SkillType = "Staff" };
    private static readonly GearItem Shield = new() { Name = "Genmei Shield", Type = "Shield", SkillType = "Shield" };
    private static readonly GearItem Grip = new() { Name = "Enki Strap", Type = "Grip", SkillType = "None" };
    private static readonly GearItem H2H = new() { Name = "Karambit", SkillType = "Hand-to-Hand" };

    private static List<string> Errors(GearItem? main, GearItem? sub)
    {
        var state = new PlayerState(TestStaticData.JobData());
        state.Equipment["main"].EquippedItem = main;
        state.Equipment["sub"].EquippedItem = sub;
        return state.ValidationErrors;
    }

    [Fact]
    public void OneHandMain_UntypedStaffInSub_IsAnError()
    {
        Errors(UntypedClub, UntypedStaff).Should().Contain(e => e.Contains("one-handed weapons can be dual-wielded"));
    }

    [Fact]
    public void EmptyMain_UntypedWeaponInSub_IsAnError()
    {
        Errors(null, UntypedClub).Should().Contain(e => e.Contains("requires a one-handed weapon in the Main slot"));
    }

    [Fact]
    public void ValidPairs_HaveNoWeaponErrors()
    {
        Errors(UntypedClub, Shield).Should().BeEmpty();
        Errors(UntypedClub, UntypedClub with { Name = "Gada II" }).Should().BeEmpty();
        Errors(UntypedStaff, Grip).Should().BeEmpty();
        Errors(null, Shield).Should().BeEmpty();
    }

    [Fact]
    public void HandToHandMain_WithShield_IsStillAnError()
    {
        // Pre-existing PlayerState behaviour (H2H validated like a 2H weapon) is kept.
        Errors(H2H, Shield).Should().Contain(e => e.Contains("Two-handed weapons only allow Grips"));
    }
}
