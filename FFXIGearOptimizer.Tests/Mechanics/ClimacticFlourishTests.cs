using AwesomeAssertions;
using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Enemies.Models;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Mechanics.Services;
using FFXIGearOptimizer.Core.Mechanics.Services.BuffProviders;
using FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Tests.EngineAdapter;

namespace FFXIGearOptimizer.Tests.Mechanics;

[Trait("Category", "Data")]
public class ClimacticFlourishTests
{
    private static CalculatorService Service() => new(TestEngine.Calculator);

    private static EnemyDto ApexBat() => new()
    {
        Name = "Apex Bat", Level = 135, Defense = 1338, Evasion = 1224, VIT = 289, AGI = 340, MND = 267, INT = 267, CHR = 282,
        MagicEvasion = 0, MagicDefense = 0, MagicDt = 0,
    };

    private static GearItem Item(string name) => new() { Name = name, Name2 = name };

    private static GearItem Tiara(double critDamage) => new()
    {
        Name = "Maculele Tiara +3", Name2 = "Maculele Tiara +3", Type = "Head",
        AbilityStats = new() { ["Climactic Flourish"] = new() { ["Crit Rate"] = 1, ["Crit Damage"] = critDamage } },
    };

    private static Dictionary<string, GearItem> Dagger(GearItem? head = null) => new()
    {
        ["main"] = Item("Aeneas"),
        ["head"] = head ?? Item("Nyame Helm"),
    };

    private static Task<WsCalculationResult> Ws(string main, string sub, Dictionary<string, GearItem> set, BuffState? buffs = null) =>
        Service().CalculateWsAsync(new WsCalculationRequest(main, sub, set, ApexBat(), "Rudra's Storm", 1000, buffs));

    [Fact]
    public void DancerMain_CanTurnItOn_AtLevel80()
    {
        var provider = new DancerBuffProvider();
        provider.GetAvailableBuffs(isMain: true, 99).Should().Contain(b => b.PropertyName == nameof(BuffState.ClimacticFlourish));
        provider.GetAvailableBuffs(isMain: true, 79).Should().NotContain(b => b.PropertyName == nameof(BuffState.ClimacticFlourish));
        provider.GetAvailableBuffs(isMain: false, 99).Should().NotContain(b => b.PropertyName == nameof(BuffState.ClimacticFlourish));
    }

    [Fact]
    public void TurningItOn_ClearsSneakAttack_AndTheOtherWayRound()
    {
        BuffRegistry.ClearedBy(nameof(BuffState.ClimacticFlourish)).Should().Equal(nameof(BuffState.SneakAttack));
        BuffRegistry.ClearedBy(nameof(BuffState.SneakAttack)).Should().Equal(nameof(BuffState.ClimacticFlourish));
        BuffRegistry.ClearedBy(nameof(BuffState.TrickAttack)).Should().BeEmpty();
    }

    [Fact]
    public async Task DancerMain_ForcesTheFirstHitToCrit()
    {
        var on = await Ws("DNC", "WAR", Dagger(), new BuffState { ClimacticFlourish = true });
        var off = await Ws("DNC", "WAR", Dagger());

        on.Status.Should().Be(CalculationStatus.Ok, on.Reason);
        on.Damage.Should().BeGreaterThan(off.Damage);
        on.Warnings.Should().NotContain(w => w.Subject == "Climactic Flourish");
    }

    [Fact]
    public async Task TheTiarasBonus_RaisesTheDamage_OnlyWhileTheAbilityIsOn()
    {
        var buffs = new BuffState { ClimacticFlourish = true };
        var plain = await Ws("DNC", "WAR", Dagger(Tiara(0)), buffs);
        var tiara = await Ws("DNC", "WAR", Dagger(Tiara(31)), buffs);
        var tiaraOff = await Ws("DNC", "WAR", Dagger(Tiara(31)));
        var plainOff = await Ws("DNC", "WAR", Dagger(Tiara(0)));

        tiara.Damage.Should().BeGreaterThan(plain.Damage);
        tiaraOff.Damage.Should().Be(plainOff.Damage);
        tiara.Warnings.Should().NotContain(w => w.Message.Contains("Climactic Flourish stats"));
    }

    [Fact]
    public async Task WithoutDancerMain_ItIsWarned_AndNotApplied()
    {
        var on = await Ws("WAR", "DNC", Dagger(), new BuffState { ClimacticFlourish = true });
        var off = await Ws("WAR", "DNC", Dagger());

        on.Damage.Should().Be(off.Damage);
        on.Warnings.Should().Contain(w => w.Subject == "Climactic Flourish");
    }

    [Fact]
    public async Task WithSneakAttack_ClimacticFlourishWins_AndSneakAttackIsWarned()
    {
        var both = await Ws("DNC", "THF", Dagger(), new BuffState { ClimacticFlourish = true, SneakAttack = true });
        var climactic = await Ws("DNC", "THF", Dagger(), new BuffState { ClimacticFlourish = true });

        both.Status.Should().Be(CalculationStatus.Ok, both.Reason);
        both.Damage.Should().Be(climactic.Damage);
        both.Warnings.Should().Contain(w => w.Subject == "Sneak Attack");
    }

    [Fact]
    public async Task WithTrickAttack_BothApply()
    {
        var both = await Ws("DNC", "THF", Dagger(), new BuffState { ClimacticFlourish = true, TrickAttack = true });
        var climactic = await Ws("DNC", "THF", Dagger(), new BuffState { ClimacticFlourish = true });

        both.Status.Should().Be(CalculationStatus.Ok, both.Reason);
        both.Damage.Should().BeGreaterThan(climactic.Damage);
        both.Warnings.Should().NotContain(w => w.Subject == "Trick Attack");
    }

    [Fact]
    public void HillClimb_ValuesTheTiara_WhileTheAbilityIsOn()
    {
        static double Read(BuffState buffs, GearItem head)
        {
            var request = new OptimizationRequest(
                [new OptimizationObjective(EngineStatNames.WsDamage, OptimizationTarget.Maximize)], ["main", "sub", "ranged"],
                "DNC", "WAR", 99, 0, 0, new Dictionary<string, GearItem?>());
            var ctx = new HillClimbRunContext(request, buffs, new DebuffState(), "DNC", "WAR", "Rudra's Storm", 1000, ApexBat(), false,
                new Dictionary<string, IReadOnlyList<GearItem?>>());
            var run = new EngineHillClimbStats(TestEngine.Calculator).ForRun(ctx);
            var values = new double[run.GoalCount];
            run.Read(new Dictionary<string, GearItem?> { ["main"] = Item("Aeneas"), ["head"] = head }, values);
            return values[0];
        }

        var on = new BuffState { ClimacticFlourish = true };
        Read(on, Tiara(31)).Should().BeGreaterThan(Read(on, Tiara(0)));
        Read(new BuffState(), Tiara(31)).Should().Be(Read(new BuffState(), Tiara(0)));
    }
}
