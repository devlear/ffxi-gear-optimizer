using AwesomeAssertions;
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
public class GearServiceSubFilterTests
{
    private static readonly Weapon TypedSword = new() { Name = "Naegling", Type = "Weapon", SkillType = "Sword", Jobs = ["All"] };
    private static readonly Weapon UntypedClub = new() { Name = "Gada", SkillType = "Club", Jobs = ["All"] };
    private static readonly Weapon UntypedStaff = new() { Name = "Reikikon", SkillType = "Staff", Jobs = ["All"] };
    private static readonly Weapon UntypedH2H = new() { Name = "Karambit", SkillType = "Hand-to-Hand", Jobs = ["All"] };
    private static readonly Shield AShield = new() { Name = "Genmei Shield", Type = "Shield", SkillType = "Shield", Jobs = ["All"] };
    private static readonly Grip AGrip = new() { Name = "Enki Strap", Type = "Grip", SkillType = "None", Jobs = ["All"] };

    private static IRepository<T> Repo<T>(params T[] items) where T : class
    {
        var mock = new Mock<IRepository<T>>();
        mock.Setup(r => r.GetAllAsync()).ReturnsAsync(items);
        return mock.Object;
    }

    private static GearService CreateService(bool dualWield, string? onlyJob = null)
    {
        var traits = new Mock<ITraitService>();
        traits.Setup(t => t.GetActiveTraitsAsync(It.IsAny<string>(), It.IsAny<int>()))
            .ReturnsAsync((string job, int _) => dualWield && (onlyJob == null || string.Equals(job, onlyJob, StringComparison.OrdinalIgnoreCase))
                ? [new JobTrait { Name = "Dual Wield", Level = 1, Value = 1 }] : Array.Empty<JobTrait>());

        return new GearService(
            Repo(TypedSword, UntypedClub, UntypedStaff, UntypedH2H),
            Repo(AShield), Repo(AGrip), Repo<Ammo>(), Repo<Ranged>(), Repo<GearRecords>(), Repo<Neck>(),
            Repo<Earring>(), Repo<Body>(), Repo<Hands>(), Repo<Ring>(), Repo<Back>(), Repo<Waist>(),
            Repo<Legs>(), Repo<Feet>(), traits.Object);
    }

    private static async Task<IReadOnlyList<string>> SubNames(bool dualWield, GearItem? main, string? dualWieldJob = null,
        string mainJob = "WAR", string subJob = "NIN")
    {
        var state = new PlayerState(TestStaticData.JobData());
        state.SetMainJob(mainJob);
        state.SetSubJob(subJob);
        state.Equipment["main"].EquippedItem = main;
        var items = await CreateService(dualWield, dualWieldJob).GetEquipmentBySlot("sub", "All", state);
        return items.Select(i => i.Name).ToList();
    }

    [Fact]
    public async Task OneHandMain_DualWieldFromTheSubJob_OffersOneHandWeapons()
    {
        var names = await SubNames(dualWield: true, main: TypedSword, dualWieldJob: "DNC", mainJob: "RDM", subJob: "DNC");
        names.Should().BeEquivalentTo(["Genmei Shield", "Naegling", "Gada"]);
    }

    [Fact]
    public async Task OneHandMain_WithDualWield_OffersShieldsAndOneHandWeaponsOnly()
    {
        var names = await SubNames(dualWield: true, main: TypedSword);
        names.Should().BeEquivalentTo(["Genmei Shield", "Naegling", "Gada"]);
    }

    [Fact]
    public async Task OneHandMain_WithoutDualWield_OffersShieldsOnly()
    {
        var names = await SubNames(dualWield: false, main: UntypedClub);
        names.Should().BeEquivalentTo(["Genmei Shield"]);
    }

    [Fact]
    public async Task TwoHandMain_OffersGripsOnly()
    {
        var names = await SubNames(dualWield: true, main: UntypedStaff);
        names.Should().BeEquivalentTo(["Enki Strap"]);
    }

    [Fact]
    public async Task HandToHandMain_OffersNothing()
    {
        var names = await SubNames(dualWield: true, main: UntypedH2H);
        names.Should().BeEmpty();
    }

    [Fact]
    public async Task EmptyMain_OffersShieldsOnly()
    {
        var names = await SubNames(dualWield: true, main: null);
        names.Should().BeEquivalentTo(["Genmei Shield"]);
    }
}
