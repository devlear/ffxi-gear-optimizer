using System.Text.Json;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.Spells;
using FFXIGearOptimizer.Core.Spells.Models;

namespace FFXIGearOptimizer.Tests.Builder;

public class DerivedGoalTests
{
    private static readonly Spell CureIV = new()
    {
        Name = "Cure IV", Skill = "Healing Magic", Magic = "WhiteMagic", CastTime = 2.5, Recast = 8
    };

    private static GearItem Item(string name, string type, Dictionary<string, double> stats) => new()
    {
        Name = name, Type = type, Jobs = ["WHM"],
        AdditionalData = stats.ToDictionary(kv => kv.Key, kv => JsonSerializer.SerializeToElement(kv.Value))
    };

    private static double[] RawOf(GoalEvaluator evaluator, params GearItem[] items)
    {
        var raw = evaluator.BaseVector();
        foreach (var item in items) evaluator.Combine(raw, evaluator.ItemVector(item), raw);
        return raw;
    }

    [Fact]
    public void PhysicalReduction_CapsDtPdt_ThenAddsPdt2()
    {
        var evaluator = new GoalEvaluator([new StatGoal("Physical Reduction", StatGoalKind.Maximize)]);

        var raw = RawOf(evaluator,
            Item("Hat", "Head", new() { ["DT"] = -30 }),
            Item("Coat", "Body", new() { ["PDT"] = -30 }),
            Item("Pants", "Legs", new() { ["PDT2"] = -10 }));

        var total = evaluator.Totals(raw).Single();
        total.Raw.Should().Be(60);
        total.Scored.Should().Be(60);
    }

    [Fact]
    public void SubtleBlowTotal_CapsEachAt50_AndTheSumAt75()
    {
        var evaluator = new GoalEvaluator([new StatGoal(BuilderStatCatalog.SubtleBlowTotal, StatGoalKind.Maximize)]);

        var total = evaluator.Totals(RawOf(evaluator,
            Item("Hat", "Head", new()) with { SubtleBlow = 40 },
            Item("Coat", "Body", new()) with { SubtleBlow = 20 },
            Item("Ring", "Ring", new() { ["Subtle Blow II"] = 10 }))).Single();
        total.Raw.Should().Be(60);
        total.Scored.Should().Be(60);

        var over = evaluator.Totals(RawOf(evaluator,
            Item("Hat", "Head", new()) with { SubtleBlow = 45 },
            Item("Ring", "Ring", new() { ["Subtle Blow II"] = 35 }))).Single();
        over.Raw.Should().Be(80);
        over.Scored.Should().Be(75);
    }

    [Fact]
    public void SubtleBlowTotal_CountsTheTraitBase_UnderTheFirstCap()
    {
        var evaluator = new GoalEvaluator([new StatGoal(BuilderStatCatalog.SubtleBlowTotal, StatGoalKind.AtLeast, 60)],
            statBase: new Dictionary<string, double> { ["Subtle Blow"] = 27 });

        var raw = RawOf(evaluator,
            Item("Hat", "Head", new()) with { SubtleBlow = 30 },
            Item("Ring", "Ring", new() { ["Subtle Blow II"] = 10 }));

        evaluator.Totals(raw).Single().Raw.Should().Be(60);
        evaluator.IsFeasible(raw).Should().BeTrue();
    }

    [Fact]
    public void MagicReduction_CapsDtMdt_ThenAddsMdt2()
    {
        var evaluator = new GoalEvaluator([new StatGoal("Magic Reduction", StatGoalKind.AtLeast, 50)]);

        var raw = RawOf(evaluator,
            Item("Hat", "Head", new() { ["DT"] = -20, ["MDT"] = -40 }),
            Item("Pants", "Legs", new() { ["MDT2"] = -5 }));

        evaluator.Totals(raw).Single().Raw.Should().Be(55);
        evaluator.IsFeasible(raw).Should().BeTrue();
    }

