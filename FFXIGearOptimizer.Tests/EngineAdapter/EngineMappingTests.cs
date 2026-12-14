using System.Reflection;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Enemies.Models;
using FFXIGearOptimizer.Core.Mechanics.Services;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Engine;
using FFXIGearOptimizer.Engine.Buffs;
using FFXIGearOptimizer.Engine.Enemies;
using EngineJob = FFXIGearOptimizer.Engine.Job;

namespace FFXIGearOptimizer.Tests.EngineAdapter;

[Trait("Category", "Data")]
public class EngineGearMappingTests
{
    private static GearItem Item(string name) => new() { Name = name, Name2 = name };

    [Fact]
    public void MapGear_FindsItemsByNameAndSlot()
    {
        var mapping = TestEngine.Mapping.MapGear(new Dictionary<string, GearItem?>
        {
            ["main"] = Item("Naegling"),
            ["head"] = Item("Nyame Helm"),
            ["neck"] = null,
        });

        mapping.Warnings.Should().BeEmpty();
        mapping.EmptiedSlots.Should().BeEmpty();
        mapping.Gear[GearSlot.Main]!.Name2.Should().Be("Naegling");
        mapping.Gear[GearSlot.Head]!.Name2.Should().Be("Nyame Helm");
        mapping.Gear[GearSlot.Neck].Should().BeNull();
    }

    [Fact]
    public void MapGear_UsesName_WhenName2IsBlank()
    {
        var mapping = TestEngine.Mapping.MapGear(new Dictionary<string, GearItem?>
        {
            ["head"] = new GearItem { Name = "Nyame Helm", Name2 = "" },
        });

        mapping.Warnings.Should().BeEmpty();
        mapping.Gear[GearSlot.Head]!.Name.Should().Be("Nyame Helm");
    }

    // A saved variant (augment or rank) that is no longer in the catalog must not quietly become another variant of the same
    // base item: the slot is empty and the warning names the saved variant.
    [Fact]
    public void MapGear_MissingVariant_DoesNotFallBackToAnotherVariantOfTheSameName()
    {
        TestEngine.Host.FindItem("Herculean Boots", GearSlot.Feet).Should().NotBeNull("the base variant exists");

        var mapping = TestEngine.Mapping.MapGear(new Dictionary<string, GearItem?>
        {
            ["feet"] = new GearItem { Name = "Herculean Boots", Name2 = "Herculean Boots (renamed QA)" },
        });

        mapping.Gear[GearSlot.Feet].Should().BeNull();
        mapping.EmptiedSlots.Should().Equal(GearSlot.Feet);
        mapping.Warnings.Should().ContainSingle().Which.Subject.Should().Contain("Herculean Boots (renamed QA)");
    }

    // Review Focus 1: an item the engine's catalog can't find leaves the slot empty, with a warning naming it; no crash.
    [Fact]
    public void MapGear_UnknownItem_EmptiesTheSlot_AndSaysSo()
    {
        var mapping = TestEngine.Mapping.MapGear(new Dictionary<string, GearItem?>
        {
            ["main"] = Item("Naegling"),
            ["head"] = Item("Helm of the Renamed Export"),
        });

        mapping.Gear[GearSlot.Head].Should().BeNull();
        mapping.Gear[GearSlot.Main].Should().NotBeNull();
        mapping.EmptiedSlots.Should().Equal(GearSlot.Head);
        mapping.Warnings.Should().ContainSingle()
            .Which.ToString().Should().Contain("Helm of the Renamed Export").And.Contain("empty");

        // The emptied set still computes.
        var stats = StatCalculator.Compute(CharacterBuild.Capped(EngineJob.War, EngineJob.Sam), mapping.Gear, BuffSelection.None);
        stats[Stat.Attack].Should().BeGreaterThan(0);
    }

