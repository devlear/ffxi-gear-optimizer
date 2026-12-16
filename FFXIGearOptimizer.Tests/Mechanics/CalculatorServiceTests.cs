using AwesomeAssertions;
using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Enemies.Models;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Mechanics.Services;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.Repositories;
using FFXIGearOptimizer.Core.Spells.Models;
using FFXIGearOptimizer.Engine;
using FFXIGearOptimizer.Engine.Buffs;
using FFXIGearOptimizer.Engine.Enemies;
using FFXIGearOptimizer.Engine.ItemEffects;
using FFXIGearOptimizer.Engine.Spells;
using FFXIGearOptimizer.Engine.WeaponSkills;
using FFXIGearOptimizer.Tests.EngineAdapter;
using Moq;
using AppSpell = FFXIGearOptimizer.Core.Spells.Models.Spell;
using AppWeaponSkill = FFXIGearOptimizer.Core.WeaponSkills.Models.WeaponSkill;

namespace FFXIGearOptimizer.Tests.Mechanics;

[Trait("Category", "Data")]
public class CalculatorServiceTests
{
    private static CalculatorService Service()
    {
        var wsRepository = new Mock<IRepository<AppWeaponSkill>>();
        wsRepository.Setup(r => r.GetAllAsync()).ReturnsAsync(new List<AppWeaponSkill>());
        return new CalculatorService(TestEngine.Calculator);
    }

    private static GameData Data => TestEngine.Host.Data;

    private static EnemyDto ApexBat() => new()
    {
        Name = "Apex Bat", Level = 135, Defense = 1338, Evasion = 1224, VIT = 289, AGI = 340, MND = 267, INT = 267, CHR = 282,
        MagicEvasion = 0, MagicDefense = 0, MagicDt = 0,
    };

    private static GearItem Item(string name) => new() { Name = name, Name2 = name };

    private static Dictionary<string, GearItem> Set(params (string Slot, string Name)[] items) =>
        items.ToDictionary(i => i.Slot, i => Item(i.Name));

    private static GearSet EngineGear(Dictionary<string, GearItem> set)
    {
        var mapping = TestEngine.Mapping.MapGear(set.Select(kv => new KeyValuePair<string, GearItem?>(kv.Key, kv.Value)));
        mapping.Warnings.Should().BeEmpty("the test's gear is in the engine catalog");
        return mapping.Gear;
    }

    private static CharacterBuild Capped(string main, string sub) => EngineMapping.CreateBuild(main, sub).Build!;

    private static EnemyStats Target(EnemyDto dto) => EnemyCalculator.Apply(EngineMapping.ToEnemy(dto), DebuffSelection.None);

    private static ItemEffectTotals Totals(GearSet gear, EffectContext context) =>
        ItemEffectResolver.Resolve(Data.ItemEffects!, gear, context);

    private static readonly Dictionary<string, GearItem> SavageSet = Set(
        ("main", "Naegling"), ("sub", "Blurred Shield +1"), ("head", "Nyame Helm"), ("body", "Nyame Mail"),
        ("hands", "Nyame Gauntlets"), ("legs", "Nyame Flanchard"), ("feet", "Nyame Sollerets"));

    [Fact]
    public async Task PhysicalWs_IsTheEnginesPhysicalWs()
    {
        var result = await Service().CalculateWsAsync(new WsCalculationRequest("WAR", "SAM", SavageSet, ApexBat(), "Savage Blade", 2000));

        var gear = EngineGear(SavageSet);
        var ws = Data.WeaponSkills!.Find("Savage Blade")!;
        var totals = Totals(gear, new EffectContext(WeaponSkill: ws, TpSpent: 2000));
        var stats = StatCalculator.Compute(Capped("WAR", "SAM"), gear, BuffSelection.None, totals);
        var direct = WeaponSkillCalculator.Physical(WsAttacker.From(stats, gear, totals), Target(ApexBat()), ws, 2000, new WsOptions());

        result.Status.Should().Be(CalculationStatus.Ok, result.Reason);
        direct.Status.Should().Be(WsStatus.Ok);
        result.Damage.Should().Be((double)direct.ExpectedDamage).And.BeGreaterThan(0);
        result.TpReturn.Should().Be((double)direct.ExpectedTpReturn);
        result.Breakdown.Should().ContainKey("ftp").And.ContainKey("wsc");
        result.Warnings.Should().BeEmpty();
    }