    [Fact]
    public void PhysicalReduction_SumsDtAndPdtIntoOneEntry_WithTheRunBase()
    {
        var evaluator = new GoalEvaluator([new StatGoal("Physical Reduction", StatGoalKind.AtLeast, 50)],
            statBase: new Dictionary<string, double> { ["DT"] = -10, ["PDT2"] = -2 });
        var hat = Item("Hat", "Head", new() { ["DT"] = -5, ["PDT"] = -7 });

        evaluator.VectorLength.Should().Be(3);
        evaluator.ItemVector(hat).Should().Equal(0, 12, 0);
        evaluator.Totals(RawOf(evaluator, hat)).Single().Raw.Should().Be(24);
    }

    [Fact]
    public void MagicReduction_BaseAdjustment_StaysUnderTheDtCap()
    {
        var evaluator = new GoalEvaluator([new StatGoal("Magic Reduction", StatGoalKind.AtLeast, 50, BaseAdjustment: 29)]);

        evaluator.Totals(RawOf(evaluator, Item("Hat", "Head", new() { ["DT"] = -10, ["MDT"] = -30 }))).Single().Raw.Should().Be(50);
        evaluator.Totals(RawOf(evaluator, Item("Hat", "Head", new() { ["DT"] = -10, ["MDT"] = -30 }),
            Item("Pants", "Legs", new() { ["MDT2"] = -5 }))).Single().Raw.Should().Be(55);
        evaluator.Totals(evaluator.BaseVector()).Single().Raw.Should().Be(29);
    }

    [Fact]
    public void CastTime_CountsArtsAndGrimoireGear_UnderTheArts()
    {
        var buffs = new BuffState { LightArts = true };
        var evaluator = new GoalEvaluator([new StatGoal(SpellTiming.CastTimeGoal, StatGoalKind.Minimize)],
            context: new DerivedContext(CureIV, buffs));
        var hat = Item("Hat", "Head", new() { ["Fast Cast"] = 20 }) with
        {
            AbilityStats = new() { ["Arts"] = new() { ["Spellcasting Time%"] = -12 }, ["Grimoire"] = new() { ["Spellcasting Time%"] = -10 } }
        };

        var expected = SpellTiming.CastTime(new Dictionary<string, double>
        {
            ["Fast Cast"] = 20, [SpellTiming.ArtsCastTimeKey] = -12, [SpellTiming.GrimoireCastTimeKey] = -10
        }, CureIV, buffs);
        expected.Should().BeApproximately(2.5 * 0.58, 1e-9);
        evaluator.Totals(RawOf(evaluator, hat)).Single().Raw.Should().BeApproximately(expected, 1e-9);
        evaluator.ItemVector(hat).Should().Contain(12).And.Contain(10);
    }

    [Fact]
    public void Recast_GearHaste_IsInPercent_CappedAt25()
    {
        var evaluator = new GoalEvaluator([new StatGoal(SpellTiming.RecastGoal, StatGoalKind.Minimize)],
            context: new DerivedContext(CureIV, null));

        evaluator.Totals(RawOf(evaluator, Item("Hat", "Head", new() { ["Gear Haste"] = 8 }))).Single().Raw
            .Should().BeApproximately(8 * 0.92, 1e-9);
        evaluator.Totals(RawOf(evaluator, Item("Hat", "Head", new() { ["Gear Haste"] = 20 }),
            Item("Coat", "Body", new() { ["Gear Haste"] = 10 }))).Single().Raw.Should().BeApproximately(8 * 0.75, 1e-9);
    }

    [Fact]
    public void CastTimeAndRecast_RejectACap()
    {
        var context = new DerivedContext(CureIV, null);
        var castTime = () => new GoalEvaluator([new StatGoal("Cast Time", StatGoalKind.Minimize, Cap: 1)], context: context);
        var recast = () => new GoalEvaluator([new StatGoal("Recast", StatGoalKind.AtMost, 5, Cap: 2)], context: context);

        castTime.Should().Throw<ArgumentException>().WithMessage("*Cast Time has no cap*");
        recast.Should().Throw<ArgumentException>().WithMessage("*Recast has no cap*");
    }