    [Fact]
    public void MapGear_ItemInASlotItCannotGoIn_OrAnUnknownSlotKey_IsAWarning()
    {
        var mapping = TestEngine.Mapping.MapGear(new Dictionary<string, GearItem?>
        {
            ["head"] = Item("Naegling"),
            ["elbow"] = Item("Nyame Helm"),
        });

        mapping.Gear[GearSlot.Head].Should().BeNull();
        mapping.EmptiedSlots.Should().Equal(GearSlot.Head);
        mapping.Warnings.Should().HaveCount(2);
        mapping.Warnings.Should().Contain(w => w.Subject.StartsWith("elbow"));
    }

    [Theory]
    [InlineData("main", GearSlot.Main)] [InlineData("sub", GearSlot.Sub)] [InlineData("ranged", GearSlot.Ranged)]
    [InlineData("ammo", GearSlot.Ammo)] [InlineData("head", GearSlot.Head)] [InlineData("neck", GearSlot.Neck)]
    [InlineData("ear1", GearSlot.Ear1)] [InlineData("ear2", GearSlot.Ear2)] [InlineData("body", GearSlot.Body)]
    [InlineData("hands", GearSlot.Hands)] [InlineData("ring1", GearSlot.Ring1)] [InlineData("ring2", GearSlot.Ring2)]
    [InlineData("back", GearSlot.Back)] [InlineData("waist", GearSlot.Waist)] [InlineData("legs", GearSlot.Legs)]
    [InlineData("feet", GearSlot.Feet)] [InlineData("MAIN", GearSlot.Main)]
    public void ToSlot_KnowsEveryAppSlotKey(string key, GearSlot slot) => EngineMapping.ToSlot(key).Should().Be(slot);
}

public class EngineJobAndEnemyMappingTests
{
    [Theory]
    [InlineData("war", EngineJob.War)] [InlineData("WAR", EngineJob.War)] [InlineData("Rdm", EngineJob.Rdm)] [InlineData(" geo ", EngineJob.Geo)]
    public void TryParseJob_ReadsTheAppsJobStrings(string text, EngineJob job)
    {
        EngineMapping.TryParseJob(text, out var parsed).Should().BeTrue();
        parsed.Should().Be(job);
    }

    [Theory]
    [InlineData(null)] [InlineData("")] [InlineData("None")] [InlineData("3")] [InlineData("Warrior")]
    public void TryParseJob_RejectsNonJobs(string? text) => EngineMapping.TryParseJob(text, out _).Should().BeFalse();

    [Fact]
    public void CreateBuild_IsTheCappedBuild_OrAnError()
    {
        var ok = EngineMapping.CreateBuild("war", "sam");
        ok.Ok.Should().BeTrue();
        ok.Build.Should().Be(CharacterBuild.Capped(EngineJob.War, EngineJob.Sam));

        EngineMapping.CreateBuild("war", "war").Error.Should().Contain("differ");
        EngineMapping.CreateBuild("war", "None").Error.Should().NotBeNull();
        EngineMapping.CreateBuild("xyz", "sam").Error.Should().NotBeNull();
    }

    [Fact]
    public void ToEnemy_CarriesEveryField()
    {
        var dto = new EnemyDto
        {
            Name = "Apex Bat", Level = 135, Defense = 1142, Evasion = 1104, VIT = 1, AGI = 2, INT = 3, MND = 4, CHR = 5,
            MagicEvasion = 800, MagicDefense = 10, MagicDt = 90,
        };

        var enemy = EngineMapping.ToEnemy(dto);

        enemy.Should().Be(new FFXIGearOptimizer.Engine.Enemies.Enemy("Apex Bat", 135, 1142, 1104, 1, 2, 3, 4, 5, 800, 10, 90));
        EnemyCalculator.Apply(enemy, DebuffSelection.None).Should().NotBeNull();
    }
}

[Trait("Category", "Data")]
public class EngineBuffMappingTests
{
    private static readonly CharacterBuild WarSam = CharacterBuild.Capped(EngineJob.War, EngineJob.Sam);