    [Fact]
    public async Task MagicalWs_IsTheEnginesMagicalWs_AndTheStormIsItsWeather()
    {
        var voidstorm = new BuffState { Storm = true, StormElement = "Dark" };
        var calm = await Service().CalculateWsAsync(new WsCalculationRequest("RDM", "DRK", SavageSet, ApexBat(), "Sanguine Blade", 2000));
        var stormed = await Service().CalculateWsAsync(new WsCalculationRequest("RDM", "DRK", SavageSet, ApexBat(), "Sanguine Blade", 2000, voidstorm));

        var gear = EngineGear(SavageSet);
        var ws = Data.WeaponSkills!.Find("Sanguine Blade")!;
        var totals = Totals(gear, new EffectContext(WeaponSkill: ws, TpSpent: 2000));
        var stats = StatCalculator.Compute(Capped("RDM", "DRK"), gear, BuffSelection.None, totals);
        var direct = WeaponSkillCalculator.Magical(ws, WsCaster.From(stats, gear, ws, EngineCalculator.WeaponItemLevel, totals),
            Target(ApexBat()), 2000, WsConditions.None);

        calm.Status.Should().Be(CalculationStatus.Ok, calm.Reason);
        calm.Damage.Should().Be((double)direct.ExpectedDamage).And.BeGreaterThan(0);
        stormed.Damage.Should().BeGreaterThan(calm.Damage, "a Dark storm is weather of the weapon skill's element");
    }

    private static EnemyDto SoftTarget() => ApexBat() with { Name = "Soft Target", Defense = 100 };

    [Fact]
    public async Task PhysicalWs_AttackCapped_OnlyWhenMoreAttackCannotHelp()
    {
        var bat = await Service().CalculateWsAsync(new WsCalculationRequest("WAR", "SAM", SavageSet, ApexBat(), "Savage Blade", 2000));
        var soft = await Service().CalculateWsAsync(new WsCalculationRequest("WAR", "SAM", SavageSet, SoftTarget(), "Savage Blade", 2000));

        bat.AttackCapped.Should().BeFalse();
        soft.Status.Should().Be(CalculationStatus.Ok, soft.Reason);
        soft.AttackCapped.Should().BeTrue();
    }

    [Fact]
    public async Task AttackCapped_WarcryAddsNothing_AriaOfPassionStillAdds()
    {
        var plain = await Service().CalculateWsAsync(new WsCalculationRequest("WAR", "SAM", SavageSet, SoftTarget(), "Savage Blade", 2000));
        var warcry = await Service().CalculateWsAsync(new WsCalculationRequest("WAR", "SAM", SavageSet, SoftTarget(), "Savage Blade", 2000,
            new BuffState { Warcry = true }));
        var aria = await Service().CalculateWsAsync(new WsCalculationRequest("WAR", "SAM", SavageSet, SoftTarget(), "Savage Blade", 2000,
            new BuffState { Song1 = "Aria of Passion", SongPlus = 9 }));

        warcry.Damage.Should().Be(plain.Damage, "the attack ratio is already past the cap");
        aria.Damage.Should().BeGreaterThan(plain.Damage, "Physical Damage Limit raises the cap");
        aria.Warnings.Should().BeEmpty();
    }

    [Fact]
    public async Task MightyStrikes_ReachesTheWeaponSkill()
    {
        var without = await Service().CalculateWsAsync(new WsCalculationRequest("WAR", "SAM", SavageSet, ApexBat(), "Savage Blade", 1000));
        var with = await Service().CalculateWsAsync(new WsCalculationRequest("WAR", "SAM", SavageSet, ApexBat(), "Savage Blade", 1000,
            new BuffState { MightyStrikes = true }));

        with.Damage.Should().BeGreaterThan(without.Damage, "Mighty Strikes makes every melee swing crit");
    }

    [Fact]
    public async Task SneakAttack_AppliesForAThief_AndIsWarnedWithoutOne()
    {
        var dagger = Set(("main", "Aeneas"), ("head", "Nyame Helm"));
        var sneak = new BuffState { SneakAttack = true };

        var thf = await Service().CalculateWsAsync(new WsCalculationRequest("THF", "WAR", dagger, ApexBat(), "Evisceration", 1000, sneak));
        var thfBare = await Service().CalculateWsAsync(new WsCalculationRequest("THF", "WAR", dagger, ApexBat(), "Evisceration", 1000));
        var war = await Service().CalculateWsAsync(new WsCalculationRequest("WAR", "SAM", dagger, ApexBat(), "Evisceration", 1000, sneak));
        var warBare = await Service().CalculateWsAsync(new WsCalculationRequest("WAR", "SAM", dagger, ApexBat(), "Evisceration", 1000));

        thf.Status.Should().Be(CalculationStatus.Ok, thf.Reason);
        thf.Damage.Should().BeGreaterThan(thfBare.Damage);
        war.Damage.Should().Be(warBare.Damage);
        war.Warnings.Should().Contain(w => w.Subject == "Sneak Attack");
    }

