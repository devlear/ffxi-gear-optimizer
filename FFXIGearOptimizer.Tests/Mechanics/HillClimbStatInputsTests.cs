using AwesomeAssertions;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Mechanics.Services;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Engine;
using GoalInputs = FFXIGearOptimizer.Core.Mechanics.Services.HillClimbStatInputs.GoalInputs;

namespace FFXIGearOptimizer.Tests.Mechanics;

public class HillClimbStatInputsTests
{
    private static GoalInputs Kind(string uiName, out IReadOnlyList<(string RawStat, InputDirection WhenHigherIsWanted)>? inputs,
        string? ws = null) =>
        HillClimbStatInputs.InputsFor(EngineStatNames.Translate(uiName, ws), out inputs);

    [Fact]
    public void Dt_IsLowerDt()
    {
        Kind("DT", out var inputs).Should().Be(GoalInputs.Listed);
        inputs.Should().Equal([("DT", InputDirection.Lower)]);
    }

    [Theory]
    [InlineData("PDT")]
    [InlineData("MDT")]
    public void PdtMdt_IncludeTheirOwnKeyAndDt_Lower(string stat)
    {
        Kind(stat, out var inputs).Should().Be(GoalInputs.Listed);
        inputs.Should().Contain((stat, InputDirection.Lower));
        inputs.Should().Contain(("DT", InputDirection.Lower));
    }

    [Fact]
    public void Attack_IncludesStrAndAttackHigher()
    {
        Kind("Attack", out var inputs).Should().Be(GoalInputs.Listed);
        inputs.Should().Contain(("STR", InputDirection.Higher));
        inputs.Should().Contain(("Attack", InputDirection.Higher));
    }

    /// <summary>The stat names the hill-climb UI sends (OptimizationCommandRow's InternalName values).</summary>
    [Theory]
    [InlineData("STR"), InlineData("DEX"), InlineData("VIT"), InlineData("AGI"), InlineData("INT"), InlineData("MND")]
    [InlineData("CHR"), InlineData("HP"), InlineData("MP"), InlineData("Gear Haste"), InlineData("Evasion")]
    [InlineData("Attack"), InlineData("Accuracy"), InlineData("STP"), InlineData("DT"), InlineData("SIRD")]
    [InlineData("PDT"), InlineData("MDT")]
    [InlineData("Enhancing Duration"), InlineData("Weapon Skill Damage"), InlineData("PDL"), InlineData("Crit Rate")]
    [InlineData("Divine Magic Skill"), InlineData("Elemental Magic Skill"), InlineData("Dark Magic Skill")]
    [InlineData("Summoning Magic Skill"), InlineData("Blue Magic Skill")]
    public void UiStatName_HasListedInputs(string uiName)
    {
        Kind(uiName, out var inputs).Should().Be(GoalInputs.Listed, $"\"{uiName}\" should be a goal narrowing understands");
        inputs.Should().NotBeNullOrEmpty();
    }

    [Theory]
    [InlineData("WS Damage")]
    [InlineData(EngineStatNames.SpellDamage)]
    public void DamageGoals_CompareEveryStat(string uiName)
    {
        Kind(uiName, out var inputs, ws: "Savage Blade").Should().Be(GoalInputs.AllStats);
        inputs.Should().BeNull();
    }

    [Fact]
    public void TimeToTp_ComparesDualWieldMartialArtsAndDelayBothWays()
    {
        Kind(EngineStatNames.TimeToTp, out _).Should().Be(GoalInputs.AllStats);
        var request = new OptimizationRequest([new OptimizationObjective(EngineStatNames.TimeToTp, OptimizationTarget.Minimize)], [], [],
            "NIN", "WAR", 99, 0, 0, new Dictionary<string, GearItem?>());
        var inputs = CandidateNarrower.InputsFor(request)!;
        var stats = new Dictionary<GearItem, IReadOnlyDictionary<string, double>>();
        GearItem Item(string name, string key, double value)
        {
            var item = new GearItem { Name = name, Type = "Waist" };
            stats[item] = new Dictionary<string, double> { ["Accuracy"] = 10, [key] = value };
            return item;
        }
        List<GearItem> Narrow(params GearItem[] items) => CandidateNarrower.Narrow("waist", [.. items], inputs, i => stats[i], null);

        foreach (var key in new[] { "Dual Wield", "Martial Arts", "Delay" })
        {
            var more = Item($"More {key}", key, 7);
            var less = Item($"Less {key}", key, 3);
            Narrow(more, less).Should().Equal(more, less);
            Narrow(less, more).Should().Equal(less, more);
        }

        var moreStp = Item("More STP", "Store TP", 10);
        var lessStp = Item("Less STP", "Store TP", 5);
        Narrow(lessStp, moreStp).Should().Equal(moreStp);
    }

    [Fact]
    public void EveryTableStat_IsReachableByItsName()
    {
        foreach (var stat in HillClimbStatInputs.KnownStats.Where(s => !HillClimbStatInputs.IsDamageTaken(s)))
        {
            HillClimbStatInputs.InputsFor(EngineStatNames.Translate(stat.ToString()), out var inputs)
                .Should().Be(GoalInputs.Listed, stat.ToString());
            inputs.Should().BeSameAs(HillClimbStatInputs.InputsFor(stat));
        }
    }

    [Fact]
    public void AStatOutsideTheTable_IsUnknown()
    {
        HillClimbStatInputs.InputsFor(Stat.JobAbilityHaste).Should().BeNull();
        HillClimbStatInputs.InputsFor(new EngineStatTranslation("JA Haste", EngineStatSource.Stat, Stat.JobAbilityHaste), out _)
            .Should().Be(GoalInputs.Unknown);
    }

    [Fact]
    public void DamageTakenReadUnnegated_IsUnknown()
    {
        // The table lists damage taken as its reduction; the raw (negative) stat has no proven direction.
        HillClimbStatInputs.InputsFor(new EngineStatTranslation("DamageTaken", EngineStatSource.Stat, Stat.DamageTaken), out _)
            .Should().Be(GoalInputs.Unknown);
    }

    [Fact]
    public void UnavailableGoal_AddsNoInput()
    {
        Kind("No Such Stat", out var inputs).Should().Be(GoalInputs.None);
        inputs.Should().BeNull();
    }

    [Fact]
    public void Narrower_UnavailableGoalIsIgnored_StatOutsideTheTableNarrowsNothing()
    {
        static OptimizationRequest Request(params string[] stats) => new(
            [.. stats.Select(s => new OptimizationObjective(s, OptimizationTarget.Maximize))], [], [],
            "WHM", "THF", 99, 0, 0, new Dictionary<string, GearItem?>());

        CandidateNarrower.InputsFor(Request("STR", "No Such Stat")).Should().Equal(CandidateNarrower.InputsFor(Request("STR")));
        CandidateNarrower.InputsFor(Request("STR", "JA Haste")).Should().BeNull();
    }
}