    [Fact]
    public void TimeToTp_RejectsACap()
    {
        var timeToTp = () => new GoalEvaluator([new StatGoal("Time to TP", StatGoalKind.AtMost, 6, Cap: 2)]);

        timeToTp.Should().Throw<ArgumentException>().WithMessage("*Time to TP has no cap*");
    }

    [Fact]
    public void CastTime_MatchesSpellTiming()
    {
        var evaluator = new GoalEvaluator([new StatGoal(SpellTiming.CastTimeGoal, StatGoalKind.Minimize)],
            context: new DerivedContext(CureIV, null));

        var raw = RawOf(evaluator,
            Item("Hat", "Head", new() { ["Fast Cast"] = 50 }),
            Item("Coat", "Body", new() { ["Cure Spellcasting Time%"] = -20 }));

        var expected = SpellTiming.CastTime(
            new Dictionary<string, double> { ["Fast Cast"] = 50, ["Cure Spellcasting Time%"] = -20 }, CureIV, null);
        expected.Should().BeApproximately(0.75, 1e-9);
        var total = evaluator.Totals(raw).Single();
        total.Raw.Should().BeApproximately(expected, 1e-9);
        total.Scored.Should().BeApproximately(expected, 1e-9);
    }

    [Fact]
    public void CastTime_UsesTheRunBuffs()
    {
        var buffs = new BuffState { Celerity = true };
        var evaluator = new GoalEvaluator([new StatGoal(SpellTiming.CastTimeGoal, StatGoalKind.Minimize)],
            context: new DerivedContext(CureIV, buffs));

        var raw = RawOf(evaluator, Item("Hat", "Head", new() { ["Fast Cast"] = 50 }));

        evaluator.Totals(raw).Single().Raw.Should().BeApproximately(
            SpellTiming.CastTime(new Dictionary<string, double> { ["Fast Cast"] = 50 }, CureIV, buffs), 1e-9);
    }

    [Fact]
    public void CastTime_IgnoresLaterChangesToTheBuffsItWasGiven()
    {
        var buffs = new BuffState { LightArts = true };
        var evaluator = new GoalEvaluator([new StatGoal(SpellTiming.CastTimeGoal, StatGoalKind.Minimize)],
            context: new DerivedContext(CureIV, buffs));
        var hat = Item("Hat", "Head", new() { ["Fast Cast"] = 20 }) with
        {
            AbilityStats = new() { ["Arts"] = new() { ["Spellcasting Time%"] = -12 } }
        };
        var before = evaluator.Totals(RawOf(evaluator, hat)).Single().Raw;

        buffs.LightArts = false;
        buffs.Celerity = true;
        buffs.Alacrity = true;

        evaluator.Totals(RawOf(evaluator, hat)).Single().Raw.Should().Be(before);
        before.Should().BeApproximately(2.5 * (1 - 0.32), 1e-9);
    }

    [Fact]
    public void Recast_MatchesSpellTiming()
    {
        var statBase = new Dictionary<string, double> { ["Magic Haste"] = 0.1 };
        var evaluator = new GoalEvaluator([new StatGoal(SpellTiming.RecastGoal, StatGoalKind.Minimize)],
            context: new DerivedContext(CureIV, null), statBase: statBase);

        var raw = RawOf(evaluator,
            Item("Hat", "Head", new() { ["Fast Cast"] = 50 }),
            Item("Coat", "Body", new() { ["Healing Magic Recast%"] = -25 }));

        var expected = SpellTiming.Recast(new Dictionary<string, double>
        {
            ["Fast Cast"] = 50, ["Healing Magic Recast%"] = -25, ["Magic Haste"] = 0.1
        }, CureIV);
        expected.Should().BeApproximately(3.2, 1e-9);
        evaluator.Totals(raw).Single().Raw.Should().BeApproximately(expected, 1e-9);
    }