    private static GearSet Naegling()
    {
        var gear = new GearSet(TestEngine.Host.Data);
        gear[GearSlot.Main] = TestEngine.Host.FindItem("Naegling", GearSlot.Main);
        return gear;
    }

    // Review Focus 4: buffs picked in the UI reach the engine. Same set, with and without Haste II + Minuet V.
    [Fact]
    public void HasteII_AndMinuet_ChangeTheStats_ThroughTheMapping()
    {
        var gear = Naegling();
        var none = TestEngine.Mapping.MapBuffs(new BuffState(), WarSam);
        var buffed = TestEngine.Mapping.MapBuffs(new BuffState { Haste2 = true, Song1 = "Minuet V" }, WarSam);

        buffed.Warnings.Should().BeEmpty();
        buffed.Selection.Haste.Should().Be(HasteSpell.HasteII);
        buffed.Selection.Songs.Should().ContainSingle().Which.Song.Should().Be(SongId.ValorMinuetV);

        var before = StatCalculator.Compute(WarSam, gear, none.Selection);
        var after = StatCalculator.Compute(WarSam, gear, buffed.Selection);

        after[Stat.MagicHaste].Should().BeGreaterThan(before[Stat.MagicHaste]);
        after[Stat.Attack].Should().BeGreaterThan(before[Stat.Attack]);
    }

    [Fact]
    public void NoBuffs_IsBuffSelectionNone()
    {
        TestEngine.Mapping.MapBuffs(null, WarSam).Selection.Should().BeSameAs(BuffSelection.None);
        TestEngine.Mapping.MapBuffs(new BuffState(), WarSam).Selection.Should().BeSameAs(BuffSelection.None);
    }

    [Theory]
    [InlineData("Honor March", SongId.HonorMarch)] [InlineData("Victory March", SongId.VictoryMarch)]
    [InlineData("Advancing March", SongId.AdvancingMarch)] [InlineData("Minuet V", SongId.ValorMinuetV)]
    [InlineData("Minuet IV", SongId.ValorMinuetIV)] [InlineData("Minuet", SongId.ValorMinuet)]
    [InlineData("Valor Minuet III", SongId.ValorMinuetIII)] [InlineData("Madrigal", SongId.BladeMadrigal)]
    [InlineData("Sword Madrigal", SongId.SwordMadrigal)] [InlineData("Hunter's Prelude", SongId.HuntersPrelude)]
    [InlineData("Herculean Etude", SongId.HerculeanEtude)]
    public void ParseSong_KnowsThePanelsAndTheEnginesNames(string name, SongId id) => EngineMapping.ParseSong(name).Should().Be(id);

    [Theory]
    [InlineData("Chaos Roll", RollId.ChaosRoll)] [InlineData("Samurai Roll", RollId.SamuraiRoll)]
    [InlineData("Hunter Roll", RollId.HuntersRoll)] [InlineData("Fighter Roll", RollId.FightersRoll)]
    [InlineData("Rogue Roll", RollId.RoguesRoll)] [InlineData("Hunter's Roll", RollId.HuntersRoll)] [InlineData("Chaos", RollId.ChaosRoll)]
    public void ParseRoll_KnowsThePanelsAndTheEnginesNames(string name, RollId id) => EngineMapping.ParseRoll(name).Should().Be(id);

    [Fact]
    public void PanelPicksWithNoEngineEquivalent_AreWarnings_NotErrors()
    {
        var mapped = TestEngine.Mapping.MapBuffs(new BuffState { Song1 = "Scherzo", Roll1 = "Courageous Roll", FoodType = "Not A Food" }, WarSam);

        mapped.Selection.Should().BeSameAs(BuffSelection.None);
        mapped.Warnings.Select(w => w.Subject).Should().BeEquivalentTo("Song: Scherzo", "Roll: Courageous Roll", "Food: Not A Food");
    }

