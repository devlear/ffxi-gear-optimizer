using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace FFXIGearOptimizer.Tests.EngineAdapter;

[Trait("Category", "Data")]
public class BuilderStatBaseTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly (string Slot, string Name)[] WarTp =
    [
        ("main", "Chango"), ("sub", "Utu Grip"), ("ammo", "Aurgelmir Orb +1"), ("head", "Boii Mask +3"),
        ("neck", "Lissome Necklace"), ("ear1", "Cessance Earring"), ("ear2", "Telos Earring"), ("body", "Hjarrandi Breastplate"),
        ("hands", "Boii Mufflers +3"), ("ring1", "Niqmaddu Ring"), ("ring2", "Flamma Ring"), ("back", "Cichol's Mantle (TP)"),
        ("waist", "Sailfi Belt +1"), ("legs", "Boii Cuisses +3"), ("feet", "Flamma Gambieras +2"),
    ];

    private static readonly (string Slot, string Name)[] WarWs =
    [
        ("main", "Chango"), ("sub", "Utu Grip"), ("ammo", "Seething Bomblet +1"), ("head", "Nyame Helm"),
        ("neck", "Fotia Gorget"), ("ear1", "Moonshade Earring"), ("ear2", "Thrud Earring"), ("body", "Nyame Mail"),
        ("hands", "Nyame Gauntlets"), ("ring1", "Regal Ring"), ("ring2", "Ilabrat Ring"), ("back", "Cichol's Mantle (WS STR)"),
        ("waist", "Fotia Belt"), ("legs", "Nyame Flanchard"), ("feet", "Nyame Sollerets"),
    ];

    private static readonly (string Slot, string Name)[] WarDefense =
    [
        ("ammo", "Yamarang"), ("head", "Gleti's Mask R30"), ("neck", "Loricate Torque +1"), ("ear1", "Genmei Earring"),
        ("ear2", "Alabaster Earring R30"), ("body", "Gleti's Cuirass R30"), ("hands", "Gleti's Gauntlets R30"),
        ("ring1", "Gelatinous Ring +1"), ("ring2", "Fortified Ring"), ("back", "Cichol's Mantle (TP STP)"),
        ("waist", "Sroda Belt"), ("legs", "Gleti's Breeches R30"), ("feet", "Gleti's Boots"),
    ];

    private static readonly (string Slot, string Name)[] WhmFastCast =
    [
        ("main", "Daybreak"), ("sub", "Genmei Shield"), ("head", "Ebers Cap +3"), ("neck", "Incanter's Torque"),
        ("ear1", "Loquacious Earring"), ("ear2", "Malignance Earring"), ("body", "Inyanga Jubbah +2"),
        ("hands", "Ebers Mitts +3"), ("ring1", "Kishar Ring"), ("ring2", "Prolix Ring"), ("back", "Alabaster Mantle R30"),
        ("waist", "Embla Sash"), ("legs", "Ebers Pantaloons +3"), ("feet", "Kaykaus Boots +1 (Path D)"),
    ];

    private static readonly (string Slot, string Name)[] WhmCure =
    [
        ("main", "Bunzi's Rod R30"), ("sub", "Genmei Shield"), ("head", "Ebers Cap +3"),
        ("neck", "Incanter's Torque"), ("ear1", "Ebers Earring +2"), ("ear2", "Halasz Earring"),
        ("body", "Kaykaus Bliaut +1 (Path B)"), ("hands", "Ebers Mitts +3"), ("ring1", "Lebeche Ring"),
        ("ring2", "Mephitas's Ring +1"), ("back", "Alabaster Mantle R30"), ("waist", "Sroda Belt"),
        ("legs", "Ebers Pantaloons +3"), ("feet", "Ebers Duckbills +3"),
    ];

    private static readonly (string Slot, string Name)[] WhmIdle =
    [
        ("main", "Malignance Pole"), ("sub", "Enki Strap"), ("ammo", "Yamarang"), ("head", "Bunzi's Hat R30"),
        ("neck", "Loricate Torque +1"), ("ear1", "Genmei Earring"), ("ear2", "Alabaster Earring R30"),
        ("body", "Ebers Bliaut +3"), ("hands", "Nyame Gauntlets"), ("ring1", "Stikini Ring +1"),
        ("ring2", "Gelatinous Ring +1"), ("back", "Alabaster Mantle R30"), ("waist", "Embla Sash"),
        ("legs", "Nyame Flanchard"), ("feet", "Ebers Duckbills +3"),
    ];

    public static TheoryData<string, string, string> Sets => new()
    {
        { "WAR", "SAM", nameof(WarTp) }, { "WAR", "SAM", nameof(WarWs) }, { "WAR", "SAM", nameof(WarDefense) },
        { "WHM", "SCH", nameof(WhmFastCast) }, { "WHM", "SCH", nameof(WhmCure) }, { "WHM", "SCH", nameof(WhmIdle) },
    };

    private static (string Slot, string Name)[] SetNamed(string name) => name switch
    {
        nameof(WarTp) => WarTp, nameof(WarWs) => WarWs, nameof(WarDefense) => WarDefense,
        nameof(WhmFastCast) => WhmFastCast, nameof(WhmCure) => WhmCure, _ => WhmIdle,
    };

    private async Task<List<KeyValuePair<string, GearItem?>>> GearAsync((string Slot, string Name)[] set)
    {
        var gear = factory.Services.GetRequiredService<IGearService>();
        var result = new List<KeyValuePair<string, GearItem?>>();
        foreach (var (slot, name) in set)
        {
            var item = (await gear.GetEquipmentBySlot(slot)).FirstOrDefault(i => i.Name2 == name || i.Name == name);
            item.Should().NotBeNull($"{name} is a {slot} item in the shipped data");
            result.Add(new(slot, item));
        }
        return result;
    }

    private static EnginePlayerSetup Setup(string main, string sub) =>
        TestEngine.Calculator.CreateSetup(main, sub, null, new BuildInputs(20, 2100));

    [Theory]
    [MemberData(nameof(Sets))]
    public async Task Base_PlusGearSum_EqualsEngineTotal(string main, string sub, string setName)
    {
        var gear = await GearAsync(SetNamed(setName));
        var setup = Setup(main, sub);
        var statBase = BuilderStatBase.Compute(TestEngine.Calculator, setup);
        var full = TestEngine.Calculator.ComputePlayer(setup, gear).Stats!;

        statBase.Should().NotBeEmpty();
        var mismatches = new List<string>();
        foreach (var def in BuilderStatCatalog.All.Where(d => d.Derived == null && statBase.ContainsKey(d.Id)))
        {
            var translation = EngineStatNames.Translate(def.Id);
            var expected = def.Sign * full[translation.Stat!.Value];
            var actual = statBase[def.Id] + gear.Sum(kv => GearStatReader.Contribution(kv.Value, def, null, kv.Key));
            if (Math.Abs(expected - actual) > 1e-6)
                mismatches.Add($"{def.Id}: base {statBase[def.Id]} + gear = {actual}, engine {expected}");
        }

        mismatches.Should().BeEmpty(string.Join(" | ", mismatches));
    }

    [Theory]
    [InlineData("WHM", "SCH")]
    [InlineData("WAR", "SAM")]
    public void Sird_GetsNoEngineBase(string main, string sub)
    {
        BuilderStatBase.Compute(TestEngine.Calculator, Setup(main, sub)).Should().NotContainKey("SIRD");
        foreach (var goals in BuilderPresets.All.Values)
            goals.Where(g => g.StatId == "SIRD").Should().AllSatisfy(g => g.BaseAdjustment.Should().Be(25));
    }

    [Theory]
    [InlineData("WHM", "SCH")]
    [InlineData("WAR", "SAM")]
    public void GearOnlyStats_GetNoBase(string main, string sub)
    {
        var statBase = BuilderStatBase.Compute(TestEngine.Calculator, Setup(main, sub));

        BuilderStatBase.GearOnly.Should().Contain(["Accuracy", "Attack", "Ranged Accuracy", "Ranged Attack", "Magic Accuracy",
            "Evasion", "Defense", "HP", "MP", "SIRD"]);
        statBase.Keys.Intersect(BuilderStatBase.GearOnly, StringComparer.OrdinalIgnoreCase).Should().BeEmpty();
    }

    [Fact]
    public void Reductions_StayGearOnly_AndTheBaseCarriesTheCharactersOwnStats()
    {
        var setup = Setup("WHM", "SCH");
        var statBase = BuilderStatBase.Compute(TestEngine.Calculator, setup);
        var empty = TestEngine.Calculator.ComputePlayer(setup, []);

        statBase.Keys.Should().NotContain(["DT", "PDT", "MDT", "Physical Reduction", "Magic Reduction"]);
        statBase["MND"].Should().Be(empty.Stats![FFXIGearOptimizer.Engine.Stat.MND]).And.BeGreaterThan(50);
        statBase["Magic Haste"].Should().Be(EngineCalculator.TimingStats(empty, [])["Magic Haste"]);
    }

    [Fact]
    public void CurePotency_StaysGearOnly_SoTheWhmCureRequirementStillNeeds50FromGear()
    {
        var statBase = BuilderStatBase.Compute(TestEngine.Calculator, Setup("WHM", "SCH"));
        var empty = TestEngine.Calculator.ComputePlayer(Setup("WHM", "SCH"), []);

        empty.Stats![FFXIGearOptimizer.Engine.Stat.CurePotency].Should().BeGreaterThan(0, "the WHM gift gives Cure Potency");
        statBase.Should().NotContainKey("Cure Potency");

        var evaluator = new GoalEvaluator([new StatGoal("Cure Potency", StatGoalKind.AtLeast, 50)], statBase: statBase);
        var raw = evaluator.BaseVector();
        raw[0].Should().Be(0);
        raw[0] += 49;
        evaluator.IsFeasible(raw).Should().BeFalse();
        raw[0] += 1;
        evaluator.IsFeasible(raw).Should().BeTrue();
    }

    [Theory]
    [InlineData("WHM", "SCH")]
    [InlineData("RDM", "SCH")]
    public void QuickCast_IsAGearTotal_SoItGetsNoEngineBase(string main, string sub)
    {
        EngineStatNames.Translate("Quick Cast%").Source.Should().Be(EngineStatSource.GearTotal);
        BuilderStatBase.Compute(TestEngine.Calculator, Setup(main, sub)).Should().NotContainKey("Quick Cast%");
    }
}
