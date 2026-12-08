using AwesomeAssertions;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Mechanics.Services;
using FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;
using FFXIGearOptimizer.Core.Spells;
using FFXIGearOptimizer.Engine;
using FFXIGearOptimizer.Engine.Buffs;
using EngineJob = FFXIGearOptimizer.Engine.Job;

namespace FFXIGearOptimizer.Tests.EngineAdapter;

public class EngineStatNamesTests
{
    // The goal names OptimizationCommandRow saves (StatOption.InternalName) and the magic skill goals it adds from job_skills.json.
    public static TheoryData<string> GoalNames => new(
        "STR", "DEX", "VIT", "AGI", "INT", "MND", "CHR", "HP", "MP",
        "Gear Haste", "Evasion", "Attack", "Accuracy", "STP", "DT", "PDT", "MDT",
        "WS Damage", HillClimbEvaluatorCore.SpellDamage, SpellTiming.CastTimeGoal, SpellTiming.RecastGoal,
        "Fast Cast", "Quick Cast%", "Conserve MP", "SIRD", "Enhancing Duration", "Weapon Skill Damage", "PDL", "Crit Rate",
        "Divine Magic Skill", "Healing Magic Skill", "Enhancing Magic Skill", "Enfeebling Magic Skill", "Elemental Magic Skill",
        "Dark Magic Skill", "Summoning Magic Skill", "Blue Magic Skill");

    [Theory]
    [MemberData(nameof(GoalNames))]
    public void EveryGoalTheUiOffers_HasAnEngineSource(string name) =>
        EngineStatNames.Translate(name).IsAvailable.Should().BeTrue();

    // HillClimbEvaluatorCore.MapStatName's short names (lower case, as users and older saves typed them).
    [Theory]
    [InlineData("wsd", Stat.WeaponSkillDamage)] [InlineData("stp", Stat.StoreTP)] [InlineData("da", Stat.DoubleAttack)]
    [InlineData("ta", Stat.TripleAttack)] [InlineData("qa", Stat.QuadAttack)] [InlineData("crit rate", Stat.CritRate)]
    [InlineData("crit damage", Stat.CritDamage)] [InlineData("haste", Stat.GearHaste)] [InlineData("dw", Stat.DualWield)]
    [InlineData("accuracy", Stat.Accuracy)] [InlineData("attack", Stat.Attack)] [InlineData("racc", Stat.RangedAccuracy)]
    [InlineData("ratt", Stat.RangedAttack)] [InlineData("macc", Stat.MagicAccuracy)] [InlineData("mab", Stat.MagicAttackBonus)]
    [InlineData("mdmg", Stat.MagicDamage)] [InlineData("str", Stat.STR)] [InlineData("hp", Stat.HP)] [InlineData("sird", Stat.SpellInterruptionRate)]
    [InlineData("evasion", Stat.Evasion)] [InlineData("meva", Stat.MagicEvasion)] [InlineData("mdef", Stat.MagicDefenseBonus)]
    [InlineData("Attack1", Stat.Attack)] [InlineData("Accuracy2", Stat.AccuracyOffHand)] [InlineData("Store TP", Stat.StoreTP)]
    [InlineData("Hand-to-Hand Skill", Stat.HandToHandSkill)] [InlineData("Magic Attack", Stat.MagicAttackBonus)]
    [InlineData("Magic Defense", Stat.MagicDefenseBonus)] [InlineData("Evasion Skill", Stat.EvasionSkill)]
    public void ShortAndOldNames_MapToTheEngineStat(string name, Stat stat)
    {
        var t = EngineStatNames.Translate(name);
        t.Source.Should().Be(EngineStatSource.Stat);
        t.Stat.Should().Be(stat);
    }

    [Theory]
    [InlineData("dt", Stat.DamageTaken)] [InlineData("PDT", Stat.PhysicalDamageTaken)] [InlineData("mdt", Stat.MagicDamageTaken)]
    public void DamageTakenGoals_AreTheNegatedStat(string name, Stat stat) =>
        EngineStatNames.Translate(name).Should().Be(new EngineStatTranslation(name, EngineStatSource.NegatedStat, stat));

    [Fact]
    public void EveryStatTheHillClimbNarrowsOn_IsReachableByItsName()
    {
        foreach (var stat in HillClimbStatInputs.KnownStats)
            EngineStatNames.Translate(stat.ToString()).Stat.Should().Be(stat);
    }

    [Fact]
    public void SpecialGoals_MapToTheirSources()
    {
        EngineStatNames.Translate("WS Damage").Source.Should().Be(EngineStatSource.WeaponSkillDamage);
        EngineStatNames.Translate("Damage").Source.Should().Be(EngineStatSource.WeaponSkillDamage);
        EngineStatNames.Translate("Savage Blade", weaponSkillName: "Savage Blade").Source.Should().Be(EngineStatSource.WeaponSkillDamage);
        EngineStatNames.Translate(HillClimbEvaluatorCore.SpellDamage).Source.Should().Be(EngineStatSource.SpellDamage);
        EngineStatNames.Translate(SpellTiming.CastTimeGoal).Source.Should().Be(EngineStatSource.CastTime);
        EngineStatNames.Translate(SpellTiming.RecastGoal).Source.Should().Be(EngineStatSource.Recast);
        EngineStatNames.Translate("Quick Cast").Should().Be(new EngineStatTranslation("Quick Cast", EngineStatSource.GearTotal, GearKey: "Quick Cast%"));
        EngineStatNames.Translate("Enhancing Duration").GearKey.Should().Be("Enhancing Magic Duration");
    }

    // Review Focus 2: a saved goal whose name has no engine equivalent is "not available" with a reason, never 0.
    [Theory]
    [InlineData("Pet: Attack")] [InlineData("Bogus Stat")] [InlineData("HP%")] [InlineData("Savage Blade")] [InlineData("")] [InlineData(null)]
    public void UnknownGoal_IsNotAvailable_WithAReason(string? name)
    {
        var t = EngineStatNames.Translate(name);

        t.IsAvailable.Should().BeFalse();
        t.Source.Should().Be(EngineStatSource.NotAvailable);
        t.Reason.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    [Trait("Category", "Data")]
    public void TryRead_ReadsTheSheetAndTheGear()
    {
        var gear = new GearSet(TestEngine.Host.Data);
        gear[GearSlot.Head] = TestEngine.Host.FindItem("Nyame Helm", GearSlot.Head);
        gear[GearSlot.Back] = TestEngine.Host.FindItem("Perimede Cape", GearSlot.Back);
        var stats = StatCalculator.Compute(CharacterBuild.Capped(EngineJob.War, EngineJob.Sam), gear, BuffSelection.None);

        EngineStatNames.Translate("DT").TryRead(stats, out var dt).Should().BeTrue();
        dt.Should().Be(7); // Nyame Helm DT-7%, read as a 7% reduction
        EngineStatNames.Translate("STR").TryRead(stats, out var str).Should().BeTrue();
        str.Should().Be(stats[Stat.STR]);
        EngineStatNames.Translate("Quick Cast").TryRead(gear, out var quickCast).Should().BeTrue();
        quickCast.Should().Be(4);
        EngineStatNames.Translate("Quick Cast").TryRead(stats, out _).Should().BeFalse();
        EngineStatNames.Translate("Bogus").TryRead(stats, out _).Should().BeFalse();
    }
}