    [Fact]
    public async Task UnknownWs_IsMissingData_WithAReason_NotZeroDamage()
    {
        var result = await Service().CalculateWsAsync(new WsCalculationRequest("WAR", "SAM", SavageSet, ApexBat(), "Not A Weapon Skill", 1000));

        result.Status.Should().Be(CalculationStatus.MissingData);
        result.Reason.Should().Contain("Not A Weapon Skill");
    }

    [Fact]
    public async Task WsWithTheWrongWeapon_IsNotOk_WithAReason()
    {
        var result = await Service().CalculateWsAsync(new WsCalculationRequest("WAR", "SAM", SavageSet, ApexBat(), "Upheaval", 1000));

        result.Status.Should().Be(CalculationStatus.WeaponMismatch);
        result.Reason.Should().NotBeNullOrWhiteSpace();
        result.Damage.Should().Be(0);
    }

    [Fact]
    public async Task UnknownItem_CountsAsEmpty_AndIsWarned()
    {
        var set = new Dictionary<string, GearItem>(SavageSet) { ["neck"] = Item("Renamed Gorget QA") };

        var withUnknown = await Service().CalculateWsAsync(new WsCalculationRequest("WAR", "SAM", set, ApexBat(), "Savage Blade", 1000));
        var without = await Service().CalculateWsAsync(new WsCalculationRequest("WAR", "SAM", SavageSet, ApexBat(), "Savage Blade", 1000));

        withUnknown.Damage.Should().Be(without.Damage);
        withUnknown.Warnings.Should().ContainSingle(w => w.Subject.Contains("Renamed Gorget QA"));
    }

    [Fact]
    public async Task BadInputs_AreInvalidInput_WithAReason()
    {
        var badJob = await Service().CalculateWsAsync(new WsCalculationRequest("XYZ", "SAM", SavageSet, ApexBat(), "Savage Blade", 1000));
        var badTp = await Service().CalculateWsAsync(new WsCalculationRequest("WAR", "SAM", SavageSet, ApexBat(), "Savage Blade", 500));
        var badEnemy = await Service().CalculateWsAsync(new WsCalculationRequest("WAR", "SAM", SavageSet,
            new EnemyDto { Name = "Broken", Level = 0, Defense = -5 }, "Savage Blade", 1000));

        foreach (var r in new[] { badJob, badTp, badEnemy })
        {
            r.Status.Should().Be(CalculationStatus.InvalidInput);
            r.Reason.Should().NotBeNullOrWhiteSpace();
            r.Damage.Should().Be(0);
        }
    }

    [Fact]
    public async Task Debuffs_ReachTheTarget()
    {
        var plain = await Service().CalculateWsAsync(new WsCalculationRequest("WAR", "SAM", SavageSet, ApexBat(), "Savage Blade", 1000));
        var dia = await Service().CalculateWsAsync(new WsCalculationRequest("WAR", "SAM", SavageSet, ApexBat(), "Savage Blade", 1000,
            Debuffs: new DebuffState { DiaLevel = "Dia III" }));

        dia.Damage.Should().BeGreaterThan(plain.Damage);
        dia.Warnings.Should().BeEmpty();
    }

    [Fact]
    public async Task TheCharactersBuild_ReachesTheEngine()
    {
        var capped = await Service().CalculateWsAsync(new WsCalculationRequest("WAR", "SAM", SavageSet, ApexBat(), "Savage Blade", 1000));
        var noMerits = await Service().CalculateWsAsync(new WsCalculationRequest("WAR", "SAM", SavageSet, ApexBat(), "Savage Blade", 1000,
            Build: new BuildInputs(50, 2100) { MeritSTR = 0, MeritMND = 0 }));

        noMerits.Status.Should().Be(CalculationStatus.Ok, noMerits.Reason);
        noMerits.Damage.Should().BeLessThan(capped.Damage, "Savage Blade's modifiers are STR and MND");
    }

    private static AppSpell Spell(string name, SpellType type = SpellType.ElementalMagic) => new() { Name = name, Type = type };

