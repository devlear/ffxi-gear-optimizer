using System.Text.RegularExpressions;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Data.StaticData;
using FFXIGearOptimizer.Core.Jobs.Services;
using FFXIGearOptimizer.Core.Mechanics.Services;
using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.UI.Shared.Services;

namespace FFXIGearOptimizer.Tests.Data.StaticData;

/// <summary>The job services, PlayerState and the engine host read static data from the store, never from disk.</summary>
public class StaticStoreConsumerTests
{
    [Fact]
    public async Task TraitService_ReadsFromStore_AndDoesNotShareCacheAcrossInstances()
    {
        var storeA = TestStaticData.JobData(traits: Trait("Dual Wield", "NIN", 10, 10));
        var storeB = TestStaticData.JobData(traits: Trait("Double Attack", "WAR", 25, 10));

        var a = new TraitService(storeA);
        var b = new TraitService(storeB);

        (await a.GetActiveTraitsAsync("nin", 99)).Select(t => t.Name).Should().Equal("Dual Wield");
        (await b.GetActiveTraitsAsync("nin", 99)).Should().BeEmpty();
        (await b.GetActiveTraitsAsync("war", 99)).Select(t => (t.Name, t.Value)).Should().Equal(("Double Attack", 10));
        (await a.GetActiveTraitsAsync("war", 99)).Should().BeEmpty();
    }

    // One trait in the engine's traits.json shape: tier 1 worth <paramref name="value"/>, granted to the job at <paramref name="level"/>.
    internal static string Trait(string name, string job, int level, int value) =>
        $$"""{"traits": [{"name": "{{name}}", "tiers": [{"tier": 1, "value": {{value}}}], "grants": [{"job": "{{job}}", "levels": [{"tier": 1, "level": {{level}}}]}]}]}""";

    [Fact]
    public async Task SkillGiftAndMasteryServices_ReadFromStore()
    {
        var store = TestStaticData.JobData(
            skills: """{"war": {"Great Axe Skill": 424}}""",
            gifts: """[{"RequiredJP": 30, "Description": "Su1"}, {"RequiredJP": 2100, "Description": "Su5"}]""",
            mastery: TestStaticData.Obj(TestStaticData.WarMastery));

        new SkillService(store).GetSkillValue("WAR", "Great Axe Skill").Should().Be(424);
        (await new SkillService(store).GetSkillValueAsync("war", "Great Axe Skill")).Should().Be(424);
        new GiftService(store).GetActiveGifts(100).Select(g => g.Description).Should().Equal("Su1");
        (await new GiftService(store).GetGiftsAsync()).Should().HaveCount(2);
        new MasteryBonusService(store).GetMasteryBonuses("war")["Attack"].Should().Be(70);
        (await new MasteryBonusService(store).GetMasteryBonusesAsync("mnk")).Should().BeEmpty();
    }

    [Fact]
    public void PlayerState_BaseStats_FromStore()
    {
        var store = TestStaticData.JobData(baseStats: TestStaticData.Obj(TestStaticData.WarBaseStats));

        var state = new PlayerState(store) { MainJob = "war", SubJob = "none" };

        // job_base_stats.json war base + ML 50 + 15 merits each (PlayerState defaults).
        var s = state.FinalStats;
        (s.STR, s.DEX, s.VIT, s.AGI, s.INT, s.MND, s.CHR).Should().Be((162, 158, 155, 158, 149, 149, 152));
    }

    [Fact]
    public void PlayerState_DoesNotShareJobDataAcrossInstances()
    {
        var withWar = new PlayerState(TestStaticData.JobData(baseStats: TestStaticData.Obj(TestStaticData.WarBaseStats)))
            { MainJob = "war", SubJob = "none" };
        var empty = new PlayerState(TestStaticData.JobData()) { MainJob = "war", SubJob = "none" };

        withWar.FinalStats.STR.Should().Be(162);
        empty.FinalStats.STR.Should().Be(0);
    }

    [Fact]
    [Trait("Category", "Data")]
    public void NoDiskReads_InRefactoredTypes()
    {
        var root = FindRepoRoot();
        root.Should().NotBeNull("the source tree is needed to scan the refactored files");

        string[] files =
        [
            "FFXIGearOptimizer.Core/Jobs/Services/TraitService.cs",
            "FFXIGearOptimizer.Core/Jobs/Services/SkillService.cs",
            "FFXIGearOptimizer.Core/Jobs/Services/GiftService.cs",
            "FFXIGearOptimizer.Core/Jobs/Services/MasteryBonusService.cs",
            "FFXIGearOptimizer.Core/Player/PlayerState.cs",
            "FFXIGearOptimizer.Core/Engine/EngineHost.cs",
            "FFXIGearOptimizer.Core/WeaponSkills/Services/WeaponSkillAccess.cs",
            "FFXIGearOptimizer.Core/WeaponSkills/Services/WeaponSkillService.cs",
        ];
        var diskAccess = new Regex(@"\bFile\.|\bDirectory\.|\bDirectoryInfo\b|AppDomain\.CurrentDomain\.BaseDirectory|AppContext\.BaseDirectory");

        var offenders = files
            .SelectMany(f => File.ReadAllLines(Path.Combine(root!, f))
                .Select((line, i) => (f, i, line))
                .Where(x => diskAccess.IsMatch(x.line)))
            .Select(x => $"{x.f}:{x.i + 1}: {x.line.Trim()}")
            .ToList();

        offenders.Should().BeEmpty();
    }

    private static string? FindRepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "FFXIGearOptimizer.sln"))) return dir.FullName;
        return null;
    }
}
