using AwesomeAssertions;
using FFXIGearOptimizer.Core.Data;
using FFXIGearOptimizer.Core.Data.UserData;
using FFXIGearOptimizer.Core.Missions;
using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.UI.Shared.Services;

namespace FFXIGearOptimizer.Tests.Player;

/// <summary>The Command Center's character mode: sub level, job reloads, no-character restore, availability and merit edits.</summary>
public class CommandCenterCharacterTests
{
    private static CharacterState MakeState(out PlayerState player)
    {
        player = new PlayerState(TestStaticData.JobData());
        return new CharacterState(new CharacterRepository(new InMemoryUserDataStore()), player);
    }

    private static Character Character(params (string Job, int Level, int Jp, int Ml)[] jobs)
    {
        var c = new Character { Name = "Test" };
        foreach (var (job, level, jp, ml) in jobs)
            c.Jobs.Add(new CharacterJob { JobId = job, Level = level, JobPoints = jp, MasterLevel = ml });
        CharacterProgress.EnsureAllJobs(c);
        return c;
    }

    // ── Sub level ───────────────────────────────────────────────────────

    [Theory]
    [InlineData(99, 99, 0, 49)]  // half of 99, rounded down
    [InlineData(40, 99, 0, 40)]  // the sub job's own level when lower
    [InlineData(99, 75, 0, 37)]  // a level-75 main
    [InlineData(99, 99, 30, 55)] // + 1 per 5 master levels
    [InlineData(52, 99, 30, 52)]
    [InlineData(0, 99, 0, 0)]    // not leveled
    public void SubJobLevel_IsCharactersLevel_CappedAtHalfMainPlusMasterBonus(int subLevel, int main, int ml, int expected)
    {
        var c = Character(("THF", subLevel, 0, 0));
        CharacterProgress.SubJobLevel(c, "thf", main, ml).Should().Be(expected);
    }

    [Fact]
    public void SubJobLevel_NoneOrUnknown_IsZero()
    {
        var c = Character(("THF", 99, 0, 0));
        CharacterProgress.SubJobLevel(c, "none", 99, 0).Should().Be(0);
        CharacterProgress.SubJobLevel(c, null, 99, 0).Should().Be(0);
    }

    // ── SetActiveCharacter with the Command Center's job (R14) ──────────

    [Fact]
    public void SetActiveCharacter_UsesTheGivenJob_AndSetsSubLevelFromTheCharacter()
    {
        var state = MakeState(out var player);
        player.MainJob = "drk";
        player.SubJob = "sam";
        var c = Character(("WAR", 99, 2100, 30), ("DRK", 99, 500, 10), ("SAM", 99, 0, 0));

        state.SetActiveCharacter(c, player.MainJob);

        state.ActiveJobId.Should().Be("DRK");
        player.MainJob.Should().Be("drk");
        player.MainJobLevel.Should().Be(99);
        player.JobPoints.Should().Be(500);
        player.MasterLevel.Should().Be(10);
        player.SubJobLevel.Should().Be(51); // 49 + 10 / 5
    }

    [Fact]
    public void SetActiveCharacter_JobWithoutARow_AddsTheRowsAndUsesLevelZero()
    {
        var state = MakeState(out var player);
        var c = new Character { Name = "Old", Jobs = { new CharacterJob { JobId = "WAR", Level = 99 } } };

        state.SetActiveCharacter(c, "blm");

        state.ActiveJobId.Should().Be("BLM");
        player.MainJobLevel.Should().Be(0);
        c.Jobs.Should().HaveCount(CharacterProgress.AllJobs.Count);
    }

    [Fact]
    public void MainJobChange_WhileActive_ReloadsThatJobsValues()
    {
        var state = MakeState(out var player);
        player.SubJob = "none";
        var c = Character(("WAR", 99, 2100, 30), ("BLM", 75, 0, 0));
        state.SetActiveCharacter(c, "war");

        player.MainJob = "blm";

        state.ActiveJobId.Should().Be("BLM");
        player.MainJobLevel.Should().Be(75);
        player.JobPoints.Should().Be(0);
        player.MasterLevel.Should().Be(0);
    }

