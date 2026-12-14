using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Enemies.Models;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Jobs.Models;
using FFXIGearOptimizer.Core.Jobs.Services;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Mechanics.Services;
using FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.Core.Repositories;
using FFXIGearOptimizer.Core.Spells;
using FFXIGearOptimizer.Core.Spells.Models;
using FFXIGearOptimizer.Engine;
using FFXIGearOptimizer.Tests.EngineAdapter;
using Moq;

namespace FFXIGearOptimizer.Tests.Mechanics;

/// <summary>
/// The hill-climb's "Spell Damage" goal. The search over made-up gear uses a stand-in damage (<see cref="TestStatSource"/>); the
/// figure itself is the engine calculator's (<see cref="SpellDamageGoalEngineTests"/>).
/// </summary>
public class SpellDamageGoalTests
{
    internal static readonly string[] AllSlots =
    [
        "main", "sub", "ranged", "ammo", "head", "neck", "ear1", "ear2",
        "body", "hands", "ring1", "ring2", "back", "waist", "legs", "feet",
    ];

    internal static Dictionary<string, GearItem?> EmptySet() => AllSlots.ToDictionary(s => s, _ => (GearItem?)null);

    internal static Spell StoneVi() => new()
    {
        Name = "Stone VI", Type = SpellType.ElementalMagic, Element = "Earth", Tier = "VI", MpCost = 237, Jobs = ["blm"],
    };

    internal static Enemy TestEnemy() => new()
    {
        Id = 7, Name = "Test Enemy", Level = 135, Defense = 1200, Evasion = 1100, INT = 290, MagicEvasion = 600, MagicDefense = 30, MagicDt = 0,
    };

    private static readonly List<string> AllJobs = ["All"];

    private static GearItem MageHat => new() { Name = "Mage Hat", Jobs = AllJobs, Type = "Equipment", INT = 30, MagicAttack = 40, MagicAccuracy = 30 };
    private static GearItem WarriorHelm => new() { Name = "Warrior Helm", Jobs = AllJobs, Type = "Equipment", STR = 40, Attack = 40, Accuracy = 40 };

    /// <summary>A stand-in spell damage that rises with INT, Magic Attack and Magic Accuracy.</summary>
    private static TestStatSource NukeStats() => new((_, goal, set) => goal == HillClimbEvaluatorCore.SpellDamage
        ? 1000 + set.Values.Where(i => i != null).Sum(i => i!.INT * 3 + i.MagicAttack * 5 + i.MagicAccuracy)
        : null);

    internal static OptimizationService Service(Dictionary<string, List<GearItem>> gear, IHillClimbStatSource stats, bool disableNarrowing = false,
        bool cooperative = false)
    {
        var gearService = new Mock<IGearService>();
        gearService.Setup(m => m.GetEquipmentBySlot(It.IsAny<string>()))
            .ReturnsAsync((string slot) => gear.TryGetValue(slot, out var items) ? items.ToList() : new List<GearItem>());
        var traits = new Mock<ITraitService>();
        traits.Setup(m => m.GetActiveTraitsAsync(It.IsAny<string>(), It.IsAny<int>())).ReturnsAsync(Enumerable.Empty<JobTrait>());
        var enemies = new Mock<IRepository<Enemy>>();
        enemies.Setup(e => e.GetByIdAsync(It.IsAny<int>())).ReturnsAsync(TestEnemy());
        var spells = new Mock<IRepository<Spell>>();
        spells.Setup(s => s.GetAllAsync()).ReturnsAsync([StoneVi()]);

        return new OptimizationService(gearService.Object, traits.Object,
            new OptimizerState(), new PlayerState(TestStaticData.JobData()), stats, enemies.Object,
            spellRepository: spells.Object)
        {
            DisableNarrowing = disableNarrowing,
            AllowStatOnlyGoals = true,
            ForceCooperative = cooperative,
            YieldAsync = () => Task.CompletedTask,
        };
    }

    internal static OptimizationRequest NukeRequest(List<OptimizationObjective> objectives, bool burst = true) => new(
        objectives, [], ["main", "sub", "ranged"], "BLM", "RDM", 99, 0, 0, new Dictionary<string, GearItem?>(),
        SelectedEnemyId: "7", SelectedSpell: "Stone VI", MagicBurst: burst);