    private static readonly Dictionary<string, GearItem> NukeSet = Set(("head", "Nyame Helm"), ("body", "Nyame Mail"));

    [Fact]
    public async Task Spell_IsTheEnginesSpell_AndABurstRaisesIt()
    {
        var plain = await Service().CalculateSpellAsync(new SpellCalculationRequest("BLM", "RDM", NukeSet, ApexBat(), Spell("Stone VI"), false));
        var burst = await Service().CalculateSpellAsync(new SpellCalculationRequest("BLM", "RDM", NukeSet, ApexBat(), Spell("Stone VI"), true));

        var gear = EngineGear(NukeSet);
        var build = Capped("BLM", "RDM");
        var totals = Totals(gear, new EffectContext());
        var caster = SpellCaster.From(StatCalculator.Compute(build, gear, BuffSelection.None, totals), gear, build, totals);
        var spell = Data.Spells!.Find("Stone VI")!;
        var direct = SpellCalculator.Compute(spell, caster, Target(ApexBat()), SpellConditions.None);
        var directBurst = SpellCalculator.Compute(spell, caster, Target(ApexBat()),
            new SpellConditions { MagicBurstSteps = 2, ResistanceRankPercent = 115 });

        plain.Status.Should().Be(CalculationStatus.Ok, plain.Reason);
        plain.Damage.Should().Be((double)direct.ExpectedDamage).And.BeGreaterThan(0);
        burst.Damage.Should().Be((double)directBurst.ExpectedDamage).And.BeGreaterThan(plain.Damage);
        plain.Breakdown.Should().ContainKey("D");
    }

    [Fact]
    public async Task Klimaform_AndTheStorm_ReachTheSpell_ForAScholar()
    {
        var storm = new BuffState { Storm = true, StormElement = "Earth" };
        var klima = new BuffState { Storm = true, StormElement = "Earth", Klimaform = true };
        var set = new Dictionary<string, GearItem>(NukeSet) { ["feet"] = Item("Arbatel Loafers +3") };

        var calm = await Service().CalculateSpellAsync(new SpellCalculationRequest("SCH", "RDM", set, ApexBat(), Spell("Stone V"), false));
        var stormed = await Service().CalculateSpellAsync(new SpellCalculationRequest("SCH", "RDM", set, ApexBat(), Spell("Stone V"), false, storm));
        var withKlimaform = await Service().CalculateSpellAsync(new SpellCalculationRequest("SCH", "RDM", set, ApexBat(), Spell("Stone V"), false, klima));

        calm.Status.Should().Be(CalculationStatus.Ok, calm.Reason);
        stormed.Damage.Should().BeGreaterThan(calm.Damage);
        withKlimaform.Damage.Should().BeGreaterThan(stormed.Damage);
    }

    [Fact]
    public async Task Klimaform_WithoutAScholar_IsWarned_AndNotApplied()
    {
        var storm = new BuffState { Storm = true, StormElement = "Earth" };
        var klima = new BuffState { Storm = true, StormElement = "Earth", Klimaform = true };

        var set = new Dictionary<string, GearItem>(NukeSet) { ["feet"] = Item("Arbatel Loafers +3") };

        var stormed = await Service().CalculateSpellAsync(new SpellCalculationRequest("BLM", "RDM", set, ApexBat(), Spell("Stone V"), false, storm));
        var withKlimaform = await Service().CalculateSpellAsync(new SpellCalculationRequest("BLM", "RDM", set, ApexBat(), Spell("Stone V"), false, klima));

        withKlimaform.Damage.Should().Be(stormed.Damage);
        withKlimaform.Warnings.Should().Contain(w => w.Subject == "Klimaform");
    }

    [Fact]
    public async Task Futae_ReachesNinjutsu_ForANinja_AndIsWarnedOtherwise()
    {
        var futae = new BuffState { Futae = true };
        var nin = await Service().CalculateSpellAsync(new SpellCalculationRequest("NIN", "WAR", NukeSet, ApexBat(), Spell("Doton: San", SpellType.Ninjutsu), false, futae));
        var ninBare = await Service().CalculateSpellAsync(new SpellCalculationRequest("NIN", "WAR", NukeSet, ApexBat(), Spell("Doton: San", SpellType.Ninjutsu), false));
        var war = await Service().CalculateSpellAsync(new SpellCalculationRequest("WAR", "NIN", NukeSet, ApexBat(), Spell("Doton: Ni", SpellType.Ninjutsu), false, futae));
        var warBare = await Service().CalculateSpellAsync(new SpellCalculationRequest("WAR", "NIN", NukeSet, ApexBat(), Spell("Doton: Ni", SpellType.Ninjutsu), false));

        nin.Status.Should().Be(CalculationStatus.Ok, nin.Reason);
        nin.Damage.Should().BeGreaterThan(ninBare.Damage);
        war.Damage.Should().Be(warBare.Damage);
        war.Warnings.Should().Contain(w => w.Subject == "Futae");
    }