    [Fact]
    public void SubJobChange_WhileActive_SetsTheSubLevel_ZeroWhenNotLeveled()
    {
        var state = MakeState(out var player);
        var c = Character(("WAR", 99, 2100, 0), ("NIN", 60, 0, 0));
        state.SetActiveCharacter(c, "war");

        player.SubJob = "nin";
        player.SubJobLevel.Should().Be(49);

        player.SubJob = "geo";
        player.SubJobLevel.Should().Be(0);
    }

    [Fact]
    public void MainJobChange_WithoutCharacter_LeavesLevelsAlone()
    {
        var state = MakeState(out var player);
        player.MainJobLevel = 75;

        player.MainJob = "blm";

        state.ActiveCharacter.Should().BeNull();
        player.MainJobLevel.Should().Be(75);
    }

    // ── No character ────────────────────────────────────────────────────

    [Fact]
    public void NoCharacterDefaults_AreTheMax_99_Sub59_ML50_2100()
    {
        _ = MakeState(out var player);
        player.MainJobLevel.Should().Be(99);
        player.SubJobLevel.Should().Be(59);
        player.MasterLevel.Should().Be(50);
        player.JobPoints.Should().Be(2100);
    }

    [Fact]
    public void BackToNoCharacter_RestoresTheNoCharacterLevelsAndMerits()
    {
        var state = MakeState(out var player);
        player.MainJobLevel = 75;
        player.SubJobLevel = 37;
        player.MasterLevel = 0;
        player.JobPoints = 0;
        player.MeritSTR = 7;
        var c = Character(("WAR", 99, 2100, 30));
        c.GeneralMerits["STR"] = 15;

        state.SetActiveCharacter(c, "war");
        player.MeritSTR.Should().Be(15);
        player.MainJobLevel.Should().Be(99);

        state.SetActiveCharacter(null);

        player.MainJobLevel.Should().Be(75);
        player.SubJobLevel.Should().Be(37);
        player.MasterLevel.Should().Be(0);
        player.JobPoints.Should().Be(0);
        player.MeritSTR.Should().Be(7);
    }

    [Fact]
    public void SwitchingBetweenCharacters_KeepsTheFirstNoCharacterSnapshot()
    {
        var state = MakeState(out var player);
        player.MainJobLevel = 80;
        state.SetActiveCharacter(Character(("WAR", 99, 0, 0)), "war");
        state.SetActiveCharacter(Character(("WAR", 50, 0, 0)), "war");

        state.SetActiveCharacter(null);

        player.MainJobLevel.Should().Be(80);
    }

    [Fact]
    public void CurrentAvailability_FollowsTheActiveCharacter()
    {
        var state = MakeState(out _);
        state.CurrentAvailability.Should().BeSameAs(GearAvailability.NoCharacter);

        var c = Character(("WAR", 99, 0, 0));
        c.RewardPicks["dawn"] = "Rajas Ring";
        c.OdysseyRank = 25;
        state.SetActiveCharacter(c, "war");

        var a = state.CurrentAvailability;
        a.SuggestRewards.Should().BeFalse();
        a.OdysseyRank.Should().Be(25);
        a.RewardPicks.Should().ContainKey("dawn").WhoseValue.Should().Be("Rajas Ring");
    }

    // ── Merits dialog (R12) ─────────────────────────────────────────────

    private static GeneralMeritField Field(string key) => GeneralMeritEdit.Fields.Single(f => f.Key == key);

    [Fact]
    public void MeritEdit_WithCharacter_EditsTheCharactersLevels_ClampedToTheCatalog_AndMirrorsPlayerState()
    {
        var player = new PlayerState(TestStaticData.JobData());
        var c = new Character();

        GeneralMeritEdit.Max(Field("HP"), c).Should().Be(15);
        GeneralMeritEdit.Set(Field("HP"), player, c, 40).Should().BeTrue();

        c.GeneralMerits["HP"].Should().Be(15);
        player.MeritHP.Should().Be(15);
        GeneralMeritEdit.Get(Field("HP"), player, c).Should().Be(15);

        GeneralMeritEdit.Set(Field("Crit Rate"), player, c, 3).Should().BeTrue();
        c.GeneralMerits["Crit Rate"].Should().Be(3);
        player.MeritCritRate.Should().Be(3);

        GeneralMeritEdit.Set(Field("Crit Rate"), player, c, 3).Should().BeFalse(); // unchanged: no save needed
    }

