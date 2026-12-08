using AwesomeAssertions;
using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.UI.Shared.Services;

namespace FFXIGearOptimizer.Tests.Player;

public class CharacterProgressViewTests
{
    private static Character NewCharacter()
    {
        var c = new Character { Name = "Test" };
        CharacterProgress.EnsureAllJobs(c);
        return c;
    }

    [Fact]
    public void JobsInOrder_IsTheInGameOrder()
    {
        var c = new Character();
        c.Jobs.Add(new CharacterJob { JobId = "RUN", Level = 50 });
        CharacterProgress.EnsureAllJobs(c);

        var ids = CharacterProgressView.JobsInOrder(c).Select(j => j.JobId).ToList();

        ids.Should().Equal(CharacterProgress.AllJobs);
        ids.Take(4).Should().Equal("WAR", "MNK", "WHM", "BLM");
    }

    [Fact]
    public void JobsHeader_CountsJobsAt99AndMastered()
    {
        var c = NewCharacter();
        c.Jobs.Single(j => j.JobId == "WAR").Level = 99;
        CharacterProgress.SetMastered(c.Jobs.Single(j => j.JobId == "WHM"), true);
        c.Jobs.Single(j => j.JobId == "BLM").Level = 75;

        CharacterProgressView.JobsHeader(c).Should().Be("2 of 22 jobs at 99 · 1 mastered");
    }

    [Fact]
    public void JobsHeader_NewCharacter_IsZero()
    {
        CharacterProgressView.JobsHeader(NewCharacter()).Should().Be("0 of 22 jobs at 99 · 0 mastered");
    }

    [Fact]
    public void JobsHeader_AfterMarkEverythingComplete_IsAllMastered()
    {
        var c = NewCharacter();
        CharacterProgress.MarkEverythingComplete(c);

        CharacterProgressView.JobsHeader(c).Should().Be("22 of 22 jobs at 99 · 22 mastered");
    }

    [Theory]
    [InlineData("WAR", "Warrior")]
    [InlineData("pup", "Puppetmaster")]
    [InlineData("RUN", "Rune Fencer")]
    public void JobName_IsTheFullName(string id, string name) =>
        CharacterProgressView.JobName(id).Should().Be(name);

    [Fact]
    public void JobName_EveryJobHasAFullName() =>
        CharacterProgress.AllJobs.Should().OnlyContain(id => CharacterProgressView.JobName(id) != id);

    [Fact]
    public void MeritLevel_ClampsAMigratedValueToTheMax()
    {
        var hp = new MeritDef("HP", "HP", 15);
        var stored = new Dictionary<string, int> { ["HP"] = 45 };

        CharacterProgressView.MeritLevel(stored, hp).Should().Be(15);
        stored["HP"].Should().Be(45, "showing must not write the clamped value");
    }

    [Fact]
    public void MeritLevel_Missing_IsZero() =>
        CharacterProgressView.MeritLevel(new Dictionary<string, int>(), new MeritDef("HP", "HP", 15)).Should().Be(0);

    [Fact]
    public void SetMeritLevel_ClampsAndRemovesZero()
    {
        var hp = new MeritDef("HP", "HP", 15);
        var stored = new Dictionary<string, int> { ["HP"] = 45 };

        CharacterProgressView.SetMeritLevel(stored, hp, 20);
        stored["HP"].Should().Be(15);

        CharacterProgressView.SetMeritLevel(stored, hp, 0);
        stored.Should().NotContainKey("HP");
    }

    [Fact]
    public void GroupsFor_ListsAGroupUnderEveryStorylineThatGrantsIt()
    {
        CharacterProgressView.GroupsFor("rise-of-the-zilart").Select(g => g.Id)
            .Should().Equal("ark-angels", "apocalypse-nigh");
        CharacterProgressView.GroupsFor("chains-of-promathia").Select(g => g.Id)
            .Should().Equal("apocalypse-nigh", "dawn");
        CharacterProgressView.GroupsFor("rhapsodies-of-vanadiel").Select(g => g.Id).Should().Equal("ligeia");
        CharacterProgressView.GroupsFor("seekers-of-adoulin").Select(g => g.Id)
            .Should().Equal("adoulin-neck", "adoulin-ring", "ligeia");
    }

    [Fact]
    public void QuestGroups_IsABarrelOfLaughs()
    {
        CharacterProgressView.QuestGroups.Select(g => g.Id).Should().Equal("a-barrel-of-laughs");
        CharacterProgressView.GroupsFor("").Should().BeEmpty();
    }

