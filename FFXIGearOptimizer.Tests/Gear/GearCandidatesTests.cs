using AwesomeAssertions;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Gear.Model;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Jobs.Models;
using FFXIGearOptimizer.Core.Jobs.Services;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.Core.Repositories;
using FFXIGearOptimizer.Tests.Player;
using Moq;
using Xunit;

namespace FFXIGearOptimizer.Tests.Gear;

[Collection("PlayerState")]
public class GearCandidatesTests
{
    private static readonly Weapon Sword = new() { Name = "Naegling", Type = "Weapon", SkillType = "Sword", Jobs = ["WAR", "RDM"] };
    private static readonly Weapon SubOnlyDagger = new() { Name = "Sub Only", SkillType = "Dagger", Jobs = ["All"], SubHandOnly = true };
    private static readonly Weapon WhmClub = new() { Name = "Yagrush", SkillType = "Club", Jobs = ["WHM"] };

    private static readonly Ranged Bow = new() { Name = "Yoichinoyumi", SkillType = "Archery", Jobs = ["All"] };
    private static readonly Ranged TypedGun = new() { Name = "Fomalhaut", Type = "Gun", SkillType = "Marksmanship", Jobs = ["All"] };
    private static readonly Ammo Arrow = new() { Name = "Yoichi's Arrow", Type = "Arrow", Jobs = ["All"] };
    private static readonly Ammo Bullet = new() { Name = "Chrono Bullet", Type = "Bullet", Jobs = ["All"] };
    private static readonly Ammo StatAmmo = new() { Name = "Coiste Bodhar", Type = "Ammo", Jobs = ["All"] };

    private static IRepository<T> Repo<T>(params T[] items) where T : class
    {
        var mock = new Mock<IRepository<T>>();
        mock.Setup(r => r.GetAllAsync()).ReturnsAsync(items);
        return mock.Object;
    }

    private static GearService Service()
    {
        var traits = new Mock<ITraitService>();
        traits.Setup(t => t.GetActiveTraitsAsync(It.IsAny<string>(), It.IsAny<int>())).ReturnsAsync(Array.Empty<JobTrait>());
        return new GearService(
            Repo(Sword, SubOnlyDagger, WhmClub), Repo<Shield>(), Repo<Grip>(), Repo(Arrow, Bullet, StatAmmo), Repo(Bow, TypedGun),
            Repo<GearRecords>(), Repo<Neck>(), Repo<Earring>(), Repo<Body>(), Repo<Hands>(), Repo<Ring>(), Repo<Back>(),
            Repo<Waist>(), Repo<Legs>(), Repo<Feet>(), traits.Object);
    }

    private static PlayerState Player(Ranged? ranged = null)
    {
        var state = new PlayerState(TestStaticData.JobData());
        state.SetMainJob("WAR");
        state.Equipment["ranged"].EquippedItem = ranged;
        return state;
    }

    [Fact]
    public void For_KeepsOnlyItemsTheJobCanWearInTheSlot_NotExcluded()
    {
        var picked = GearCandidates.For([Sword, SubOnlyDagger, WhmClub, null], "main", "war",
            GearCandidates.Excluded(null), availability: null);

        picked.Select(i => i.Name).Should().Equal("Naegling");
        GearCandidates.For([Sword, WhmClub], "main", "WAR", GearCandidates.Excluded(["naegling"]), null).Should().BeEmpty();
    }

    [Fact]
    public void Excluded_IsNullWhenNothingIsExcluded()
    {
        GearCandidates.Excluded(null).Should().BeNull();
        GearCandidates.Excluded([]).Should().BeNull();
    }

    [Fact]
    public async Task Browser_MainSlot_MatchesTheOptimizersFilter()
    {
        var shown = await Service().GetEquipmentBySlot("main", "WAR", Player());

        shown.Select(i => i.Name).Should().BeEquivalentTo(
            GearCandidates.For([Sword, SubOnlyDagger, WhmClub], "main", "WAR", null, null).Select(i => i.Name));
    }

    [Theory]
    [InlineData("Yoichinoyumi")]
    [InlineData("Fomalhaut")]
    public async Task Browser_AmmoSlot_OffersWhatTheOptimizerAllowsWithTheRangedWeapon(string rangedName)
    {
        var ranged = rangedName == Bow.Name ? Bow : TypedGun;

        var shown = await Service().GetEquipmentBySlot("ammo", "WAR", Player(ranged));

        shown.Select(i => i.Name).Should().BeEquivalentTo(
            new GearItem[] { Arrow, Bullet, StatAmmo }.Where(a => GearCompatibility.IsRangedAmmoValid(ranged, a)).Select(a => a.Name));
    }

    [Fact]
    public async Task Browser_AmmoSlot_WithNoRangedWeapon_OffersAllAmmo()
    {
        var shown = await Service().GetEquipmentBySlot("ammo", "WAR", Player());

        shown.Select(i => i.Name).Should().BeEquivalentTo(["Yoichi's Arrow", "Chrono Bullet", "Coiste Bodhar"]);
    }
}
