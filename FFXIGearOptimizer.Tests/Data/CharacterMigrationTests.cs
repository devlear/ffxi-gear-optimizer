using AwesomeAssertions;
using FFXIGearOptimizer.Core.Data;
using FFXIGearOptimizer.Core.Data.UserData;
using FFXIGearOptimizer.Core.Missions;
using FFXIGearOptimizer.Core.PlayerConfig;

namespace FFXIGearOptimizer.Tests.Data;

public class CharacterMigrationTests
{
    // A characters document as saved before the character-progress change: no schema version or progress fields.
    private const string V1Json = """
        [
          {
            "Id": "6f1c2a7e-3b0d-4b8e-9a51-0c7d2e4f9a11",
            "Name": "Zandrik",
            "GearSwapFolder": null,
            "Jobs": [
              { "JobId": "WAR", "Level": 99, "JobPoints": 2100, "MasterLevel": 50 },
              { "JobId": "BLM", "Level": 75, "JobPoints": 0, "MasterLevel": 0 }
            ],
            "GearOwnership": []
          }
        ]
        """;

    private static readonly Dictionary<string, int> GlobalMerits = new()
    {
        ["HP"] = 15, ["MP"] = 10, ["STR"] = 5, ["DEX"] = 4, ["VIT"] = 3, ["AGI"] = 2,
        ["INT"] = 1, ["MND"] = 0, ["CHR"] = 0, ["Crit Rate"] = 5,
    };

    private static void AssertMigrated(Character c)
    {
        c.SchemaVersion.Should().Be(2);
        c.Jobs.Should().HaveCount(2);
        var war = c.Jobs.Single(j => j.JobId == "WAR");
        (war.Level, war.JobPoints, war.MasterLevel).Should().Be((99, 2100, 50));
        var blm = c.Jobs.Single(j => j.JobId == "BLM");
        (blm.Level, blm.JobPoints, blm.MasterLevel).Should().Be((75, 0, 0));
        foreach (var storyline in MissionCatalog.Storylines)
            c.MissionProgress[storyline.Id].Should().Be(storyline.Missions[^1].Id);
        c.OdysseyRank.Should().Be(30);
        c.NyameRank.Should().Be(30);
        c.RewardPicks.Should().BeEmpty();
        c.MissionsReviewed.Should().BeFalse();
    }

    [Fact]
    public void Migrate_KeepsJobLevels_CopiesGlobalMerits_SetsMissionsAndOdysseyMax_NoPicks_NotReviewed()
    {
        var c = new Character
        {
            SchemaVersion = 1,
            Name = "Zandrik",
            Jobs =
            {
                new CharacterJob { JobId = "WAR", Level = 99, JobPoints = 2100, MasterLevel = 50 },
                new CharacterJob { JobId = "BLM", Level = 75 },
            },
        };

        CharacterProgress.MigrateToV2(c, GlobalMerits);

        AssertMigrated(c);
        c.GeneralMerits.Should().BeEquivalentTo(GlobalMerits);
    }

    [Fact]
    public void Migrate_IsIdempotent()
    {
        var c = new Character
        {
            SchemaVersion = 1,
            Jobs =
            {
                new CharacterJob { JobId = "WAR", Level = 99, JobPoints = 2100, MasterLevel = 50 },
                new CharacterJob { JobId = "BLM", Level = 75 },
            },
        };
        CharacterProgress.MigrateToV2(c, GlobalMerits);
        // The user then edits the migrated character.
        c.GeneralMerits["HP"] = 0;
        c.OdysseyRank = 15;
        c.MissionsReviewed = true;
        CharacterProgress.PickReward(c, "adoulin-ring", "Vocane Ring");

        CharacterProgress.MigrateToV2(c, new Dictionary<string, int> { ["HP"] = 99 });

        c.SchemaVersion.Should().Be(2);
        c.GeneralMerits["HP"].Should().Be(0);
        c.OdysseyRank.Should().Be(15);
        c.MissionsReviewed.Should().BeTrue();
        c.RewardPicks["adoulin-ring"].Should().Be("Vocane Ring");
    }

    [Fact]
    public async Task Repository_ReadsAV1DocumentAsSchemaVersion1()
    {
        var store = new InMemoryUserDataStore();
        await store.SetAsync(CharacterRepository.Key, V1Json);

        var loaded = await new CharacterRepository(store).GetAllAsync();

        loaded.Single().SchemaVersion.Should().Be(1);
    }

    [Fact]
    public async Task Repository_RoundTripsTheNewFields()
    {
        var store = new InMemoryUserDataStore();
        var repo = new CharacterRepository(store);
        var c = new Character { Name = "Thalindra", OdysseyRank = 25, NyameRank = null, MissionsReviewed = true };
        c.GeneralMerits["STR"] = 5;
        c.MissionProgress["seekers-of-adoulin"] = "soa-5-5-1";
        c.RewardPicks["adoulin-ring"] = "Vocane Ring";
        c.Jobs.Add(new CharacterJob { JobId = "WAR", Mastered = true, JobMerits = { ["Berserk Recast"] = 5 } });

        await repo.SaveAsync([c]);
        var loaded = (await repo.GetAllAsync()).Single();

        loaded.SchemaVersion.Should().Be(2);
        loaded.Should().BeEquivalentTo(c);
    }

    [Fact]
    public async Task LoadAsync_MigratesOldCharacters_FromPlayerStateMerits_AndSaves()
    {
        var store = new InMemoryUserDataStore();
        await store.SetAsync(CharacterRepository.Key, V1Json);
        var player = new PlayerState(TestStaticData.JobData())
        {
            MeritHP = 15, MeritMP = 10, MeritSTR = 5, MeritDEX = 4, MeritVIT = 3, MeritAGI = 2,
            MeritINT = 1, MeritMND = 0, MeritCHR = 0, MeritCritRate = 5,
        };
        var state = new CharacterState(new CharacterRepository(store), player);

        await state.LoadAsync();

        var c = state.Characters.Single();
        AssertMigrated(c);
        c.GeneralMerits.Should().BeEquivalentTo(GlobalMerits);
        var saved = await new CharacterRepository(store).GetAllAsync();
        saved.Single().SchemaVersion.Should().Be(2);
        saved.Single().GeneralMerits.Should().BeEquivalentTo(GlobalMerits);
    }

    [Fact]
    public async Task LoadAsync_CurrentCharacters_AreNotTouchedOrSaved()
    {
        var store = new CountingStore();
        var repo = new CharacterRepository(store);
        await repo.SaveAsync([new Character { Name = "Fresh" }]);
        store.Sets = 0;
        var state = new CharacterState(repo, new PlayerState(TestStaticData.JobData()));

        await state.LoadAsync();

        var c = state.Characters.Single();
        c.MissionProgress.Should().BeEmpty();
        c.OdysseyRank.Should().BeNull();
        c.GeneralMerits.Should().BeEmpty();
        store.Sets.Should().Be(0);
    }

    private sealed class CountingStore : IUserDataStore
    {
        private readonly InMemoryUserDataStore _inner = new();
        public int Sets { get; set; }

        public Task<string?> GetAsync(string key, CancellationToken ct = default) => _inner.GetAsync(key, ct);

        public Task SetAsync(string key, string json, CancellationToken ct = default)
        {
            Sets++;
            return _inner.SetAsync(key, json, ct);
        }

        public Task DeleteAsync(string key, CancellationToken ct = default) => _inner.DeleteAsync(key, ct);

        public Task<IReadOnlyList<string>> ListKeysAsync(string prefix, CancellationToken ct = default) => _inner.ListKeysAsync(prefix, ct);
    }
}