    [Fact]
    public void EveryGroup_IsListedUnderAStorylineOrQuests()
    {
        var listed = Core.Missions.MissionCatalog.Storylines
            .SelectMany(s => CharacterProgressView.GroupsFor(s.Id))
            .Concat(CharacterProgressView.QuestGroups)
            .Select(g => g.Id)
            .ToHashSet();

        listed.Should().BeEquivalentTo(Core.Missions.MissionCatalog.Groups.Select(g => g.Id));
    }

    [Fact]
    public void SetPick_RaisesProgress_AndNoneClearsThePick()
    {
        var c = NewCharacter();

        CharacterProgressView.SetPick(c, "dawn", "Rajas Ring");
        CharacterProgressView.PickValue(c, "dawn").Should().Be("Rajas Ring");
        CharacterProgressView.ProgressValue(c, "chains-of-promathia").Should().Be("cop-8-4");

        CharacterProgressView.SetPick(c, "dawn", CharacterProgressView.None);
        CharacterProgressView.PickValue(c, "dawn").Should().Be(CharacterProgressView.None);
        CharacterProgressView.ProgressValue(c, "chains-of-promathia").Should().Be("cop-8-4", "unpicking keeps progress");
    }

    [Fact]
    public void ProgressValue_NotStarted_IsNone() =>
        CharacterProgressView.ProgressValue(NewCharacter(), "chains-of-promathia").Should().Be(CharacterProgressView.None);

    [Fact]
    public void NotStarted_ClearsEveryPickOfTheStoryline()
    {
        var c = NewCharacter();
        CharacterProgressView.SetPick(c, "dawn", "Rajas Ring");
        CharacterProgressView.SetPick(c, "apocalypse-nigh", "Ethereal Earring");
        CharacterProgressView.SetPick(c, "ark-angels", "Bushinomimi");

        CharacterProgressView.PicksClearedBy(c, "chains-of-promathia", CharacterProgressView.None)
            .Should().BeEquivalentTo("dawn", "apocalypse-nigh");

        CharacterProgressView.SetProgress(c, "chains-of-promathia", CharacterProgressView.None);

        c.MissionProgress.Should().NotContainKey("chains-of-promathia");
        c.RewardPicks.Keys.Should().BeEquivalentTo("ark-angels");
    }

    [Fact]
    public void SetProgress_ToAMission_ClearsOnlyLaterPicks()
    {
        var c = NewCharacter();
        CharacterProgressView.SetPick(c, "dawn", "Rajas Ring");
        CharacterProgressView.SetPick(c, "apocalypse-nigh", "Ethereal Earring");

        CharacterProgressView.PicksClearedBy(c, "chains-of-promathia", "cop-8-4").Should().Equal("apocalypse-nigh");
        CharacterProgressView.SetProgress(c, "chains-of-promathia", "cop-8-4");

        c.RewardPicks.Keys.Should().BeEquivalentTo("dawn");
        CharacterProgressView.ProgressValue(c, "chains-of-promathia").Should().Be("cop-8-4");
    }

    [Fact]
    public void GroupLabels_JoinsWithAnd()
    {
        CharacterProgressView.GroupLabels(["dawn"]).Should().Be("Dawn ring");
        CharacterProgressView.GroupLabels(["dawn", "apocalypse-nigh"]).Should().Be("Dawn ring and Apocalypse Nigh earring");
        CharacterProgressView.GroupLabels(["dawn", "apocalypse-nigh", "ark-angels"])
            .Should().Be("Dawn ring, Apocalypse Nigh earring and Ark Angels (Divine Might) earring");
    }

    [Fact]
    public void MissionLabel_IsNumberThenName()
    {
        var dawn = Core.Missions.MissionCatalog.Storylines.Single(s => s.Id == "chains-of-promathia")
            .Missions.Single(m => m.Id == "cop-8-4");

        CharacterProgressView.MissionLabel(dawn).Should().Be("8-4 Dawn");
    }

    [Fact]
    public void MissionLabel_NameStartingWithTheNumber_IsNotRepeated() =>
        CharacterProgressView.MissionLabel(new Core.Missions.Mission("x", "Epilogue", "Epilogue Quests"))
            .Should().Be("Epilogue Quests");

    [Fact]
    public void RankOptions_AreNoneThenR15ToR30() =>
        CharacterProgressView.RankOptions.Select(o => o.Label).Should().Equal("None", "R15", "R20", "R25", "R30");
}
