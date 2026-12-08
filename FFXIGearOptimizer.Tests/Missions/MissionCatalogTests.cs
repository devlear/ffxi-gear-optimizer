using AwesomeAssertions;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Missions;

namespace FFXIGearOptimizer.Tests.Missions;

public class MissionCatalogTests
{
    [Fact]
    public void GroupOf_MatchesByBaseName()
    {
        MissionCatalog.GroupOf("Moonlight Ring").Should().BeNull();
        MissionCatalog.GroupOf("Adoulin Ring +1")!.Id.Should().Be("adoulin-ring");
        MissionCatalog.GroupOf("Adoulin Ring +1 (Augmented)")!.Id.Should().Be("adoulin-ring");
        MissionCatalog.GroupOf("adoulin ring")!.Id.Should().Be("adoulin-ring");
    }

    [Fact]
    public void VoraciousBeast_HasSevenItems_UsingTheGearDataSpellingOfLehko()
    {
        MissionCatalog.GroupOf("Lehko Habhoka's ring")!.Id.Should().Be("voracious-beast");
        var group = MissionCatalog.Groups.Single(g => g.Id == "voracious-beast");
        group.Items.Should().HaveCount(7);
        group.Items.Select(i => i.Name).Should().NotContain("Lehko's Ring");
    }

    // T2: the builder's used-group mask is a ulong, one bit per group.
    [Fact]
    public void Groups_FitTheBuildersRewardGroupMask()
    {
        MissionCatalog.Groups.Count.Should().BeLessThanOrEqualTo(GearCompatibility.MaxRewardGroups);
        MissionCatalog.Groups.Select(g => g.Id).Should().OnlyHaveUniqueItems();
    }

    // T3: the item -> group index would silently keep only one group for a name listed in two.
    [Fact]
    public void NoItemName_IsInTwoGroups()
    {
        var duplicates = MissionCatalog.Groups
            .SelectMany(g => g.Items.Select(i => (Name: SetBonusCatalog.BaseName(i.Name), Group: g.Id)))
            .GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Select(x => x.Group).Distinct().Count() > 1)
            .Select(g => $"{g.Key}: {string.Join(", ", g.Select(x => x.Group).Distinct())}")
            .ToList();

        duplicates.Should().BeEmpty();
        foreach (var group in MissionCatalog.Groups)
            foreach (var item in group.Items)
                MissionCatalog.GroupOf(item.Name)!.Id.Should().Be(group.Id);
    }

    [Fact]
    public void ApocalypseNigh_IsGrantedByRozAndCop()
    {
        var group = MissionCatalog.Groups.Single(g => g.Id == "apocalypse-nigh");
        group.Items.Should().HaveCount(4);
        foreach (var item in group.Items)
            item.GrantedBy.Select(r => r.StorylineId).Should().Equal("rise-of-the-zilart", "chains-of-promathia");
    }

    [Fact]
    public void AdoulinRing_HasTwentyFourItems_PlusOnesNeedTheEpilogue()
    {
        var group = MissionCatalog.Groups.Single(g => g.Id == "adoulin-ring");
        group.Items.Should().HaveCount(24);
        var nq = group.Items.Where(i => !i.Name.EndsWith("+1")).ToList();
        var plus = group.Items.Where(i => i.Name.EndsWith("+1")).ToList();
        nq.Should().HaveCount(12);
        plus.Should().HaveCount(12);
        nq.Should().OnlyContain(i => i.GrantedBy.Single().MissionId == "soa-5-5-1");
        plus.Should().OnlyContain(i => i.GrantedBy.Single().MissionId == "soa-epilogue-the-ygnas-directive");
        MissionCatalog.IndexOf("seekers-of-adoulin", "soa-epilogue-the-ygnas-directive")
            .Should().BeGreaterThan(MissionCatalog.IndexOf("seekers-of-adoulin", "soa-5-5-1"));
    }

    [Fact]
    public void AdoulinNeck_NqAt438_PlusOneAt461()
    {
        var group = MissionCatalog.Groups.Single(g => g.Id == "adoulin-neck");
        group.Items.Where(i => !i.Name.EndsWith("+1")).Should().OnlyContain(i => i.GrantedBy.Single().MissionId == "soa-4-3-8");
        group.Items.Where(i => i.Name.EndsWith("+1")).Should().OnlyContain(i => i.GrantedBy.Single().MissionId == "soa-4-6-1");
    }

    [Fact]
    public void AesirAndColossus_AreSeparateGroups_AndBarrelIsAQuest()
    {
        MissionCatalog.GroupOf("Aesir Torque")!.Id.Should().Be("aesir");
        MissionCatalog.GroupOf("Colossus's Mantle")!.Id.Should().Be("colossus");
        MissionCatalog.Groups.Single(g => g.Id == "a-barrel-of-laughs").Items.Should().OnlyContain(i => i.GrantedBy.Count == 0);
    }

    [Fact]
    public void EveryMissionRef_ResolvesToAMission()
    {
        foreach (var r in MissionCatalog.Groups.SelectMany(g => g.Items).SelectMany(i => i.GrantedBy))
            MissionCatalog.IndexOf(r.StorylineId, r.MissionId).Should().BeGreaterThanOrEqualTo(0, $"{r.StorylineId}/{r.MissionId}");
    }

    [Fact]
    public void IndexOf_ReturnsMinusOneWhenNotFound()
    {
        MissionCatalog.IndexOf("rise-of-the-zilart", "nope").Should().Be(-1);
        MissionCatalog.IndexOf("nope", "rotz-1").Should().Be(-1);
        MissionCatalog.IndexOf("rise-of-the-zilart", "rotz-1").Should().Be(0);
    }

    [Fact]
    public void IdsAreUnique()
    {
        MissionCatalog.Storylines.Select(s => s.Id).Should().OnlyHaveUniqueItems();
        MissionCatalog.Groups.Select(g => g.Id).Should().OnlyHaveUniqueItems();
        foreach (var s in MissionCatalog.Storylines) s.Missions.Select(m => m.Id).Should().OnlyHaveUniqueItems();
    }
}