    internal static OptimizationRequest NukeGoalRequest(List<StatGoal> goals, bool burst = true) => new(
        [], [], ["main", "sub", "ranged"], "BLM", "RDM", 99, 0, 0, new Dictionary<string, GearItem?>(),
        SelectedEnemyId: "7", SelectedSpell: "Stone VI", MagicBurst: burst, Goals: goals);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SpellGoal_PrefersMagicGear_OverMeleeGear(bool cooperative)
    {
        var gear = new Dictionary<string, List<GearItem>> { ["head"] = [WarriorHelm, MageHat] };

        var nuke = await Service(gear, NukeStats(), cooperative: cooperative).OptimizeGoalsAsync(
            NukeGoalRequest([new(EngineStatNames.SpellDamage, StatGoalKind.Maximize)]), ct: TestContext.Current.CancellationToken);
        var melee = await Service(gear, NukeStats(), cooperative: cooperative).OptimizeGoalsAsync(
            NukeGoalRequest([new("STR", StatGoalKind.Maximize)]), ct: TestContext.Current.CancellationToken);

        nuke.BestSet["head"]!.Name.Should().Be("Mage Hat");
        nuke.Totals.Single().Raw.Should().Be(1000 + 30 * 3 + 40 * 5 + 30, "the goal's value is the spell's damage");
        melee.BestSet["head"]!.Name.Should().Be("Warrior Helm", "the same gear with a melee goal picks the melee item");
    }

    [Fact]
    public async Task SpellGoal_CombinesWithRequirements()
    {
        var dtHat = new GearItem
        {
            Name = "Tank Hat", Jobs = AllJobs, Type = "Equipment", INT = 5,
            AdditionalData = new() { ["DT"] = System.Text.Json.JsonSerializer.SerializeToElement(-10) },
        };
        var gear = new Dictionary<string, List<GearItem>> { ["head"] = [MageHat, dtHat] };

        var result = await Service(gear, NukeStats()).OptimizeGoalsAsync(
            NukeGoalRequest([new("DT", StatGoalKind.AtLeast, 10), new(EngineStatNames.SpellDamage, StatGoalKind.Maximize)]),
            ct: TestContext.Current.CancellationToken);

        result.BestSet["head"]!.Name.Should().Be("Tank Hat", "the DT floor wins over raw spell damage");
        result.RequirementsMet.Should().BeTrue();
        result.Totals.Single(t => t.StatId == EngineStatNames.SpellDamage).Raw.Should().BePositive();
    }

    [Fact]
    public async Task SpellGoal_NarrowedMatchesUnnarrowed()
    {
        var gear = OptimizationExclusionTests.MixedStatGear();
        gear["head"] = [.. gear["head"], MageHat, WarriorHelm];
        var request = NukeGoalRequest([new(EngineStatNames.SpellDamage, StatGoalKind.Maximize), new("HP", StatGoalKind.Maximize, Priority: 2)]);

        var unnarrowed = await Service(gear, NukeStats(), disableNarrowing: true).OptimizeGoalsAsync(request, ct: TestContext.Current.CancellationToken);
        var narrowed = await Service(gear, NukeStats()).OptimizeGoalsAsync(request, ct: TestContext.Current.CancellationToken);

        // Equally fit items can differ between the two (narrowing keeps one of a tied group), so the goals' totals are compared.
        GoalRunAsserts.Raws(narrowed).Should().Equal(GoalRunAsserts.Raws(unnarrowed));
    }

    [Theory]
    [InlineData(false, false, "Earth", "None")]
    [InlineData(true, false, "None", "None")]
    [InlineData(true, false, "Earth", "Sandstorm")]
    [InlineData(false, true, "Earth", "Sandstorm II")]
    [InlineData(true, true, "Water", "Rainstorm II")]
    [InlineData(true, false, "Wind", "Windstorm")]
    [InlineData(false, true, "Fire", "Firestorm II")]
    [InlineData(false, true, "Ice", "Hailstorm II")]
    [InlineData(false, true, "Thunder", "Thunderstorm II")]
    [InlineData(false, true, "Light", "Aurorastorm II")]
    [InlineData(false, true, "dark", "Voidstorm II")]
    public void StormSpell_NamesTheStormTheBuffsCast(bool storm, bool storm2, string element, string expected)
    {
        GearWeather.StormSpell(new BuffState { Storm = storm, Storm2 = storm2, StormElement = element }).Should().Be(expected);
        GearWeather.StormSpell(null).Should().Be("None");
    }

    // ---- Narrowing ----

    [Fact]
    public void Narrowing_SpellDamage_ComparesEveryStat_HigherIsBetter()
    {
        var inputs = CandidateNarrower.InputsFor(NukeRequest([new(HillClimbEvaluatorCore.SpellDamage, OptimizationTarget.Maximize)]));

        inputs.Should().Equal(new NarrowingInput(NarrowingInput.AllStats, InputDirection.Higher));
    }