    [Fact]
    public void SongPlus_IsCappedPerSong_AndEnhancersFollowTheGame()
    {
        var mapped = TestEngine.Mapping.MapBuffs(new BuffState
        {
            Song1 = "Honor March", Song2 = "Minuet V", SongPlus = 9, Marcato = true,
            Roll1 = "Chaos Roll", Roll1Value = 11, Roll2 = "Samurai Roll", Roll2Value = 11, RollPlus = 10, CrookedCards = true,
        }, WarSam);

        mapped.Selection.Songs.Should().Equal(
            new SongBuff(SongId.HonorMarch, SongBonus: 4, Enhancer: SongEnhancer.Marcato),
            new SongBuff(SongId.ValorMinuetV, SongBonus: 8));
        mapped.Selection.Rolls.Should().Equal(
            new RollBuff(RollId.ChaosRoll, 11, RollBonus: 8, CrookedCards: true),
            new RollBuff(RollId.SamuraiRoll, 11, RollBonus: 8));
        TestEngine.Host.Data.Resolver!.Invoking(r => r.Resolve(mapped.Selection)).Should().NotThrow();
    }

    [Fact]
    public void Geomancy_PlayerSpellsAreBuffs_AndDebuffSpellsAreLeftForTheTarget()
    {
        var mapped = TestEngine.Mapping.MapBuffs(new BuffState
        {
            Indi = "Fury", Geo = "Frailty", Entrust = "Precision", GeoPlus = 10, BlazeOfGlory = true,
        }, WarSam);

        mapped.Warnings.Should().BeEmpty();
        mapped.Selection.Geomancy.Should().Equal(
            new GeoBuff(GeoSpell.Fury, GeoSource.Indi, GeomancyBonus: 10),
            new GeoBuff(GeoSpell.Precision, GeoSource.EntrustedIndi, GeomancyBonus: 10));
    }

    [Fact]
    public void JobAbilities_UseTheMainOrSubJobLevel_AndOtherJobsAbilitiesAreWarnings()
    {
        var mapped = TestEngine.Mapping.MapBuffs(new BuffState { Berserk = true, Hasso = true, Innin = true, Focus = true }, WarSam);

        mapped.Selection.JobAbilities.Should().Equal(
            new JobAbilityBuff(JobAbility.Berserk),
            new JobAbilityBuff(JobAbility.Hasso, Level: WarSam.SubJobLevel, JobPointLevels: 0, MeritLevels: 0));
        mapped.Warnings.Select(w => w.Subject).Should().BeEquivalentTo("Innin", "Focus");

        var ninWar = CharacterBuild.Capped(EngineJob.Nin, EngineJob.War);
        TestEngine.Mapping.MapBuffs(new BuffState { Innin = true }, ninWar).Selection.JobAbilities
            .Should().Equal(new JobAbilityBuff(JobAbility.Innin));
        TestEngine.Mapping.MapBuffs(new BuffState { Innin = true }, CharacterBuild.Capped(EngineJob.War, EngineJob.Nin))
            .Warnings.Should().ContainSingle().Which.Message.Should().Contain("main job");
    }