    [Fact]
    public void Components_FollowTheDataSignConvention()
    {
        var castTime = BuilderStatCatalog.Get(SpellTiming.CastTimeGoal).Derived!;
        var recast = BuilderStatCatalog.Get(SpellTiming.RecastGoal).Derived!;
        var physical = BuilderStatCatalog.Get("Physical Reduction").Derived!;

        castTime.LowerIsBetter.Should().BeTrue();
        recast.LowerIsBetter.Should().BeTrue();
        physical.LowerIsBetter.Should().BeFalse();
        castTime.Components.Single(c => c.Key == "Fast Cast").Direction.Should().Be(1);
        castTime.Components.Where(c => c.Key != "Fast Cast").Should().OnlyContain(c => c.Direction == -1);
        castTime.Components.Select(c => c.Key).Should().Contain(["Cure Spellcasting Time%", SpellTiming.ArtsCastTimeKey, SpellTiming.GrimoireCastTimeKey]);
        recast.Components.Where(c => c.Key is "Fast Cast" or "Gear Haste").Should().HaveCount(2)
            .And.OnlyContain(c => c.Direction == 1);
        recast.Components.Where(c => c.Key is not ("Fast Cast" or "Gear Haste")).Should().OnlyContain(c => c.Direction == -1);
        recast.Components.Select(c => c.Key).Should().Contain(["Healing Magic Recast%", "Song Recast (s)"]);
        physical.Components.Select(c => (c.Key, c.Direction, string.Join(",", c.Keys)))
            .Should().Equal(("DT+PDT", -1, "DT,PDT"), ("PDT2", -1, "PDT2"));

        var evaluator = new GoalEvaluator(
        [
            new StatGoal(SpellTiming.CastTimeGoal, StatGoalKind.Minimize),
            new StatGoal(SpellTiming.RecastGoal, StatGoalKind.Minimize)
        ], context: new DerivedContext(CureIV, null));
        var cure = Item("Cure Hat", "Head", new() { ["Cure Spellcasting Time%"] = -10, ["Healing Magic Recast%"] = -25 });
        var vector = evaluator.ItemVector(cure);
        vector.Should().OnlyContain(v => v >= 0);
        vector.Should().Contain(10).And.Contain(25);
        var empty = evaluator.Totals(evaluator.BaseVector());
        var worn = evaluator.Totals(RawOf(evaluator, cure));
        worn[0].Raw.Should().BeLessThan(empty[0].Raw);
        worn[1].Raw.Should().BeLessThan(empty[1].Raw);
    }

    [Fact]
    public void DerivedGoal_WrongDirection_Throws()
    {
        var context = new DerivedContext(CureIV, null);
        var maximize = () => new GoalEvaluator([new StatGoal("Cast Time", StatGoalKind.Maximize)], context: context);
        var atLeast = () => new GoalEvaluator([new StatGoal("Recast", StatGoalKind.AtLeast, 3)], context: context);
        var minimize = () => new GoalEvaluator([new StatGoal("Physical Reduction", StatGoalKind.Minimize)]);
        var atMost = () => new GoalEvaluator([new StatGoal("Physical Reduction", StatGoalKind.AtMost, 10)]);

        maximize.Should().Throw<ArgumentException>().WithMessage("*Cast Time can only be minimized or capped with At most*");
        atLeast.Should().Throw<ArgumentException>().WithMessage("*Recast can only be minimized or capped with At most*");
        minimize.Should().Throw<ArgumentException>()
            .WithMessage("*Physical Reduction can only be maximized or required with At least*");
        atMost.Should().Throw<ArgumentException>()
            .WithMessage("*Physical Reduction can only be maximized or required with At least*");
    }

    [Fact]
    public void CastTime_WithoutSpell_Throws()
    {
        var noContext = () => new GoalEvaluator([new StatGoal("Cast Time", StatGoalKind.Minimize)]);
        var noSpell = () => new GoalEvaluator([new StatGoal("Cast Time", StatGoalKind.Minimize)],
            context: new DerivedContext(null, new BuffState()));
        var recast = () => new GoalEvaluator([new StatGoal("Recast", StatGoalKind.AtMost, 5)]);

        noContext.Should().Throw<ArgumentException>().WithMessage("*Cast Time needs a selected spell*");
        noSpell.Should().Throw<ArgumentException>().WithMessage("*Cast Time needs a selected spell*");
        recast.Should().Throw<ArgumentException>().WithMessage("*Recast needs a selected spell*");
    }

