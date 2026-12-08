using AwesomeAssertions;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.Mechanics.Services;
using FFXIGearOptimizer.Core.PlayerConfig;
using Xunit;

namespace FFXIGearOptimizer.Tests.Player;

[Collection("PlayerState")]
public class MeritCatalogTests
{
    private static readonly Core.Data.StaticData.StaticDataStore Store = TestStaticData.JobData(
        baseStats: TestStaticData.Obj(TestStaticData.WarBaseStats, TestStaticData.MnkBaseStats, TestStaticData.ThfBaseStats));

    [Fact]
    public void General_HasHpMpAndAttributes()
    {
        var keys = MeritCatalog.General.SelectMany(c => c.Merits).Select(m => m.Key).ToList();

        keys.Should().Contain(["HP", "MP", "STR", "DEX", "VIT", "AGI", "INT", "MND", "CHR", "Crit Rate"]);
        keys.Should().OnlyHaveUniqueItems();
        MeritCatalog.General.SelectMany(c => c.Merits).Should().OnlyContain(m => m.MaxLevel > 0);
        MeritCatalog.General.Single(c => c.Category == "Combat Skills").Merits.Should().HaveCount(19).And.OnlyContain(m => m.MaxLevel == 8);
        MeritCatalog.General.Single(c => c.Category == "Magic Skills").Merits.Should().HaveCount(14).And.OnlyContain(m => m.MaxLevel == 8);
        MeritCatalog.General.Single(c => c.Category == "Attributes").Merits.Should().OnlyContain(m => m.MaxLevel == 15);
    }

    [Fact]
    public void ForJob_Whm_HasGroup1AndGroup2()
    {
        var whm = MeritCatalog.ForJob("WHM");

        whm.Select(m => m.Name).Should().Contain(["Divine Seal Recast", "Regen Effect", "Martyr", "Animus Misery"]);
        whm.Should().HaveCount(9);
        MeritCatalog.ForJob("whm").Should().HaveCount(9);
    }

    [Fact]
    public void EveryJob_HasMerits()
    {
        foreach (var job in CharacterProgress.AllJobs)
        {
            var merits = MeritCatalog.ForJob(job);
            merits.Should().NotBeEmpty(job);
            merits.Select(m => m.Key).Should().OnlyHaveUniqueItems(job);
        }
        MeritCatalog.ForJob("XXX").Should().BeEmpty();
    }

    [Fact]
    public void LoadFromCharacter_SetsMeritsFromCharacter()
    {
        var state = new PlayerState(Store);
        state.MeritSTR = 9; state.MeritCritRate = 4; // stale values from another character
        var character = new Character
        {
            GeneralMerits = new() { ["HP"] = 5, ["MP"] = 2, ["STR"] = 3, ["DEX"] = 4, ["VIT"] = 6, ["AGI"] = 7, ["INT"] = 8, ["MND"] = 1, ["CHR"] = 15 },
        };
        var job = new CharacterJob { JobId = "WAR", Level = 99 };

        state.LoadFromCharacter(character, job);

        state.MeritHP.Should().Be(5);
        state.MeritMP.Should().Be(2);
        state.MeritSTR.Should().Be(3);
        state.MeritDEX.Should().Be(4);
        state.MeritVIT.Should().Be(6);
        state.MeritAGI.Should().Be(7);
        state.MeritINT.Should().Be(8);
        state.MeritMND.Should().Be(1);
        state.MeritCHR.Should().Be(15);
        state.MeritCritRate.Should().Be(0, "a missing merit is 0");
    }

    [Fact]
    public void JobMerits_DoNotChangeStats()
    {
        var character = new Character { GeneralMerits = new() { ["STR"] = 5 } };
        var without = new CharacterJob { JobId = "WAR", Level = 99 };
        var with = new CharacterJob { JobId = "WAR", Level = 99, JobMerits = new() { ["g1-berserk-recast"] = 5, ["g2-savagery"] = 3 } };
        var a = new PlayerState(Store); a.LoadFromCharacter(character, without);
        var b = new PlayerState(Store); b.LoadFromCharacter(character, with);

        b.FinalStats.STR.Should().Be(a.FinalStats.STR);
        b.FinalStats.Should().BeEquivalentTo(a.FinalStats);
    }
}
