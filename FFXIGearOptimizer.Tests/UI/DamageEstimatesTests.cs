using AwesomeAssertions;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.UI.Shared.Services;

namespace FFXIGearOptimizer.Tests.UI;

public class DamageEstimatesTests
{
    [Fact]
    public void Rows_NoPicks_ShowsNothing()
    {
        DamageEstimates.PickRows(null, null, false).Should().BeEmpty();
    }

    [Fact]
    public void Rows_WeaponSkill_ShowsWsDamage()
    {
        DamageEstimates.PickRows("Savage Blade", null, false).Should().Equal("WS Damage");
    }

    [Fact]
    public void Rows_DamagingSpell_ShowsDamageAndTiming()
    {
        DamageEstimates.PickRows(null, "Fire V", true).Should().Equal("Spell Damage", "Cast Time", "Recast");
    }

    [Fact]
    public void Rows_NonDamagingSpell_ShowsTimingOnly()
    {
        DamageEstimates.PickRows(null, "Cure IV", false).Should().Equal("Cast Time", "Recast");
    }

    [Fact]
    public void Rows_Both()
    {
        DamageEstimates.PickRows("Savage Blade", "Fire V", true).Should().Equal("WS Damage", "Spell Damage", "Cast Time", "Recast");
    }

    [Fact]
    public void Describe_ShowsTheFigureWhenComputed()
    {
        var ok = new WsCalculationResult(18119.4, []);

        DamageEstimates.Describe(ok.Status, ok.Damage, hasEnemy: true).Should().Be(18119.ToString("N0"));
    }

    [Fact]
    public void Describe_SaysNoEnemyWithoutATarget()
    {
        DamageEstimates.Describe(null, 0, hasEnemy: false).Should().Be("no enemy");
    }

    [Fact]
    public void Describe_SaysNoFigureWhenTheEngineCannotCompute()
    {
        DamageEstimates.Describe(CalculationStatus.MissingData, 0, hasEnemy: true).Should().Be("no figure");
    }

    [Fact]
    public void Describe_IsADashWhileNotYetComputed()
    {
        DamageEstimates.Describe(null, 0, hasEnemy: true).Should().Be("–");
    }

    [Fact]
    public void Setting_AResult_RaisesChanged()
    {
        var estimates = new DamageEstimates();
        var raised = 0;
        estimates.Changed += () => raised++;

        estimates.SetWs(new WsCalculationResult(100, []));
        estimates.SetSpell(null);

        raised.Should().Be(2);
        estimates.Ws!.Damage.Should().Be(100);
        estimates.Spell.Should().BeNull();
    }
}
