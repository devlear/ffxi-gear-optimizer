using AwesomeAssertions;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;
using FFXIGearOptimizer.Core.PlayerConfig;
using System.Text.Json;
using FFXIGearOptimizer.Core.Data;
using FFXIGearOptimizer.Core.Data.UserData;
using FFXIGearOptimizer.Engine;
using EngineJob = FFXIGearOptimizer.Engine.Job;

namespace FFXIGearOptimizer.Tests.EngineAdapter;

public class EngineMeritMappingTests
{
    private static BuildInputs Inputs(Dictionary<string, int>? general = null, Dictionary<string, int>? job = null) =>
        new(50, 2100) { GeneralMerits = general, JobMerits = job };

    private static MeritSet Merits(string main, string sub, BuildInputs inputs)
    {
        var mapped = EngineMapping.CreateBuild(main, sub, inputs);
        mapped.Error.Should().BeNull();
        return mapped.Build!.Merits;
    }

    [Fact]
    public void NoSavedMerits_KeepsTheCappedSkillOtherAndGroupMerits()
    {
        var merits = Merits("war", "sam", Inputs());

        merits.SkillLevels(Skill.GreatAxe).Should().Be(8);
        merits[Merit.EnemyCriticalHitRate].Should().Be(5);
        merits[Merit.WarDoubleAttackRate].Should().Be(5);
    }

    [Fact]
    public void EmptySavedJobMerits_CountAsZero()
    {
        var merits = Merits("war", "sam", Inputs(job: []));

        merits[Merit.WarDoubleAttackRate].Should().Be(0);
        merits[Merit.WarBerserkRecast].Should().Be(0);
    }

    [Theory]
    [InlineData("war", "g1-double-attack-rate", Merit.WarDoubleAttackRate)]
    [InlineData("war", "g1-berserk-recast", Merit.WarBerserkRecast)]
    [InlineData("thf", "g1-triple-attack-rate", Merit.ThfTripleAttackRate)]
    [InlineData("sam", "g1-store-tp-effect", Merit.SamStoreTP)]
    [InlineData("sam", "g1-zanshin-attack-rate", Merit.SamZanshin)]
    [InlineData("nin", "g1-subtle-blow-effect", Merit.NinSubtleBlow)]
    [InlineData("rng", "g1-rapid-shot-rate", Merit.RngRapidShot)]
    [InlineData("rdm", "g2-magic-accuracy", Merit.RdmMagicAccuracy)]
    [InlineData("rdm", "g2-accuracy", Merit.RdmAccuracy)]
    [InlineData("blm", "g2-elemental-magic-magic-accuracy", Merit.BlmElementalMagicAccuracy)]
    public void SavedJobMerits_ReachTheirEngineSlot(string main, string key, Merit merit)
    {
        var merits = Merits(main, main == "war" ? "sam" : "war", Inputs(job: new() { [key] = 3 }));

        merits[merit].Should().Be(3);
    }

    [Fact]
    public void AnotherJobsMeritKey_IsIgnored()
    {
        var merits = Merits("war", "sam", Inputs(job: new() { ["g2-magic-accuracy"] = 5, ["g1-warcry-recast"] = 5 }));

        merits[Merit.RdmMagicAccuracy].Should().Be(0);
        merits[Merit.Group1Other].Should().Be(0);
    }

    [Fact]
    public void SavedSkillMerits_ReplaceTheCappedOnes()
    {
        var merits = Merits("war", "sam", Inputs(general: new() { ["skill-great-axe"] = 4, ["skill-hand-to-hand"] = 2 }));

        merits.SkillLevels(Skill.GreatAxe).Should().Be(4);
        merits.SkillLevels(Skill.HandToHand).Should().Be(2);
        merits.SkillLevels(Skill.Sword).Should().Be(0);
    }

    [Fact]
    public void SavedOtherMerits_ReachTheEngine_WithEnmityAsIncreaseMinusDecrease()
    {
        var inputs = Inputs(general: new() { ["Enemy Crit Rate"] = 2, ["Enmity Decrease"] = 3, ["Spell Interruption Rate"] = 1 })
            with { MeritCritRate = 4 };

        var merits = Merits("pld", "war", inputs);

        merits[Merit.CriticalHitRate].Should().Be(4);
        merits[Merit.EnemyCriticalHitRate].Should().Be(2);
        merits[Merit.Enmity].Should().Be(-3);
        merits[Merit.SpellInterruptionRate].Should().Be(1);
    }