    [Fact]
    public void EverythingOn_StillResolves_WithAWarningPerPickTheEngineLacks()
    {
        var all = new BuffState
        {
            Song1 = "Honor March", Song2 = "Victory March", Song3 = "Advancing March", Song4 = "Minuet V", Song5 = "Madrigal",
            SongPlus = 10, SoulVoice = true, Marcato = true, Roll1 = "Chaos Roll", Roll2 = "Rogue Roll", RollPlus = 8,
            Indi = "Haste", Geo = "Fury", Entrust = "Precision", Bolster = true, BlazeOfGlory = true,
            Storm2 = true, StormElement = "Thunder", FoodType = "Grape Daifuku",
        };
        foreach (var p in typeof(BuffState).GetProperties().Where(p => p.PropertyType == typeof(bool) && p.CanWrite))
            p.SetValue(all, true);

        // WAR main, so Berserk/Defender and Warcry/Blood Rage are real conflicts.
        var mapped = TestEngine.Mapping.MapBuffs(all, CharacterBuild.Capped(EngineJob.War, EngineJob.Sch));

        TestEngine.Host.Data.Resolver!.Invoking(r => r.Resolve(mapped.Selection)).Should().NotThrow();
        mapped.Selection.Storm.Should().Be(new StormBuff(Element.Lightning, StormsurgeMerits: 0));
        mapped.Selection.Food.Should().Be("Grape Daifuku");
        mapped.Warnings.Should().Contain(w => w.Subject == "Defender" && w.Message.Contains("overwrite"));
        mapped.Warnings.Should().Contain(w => w.Subject == "Blood Rage" && w.Message.Contains("overwrite"));
        foreach (var (property, how) in EngineMapping.BuffPropertyCoverage.Where(kv => kv.Value == "warned"))
            mapped.Warnings.Should().Contain(w => w.Message.Contains("not computed"), property);
        mapped.Warnings.Count(w => w.Message.Contains("not computed"))
            .Should().Be(EngineMapping.BuffPropertyCoverage.Count(kv => kv.Value == "warned"));
    }

    [Fact]
    public void SubJob_GetsOnlyAbilitiesItCanUseAtItsLevel()
    {
        var drkWar = CharacterBuild.Capped(EngineJob.Drk, EngineJob.War);
        var buffs = new BuffState { Berserk = true, MightyStrikes = true };

        var mapped = TestEngine.Mapping.MapBuffs(buffs, drkWar);

        mapped.Selection.JobAbilities.Should().Equal(
            new JobAbilityBuff(JobAbility.Berserk, Level: drkWar.SubJobLevel, JobPointLevels: 0, MeritLevels: 0));
        mapped.Warnings.Should().ContainSingle().Which.Message.Should().Contain("/WAR");
    }

    [Theory]
    [InlineData(nameof(BuffState.Warcry), JobAbility.Warcry)]
    [InlineData(nameof(BuffState.BloodRage), JobAbility.BloodRage)]
    public void PartyWarcryAndBloodRage_ReachAPlayerWhoIsNotWar(string property, JobAbility ability)
    {
        var buffs = new BuffState();
        typeof(BuffState).GetProperty(property)!.SetValue(buffs, true);

        var mapped = TestEngine.Mapping.MapBuffs(buffs, CharacterBuild.Capped(EngineJob.Rdm, EngineJob.Dnc));

        mapped.Selection.JobAbilities.Should().Equal(new JobAbilityBuff(ability));
        mapped.Warnings.Should().BeEmpty();
    }

    [Fact]
    public void PartyBloodRage_ReachesAWarSubJobAsTheLevel99Cast()
    {
        var mapped = TestEngine.Mapping.MapBuffs(new BuffState { BloodRage = true }, CharacterBuild.Capped(EngineJob.Drk, EngineJob.War));

        mapped.Selection.JobAbilities.Should().Equal(new JobAbilityBuff(JobAbility.BloodRage));
        mapped.Warnings.Should().BeEmpty();
    }

    [Theory]
    [InlineData(nameof(BuffState.BoostStr), BaseStat.STR)]
    [InlineData(nameof(BuffState.BoostDex), BaseStat.DEX)]
    [InlineData(nameof(BuffState.BoostVit), BaseStat.VIT)]
    [InlineData(nameof(BuffState.BoostAgi), BaseStat.AGI)]
    [InlineData(nameof(BuffState.BoostInt), BaseStat.INT)]
    [InlineData(nameof(BuffState.BoostMnd), BaseStat.MND)]
    [InlineData(nameof(BuffState.BoostChr), BaseStat.CHR)]
    public void EachBoost_MapsToItsStat(string property, BaseStat stat)
    {
        var buffs = new BuffState();
        typeof(BuffState).GetProperty(property)!.SetValue(buffs, true);

        TestEngine.Mapping.MapBuffs(buffs, CharacterBuild.Capped(EngineJob.Rdm, EngineJob.Dnc)).Selection.Boost
            .Should().Be(new StatBoost(stat));
    }