    [Fact]
    public void MeritEdit_WithoutCharacter_EditsTheGlobalValues()
    {
        var player = new PlayerState(TestStaticData.JobData());

        GeneralMeritEdit.Max(Field("HP"), null).Should().Be(45);
        GeneralMeritEdit.Set(Field("HP"), player, null, 30).Should().BeFalse();
        GeneralMeritEdit.Set(Field("DEX"), player, null, 9).Should().BeFalse();

        player.MeritHP.Should().Be(30);
        player.MeritDEX.Should().Be(9);
        GeneralMeritEdit.Get(Field("DEX"), player, null).Should().Be(9);
    }

    [Fact]
    public void MeritEdit_FieldsAreAllInTheCatalog()
    {
        var keys = MeritCatalog.General.SelectMany(c => c.Merits).Select(m => m.Key).ToHashSet();
        GeneralMeritEdit.Fields.Select(f => f.Key).Should().OnlyContain(k => keys.Contains(k));
    }

    [Fact]
    public void MeritEdit_ThenReselectingTheCharacter_KeepsTheEdit()
    {
        var state = MakeState(out var player);
        var c = Character(("WAR", 99, 0, 0));
        state.SetActiveCharacter(c, "war");

        GeneralMeritEdit.Set(Field("STR"), player, c, 12);
        state.SetActiveCharacter(c, "war");

        player.MeritSTR.Should().Be(12);
    }

    // ── Main job not leveled (M6) ───────────────────────────────────────

    [Fact]
    public void ActiveJobNotLeveled_TrueOnlyForAJobTheCharacterHasNotLeveled()
    {
        var state = MakeState(out _);
        state.ActiveJobNotLeveled.Should().BeFalse(); // no character

        var c = Character(("WAR", 99, 0, 0)); // every other job is a level-0 row
        state.SetActiveCharacter(c, "war");
        state.ActiveJobNotLeveled.Should().BeFalse();

        state.SetActiveCharacter(c, "blm");
        state.ActiveJobNotLeveled.Should().BeTrue();
    }

    // ── Remembering the active character (I1) ───────────────────────────

    private static CharacterState MakeState(IUserDataStore store, out PlayerState player)
    {
        player = new PlayerState(TestStaticData.JobData());
        return new CharacterState(new CharacterRepository(store), player);
    }

    /// <summary>A store whose saves of <see cref="CharacterRepository.ActiveKey"/> fail; everything else works.</summary>
    private sealed class FailingActiveStore : IUserDataStore
    {
        private readonly InMemoryUserDataStore _inner = new();
        public Task<string?> GetAsync(string key, CancellationToken ct = default) => _inner.GetAsync(key, ct);
        public Task SetAsync(string key, string json, CancellationToken ct = default) =>
            key == CharacterRepository.ActiveKey
                ? throw new UserDataStoreException("Storage is full.")
                : _inner.SetAsync(key, json, ct);
        public Task DeleteAsync(string key, CancellationToken ct = default) => _inner.DeleteAsync(key, ct);
        public Task<IReadOnlyList<string>> ListKeysAsync(string prefix, CancellationToken ct = default) =>
            _inner.ListKeysAsync(prefix, ct);
    }

    // A first session: loads, saves one character (WAR and DRK) and makes it active on DRK.
    private static async Task<Character> FirstSessionAsync(IUserDataStore store)
    {
        var state = MakeState(store, out _);
        await state.LoadAsync();
        var c = Character(("WAR", 99, 2100, 30), ("DRK", 99, 500, 10));
        c.RewardPicks["dawn"] = "Rajas Ring";
        state.Characters.Add(c);
        await state.SaveAsync();
        state.SetActiveCharacter(c, "drk");
        await state.PendingActiveSave;
        return c;
    }