    [Fact]
    public void Narrowing_SpellDamage_KeepsWhatTheSourceKeeps_AndAnyItemBetterOnOneStat()
    {
        var plain = new GearItem { Name = "Plain Belt", Jobs = AllJobs, Type = "Equipment", INT = 20, MagicAttack = 10 };
        var mabBelt = new GearItem { Name = "MAB Belt", Jobs = AllJobs, Type = "Equipment", INT = 10, MagicAttack = 20 };
        var obi = new GearItem { Name = "Hachirin-no-Obi", Jobs = AllJobs, Type = "Equipment" };
        var dominated = new GearItem { Name = "Weak Belt", Jobs = AllJobs, Type = "Equipment", INT = 5, MagicAttack = 5 };
        var inputs = CandidateNarrower.InputsFor(NukeRequest([new(HillClimbEvaluatorCore.SpellDamage, OptimizationTarget.Maximize)]))!;

        // The obi's effect is an item effect, which the engine source keeps (SpellDamageGoalEngineTests).
        var kept = CandidateNarrower.Narrow("waist", [plain, mabBelt, obi, dominated, null!], inputs, TestStatSource.Raw, seedItem: null,
            alwaysKeep: i => i.Name == "Hachirin-no-Obi");

        kept.Select(i => i?.Name).Should().Equal("Plain Belt", "MAB Belt", "Hachirin-no-Obi", null);
    }

    // ---- The job's spell list ----

    [Fact]
    public void CastableSpells_AreTheMainOrSubJobsSpells_InListOrder()
    {
        Spell S(string name, params string[] jobs) => new() { Name = name, Jobs = jobs };
        var spells = new[] { S("Stone VI", "blm"), S("Stone", "blm", "rdm"), S("Doton: Ichi", "nin"), S("Fire Shot", "cor"), S("Geohelix", "sch") };

        SpellCatalog.CastableBy(spells, "BLM", "RDM").Select(s => s.Name).Should().Equal("Stone VI", "Stone");
        SpellCatalog.CastableBy(spells, "war", "nin").Select(s => s.Name).Should().Equal("Doton: Ichi");
        SpellCatalog.CastableBy(spells, "SCH", "").Select(s => s.Name).Should().Equal("Geohelix");
        SpellCatalog.CastableBy(spells, "WAR", "SAM").Should().BeEmpty();
    }
}

/// <summary>
/// The "Spell Damage" goal read from the engine (shipped items named by their export names): the figure is the engine calculator's
/// own, with the run's burst switch and storm, and a goal the engine cannot read is skipped with its reason (Review Focus 2, 3).
/// </summary>
[Trait("Category", "Data")]
public class SpellDamageGoalEngineTests
{
    private static GearItem Real(string name) => new() { Name = name, Name2 = name };

    private static HillClimbEvaluatorCore Core() => new(new EngineHillClimbStats(TestEngine.Calculator));

    private static HillClimbRunContext NukeContext(BuffState buffs, bool burst, List<OptimizationObjective>? objectives = null) =>
        new(SpellDamageGoalTests.NukeRequest(objectives ?? [new(HillClimbEvaluatorCore.SpellDamage, OptimizationTarget.Maximize)], burst),
            buffs, new DebuffState(), "BLM", "RDM", null, 1000, new EnemyDto(SpellDamageGoalTests.TestEnemy()), false,
            new Dictionary<string, IReadOnlyList<GearItem?>>(), SpellDamageGoalTests.StoneVi(), burst);

    private static HillClimbRunContext NukeGoalContext(BuffState buffs, bool burst) =>
        new(GoalRunScorer.PrepareRequest(SpellDamageGoalTests.NukeGoalRequest([new(EngineStatNames.SpellDamage, StatGoalKind.Maximize)], burst)),
            buffs, new DebuffState(), "BLM", "RDM", null, 1000, new EnemyDto(SpellDamageGoalTests.TestEnemy()), false,
            new Dictionary<string, IReadOnlyList<GearItem?>>(), SpellDamageGoalTests.StoneVi(), burst);

    /// <summary>The goal run's score for the set: the negated shortfall, then the spell damage.</summary>
    private static async Task<double> Damage(HillClimbEvaluatorCore core, HillClimbRunContext ctx, Dictionary<string, GearItem?> set) =>
        (await core.ScoreAsync(ctx, set))[1];

    /// <summary>The calculator's figure for the same set, build, buffs and enemy.</summary>
    private static double DirectCast(HillClimbRunContext ctx, Dictionary<string, GearItem?> set)
    {
        var calculator = TestEngine.Calculator;
        var result = calculator.ComputeSpell(calculator.CreateSetup("BLM", "RDM", ctx.Buffs, BuildInputs.From(ctx.Request)),
            EngineCalculator.CreateEnemy(ctx.Enemy!, ctx.Debuffs, ctx.Buffs), ctx.Spell!, ctx.MagicBurst, set);
        result.Status.Should().Be(CalculationStatus.Ok, result.Reason);
        return result.Damage;
    }

