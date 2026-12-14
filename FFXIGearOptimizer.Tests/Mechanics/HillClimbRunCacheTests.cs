using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Enemies.Models;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Mechanics.Services;
using FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.Repositories;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using FFXIGearOptimizer.Tests.EngineAdapter;

namespace FFXIGearOptimizer.Tests.Mechanics;

/// <summary>
/// The hill-climb's per-run stats (the engine's run setup and item lookups): each gives exactly what the calculator gives, bit
/// for bit, and a run with other inputs never sees another run's cached values.
/// </summary>
public class HillClimbRunCacheTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly string[] AllSlots =
    [
        "main", "sub", "ranged", "ammo", "head", "neck", "ear1", "ear2",
        "body", "hands", "ring1", "ring2", "back", "waist", "legs", "feet",
    ];

    private async Task<Dictionary<string, List<GearItem>>> GearFor(string job)
    {
        var gear = factory.Services.GetRequiredService<IGearService>();
        var bySlot = new Dictionary<string, List<GearItem>>();
        foreach (var slot in AllSlots)
        {
            bySlot[slot] = (await gear.GetEquipmentBySlot(slot))
                .Where(i => i.Jobs.Contains(job, StringComparer.OrdinalIgnoreCase) || i.Jobs.Contains("All", StringComparer.OrdinalIgnoreCase))
                .ToList();
        }
        return bySlot;
    }

    /// <summary>Random sets from <paramref name="gear"/>, some slots empty, in the hill-climb's slot order.</summary>
    private static List<Dictionary<string, GearItem?>> RandomSets(Dictionary<string, List<GearItem>> gear, int count, int seed)
    {
        var random = new Random(seed);
        var sets = new List<Dictionary<string, GearItem?>>();
        for (int n = 0; n < count; n++)
        {
            var set = new Dictionary<string, GearItem?>();
            foreach (var slot in AllSlots)
            {
                var items = gear[slot];
                set[slot] = items.Count == 0 || random.Next(6) == 0 ? null : items[random.Next(items.Count)];
            }
            sets.Add(set);
        }
        return sets;
    }

    private static BuffState Buffs()
    {
        var buffs = new BuffState
        {
            Haste2 = true, Berserk = true, Warcry = true, Hasso = true, SaberDance = true, ClosedPosition = true,
            DoubleShot = true, TripleShot = true, Innin = true, ProtectV = true, ShellV = true, Temper2 = true,
        };
        buffs.Song1 = "Honor March";
        buffs.Song2 = "Valor Minuet V";
        buffs.Roll1 = "Chaos Roll";
        buffs.Geo = "Fury";
        return buffs;
    }

    // ---- The hill climb's run stats (engine) ----

    private async Task<HillClimbRunContext> WsContext(string mainJob, string subJob, string ws, int tp, string enemyName, BuffState buffs, DebuffState debuffs)
    {
        var toad = (await factory.Services.GetRequiredService<IRepository<Enemy>>().GetAllAsync()).First(e => e.Name == enemyName);
        var request = GoalRunScorer.PrepareRequest(new OptimizationRequest(
            [], [], [], mainJob, subJob, 99, 0, 0, new Dictionary<string, GearItem?>(),
            SelectedWeaponSkill: ws, SelectedTpLevel: tp, SelectedEnemyId: toad.Id.ToString(),
            Goals:
            [
                new("Accuracy", StatGoalKind.AtLeast, 1200),
                new("DT", StatGoalKind.AtLeast, 20),
                new("WS Damage", StatGoalKind.Maximize),
                new("STR", StatGoalKind.Maximize, Priority: 2),
                new("Weapon Skill Damage", StatGoalKind.Maximize, Priority: 3),
            ]));
        return new HillClimbRunContext(request, buffs, debuffs, mainJob, subJob, ws, tp, new EnemyDto(toad), HasDualWield: true,
            new Dictionary<string, IReadOnlyList<GearItem?>>());
    }

    private HillClimbEvaluatorCore Core() => new(factory.Services.GetRequiredService<IHillClimbStatSource>());

    /// <summary>The calculator's own figures for each goal of <paramref name="ctx"/> (what the calculator page shows).</summary>
    private static double[] CalculatorValues(HillClimbRunContext ctx, IReadOnlyDictionary<string, GearItem?> set)
    {
        var calculator = TestEngine.Calculator;
        var setup = calculator.CreateSetup(ctx.MainJob, ctx.SubJob, ctx.Buffs, BuildInputs.From(ctx.Request));
        var enemy = EngineCalculator.CreateEnemy(ctx.Enemy!, ctx.Debuffs, ctx.Buffs);
        var player = calculator.ComputePlayer(setup, set);
        var ws = calculator.ComputeWs(setup, enemy, ctx.WsName!, ctx.Tp, set);
        return ctx.Request.Objectives.Select(o => o.Stat).Concat(ctx.Request.Constraints.Select(c => c.Stat))
            .Select(name => EngineStatNames.Translate(name, ctx.WsName))
            .Select(goal => goal.Source == EngineStatSource.WeaponSkillDamage
                ? (ws.Status == CalculationStatus.Ok ? ws.Damage : 0)
                : goal.TryRead(player.Stats!, out var v) ? v : double.NaN)
            .ToArray();
    }

    private static double[] Read(IHillClimbRunStats run, IReadOnlyDictionary<string, GearItem?> set)
    {
        var values = new double[run.GoalCount];
        run.Read(set, values);
        return values;
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task RunStats_AreTheCalculatorsFigures_BitForBit()
    {
        var core = Core();
        var debuffs = new DebuffState { DiaLevel = "Dia III", DefenseDownEffect = "Angon", BoxStepLevel = 3 };
        var cases = new[]
        {
            (Ctx: await WsContext("WHM", "THF", "Black Halo", 1000, "Apex Knight Lugcrawler", new BuffState(), new DebuffState()), Job: "WHM"),
            (Ctx: await WsContext("RDM", "NIN", "Savage Blade", 1500, "Apex Bat", Buffs(), debuffs), Job: "RDM"),
            (Ctx: await WsContext("SAM", "WAR", "Tachi: Fudo", 2000, "Apex Knight Lugcrawler", Buffs(), debuffs), Job: "SAM"),
        };

        foreach (var (ctx, job) in cases)
        {
            var run = core.RunStats(ctx);
            Enumerable.Range(0, run.GoalCount).Where(run.IsSkipped).Should().BeEmpty();
            int damaging = 0;
            foreach (var set in RandomSets(await GearFor(job), 60, seed: 21))
            {
                var values = Read(run, set);
                var expected = CalculatorValues(ctx, set);
                values.Select(BitConverter.DoubleToInt64Bits).Should().Equal(expected.Select(BitConverter.DoubleToInt64Bits), job);
                if (values[0] > 0) damaging++;
            }
            damaging.Should().BeGreaterThan(0, $"some {job} sets can use the weapon skill");
        }
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task RunStats_ArePerRun_SoChangedInputsAreNeverServedStale()
    {
        var shared = Core();
        var first = await WsContext("WHM", "THF", "Black Halo", 1000, "Apex Knight Lugcrawler", new BuffState(), new DebuffState());
        // Each input a run holds, changed: TP, enemy, weapon skill, buffs, debuffs and the build.
        var others = new[]
        {
            first with { Tp = 2500 },
            first with { Enemy = (await WsContext("WHM", "THF", "Black Halo", 1000, "Apex Bat", new BuffState(), new DebuffState())).Enemy },
            first with { WsName = "Judgment" },
            first with { Buffs = Buffs() },
            first with { Debuffs = new DebuffState { DiaLevel = "Dia III", DefenseDownEffect = "Angon" } },
            first with { Request = first.Request with { Build = BuildInputs.From(first.Request) with { MasterLevel = 50 } } },
        };

        var sets = RandomSets(await GearFor("WHM"), 30, seed: 8);
        foreach (var set in sets)
        {
            // Interleaved on one evaluator, as overlapping runs would be; each checked against a fresh evaluator.
            foreach (var ctx in others.Prepend(first))
            {
                var expected = Core().Score(ctx, set);
                var actual = shared.Score(ctx, set);
                actual.Select(BitConverter.DoubleToInt64Bits).Should().Equal(expected.Select(BitConverter.DoubleToInt64Bits));
            }
        }

        others.Prepend(first).Select(shared.RunStatsFor).Should().OnlyHaveUniqueItems().And.NotContainNulls();
        shared.RunStats(first).Should().BeSameAs(shared.RunStats(first));
        // A changed input does change the score, so a stale run would have been caught above.
        var firstRun = Core().RunStats(first);
        var withWeapon = sets.First(s => Read(firstRun, s)[0] > 0);
        for (int i = 0; i < others.Length; i++)
            Core().Score(others[i], withWeapon).Should().NotEqual(Core().Score(first, withWeapon), $"change {i}");
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task RunStats_MapEachCandidateOnce_WhateverTheEvaluations()
    {
        var gear = await GearFor("WAR");
        var ctx = (await WsContext("WAR", "SAM", "Upheaval", 1500, "Apex Knight Lugcrawler", Buffs(), new DebuffState())) with
        {
            Candidates = gear.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<GearItem?>)[null, .. kv.Value]),
        };
        var core = Core();
        var run = (EngineHillClimbStats.Run)core.RunStats(ctx);
        int mapped = run.LookupCount;
        mapped.Should().Be(gear.Sum(kv => kv.Value.Distinct(ReferenceEqualityComparer.Instance).Count()),
            "each candidate of each slot is mapped once, when the run starts");

        foreach (var set in RandomSets(gear, 200, seed: 4)) core.Score(ctx, set);
        run.LookupCount.Should().Be(mapped, "no evaluation maps an item again");

        // Items outside the lists (a worker decodes a new copy in every batch) are mapped once per name, then reused.
        foreach (var copy in Enumerable.Range(0, 5).Select(_ => gear["head"][0] with { }))
            core.Score(ctx, new Dictionary<string, GearItem?> { ["head"] = copy });
        run.LookupCount.Should().Be(mapped + 1);
    }
}