    [Fact]
    public async Task LoadAsync_RestoresTheLastActiveCharacterAndJob_ThroughSetActiveCharacter()
    {
        var store = new InMemoryUserDataStore();
        var c = await FirstSessionAsync(store);

        var state = MakeState(store, out var player);
        player.MainJob.Should().NotBe("drk");
        var changed = 0;
        state.OnChanged += () => changed++;
        await state.LoadAsync();

        state.ActiveCharacter!.Id.Should().Be(c.Id);
        state.ActiveJobId.Should().Be("DRK");
        player.MainJob.Should().Be("drk");
        player.MainJobLevel.Should().Be(99);
        player.JobPoints.Should().Be(500);
        player.MasterLevel.Should().Be(10);
        state.CurrentAvailability.Should().NotBeSameAs(GearAvailability.NoCharacter);
        changed.Should().BeGreaterThan(0);

        // The no-character snapshot was taken from the defaults (R16), so going back restores them.
        state.SetActiveCharacter(null);
        player.MainJobLevel.Should().Be(99);
        player.SubJobLevel.Should().Be(59);
        player.MasterLevel.Should().Be(50);
        player.JobPoints.Should().Be(2100);
    }

    [Fact]
    public async Task LoadAsync_SavedCharacterDeleted_StaysNoCharacter()
    {
        var store = new InMemoryUserDataStore();
        await FirstSessionAsync(store);
        await store.SetAsync(CharacterRepository.Key, "[]"); // the character list without it

        var state = MakeState(store, out var player);
        await state.LoadAsync();

        state.ActiveCharacter.Should().BeNull();
        state.ActiveJobId.Should().BeNull();
        player.MainJobLevel.Should().Be(99);
        player.MasterLevel.Should().Be(50);
        state.CurrentAvailability.Should().BeSameAs(GearAvailability.NoCharacter);
    }

    [Fact]
    public async Task ChoosingNoCharacter_IsRememberedToo()
    {
        var store = new InMemoryUserDataStore();
        var c = await FirstSessionAsync(store);
        var second = MakeState(store, out _);
        await second.LoadAsync();
        second.ActiveCharacter!.Id.Should().Be(c.Id);

        second.SetActiveCharacter(null);
        await second.PendingActiveSave;

        var third = MakeState(store, out _);
        await third.LoadAsync();
        third.ActiveCharacter.Should().BeNull();
    }

    [Fact]
    public async Task ChangingTheMainJob_WithACharacter_IsRemembered()
    {
        var store = new InMemoryUserDataStore();
        var c = await FirstSessionAsync(store);
        var second = MakeState(store, out var player);
        await second.LoadAsync();

        player.MainJob = "war"; // the Command Center's job dropdown
        await second.PendingActiveSave;

        var third = MakeState(store, out var player3);
        await third.LoadAsync();
        third.ActiveCharacter!.Id.Should().Be(c.Id);
        third.ActiveJobId.Should().Be("WAR");
        player3.MasterLevel.Should().Be(30);
    }

    [Fact]
    public async Task SetActiveCharacter_BeforeLoad_DoesNotOverwriteTheSavedChoice()
    {
        var store = new InMemoryUserDataStore();
        await FirstSessionAsync(store);
        var saved = await store.GetAsync(CharacterRepository.ActiveKey);

        var state = MakeState(store, out _);
        state.SetActiveCharacter(null);
        await state.PendingActiveSave;

        (await store.GetAsync(CharacterRepository.ActiveKey)).Should().Be(saved);
    }

    [Fact]
    public async Task LoadAsync_UnreadableSavedChoice_StaysNoCharacter()
    {
        var store = new InMemoryUserDataStore();
        await FirstSessionAsync(store);
        await store.SetAsync(CharacterRepository.ActiveKey, "not json");

        var state = MakeState(store, out _);
        await state.LoadAsync();

        state.IsLoaded.Should().BeTrue();
        state.ActiveCharacter.Should().BeNull();
    }

    [Fact]
    public async Task SavingTheActiveCharacter_StoreFailure_SetsSaveError()
    {
        var state = MakeState(new FailingActiveStore(), out _);
        await state.LoadAsync();
        var c = Character(("WAR", 99, 2100, 30));
        state.Characters.Add(c);

        state.SetActiveCharacter(c, "war");
        await state.PendingActiveSave;

        state.SaveError.Should().Be("Storage is full.");
        state.ActiveCharacter.Should().BeSameAs(c);
    }
}