    [Fact]
    public void OtherMeritsOverTheirLimit_AreAnError_NotAnException()
    {
        var mapped = EngineMapping.CreateBuild("war", "sam",
            Inputs(general: new() { ["Enemy Crit Rate"] = 5, ["Enmity Increase"] = 5 }) with { MeritCritRate = 5 });

        mapped.Build.Should().BeNull();
        mapped.Error.Should().NotBeNullOrEmpty();
    }

    [Theory]
    [InlineData(5, 5, 5, 0, 0)]
    [InlineData(5, 2, 2, 15, 0)]
    [InlineData(1, 4, 1, 0, 12)]
    [InlineData(0, 0, 0, 0, 0)]
    public void NinjaMagicAccuracyAndAttack_AreSeparate(int accuracy, int attack, int slot, int extraAccuracy, int extraAttack)
    {
        var mapped = EngineMapping.CreateBuild("nin", "war", Inputs(job: new()
        {
            [EngineMapping.NinjutsuMagicAccuracyKey] = accuracy, [EngineMapping.NinjutsuMagicAttackKey] = attack,
        }));

        mapped.Build!.Merits[Merit.NinElementalNinjutsu].Should().Be(slot);
        mapped.NinjutsuExtra.Should().Be(new NinjutsuMeritExtra(extraAccuracy, extraAttack));
    }

    [Fact]
    public void BuildInputs_WithEqualSavedMerits_AreEqual()
    {
        var a = Inputs(new() { ["skill-sword"] = 3 }, new() { ["g1-double-attack-rate"] = 5 });
        var b = Inputs(new() { ["skill-sword"] = 3 }, new() { ["g1-double-attack-rate"] = 5 });

        a.Should().Be(b);
        a.GetHashCode().Should().Be(b.GetHashCode());
        a.Should().NotBe(b with { JobMerits = new Dictionary<string, int> { ["g1-double-attack-rate"] = 4 } });
        a.Should().NotBe(b with { JobMerits = null });
    }

    [Fact]
    public void SavedMerits_SurviveTheWorkerWire()
    {
        var inputs = Inputs(new() { ["skill-katana"] = 8, ["Enmity Decrease"] = 2 }, new() { ["g1-subtle-blow-effect"] = 5 });

        var json = JsonSerializer.Serialize(inputs, HillClimbWire.Options);
        var back = JsonSerializer.Deserialize<BuildInputs>(json, HillClimbWire.Options);

        back.Should().Be(inputs);
    }

    [Fact]
    public void PlayerState_GivesTheMainJobsSavedMerits()
    {
        var state = new PlayerState(TestStaticData.JobData()) { SubJob = "sam" };
        var character = new Character
        {
            GeneralMerits = new() { ["skill-great-axe"] = 6 },
            Jobs =
            [
                new CharacterJob { JobId = "WAR", JobMerits = new() { ["g1-double-attack-rate"] = 2 } },
                new CharacterJob { JobId = "SAM", JobMerits = new() { ["g1-store-tp-effect"] = 4 } },
            ],
        };

        state.LoadFromCharacter(character, character.Jobs[0]);
        var war = BuildInputs.From(state);
        state.MainJob = "sam";
        var sam = BuildInputs.From(state);
        state.ClearCharacterMerits();
        var none = BuildInputs.From(state);

        war.GeneralMerits.Should().BeEquivalentTo(new Dictionary<string, int> { ["skill-great-axe"] = 6 });
        war.JobMerits.Should().BeEquivalentTo(new Dictionary<string, int> { ["g1-double-attack-rate"] = 2 });
        sam.JobMerits.Should().BeEquivalentTo(new Dictionary<string, int> { ["g1-store-tp-effect"] = 4 });
        none.GeneralMerits.Should().BeNull();
        none.JobMerits.Should().BeNull();
    }

    [Fact]
    public async Task SavingTheActiveCharacter_RefreshesItsMeritsInPlayerState()
    {
        var player = new PlayerState(TestStaticData.JobData());
        var state = new CharacterState(new CharacterRepository(new InMemoryUserDataStore()), player);
        var character = new Character { Name = "A", Jobs = [new CharacterJob { JobId = "WAR" }] };
        state.Characters.Add(character);
        state.SetActiveCharacter(character, "WAR");

        character.Jobs[0].JobMerits["g1-double-attack-rate"] = 5;
        character.GeneralMerits["STR"] = 9;
        await state.SaveCharacterAsync(character);

        BuildInputs.From(player).JobMerits.Should().ContainKey("g1-double-attack-rate").WhoseValue.Should().Be(5);
        player.MeritSTR.Should().Be(9);

        state.SetActiveCharacter(null);
        BuildInputs.From(player).JobMerits.Should().BeNull();
    }
}