    [Fact]
    public void DerivedGoals_LiveInTheirGroups_AndSourceTheirComponents()
    {
        foreach (var id in new[] { SpellTiming.CastTimeGoal, SpellTiming.RecastGoal })
        {
            var def = BuilderStatCatalog.Get(id);
            def.Category.Should().Be(BuilderStatCatalog.Casting, id);
            def.SourceKeys.Should().Equal(def.Derived!.Components.Select(c => c.Key), id);
            def.DefaultCap.Should().BeNull(id);
        }
        BuilderStatCatalog.Get("Physical Reduction").SourceKeys.Should().Equal("DT", "PDT", "PDT2");
        BuilderStatCatalog.Get("Magic Reduction").SourceKeys.Should().Equal("DT", "MDT", "MDT2");
        BuilderStatCatalog.Get("Physical Reduction").DefaultCap.Should().BeNull();
        BuilderStatCatalog.All.Where(s => s.Derived == null).Should().NotBeEmpty();
    }

    [Fact]
    public async Task Build_PassesTheRequestSpellBuffsAndBase()
    {
        var items = new Dictionary<string, List<GearItem>>
        {
            ["head"] = [Item("Fast Hat", "Head", new() { ["Fast Cast"] = 10 }), Item("Cure Hat", "Head", new() { ["Cure Spellcasting Time%"] = -15 })],
            ["body"] = [Item("Recast Coat", "Body", new() { ["Healing Magic Recast%"] = -25 })],
        };
        var goals = new List<StatGoal>
        {
            new(SpellTiming.CastTimeGoal, StatGoalKind.Minimize),
            new(SpellTiming.RecastGoal, StatGoalKind.AtMost, 5.5)
        };
        var request = GearBuilderSearchTests.Request(goals) with
        {
            Spell = CureIV, Buffs = new BuffState(), StatBase = new Dictionary<string, double> { ["Magic Haste"] = 0.1 }
        };

        var result = await GearBuilderSearchTests.Service(items).BuildAsync(request, ct: TestContext.Current.CancellationToken);

        result.ProvenOptimal.Should().BeTrue();
        result.RequirementsMet.Should().BeTrue();
        result.BestSet["head"]?.Name.Should().Be("Cure Hat");
        result.BestSet["body"]?.Name.Should().Be("Recast Coat");
        result.Totals[0].Raw.Should().BeApproximately(2.5 * 0.85, 1e-9);
        result.Totals[1].Raw.Should().BeApproximately(8 * (1 - 0.35), 1e-9);
    }

    [Fact]
    public void BuilderRequest_NewProperties_DefaultToNull_AndDeserialize()
    {
        var request = JsonSerializer.Deserialize<BuilderRequest>("""{"MainJob":"WHM","SubJob":"SCH","Goals":[],"LockedGear":{}}""")!;

        request.Spell.Should().BeNull();
        request.Buffs.Should().BeNull();
        request.StatBase.Should().BeNull();

        var withSpell = JsonSerializer.Deserialize<BuilderRequest>(
            """{"MainJob":"WHM","SubJob":"SCH","Goals":[],"LockedGear":{},"Spell":{"Name":"Cure IV","CastTime":2.5},"Buffs":{"Celerity":true},"StatBase":{"Magic Haste":0.1}}""")!;
        withSpell.Spell!.CastTime.Should().Be(2.5);
        withSpell.Buffs!.Celerity.Should().BeTrue();
        withSpell.StatBase!["Magic Haste"].Should().Be(0.1);
    }

    [Fact]
    public void Catalog_SerializesWithoutTheDerivedFormula()
    {
        var json = JsonSerializer.Serialize(BuilderStatCatalog.All);
        var back = JsonSerializer.Deserialize<List<BuilderStatDefinition>>(json)!;

        back.Should().Contain(s => s.Id == SpellTiming.CastTimeGoal);
    }
}