    [Fact]
    public void SubJobLevel_GatesAbilities_AndMeritAbilitiesNeedTheMainJob()
    {
        // Footwork is a level-65 MNK ability: a ML 50 sub job (level 59) does not have it, a ML 50 main job does.
        TestEngine.Mapping.MapBuffs(new BuffState { Footwork = true }, CharacterBuild.Capped(EngineJob.War, EngineJob.Mnk))
            .Selection.JobAbilities.Should().BeEmpty();
        TestEngine.Mapping.MapBuffs(new BuffState { Footwork = true }, CharacterBuild.Capped(EngineJob.Mnk, EngineJob.War))
            .Selection.JobAbilities.Should().Equal(new JobAbilityBuff(JobAbility.Footwork));
        // Saber Dance is a DNC merit ability: never on a sub job.
        TestEngine.Mapping.MapBuffs(new BuffState { SaberDance = true }, CharacterBuild.Capped(EngineJob.War, EngineJob.Dnc))
            .Warnings.Should().ContainSingle().Which.Message.Should().Contain("/DNC");
        // Mighty Strikes on a WAR main is the player's own.
        TestEngine.Mapping.MapBuffs(new BuffState { MightyStrikes = true }, WarSam)
            .Selection.JobAbilities.Should().Equal(new JobAbilityBuff(JobAbility.MightyStrikes));
    }

    // Every buff the UI offers maps or is a listed gap: the coverage table names every BuffState property, and every
    // property a job's buff list (BuffRegistry) sets.
    [Fact]
    public void Coverage_NamesEveryBuffStateProperty_AndEveryRegistryBuff()
    {
        var properties = typeof(BuffState).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanWrite).Select(p => p.Name).ToList();

        properties.Except(EngineMapping.BuffPropertyCoverage.Keys).Should().BeEmpty();
        EngineMapping.BuffPropertyCoverage.Keys.Except(properties).Should().BeEmpty();
        BuffRegistry.AllPropertyNames.Where(n => !EngineMapping.BuffPropertyCoverage.ContainsKey(n)).Should().BeEmpty();
    }

    [Fact]
    public void Storm_GivesItsStatOnlyToAScholar_AndNeedsAnElement()
    {
        TestEngine.Mapping.MapBuffs(new BuffState { Storm = true, StormElement = "Fire" }, WarSam).Selection.Storm
            .Should().Be(new StormBuff(Element.Fire, StormsurgeMerits: 0));
        TestEngine.Mapping.MapBuffs(new BuffState { Storm = true }, WarSam).Warnings.Should().ContainSingle();
        TestEngine.Mapping.MapBuffs(new BuffState { Storm2 = true, StormElement = "Thunder" }, CharacterBuild.Capped(EngineJob.Sch, EngineJob.Rdm))
            .Selection.Storm.Should().Be(new StormBuff(Element.Lightning, StormsurgeMerits: 5));
        EngineMapping.StormElement(new BuffState { Storm2 = true, StormElement = "Water" }).Should().Be(Element.Water);
        EngineMapping.StormElement(new BuffState { StormElement = "Water" }).Should().BeNull();
    }
}

