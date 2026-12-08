using AwesomeAssertions;
using FFXIGearOptimizer.Core.Jobs.Services;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.WeaponSkills.Services;

namespace FFXIGearOptimizer.Tests.EngineAdapter;

/// <summary>The app's weapon skill lists and the hill climb's weapon filter come from the engine's weaponskills.json (step 6 task 4).</summary>
public class WeaponSkillAccessParseTests
{
    [Fact]
    public void ParseAccessWeapons_ReadsTheWeaponsWithAccess_WithoutTheirLevels()
    {
        const string notes = "TP-scaled 'Aftermath'. Equipment: Yoshimitsu: In Dynamis: Weapon skill access, Relic Aftermath; "
            + "Sekirei: Weapon skill access after performing 13 other weapon skills; Kikoku: Weapon skill access, Relic Aftermath; "
            + "Kikoku (Level 90), Kikoku (Level 95): Blade: Metsu damage +25%. Page marks as unverified: ftp[0].";

        WeaponSkillAccess.ParseAccessWeapons(notes).Should().Equal("Yoshimitsu", "Sekirei", "Kikoku");
    }

    [Fact]
    public void ParseAccessWeapons_NoAccessEntry_IsEmpty()
    {
        WeaponSkillAccess.ParseAccessWeapons("Kaja Sword / Naegling in the main hand: Savage Blade damage +15%, applies to all hits.").Should().BeEmpty();
        WeaponSkillAccess.ParseAccessWeapons("Equipment: Glanzfaust (Level 90): Ascetic's Fury damage +15%.").Should().BeEmpty();
        WeaponSkillAccess.ParseAccessWeapons(null).Should().BeEmpty();
    }
}

[Trait("Category", "Data")]
public class WeaponSkillAccessTests
{
    private static readonly WeaponSkillAccess Access = new(TestEngine.Host);

    private static GearItem Weapon(string name, string skill) => new() { Name = name, Name2 = name, SkillType = skill };

    [Fact]
    public void AGenericWeaponSkill_NeedsItsWeaponType()
    {
        Access.CanUse("Savage Blade", Weapon("Naegling", "Sword")).Should().BeTrue();
        Access.CanUse("Savage Blade", Weapon("Ukonvasara", "Great Axe")).Should().BeFalse();
        Access.CanUse("Savage Blade", null).Should().BeFalse();
        Access.CanUse("Not A Weapon Skill", Weapon("Naegling", "Sword")).Should().BeFalse();
    }

    [Fact]
    public void ARestrictedWeaponSkill_NeedsOneOfItsWeapons()
    {
        Access.AccessWeapons("Blade: Metsu").Should().Contain("Kikoku");
        Access.CanUse("Blade: Metsu", Weapon("Kikoku", "Katana")).Should().BeTrue();
        Access.CanUse("Blade: Metsu", new GearItem { Name = "Kikoku", Name2 = "Kikoku R15", SkillType = "Katana" }).Should().BeTrue();
        Access.CanUse("Blade: Metsu", Weapon("Heishi Shorinken", "Katana")).Should().BeFalse();
        // BG Wiki's "Kusanagi" is the item Kusanagi-no-Tsurugi; a name only matches at a word break.
        Access.CanUse("Tachi: Mumei", Weapon("Kusanagi-no-Tsurugi", "Great Katana")).Should().BeTrue();
        Access.CanUse("Imperator", Weapon("Caliburnus", "Sword")).Should().BeTrue();
        Access.CanUse("Knights of Round", Weapon("Caliburnus", "Sword")).Should().BeFalse();
    }

    [Fact]
    public void ForWeapon_ListsItsTypesSkills_AndOnlyItsOwnRestrictedOnes()
    {
        var naegling = Access.ForWeapon(Weapon("Naegling", "Sword"));
        naegling.Should().Contain(["Savage Blade", "Chant du Cygne", "Requiescat"]).And.NotContain(["Knights of Round", "Imperator", "Blade: Metsu"]);

        Access.ForWeapon(Weapon("Excalibur", "Sword")).Should().Contain(["Savage Blade", "Knights of Round"]);
        Access.UnrestrictedForType("Hand-to-Hand").Should().Contain("Victory Smite").And.NotContain("Final Heaven");
    }

    [Fact]
    public void Slot_IsRangedForArcheryAndMarksmanship_ElseMain()
    {
        Access.Slot("Last Stand").Should().Be("ranged");
        Access.Slot("Jishnu's Radiance").Should().Be("ranged");
        Access.Slot("Savage Blade").Should().Be("main");
        Access.Slot("Bora Axe").Should().Be("main"); // a thrown axe attack, done with the main-hand axe
        Access.Slot("Not A Weapon Skill").Should().BeNull();
    }

    [Fact]
    public async Task Traits_ComeFromTheEnginesTraitsJson_ByLevel()
    {
        var traits = new TraitService(TestStaticData.Real());

        (await traits.GetActiveTraitsAsync("NIN", 99)).Should().Contain(t => t.Name == "Dual Wield" && t.Value == 35 && t.Level == 85);
        (await traits.GetActiveTraitsAsync("nin", 24)).Should().Contain(t => t.Name == "Dual Wield" && t.Value == 10);
        (await traits.GetActiveTraitsAsync("WAR", 99)).Should().NotContain(t => t.Name == "Dual Wield");
        (await traits.GetActiveTraitsAsync("DNC", 59)).Should().Contain(t => t.Name == "Dual Wield" && t.Value == 15);
        (await traits.GetActiveTraitsAsync("THF", 82)).Should().NotContain(t => t.Name == "Dual Wield");
    }

    // BLU's traits come only from set blue magic, which the engine does not model (it skips those grants),
    // so the app must not count them either: no Dual Wield means no one-handed sub weapons for BLU.
    [Fact]
    public async Task Traits_SkipBluesSetSpellGrants_AsTheEngineDoes()
    {
        var traits = new TraitService(TestStaticData.Real());

        (await traits.GetActiveTraitsAsync("BLU", 99)).Should().BeEmpty();
    }
}
