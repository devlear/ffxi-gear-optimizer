using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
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
/// narrowed run's result is the unnarrowed run's.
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

    private async Task<(BuilderResult Unnarrowed, BuilderResult Narrowed, OptimizationService NarrowedService)> Both(
        Dictionary<string, List<GearItem>> gear, OptimizerState state, OptimizationRequest request)
    {
        var ct = TestContext.Current.CancellationToken;
        var unnarrowed = await Service(gear, state, disableNarrowing: true).OptimizeGoalsAsync(request, ct: ct);
        var service = Service(gear, state, disableNarrowing: false);
        var narrowed = await service.OptimizeGoalsAsync(request, ct: ct);
        return (unnarrowed, narrowed, service);
    }

    /// <summary>The goals, then WS Damage last unless they have it: an engine goal turns narrowing on (a run with no weapon skill skips its value).</summary>
    private static OptimizationRequest Request(string job, string sub, List<StatGoal> goals,
        string? spell = null, List<string>? locked = null) => new(
        [], [], locked ?? ["main", "sub", "ranged"], job, sub, 99, 0, 0, new Dictionary<string, GearItem?>(),
        SelectedSpell: spell,
        Goals: goals.Any(g => g.StatId == "WS Damage") ? goals : [.. goals, new("WS Damage", StatGoalKind.Maximize, Priority: 1 + goals.Max(g => g.Priority))]);

    [Fact]
    public async Task CastTime_UnderDarkArts_KeepsGrimoireGear()
    {
        // Pedagogy Mortarboard +3's Grimoire casting time is a nested ability stat; Amalric Coif +1 beats it on every plain key.
        var gear = await Slice("sch", "Pedagogy Mortarboard +3", "Amalric Coif +1", "Academic's Loafers +1", "Academic's Loafers +3");
        var state = new OptimizerState();
        state.Buffs.DarkArts = true;
        var request = Request("SCH", "RDM", [new("Cast Time", StatGoalKind.Minimize), new("HP", StatGoalKind.Maximize, Priority: 2)],
            spell: "Stone V");

        var (unnarrowed, narrowed, service) = await Both(gear, state, request);

        service.LastDiagnostics!.Narrowed.Should().BeTrue();
        narrowed.ShouldMatch(unnarrowed);

        // The case itself: Amalric Coif +1 is at least as good on every plain key, so only the nested Grimoire key (in the Cast Time
        // goal's vector) keeps Pedagogy.
        var prepared = GoalRunScorer.PrepareRequest(request);
        var context = new HillClimbRunContext(prepared, state.Buffs, state.Debuffs,
            "SCH", "RDM", null, 1000, null, false, gear.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<GearItem?>)[.. kv.Value]),
            (await Sp.GetRequiredService<IRepository<Spell>>().GetAllAsync()).First(s => s.Name == "Stone V"));
        var run = Sp.GetRequiredService<IHillClimbStatSource>().ForRun(context);
        var scorer = new GoalRunScorer(context, null);
        var goalVector = new GoalDominance(
            Enumerable.Range(0, scorer.Evaluator.VectorLength).Select(scorer.Evaluator.LowerIsBetter).ToArray(), i => scorer.ItemVector("head", i));
        var heads = gear["head"].Where(i => i.Name is "Pedagogy Mortarboard +3" or "Amalric Coif +1").ToList();
        var inputs = CandidateNarrower.InputsFor(prepared)!;
        var kept = CandidateNarrower.Narrow("head", heads, inputs, i => run.NarrowingStats(i, "head")!, null,
            i => run.AlwaysKeep(i, "head"), goals: goalVector);
        kept.Select(i => i.Name).Should().Contain("Pedagogy Mortarboard +3");
    }

    [Fact]
    public async Task Recast_UnderLightArts_NarrowedEqualsUnnarrowed()
    {
        var gear = await Slice("sch", "Pedagogy Mortarboard +3", "Academic's Loafers +3");
        var state = new OptimizerState();
        state.Buffs.LightArts = true;
        var request = Request("SCH", "WHM", [new("Recast", StatGoalKind.Minimize), new("HP", StatGoalKind.Maximize, Priority: 2)],
            spell: "Cure IV");

        var (unnarrowed, narrowed, service) = await Both(gear, state, request);

        service.LastDiagnostics!.Narrowed.Should().BeTrue();
        narrowed.ShouldMatch(unnarrowed);
    }

    [Fact]
    public async Task GearTotal_NarrowedEqualsUnnarrowed()
    {
        var gear = await Slice("rdm");
        var request = Request("RDM", "WHM", [new("Enhancing Magic Duration", StatGoalKind.Maximize), new("HP", StatGoalKind.Maximize, Priority: 2)]);

        var (unnarrowed, narrowed, service) = await Both(gear, new OptimizerState(), request);

        service.LastDiagnostics!.Narrowed.Should().BeTrue();
        narrowed.ShouldMatch(unnarrowed);
        unnarrowed.Totals.Single(t => t.StatId == "Enhancing Magic Duration").Raw.Should().BeGreaterThan(10, "the slice holds enhancing-duration gear");
    }

    [Theory]
    [InlineData("DA", 10)]          // in the narrowing table
    [InlineData("Subtle Blow", 10)] // a stat of its own: its items are kept when nothing else beats them on it
    public async Task WsDamage_WithAConstraint_NarrowedEqualsUnnarrowed(string constraintStat, double floor)
    {
        var gear = await Slice("war");
        var naegling = (await Sp.GetRequiredService<IGearService>().GetEquipmentBySlot("main")).First(i => i.Name == "Naegling");
        var toad = (await Sp.GetRequiredService<IRepository<Enemy>>().GetAllAsync()).First(e => e.Name == "Apex Knight Lugcrawler");
        var request = Request("WAR", "SAM", [new("WS Damage", StatGoalKind.Maximize), new(constraintStat, StatGoalKind.AtLeast, floor)]) with
        {
            CurrentGear = new Dictionary<string, GearItem?> { ["main"] = naegling },
            SelectedWeaponSkill = "Savage Blade", SelectedTpLevel = 1500, SelectedEnemyId = toad.Id.ToString(),
        };

        var (unnarrowed, narrowed, service) = await Both(gear, new OptimizerState(), request);

        service.LastDiagnostics!.Narrowed.Should().BeTrue();
        narrowed.ShouldMatch(unnarrowed);
        unnarrowed.Totals.Single(t => t.StatId == "WS Damage").Raw.Should().BeGreaterThan(0);
    }
}