public class EngineDebuffMappingTests
{
    // The debuff dialog's lists come from the engine's own debuff tables (step 6 task 4): every option maps back to exactly
    // that effect with no warning, so a pick from the dialog always reaches the engine.
    [Fact]
    public void DialogOptions_AreTheEnginesEffects_AndEachMapsBackWithoutWarning()
    {
        EngineMapping.DiaOptions.Should().Equal("Dia", "Dia II", "Dia III");
        EngineMapping.DefenseDownOptions.Should().HaveCount(Enum.GetValues<DefenseDownEffect>().Length - 2) // not None, not Custom
            .And.Contain(["Angon", "Armor Break", "Tachi Ageha", "Full Break", "Swooping Frenzy"]);
        EngineMapping.EvasionDownOptions.Should().HaveCount(Enum.GetValues<EvasionDownEffect>().Length - 2)
            .And.Contain(["Distract", "Distract II", "Distract III", "Feint"]);

        foreach (var dia in EngineMapping.DiaOptions)
        {
            var mapped = EngineMapping.MapDebuffs(new DebuffState { DiaLevel = dia });
            mapped.Warnings.Should().BeEmpty();
            mapped.Selection.Dia.Should().NotBe(DiaTier.None);
        }
        foreach (var dd in EngineMapping.DefenseDownOptions)
        {
            var mapped = EngineMapping.MapDebuffs(new DebuffState { DefenseDownEffect = dd });
            mapped.Warnings.Should().BeEmpty(dd);
            mapped.Selection.DefenseDown.Should().NotBe(DefenseDownEffect.None, dd);
        }
        foreach (var ed in EngineMapping.EvasionDownOptions)
        {
            var mapped = EngineMapping.MapDebuffs(new DebuffState { EvasionDownEffect = ed });
            mapped.Warnings.Should().BeEmpty(ed);
            mapped.Selection.EvasionDown.Should().NotBe(EvasionDownEffect.None, ed);
        }
    }

    [Theory]
    [InlineData("Dia", DiaTier.Dia)] [InlineData("Dia II", DiaTier.DiaII)] [InlineData("Dia III", DiaTier.DiaIII)]
    public void Dia_Maps(string name, DiaTier tier) =>
        EngineMapping.MapDebuffs(new DebuffState { DiaLevel = name }).Selection.Dia.Should().Be(tier);

    [Fact]
    public void DiaIV_AndLightShotWithoutDia_AreWarnings()
    {
        var mapped = EngineMapping.MapDebuffs(new DebuffState { DiaLevel = "Dia IV", LightShot = true });

        mapped.Selection.Dia.Should().Be(DiaTier.None);
        mapped.Warnings.Select(w => w.Subject).Should().BeEquivalentTo("Dia: Dia IV", "Light Shot");
    }

    // The Defense Down and Evasion Down choices the debuff dialog offers.
    [Theory]
    [InlineData("Angon", DefenseDownEffect.Angon)] [InlineData("Armor Break", DefenseDownEffect.ArmorBreak)]
    [InlineData("Ageha", DefenseDownEffect.TachiAgeha)] [InlineData("Full Break", DefenseDownEffect.FullBreak)]
    [InlineData("Shell Crusher", DefenseDownEffect.ShellCrusher)] [InlineData("Tenebral Crush", DefenseDownEffect.TenebralCrush)]
    [InlineData("Sweeping Gouge", DefenseDownEffect.SweepingGouge)] [InlineData("Tourbillion", DefenseDownEffect.Tourbillion)]
    [InlineData("Frightful Roar", DefenseDownEffect.FrightfulRoar)] [InlineData("Corrosive Ooze", DefenseDownEffect.CorrosiveOoze)]
    [InlineData("Swooping Frenzy", DefenseDownEffect.SwoopingFrenzy)] [InlineData("Tachi: Ageha", DefenseDownEffect.TachiAgeha)]
    public void DefenseDown_Maps(string name, DefenseDownEffect effect)
    {
        var mapped = EngineMapping.MapDebuffs(new DebuffState { DefenseDownEffect = name });

        mapped.Warnings.Should().BeEmpty();
        mapped.Selection.DefenseDown.Should().Be(effect);
        EnemyCalculator.Apply(Bat, mapped.Selection).Defense.Should().BeLessThan(Bat.Defense);
    }

    [Fact]
    public void MultiFamilyEffects_LandInEveryFamily()
    {
        EngineMapping.MapDebuffs(new DebuffState { DefenseDownEffect = "Swooping Frenzy" }).Selection.MagicDefenseDown
            .Should().Be(MagicDefenseDownEffect.SwoopingFrenzy);
        EngineMapping.MapDebuffs(new DebuffState { DefenseDownEffect = "Full Break" }).Selection.EvasionDown
            .Should().Be(EvasionDownEffect.FullBreak);
        EngineMapping.MapDebuffs(new DebuffState { DefenseDownEffect = "Full Break", EvasionDownEffect = "Distract III" }).Selection.EvasionDown
            .Should().Be(EvasionDownEffect.DistractIII);
    }