    [Fact]
    public async Task Score_IsTheCalculatorsSpellDamage_WithTheRunsBurstSwitch()
    {
        var set = SpellDamageGoalTests.EmptySet();
        set["head"] = Real("Wicce Petasos +3");
        var core = Core();
        var offCtx = NukeGoalContext(new BuffState(), burst: false);
        var onCtx = NukeGoalContext(new BuffState(), burst: true);

        double off = await Damage(core, offCtx, set);
        double on = await Damage(core, onCtx, set);

        off.Should().Be(DirectCast(offCtx, set));
        on.Should().Be(DirectCast(onCtx, set));
        on.Should().BeGreaterThan(off, "a magic burst deals more damage");
    }

    [Fact]
    public async Task Score_CountsTheRunsStorm_ForTheObi()
    {
        var withObi = SpellDamageGoalTests.EmptySet();
        withObi["head"] = Real("Wicce Petasos +3");
        withObi["waist"] = Real("Hachirin-no-Obi");
        var sandstorm = new BuffState { Storm2 = true, StormElement = "Earth" };
        var core = Core();
        var stormCtx = NukeGoalContext(sandstorm, burst: false);

        double stormed = await Damage(core, stormCtx, withObi);
        double clear = await Damage(core, NukeGoalContext(new BuffState(), burst: false), withObi);

        stormed.Should().Be(DirectCast(stormCtx, withObi));
        stormed.Should().BeGreaterThan(clear, "the obi adds damage under the spell's own Storm II");
        core.RunStats(stormCtx).AlwaysKeep(withObi["waist"]!, "waist").Should().BeTrue("narrowing never drops an item-effect item");
    }

    [Fact]
    public void SpellPickedButNotAGoal_StatGoalsNeedNoEnemy()
    {
        var ctx = NukeContext(new BuffState(), burst: true, [new("Fast Cast", OptimizationTarget.Maximize)]) with { Enemy = null };
        var set = SpellDamageGoalTests.EmptySet();
        set["head"] = Real("Agwu's Cap");

        var run = Core().RunStats(ctx);
        var values = new double[1];
        run.Read(set, values);

        run.IsSkipped(0).Should().BeFalse();
        run.Warnings.Should().BeEmpty();
        var calculator = TestEngine.Calculator;
        var player = calculator.ComputePlayer(calculator.CreateSetup("BLM", "RDM", ctx.Buffs, BuildInputs.From(ctx.Request)), set);
        values[0].Should().Be(player.Stats![Stat.FastCast]).And.BeGreaterThan(0);
    }

    [Fact]
    public async Task WithoutEnemy_TheGoalIsSkipped_WithItsReason()
    {
        var set = SpellDamageGoalTests.EmptySet();
        set["head"] = Real("Wicce Petasos +3");
        var ctx = NukeGoalContext(new BuffState(), burst: true) with { Enemy = null };
        var core = Core();

        (await Damage(core, ctx, set)).Should().Be(0);
        core.RunStats(ctx).IsSkipped(0).Should().BeTrue();
        core.RunStats(ctx).Warnings.Should().Contain(w => w.Message.Contains("No enemy is selected"));
    }

    [Fact]
    public async Task OptimizeGoals_NoSpell_AndASpellTheEngineLacks_AreWarnedNotScored()
    {
        var gear = new Dictionary<string, List<GearItem>> { ["head"] = [Real("Wicce Petasos +3")] };
        var stats = new EngineHillClimbStats(TestEngine.Calculator);
        var ct = TestContext.Current.CancellationToken;

        var noSpell = await SpellDamageGoalTests.Service(gear, stats).OptimizeGoalsAsync(
            SpellDamageGoalTests.NukeGoalRequest([new(EngineStatNames.SpellDamage, StatGoalKind.Maximize)])
                with { SelectedSpell = null }, ct: ct);

        noSpell.Totals.Single().Raw.Should().Be(0);
        noSpell.Warnings.Should().Contain(w => w.Contains($"Goal \"{EngineStatNames.SpellDamage}\"") && w.Contains("No spell is selected"));

        // A spell the engine's data lacks: its reason, not a 0 damage.
        var ctx = NukeGoalContext(new BuffState(), burst: false) with
        {
            Spell = new Spell { Name = "Not A Spell QA", Type = SpellType.ElementalMagic, Element = "Earth", Jobs = ["blm"] },
        };
        var run = new HillClimbEvaluatorCore(stats).RunStats(ctx);
        run.IsSkipped(0).Should().BeTrue();
        run.Warnings.Should().Contain(w => w.Subject == $"Goal \"{HillClimbEvaluatorCore.SpellDamage}\"" && w.Message.Contains("Not A Spell QA"));
    }
}
