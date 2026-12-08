using AwesomeAssertions;
using FFXIGearOptimizer.Core.Data.StaticData;
using FFXIGearOptimizer.Core.Jobs.Services;

namespace FFXIGearOptimizer.Tests.Data.StaticData;

/// <summary>
/// The desktop app loads the store asynchronously behind StaticDataGate. A job-service singleton touched before
/// the load finishes must fail for that call only, then work once the store is loaded (no cached exception).
/// </summary>
public class JobServicesBeforeLoadTests
{
    private sealed class JsonSource : IStaticDataSource
    {
        public Task<string> ReadTextAsync(string relativePath, CancellationToken ct = default) =>
            Task.FromResult(relativePath switch
            {
                "engine/traits.json" => StaticStoreConsumerTests.Trait("Attack Bonus", "WAR", 30, 10),
                "data/job_skills.json" => """{"war":{"Axe":5}}""",
                "data/job_gifts.json" => """[{"RequiredJP":5,"Description":"x"}]""",
                "data/job_mastery_bonuses.json" => """{"war":{"STR":1}}""",
                _ => "{}"
            });
    }

    [Fact]
    public async Task TraitService_UsedBeforeLoad_ThrowsThenWorksAfterLoad()
    {
        var store = new StaticDataStore();
        var service = new TraitService(store);

        var early = () => service.GetActiveTraitsAsync("war", 99);
        await early.Should().ThrowAsync<InvalidOperationException>();

        await store.EnsureLoadedAsync(new JsonSource());
        var act = () => service.GetActiveTraitsAsync("war", 99);
        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task SkillService_UsedBeforeLoad_ThrowsThenWorksAfterLoad()
    {
        var store = new StaticDataStore();
        var service = new SkillService(store);

        var early = () => service.GetJobSkills("war");
        early.Should().Throw<InvalidOperationException>();

        await store.EnsureLoadedAsync(new JsonSource());
        service.GetJobSkills("war").Should().NotBeEmpty();
    }

    [Fact]
    public async Task GiftService_UsedBeforeLoad_ThrowsThenWorksAfterLoad()
    {
        var store = new StaticDataStore();
        var service = new GiftService(store);

        var early = () => service.GetGifts();
        early.Should().Throw<InvalidOperationException>();

        await store.EnsureLoadedAsync(new JsonSource());
        service.GetGifts().Should().ContainSingle();
    }

    [Fact]
    public async Task MasteryBonusService_UsedBeforeLoad_ThrowsThenWorksAfterLoad()
    {
        var store = new StaticDataStore();
        var service = new MasteryBonusService(store);

        var early = () => service.GetMasteryBonuses("war");
        early.Should().Throw<InvalidOperationException>();

        await store.EnsureLoadedAsync(new JsonSource());
        service.GetMasteryBonuses("war").Should().ContainKey("STR").WhoseValue.Should().Be(1);
    }
}
