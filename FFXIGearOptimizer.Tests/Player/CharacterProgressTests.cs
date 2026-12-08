using AwesomeAssertions;
using FFXIGearOptimizer.Core.Missions;
using FFXIGearOptimizer.Core.PlayerConfig;

namespace FFXIGearOptimizer.Tests.Player;

public class CharacterProgressTests
{
    private const string Roz = "rise-of-the-zilart";
    private const string Cop = "chains-of-promathia";
    private const string Soa = "seekers-of-adoulin";
    private const string SoaNqMission = "soa-5-5-1";
    private const string SoaPlusOneMission = "soa-epilogue-the-ygnas-directive";

    private static string LastMission(string storylineId) =>
        MissionCatalog.Storylines.Single(s => s.Id == storylineId).Missions[^1].Id;

    private static string MissionBefore(string storylineId, string missionId)
    {
        var missions = MissionCatalog.Storylines.Single(s => s.Id == storylineId).Missions;
        return missions[MissionCatalog.IndexOf(storylineId, missionId) - 1].Id;
    }

    [Fact]
    public void NewCharacter_StartsAtCurrentSchema_WithNoProgress()
    {
        var c = new Character();

        c.SchemaVersion.Should().Be(CharacterProgress.CurrentSchemaVersion).And.Be(2);
        c.RewardPicks.Should().BeEmpty();
        c.MissionProgress.Should().BeEmpty();
        c.GeneralMerits.Should().BeEmpty();
        c.OdysseyRank.Should().BeNull();
        c.NyameRank.Should().BeNull();
        c.MissionsReviewed.Should().BeFalse();
        new CharacterJob().Mastered.Should().BeFalse();
        new CharacterJob().JobMerits.Should().BeEmpty();
    }

    [Fact]
    public void EnsureAllJobs_AddsMissingJobsAtLevelZero_KeepsExisting()
    {
        var c = new Character { Jobs = { new CharacterJob { JobId = "WAR", Level = 75, JobPoints = 10, MasterLevel = 2 } } };

        CharacterProgress.EnsureAllJobs(c);

        c.Jobs.Should().HaveCount(22);
        c.Jobs.Select(j => j.JobId).Should().OnlyHaveUniqueItems().And.Contain(CharacterProgress.AllJobs);
        var war = c.Jobs.Single(j => j.JobId == "WAR");
        war.Level.Should().Be(75);
        war.JobPoints.Should().Be(10);
        war.MasterLevel.Should().Be(2);
        c.Jobs.Where(j => j.JobId != "WAR").Should().AllSatisfy(j =>
        {
            j.Level.Should().Be(0);
            j.JobPoints.Should().Be(0);
            j.MasterLevel.Should().Be(0);
            j.Mastered.Should().BeFalse();
        });
    }

    [Fact]
    public void EnsureAllJobs_MatchesExistingJobIdsCaseInsensitively()
    {
        var c = new Character { Jobs = { new CharacterJob { JobId = "war", Level = 50 } } };

        CharacterProgress.EnsureAllJobs(c);

        c.Jobs.Should().HaveCount(22);
        c.Jobs.Count(j => string.Equals(j.JobId, "WAR", StringComparison.OrdinalIgnoreCase)).Should().Be(1);
    }

    [Fact]
    public void SetMastered_SetsMaxValues()
    {
        var job = new CharacterJob { JobId = "WAR", Level = 50, JobPoints = 100, MasterLevel = 5 };

        CharacterProgress.SetMastered(job, true);

        job.Mastered.Should().BeTrue();
        job.Level.Should().Be(99);
        job.JobPoints.Should().Be(2100);
        job.MasterLevel.Should().Be(30);
    }

    [Fact]
    public void SetMastered_KeepsAHigherMasterLevel()
    {
        var job = new CharacterJob { JobId = "WAR", Level = 99, JobPoints = 2100, MasterLevel = 45 };

        CharacterProgress.SetMastered(job, true);

        job.MasterLevel.Should().Be(45);
    }

    [Fact]
    public void SetMastered_Off_KeepsValues()
    {
        var job = new CharacterJob { JobId = "WAR", Level = 50 };
        CharacterProgress.SetMastered(job, true);

        CharacterProgress.SetMastered(job, false);

        job.Mastered.Should().BeFalse();
        job.Level.Should().Be(99);
        job.JobPoints.Should().Be(2100);
        job.MasterLevel.Should().Be(30);
    }

    [Fact]
    public void PickApocalypseNighEarring_RaisesRozAndCop()
    {
        var c = new Character();

        CharacterProgress.PickReward(c, "apocalypse-nigh", "Static Earring");

        c.RewardPicks.Should().ContainKey("apocalypse-nigh").WhoseValue.Should().Be("Static Earring");
        c.MissionProgress[Roz].Should().Be("rotz-epilogue-quest-3");
        c.MissionProgress[Cop].Should().Be("cop-epilogue-quest-3");
    }

    // T1 (ruling R9): the Apocalypse Nigh pick needs both epilogues, so lowering either storyline below it clears the pick.
    [Theory]
    [InlineData(Roz, Cop)]
    [InlineData(Cop, Roz)]
    public void LoweringRozOrCopBelowTheEpilogue_ClearsTheApocalypseNighPick(string lowered, string kept)
    {
        var c = new Character();
        CharacterProgress.PickReward(c, "apocalypse-nigh", "Static Earring");
        var below = MissionBefore(lowered, c.MissionProgress[lowered]);

        CharacterProgress.PicksClearedBy(c, lowered, below).Should().Equal("apocalypse-nigh");
        CharacterProgress.PicksClearedBy(c, kept, c.MissionProgress[kept]).Should().BeEmpty();

        CharacterProgress.SetProgress(c, lowered, below, clearInvalidPicks: true);
        c.RewardPicks.Should().NotContainKey("apocalypse-nigh");
    }

