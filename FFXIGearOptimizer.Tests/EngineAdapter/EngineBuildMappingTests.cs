using AwesomeAssertions;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Enemies.Models;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Engine;
using FFXIGearOptimizer.Engine.Buffs;
using EngineJob = FFXIGearOptimizer.Engine.Job;

namespace FFXIGearOptimizer.Tests.EngineAdapter;

public class EngineBuildMappingTests
{
    [Fact]
    public void CreateBuild_UsesTheCharactersMasterLevelJobPointsAndMerits()
    {
        var mapped = EngineMapping.CreateBuild("war", "sam", new BuildInputs(MasterLevel: 20, JobPoints: 500)
        {
            MeritSTR = 5, MeritCritRate = 2,
        });

        mapped.Error.Should().BeNull();
        var build = mapped.Build!;
        build.MasterLevel.Should().Be(20);
        build.SubJobLevel.Should().Be(53);
        build.JobPoints.Spent(EngineJob.War).Should().Be(500);
        // The app stores only the total: each of the 10 categories gets the highest level the total pays for (9: 10 × 45 = 450).
        Enumerable.Range(0, JobPointSet.CategoriesPerJob).Select(c => build.JobPoints.CategoryLevel(EngineJob.War, c))
            .Should().AllBeEquivalentTo(9);
        build.Merits[Merit.STR].Should().Be(5);
        build.Merits[Merit.CriticalHitRate].Should().Be(2);
        // Merits the app has no field for keep the capped values.
        build.Merits[Merit.WarDoubleAttackRate].Should().Be(MeritSet.Capped(EngineJob.War)[Merit.WarDoubleAttackRate]);
        mapped.Warnings.Should().BeEmpty();
    }

    [Fact]
    public void CreateBuild_WithCappedInputs_IsTheCappedBuild()
    {
        var mapped = EngineMapping.CreateBuild("war", "sam", new BuildInputs(MasterLevel: 50, JobPoints: 2100));

        mapped.Build.Should().Be(CharacterBuild.Capped(EngineJob.War, EngineJob.Sam));
        mapped.Warnings.Should().BeEmpty();
    }

    [Fact]
    public void CreateBuild_FromPlayerState_ReadsItsFields()
    {
        var state = new PlayerState(TestStaticData.JobData())
        {
            MainJob = "drk", SubJob = "war", MasterLevel = 10, JobPoints = 100, MeritDEX = 3,
        };

        var mapped = EngineMapping.CreateBuild(state.MainJob, state.SubJob, BuildInputs.From(state));

        mapped.Error.Should().BeNull();
        var build = mapped.Build!;
        build.MainJob.Should().Be(EngineJob.Drk);
        build.MasterLevel.Should().Be(10);
        build.JobPoints.Spent(EngineJob.Drk).Should().Be(100);
        build.Merits[Merit.DEX].Should().Be(3);
        // PlayerState's no-character HP/MP merit default is 45; the engine's HP/MP merits have 15 levels.
        state.MeritHP.Should().Be(45);
        build.Merits[Merit.HP].Should().Be(15);
    }

    [Fact]
    public void CreateBuild_FromAnOptimizationRequest_ReadsMasterLevelAndJobPoints()
    {
        var request = new OptimizationRequest([], [], [], "war", "sam", 99, 30, 1000, new Dictionary<string, GearItem?>());

        var build = EngineMapping.CreateBuild(request.MainJob, request.SubJob, BuildInputs.From(request)).Build!;

        build.MasterLevel.Should().Be(30);
        build.JobPoints.Spent(EngineJob.War).Should().Be(1000);
    }

    [Fact]
    public void CreateBuild_LevelsTheEngineCannotTakeAreWarnings()
    {
        var mapped = EngineMapping.CreateBuild("war", "sam", new BuildInputs(MasterLevel: 50, JobPoints: 2100, MainJobLevel: 90, SubJobLevel: 45));

        mapped.Build.Should().NotBeNull();
        mapped.Warnings.Select(w => w.Subject).Should().BeEquivalentTo("Main job level 90", "Sub job level 45");
    }

    [Fact]
    public void CreateBuild_ImpossibleMerits_AreAnError_NotAnException()
    {
        var mapped = EngineMapping.CreateBuild("war", "sam", new BuildInputs(MasterLevel: 50, JobPoints: 2100) { MeritSTR = 99 });

        mapped.Build.Should().BeNull();
        mapped.Error.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    [Trait("Category", "Data")]
    public void ALowerMasterLevel_GivesLowerStats()
    {
        var gear = new GearSet(TestEngine.Host.Data);
        var capped = StatCalculator.Compute(CharacterBuild.Capped(EngineJob.War, EngineJob.Sam), gear, BuffSelection.None);
        var low = StatCalculator.Compute(
            EngineMapping.CreateBuild("war", "sam", new BuildInputs(MasterLevel: 0, JobPoints: 0)).Build!, gear, BuffSelection.None);

        low[Stat.STR].Should().BeLessThan(capped[Stat.STR]);
        low[Stat.Attack].Should().BeLessThan(capped[Stat.Attack]);
    }

    [Theory]
    [InlineData(0, 100, 0, null)]    // level 0
    [InlineData(135, -1, 0, null)]   // negative defense
    [InlineData(135, 100, -60, null)] // MDB below -50
    [InlineData(135, 100, 0, "ok")]
    public void TryToEnemy_ReportsWhatTheEngineWouldReject(int level, int defense, int mdb, string? ok)
    {
        var dto = new EnemyDto { Name = "User Enemy", Level = level, Defense = defense, Evasion = 100, MagicDefense = mdb };

        bool result = EngineMapping.TryToEnemy(dto, out var enemy, out var error);

        result.Should().Be(ok is not null);
        if (ok is null) { enemy.Should().BeNull(); error.Should().NotBeNullOrWhiteSpace(); }
        else { enemy.Should().NotBeNull(); error.Should().BeNull(); }
    }
}
