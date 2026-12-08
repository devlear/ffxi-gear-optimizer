using AwesomeAssertions;
using FFXIGearOptimizer.Core.Enemies.Models;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Jobs.Services;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Mechanics.Services;
using FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.Core.Repositories;
using FFXIGearOptimizer.Core.Spells.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace FFXIGearOptimizer.Tests.Mechanics;

/// <summary>
/// Narrowing loses nothing on the engine, for the goals outside the stat sheet (casting time and recast with Arts/Grimoire gear,
/// gear totals), for weapon skill damage, and for a goal the narrowing table does not list: on a slice of the real gear, the
/// narrowed run's fitness is the unnarrowed run's.
/// </summary>
[Trait("Category", "Data")]
public class NarrowingDataTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly string[] AllSlots =
    [
        "main", "sub", "ranged", "ammo", "head", "neck", "ear1", "ear2",
        "body", "hands", "ring1", "ring2", "back", "waist", "legs", "feet",
    ];

    private IServiceProvider Sp => factory.Services;

    /// <summary>The job's real gear, every 5th item per slot plus <paramref name="include"/> (so the unnarrowed run stays quick).</summary>
    private async Task<Dictionary<string, List<GearItem>>> Slice(string job, params string[] include)
    {
        var all = Sp.GetRequiredService<IGearService>();
        var gear = new Dictionary<string, List<GearItem>>();
        foreach (var slot in AllSlots)
        {
            var items = (await all.GetEquipmentBySlot(slot)).Where(i => i.Jobs.Contains(job, StringComparer.OrdinalIgnoreCase)
                || i.Jobs.Contains("All", StringComparer.OrdinalIgnoreCase)).ToList();
            gear[slot] = [.. items.Where((i, n) => n % 5 == 0 || include.Contains(i.Name)).Distinct()];
        }
        foreach (var name in include)
            gear.Values.Should().Contain(list => list.Any(i => i.Name == name), $"{name} is in the slice");
        return gear;
    }

    private OptimizationService Service(Dictionary<string, List<GearItem>> gear, OptimizerState state, bool disableNarrowing)
    {
        var mock = new Mock<IGearService>();
        mock.Setup(m => m.GetEquipmentBySlot(It.IsAny<string>()))
            .ReturnsAsync((string slot) => gear.TryGetValue(slot, out var items) ? items.ToList() : new List<GearItem>());
        return new OptimizationService(mock.Object, Sp.GetRequiredService<ITraitService>(), state, Sp.GetRequiredService<PlayerState>(),
            Sp.GetRequiredService<IHillClimbStatSource>(), Sp.GetRequiredService<IRepository<Enemy>>(),
            spellRepository: Sp.GetRequiredService<IRepository<Spell>>())
        {
            DisableNarrowing = disableNarrowing,
        };
    }

    private async Task<(OptimizationResult Unnarrowed, OptimizationResult Narrowed, OptimizationService NarrowedService)> Both(
        Dictionary<string, List<GearItem>> gear, OptimizerState state, OptimizationRequest request)
    {
        var ct = TestContext.Current.CancellationToken;
        var unnarrowed = await Service(gear, state, disableNarrowing: true).OptimizeAsync(request, ct);
        var service = Service(gear, state, disableNarrowing: false);
        var narrowed = await service.OptimizeAsync(request, ct);
        return (unnarrowed, narrowed, service);
    }

    private static OptimizationRequest Request(string job, string sub, List<OptimizationObjective> objectives,
        List<OptimizationConstraint>? constraints = null, string? spell = null, List<string>? locked = null) => new(
        objectives, constraints ?? [], locked ?? ["main", "sub", "ranged"], job, sub, 99, 0, 0, new Dictionary<string, GearItem?>(),
        SelectedSpell: spell);

    [Fact]
    public async Task CastTime_UnderDarkArts_KeepsGrimoireGear()
    {
        // Pedagogy Mortarboard +3's Grimoire casting time is a nested ability stat; Amalric Coif +1 beats it on every plain key.
        var gear = await Slice("sch", "Pedagogy Mortarboard +3", "Amalric Coif +1", "Academic's Loafers +1", "Academic's Loafers +3");
        var state = new OptimizerState();
        state.Buffs.DarkArts = true;
        var request = Request("SCH", "RDM", [new("Cast Time", OptimizationTarget.Minimize, 10), new("HP", OptimizationTarget.Maximize, 0.01)],
            spell: "Stone V");

        var (unnarrowed, narrowed, service) = await Both(gear, state, request);

        service.LastDiagnostics!.Narrowed.Should().BeTrue();
        narrowed.FitnessScore.Should().Be(unnarrowed.FitnessScore);

        // The case itself: Amalric Coif +1 is at least as good on every plain key, so only the nested Grimoire key keeps Pedagogy.
        var run = Sp.GetRequiredService<IHillClimbStatSource>().ForRun(new HillClimbRunContext(request, state.Buffs, state.Debuffs,
            "SCH", "RDM", null, 1000, null, false, gear.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<GearItem?>)[.. kv.Value]),
            (await Sp.GetRequiredService<IRepository<Spell>>().GetAllAsync()).First(s => s.Name == "Stone V")));
        var heads = gear["head"].Where(i => i.Name is "Pedagogy Mortarboard +3" or "Amalric Coif +1").ToList();
        var kept = CandidateNarrower.Narrow("head", heads, CandidateNarrower.InputsFor(request)!, i => run.NarrowingStats(i, "head")!, null,
            i => run.AlwaysKeep(i, "head"));
        kept.Select(i => i.Name).Should().Contain("Pedagogy Mortarboard +3");
    }

    [Fact]
    public async Task Recast_UnderLightArts_NarrowedEqualsUnnarrowed()
    {
        var gear = await Slice("sch", "Pedagogy Mortarboard +3", "Academic's Loafers +3");
        var state = new OptimizerState();
        state.Buffs.LightArts = true;
        var request = Request("SCH", "WHM", [new("Recast", OptimizationTarget.Minimize, 10), new("HP", OptimizationTarget.Maximize, 0.01)],
            spell: "Cure IV");

        var (unnarrowed, narrowed, service) = await Both(gear, state, request);

        service.LastDiagnostics!.Narrowed.Should().BeTrue();
        narrowed.FitnessScore.Should().Be(unnarrowed.FitnessScore);
    }

    [Fact]
    public async Task GearTotal_NarrowedEqualsUnnarrowed()
    {
        var gear = await Slice("rdm");
        var request = Request("RDM", "WHM", [new("Enhancing Duration", OptimizationTarget.Maximize, 10), new("HP", OptimizationTarget.Maximize, 0.01)]);

        var (unnarrowed, narrowed, service) = await Both(gear, new OptimizerState(), request);

        service.LastDiagnostics!.Narrowed.Should().BeTrue();
        narrowed.FitnessScore.Should().Be(unnarrowed.FitnessScore);
        unnarrowed.FitnessScore.Should().BeGreaterThan(100, "the slice holds enhancing-duration gear");
    }

    [Theory]
    [InlineData("DA", 10)]          // in the narrowing table
    [InlineData("Subtle Blow", 10)] // outside it: its items are kept, the rest narrows
    public async Task WsDamage_WithAConstraint_NarrowedEqualsUnnarrowed(string constraintStat, double floor)
    {
        var gear = await Slice("war");
        var naegling = (await Sp.GetRequiredService<IGearService>().GetEquipmentBySlot("main")).First(i => i.Name == "Naegling");
        var toad = (await Sp.GetRequiredService<IRepository<Enemy>>().GetAllAsync()).First(e => e.Name == "Apex Knight Lugcrawler");
        var request = Request("WAR", "SAM", [new("WS Damage", OptimizationTarget.Maximize)],
            [new(constraintStat, ConstraintOperator.GreaterThanOrEqual, floor)]) with
        {
            CurrentGear = new Dictionary<string, GearItem?> { ["main"] = naegling },
            SelectedWeaponSkill = "Savage Blade", SelectedTpLevel = 1500, SelectedEnemyId = toad.Id.ToString(),
        };

        var (unnarrowed, narrowed, service) = await Both(gear, new OptimizerState(), request);

        service.LastDiagnostics!.Narrowed.Should().BeTrue();
        narrowed.FitnessScore.Should().Be(unnarrowed.FitnessScore);
        unnarrowed.FitnessScore.Should().BeGreaterThan(0);
    }
}