    [Fact]
    public async Task NinjaMagicAttackMerit_RaisesNinjutsuDamage_OnItsOwn()
    {
        Task<SpellCalculationResult> Cast(int accuracy, int attack) => Service().CalculateSpellAsync(new SpellCalculationRequest("NIN", "WAR",
            NukeSet, ApexBat(), Spell("Doton: San", SpellType.Ninjutsu), false,
            Build: new BuildInputs(50, 2100)
            {
                JobMerits = new Dictionary<string, int>
                {
                    [EngineMapping.NinjutsuMagicAccuracyKey] = accuracy, [EngineMapping.NinjutsuMagicAttackKey] = attack,
                },
            }));

        var capped = await Service().CalculateSpellAsync(new SpellCalculationRequest("NIN", "WAR", NukeSet, ApexBat(),
            Spell("Doton: San", SpellType.Ninjutsu), false));
        var both = await Cast(5, 5);
        var attackOnly = await Cast(0, 5);
        var accuracyOnly = await Cast(5, 0);
        var none = await Cast(0, 0);

        both.Status.Should().Be(CalculationStatus.Ok, both.Reason);
        both.Damage.Should().Be(capped.Damage);
        attackOnly.Damage.Should().BeGreaterThan(none.Damage);
        both.Damage.Should().BeGreaterThanOrEqualTo(attackOnly.Damage);
        accuracyOnly.Damage.Should().BeGreaterThanOrEqualTo(none.Damage);
        accuracyOnly.Damage.Should().BeLessThan(both.Damage);
    }

    [Fact]
    public async Task QuickDraw_TakesNoBurst_AndGetsTheCorsairsJobPoints()
    {
        var gun = Set(("ranged", "Death Penalty"), ("ammo", "Living Bullet"));

        var burst = await Service().CalculateSpellAsync(new SpellCalculationRequest("COR", "NIN", gun, ApexBat(), Spell("Fire Shot", SpellType.QuickDraw), MagicBurst: true));
        var plain = await Service().CalculateSpellAsync(new SpellCalculationRequest("COR", "NIN", gun, ApexBat(), Spell("Fire Shot", SpellType.QuickDraw), false));
        var noJobPoints = await Service().CalculateSpellAsync(new SpellCalculationRequest("COR", "NIN", gun, ApexBat(), Spell("Fire Shot", SpellType.QuickDraw), false,
            Build: new BuildInputs(50, 0)));

        burst.Status.Should().Be(CalculationStatus.Ok, burst.Reason);
        burst.Damage.Should().Be(plain.Damage, "Quick Draw cannot magic burst");
        plain.Damage.Should().BeGreaterThan(noJobPoints.Damage, "capped job points include the Quick Draw Effect category");
    }

    [Fact]
    public async Task SpellWithoutDamageData_IsMissingData_WithAReason()
    {
        var result = await Service().CalculateSpellAsync(new SpellCalculationRequest("WHM", "SCH", NukeSet, ApexBat(), Spell("Cure IV", SpellType.Other), false));

        result.Status.Should().Be(CalculationStatus.MissingData);
        result.Reason.Should().Contain("Cure IV");
        result.Damage.Should().Be(0);
    }

    [Fact]
    public async Task Tp_IsTheEnginesTpPerHit()
    {
        var set = Set(("main", "Naegling"));
        var result = await Service().CalculateTpAsync(new TpCalculationRequest("WAR", "SAM", set));

        var gear = EngineGear(set);
        var stats = StatCalculator.Compute(Capped("WAR", "SAM"), gear, BuffSelection.None, Totals(gear, new EffectContext()));
        // Spec 06: a 240-delay weapon gives a base of 61 + (240 − 180) × 88 / 360 = 75 (floored); Store TP multiplies it.
        int expected = (int)Math.Floor(75 * (100 + stats[Stat.StoreTP]) / 100.0);

        result.Status.Should().Be(CalculationStatus.Ok, result.Reason);
        result.TpPerHit.Should().Be(expected);
        result.HitsTo1000.Should().Be((int)Math.Ceiling(1000.0 / expected));
    }
}