    [Fact]
    public void PickReward_NeverLowersProgress()
    {
        var c = new Character();
        c.MissionProgress[Roz] = LastMission(Roz);
        c.MissionProgress[Cop] = LastMission(Cop);

        CharacterProgress.PickReward(c, "apocalypse-nigh", "Static Earring");

        c.MissionProgress[Roz].Should().Be(LastMission(Roz));
        c.MissionProgress[Cop].Should().Be(LastMission(Cop));
    }

    [Fact]
    public void PickReward_UnknownGroupOrItem_Throws()
    {
        var c = new Character();

        FluentActions.Invoking(() => CharacterProgress.PickReward(c, "no-such-group", "Static Earring"))
            .Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => CharacterProgress.PickReward(c, "apocalypse-nigh", "Vocane Ring"))
            .Should().Throw<ArgumentException>();
    }

    [Fact]
    public void PickAdoulinRingPlusOne_RaisesSoaToTheYgnasDirective()
    {
        var c = new Character();
        c.MissionProgress[Soa] = SoaNqMission;

        CharacterProgress.PickReward(c, "adoulin-ring", "Vocane Ring +1");

        c.RewardPicks["adoulin-ring"].Should().Be("Vocane Ring +1");
        c.MissionProgress[Soa].Should().Be(SoaPlusOneMission);
    }

    [Fact]
    public void PicksClearedBy_LoweringBelowPlusOne_ReturnsAdoulinRing_EvenThoughNqMissionIsReached()
    {
        var c = new Character();
        CharacterProgress.PickReward(c, "adoulin-ring", "Vocane Ring +1");
        var newMission = MissionBefore(Soa, SoaPlusOneMission);
        MissionCatalog.IndexOf(Soa, newMission).Should().BeGreaterThanOrEqualTo(MissionCatalog.IndexOf(Soa, SoaNqMission));

        CharacterProgress.PicksClearedBy(c, Soa, newMission).Should().Equal("adoulin-ring");
    }

    [Fact]
    public void PicksClearedBy_ProgressStillCoversPick_ReturnsNothing()
    {
        var c = new Character();
        CharacterProgress.PickReward(c, "adoulin-ring", "Vocane Ring");

        CharacterProgress.PicksClearedBy(c, Soa, SoaNqMission).Should().BeEmpty();
        var firstRozMission = MissionCatalog.Storylines.Single(s => s.Id == Roz).Missions[0].Id;
        CharacterProgress.PicksClearedBy(c, Roz, firstRozMission).Should().BeEmpty(); // another storyline's change
    }

    [Fact]
    public void SetProgress_WithClear_RemovesInvalidPicks()
    {
        var c = new Character();
        CharacterProgress.PickReward(c, "adoulin-ring", "Vocane Ring +1");
        var newMission = MissionBefore(Soa, SoaPlusOneMission);

        CharacterProgress.SetProgress(c, Soa, newMission, clearInvalidPicks: true);

        c.MissionProgress[Soa].Should().Be(newMission);
        c.RewardPicks.Should().NotContainKey("adoulin-ring");
    }

    [Fact]
    public void SetProgress_WithoutClear_KeepsPick()
    {
        var c = new Character();
        CharacterProgress.PickReward(c, "adoulin-ring", "Vocane Ring +1");
        var newMission = MissionBefore(Soa, SoaPlusOneMission);

        CharacterProgress.SetProgress(c, Soa, newMission, clearInvalidPicks: false);

        c.MissionProgress[Soa].Should().Be(newMission);
        c.RewardPicks["adoulin-ring"].Should().Be("Vocane Ring +1");
    }

    [Fact]
    public void SetProgress_UnknownMission_Throws()
    {
        var c = new Character();

        FluentActions.Invoking(() => CharacterProgress.SetProgress(c, Soa, "no-such-mission", false))
            .Should().Throw<ArgumentException>();
    }

    [Fact]
    public void MarkEverythingComplete_LeavesPicksUnpicked()
    {
        var c = new Character { Jobs = { new CharacterJob { JobId = "BLM", Level = 40 } } };

        CharacterProgress.MarkEverythingComplete(c);

        c.RewardPicks.Should().BeEmpty();
        foreach (var storyline in MissionCatalog.Storylines)
            c.MissionProgress[storyline.Id].Should().Be(storyline.Missions[^1].Id);
        c.OdysseyRank.Should().Be(30);
        c.NyameRank.Should().Be(30);
        c.Jobs.Should().HaveCount(22).And.AllSatisfy(j =>
        {
            j.Mastered.Should().BeTrue();
            j.Level.Should().Be(99);
            j.JobPoints.Should().Be(2100);
            j.MasterLevel.Should().BeGreaterThanOrEqualTo(30);
        });
    }

    [Fact]
    public void MarkEverythingComplete_KeepsExistingPicks()
    {
        var c = new Character();
        CharacterProgress.PickReward(c, "adoulin-ring", "Vocane Ring");

        CharacterProgress.MarkEverythingComplete(c);

        c.RewardPicks["adoulin-ring"].Should().Be("Vocane Ring");
    }
}