    [Fact]
    public void BoxStep_AndDistract_Map_AndUnknownsWarn()
    {
        var mapped = EngineMapping.MapDebuffs(new DebuffState { BoxStepLevel = 10, EvasionDownEffect = "Distract III", DefenseDownEffect = "Bogus" });

        mapped.Selection.SluggishDazeLevel.Should().Be(10);
        mapped.Selection.EvasionDown.Should().Be(EvasionDownEffect.DistractIII);
        mapped.Warnings.Should().ContainSingle().Which.Subject.Should().Contain("Bogus");
    }

    [Fact]
    public void GeomancyDebuffs_ComeFromTheParty_WithItemAndEnhancement()
    {
        var mapped = EngineMapping.MapDebuffs(new DebuffState(),
            new BuffState { Geo = "Frailty", Indi = "Torpor", Entrust = "Frailty", GeoPlus = 10, Bolster = true });

        mapped.Warnings.Should().BeEmpty();
        mapped.Selection.Frailty.Should().Be(new GeomancyDebuff(GeomancySource.Geocolure, Item: GeomancyPlusItem.Idris, Enhancement: GeomancyEnhancement.Bolster));
        mapped.Selection.Torpor.Should().Be(new GeomancyDebuff(GeomancySource.Indicolure, Item: GeomancyPlusItem.Idris, Enhancement: GeomancyEnhancement.Bolster));

        var noFrailty = EnemyCalculator.Apply(Bat, DebuffSelection.None);
        EnemyCalculator.Apply(Bat, mapped.Selection).Defense.Should().BeLessThan(noFrailty.Defense);
    }

    [Theory]
    [InlineData(10, GeomancyPlusItem.Idris, false)] [InlineData(7, GeomancyPlusItem.BaguaCharmPlus2, false)]
    [InlineData(5, GeomancyPlusItem.Dunna, false)] [InlineData(0, GeomancyPlusItem.None, false)]
    [InlineData(9, GeomancyPlusItem.BaguaCharmPlus2, true)] [InlineData(2, GeomancyPlusItem.None, true)]
    public void GeoPlus_PicksTheGeomancyItem(int plus, GeomancyPlusItem item, bool warns)
    {
        var warnings = new List<EngineWarning>();
        EngineMapping.GeomancyItem(plus, warnings).Should().Be(item);
        warnings.Should().HaveCount(warns ? 1 : 0);
    }

    [Fact]
    public void NoDebuffs_IsDebuffSelectionNone()
    {
        EngineMapping.MapDebuffs(null).Selection.Should().BeSameAs(DebuffSelection.None);
        EngineMapping.MapDebuffs(new DebuffState(), new BuffState { GeoPlus = 4, Indi = "Fury" }).Should()
            .BeEquivalentTo(new DebuffMapping(DebuffSelection.None, []));
    }

    private static readonly FFXIGearOptimizer.Engine.Enemies.Enemy Bat = new("Apex Bat", 135, 1142, 1104, 300, 300, 300, 300, 300, 800, 0, 0);

    [Theory]
    [InlineData("Box Step", 10)] [InlineData("Box Step (sub)", 5)]
    public void BoxStep_FromOlderDefenseDownLists_IsSluggishDaze(string name, int level)
    {
        var mapped = EngineMapping.MapDebuffs(new DebuffState { DefenseDownEffect = name, BoxStepLevel = 2 });

        mapped.Warnings.Should().BeEmpty();
        mapped.Selection.SluggishDazeLevel.Should().Be(level);
        mapped.Selection.DefenseDown.Should().Be(DefenseDownEffect.None);
    }
}
