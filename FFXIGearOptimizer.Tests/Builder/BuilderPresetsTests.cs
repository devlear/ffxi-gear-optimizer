using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;

namespace FFXIGearOptimizer.Tests.Builder;

public class BuilderPresetsTests
{
    private static object Shape(StatGoal g) => new { g.StatId, g.Kind, g.Value, g.Priority };

    [Fact]
    public void Presets_IncludeTanky()
    {
        BuilderPresets.All["Tanky"].Select(Shape).Should().Equal(
            Shape(new StatGoal("Physical Reduction", StatGoalKind.AtLeast, 50)),
            Shape(new StatGoal("Magic Reduction", StatGoalKind.AtLeast, 50)),
            Shape(new StatGoal("HP", StatGoalKind.Maximize, Priority: 1)));

        foreach (var (name, goals) in BuilderPresets.All)
            goals.Should().OnlyContain(g => BuilderStatCatalog.All.Any(s => s.Id == g.StatId), name);
    }

    [Fact]
    public void Presets_MatchSpec()
    {
        BuilderPresets.All.Keys.Should().Equal("Tanky", "TP", "WS Damage", "Nuke", "WHM Cure", "WHM Idle", "WHM Enhancing");

        BuilderPresets.All["WHM Cure"].Select(Shape).Should().Equal(
            Shape(new StatGoal("Cure Potency", StatGoalKind.AtLeast, 50)),
            Shape(new StatGoal("Physical Reduction", StatGoalKind.AtLeast, 50)),
            Shape(new StatGoal("Magic Reduction", StatGoalKind.AtLeast, 50)),
            Shape(new StatGoal("Cure Potency II", StatGoalKind.Maximize, Priority: 1)),
            Shape(new StatGoal("Healing Magic Skill", StatGoalKind.Maximize, Priority: 2)),
            Shape(new StatGoal("MND", StatGoalKind.Maximize, Priority: 3)),
            Shape(new StatGoal("Enmity", StatGoalKind.Minimize, Priority: 4)));

        BuilderPresets.All["WHM Idle"].Select(Shape).Should().Equal(
            Shape(new StatGoal("Physical Reduction", StatGoalKind.AtLeast, 50)),
            Shape(new StatGoal("Magic Reduction", StatGoalKind.AtLeast, 50)),
            Shape(new StatGoal("Magic Evasion", StatGoalKind.Maximize, Priority: 1)),
            Shape(new StatGoal("Refresh", StatGoalKind.Maximize, Priority: 2)),
            Shape(new StatGoal("Magic Defense Bonus", StatGoalKind.Maximize, Priority: 3)),
            Shape(new StatGoal("HP", StatGoalKind.Maximize, Priority: 4)));

        BuilderPresets.All["WHM Enhancing"].Select(Shape).Should().Equal(
            Shape(new StatGoal("Enhancing Magic Duration", StatGoalKind.Maximize, Priority: 1)),
            Shape(new StatGoal("Regen Potency", StatGoalKind.Maximize, Priority: 2)),
            Shape(new StatGoal("Regen Duration", StatGoalKind.Maximize, Priority: 3)));

        foreach (var (name, goals) in BuilderPresets.All)
        {
            goals.Should().OnlyContain(g => BuilderStatCatalog.All.Any(s => s.Id == g.StatId), name);
            goals.Count.Should().BeLessThanOrEqualTo(7, name);
            goals.Should().OnlyContain(g => g.Cap == null, "presets use catalogue default caps");
            goals.Where(g => g.StatId == "SIRD").Should().OnlyContain(g => g.BaseAdjustment == 25);
            goals.Where(g => g.StatId == "Magic Reduction").Should().OnlyContain(g => g.BaseAdjustment == 0);
            _ = new GoalEvaluator(goals);
        }
    }

    [Fact]
    public void Presets_WsDamageAndNuke()
    {
        BuilderPresets.All["WS Damage"].Select(Shape).Should().Equal(
            Shape(new StatGoal("WS Damage", StatGoalKind.Maximize, Priority: 1)));
        BuilderPresets.All["Nuke"].Select(Shape).Should().Equal(
            Shape(new StatGoal("Spell Damage", StatGoalKind.Maximize, Priority: 1)));
    }

    [Fact]
    public void TpPreset_MinimizesTimeToTpAtPriority1() =>
        BuilderPresets.All["TP"].Select(Shape).Should().Equal(
            Shape(new StatGoal("Time to TP", StatGoalKind.Minimize, Priority: 1)));

    [Fact]
    public void OnlyNuke_TurnsOnMagicBurst()
    {
        BuilderPresets.TurnsOnMagicBurst("Nuke").Should().BeTrue();
        BuilderPresets.All.Keys.Where(k => k != "Nuke").Should().OnlyContain(k => !BuilderPresets.TurnsOnMagicBurst(k));
    }
}
