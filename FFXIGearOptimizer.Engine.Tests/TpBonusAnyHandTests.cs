using System.Text.Json;
using AwesomeAssertions;
using FFXIGearOptimizer.Engine.Buffs;
using FFXIGearOptimizer.Engine.Enemies;
using FFXIGearOptimizer.Engine.WeaponSkills;
using Calc = FFXIGearOptimizer.Engine.WeaponSkills.WeaponSkillCalculator;

namespace FFXIGearOptimizer.Engine.Tests;

/// <summary>Spec 01 erratum E18 and spec 04 erratum P13: TP Bonus from augmented weapons (tp_bonus_any_hand.json).</summary>
public class TpBonusAnyHandTests
{
    private static GameData Game => TestData.Game;

    private static GearSet Gear(params (GearSlot Slot, string Name)[] pieces)
    {
        var gear = new GearSet(Game);
        foreach (var (slot, name) in pieces)
        {
            var item = Game.Items.Find(name, slot);
            item.Should().NotBeNull($"item '{name}' should be allowed in {slot}");
            gear[slot] = item;
        }
        return gear;
    }

    private static PlayerStats Compute(Job main, Job sub, GearSet gear) =>
        StatCalculator.Compute(CharacterBuild.Capped(main, sub), gear, BuffSelection.None);

    private static WeaponSkill Ws(string name)
    {
        var ws = Game.WeaponSkills!.Find(name);
        ws.Should().NotBeNull($"'{name}' should be in weaponskills.json");
        return ws!;
    }

    private static EnemyStats TargetA => EnemyCalculator.Apply(
        new Enemy("Target A", 135, 1000, 1000, 280, 260, 200, 200, 200, 600, 0, 0), DebuffSelection.None);

    private static GearSet ThibronSet() =>
        Gear((GearSlot.Main, "Naegling"), (GearSlot.Sub, "Thibron"), (GearSlot.Ear1, "Moonshade Earring"));

    // ---------------------------------------------------------------- E18

    [Fact]
    public void E18_ThibronInSub_CountsItsTpBonus()
    {
        Compute(Job.Rdm, Job.Dnc, ThibronSet())[Stat.TPBonus].Should().Be(1250);
    }

    [Fact]
    public void E18_UnlistedOffHandTpBonusWeapon_IsStillIgnored()
    {
        var gear = Gear((GearSlot.Main, "Naegling"), (GearSlot.Sub, "Aeneas R15"), (GearSlot.Ear1, "Moonshade Earring"));
        var stats = Compute(Job.Rdm, Job.Dnc, gear);
        stats[Stat.OffHandSkill].Should().BeGreaterThan(0);
        stats[Stat.TPBonus].Should().Be(250);
    }

    [Fact]
    public void E18_AnyHandSubWeapon_TurnsFencerOff()
    {
        var alone = Compute(Job.War, Job.Nin, Gear((GearSlot.Main, "Naegling")));
        alone[Stat.TPBonus].Should().BeGreaterThan(0, "WAR's Fencer is active with Naegling alone");
        var withThibron = Compute(Job.War, Job.Nin, Gear((GearSlot.Main, "Naegling"), (GearSlot.Sub, "Thibron")));
        withThibron[Stat.TPBonus].Should().Be(1000);
    }

    // ---------------------------------------------------------------- P13

    [Fact]
    public void P13_SavageBlade_WithThibronInSub_EffectiveTp2250()
    {
        var gear = ThibronSet();
        var stats = Compute(Job.Rdm, Job.Dnc, gear);
        var attacker = WsAttacker.From(stats, gear);
        attacker.TpBonusMelee.Should().Be(1250);
        var r = Calc.Physical(stats, gear, TargetA, Ws("Savage Blade"), 1000);
        r.Status.Should().Be(WsStatus.Ok, r.Message);
        r.EffectiveTp.Should().Be(2250);
    }

    [Fact]
    public void P13_ListedRangedWeapon_CountsForMeleeWs()
    {
        var listed = Gear((GearSlot.Main, "Naegling"), (GearSlot.Ranged, "Ataktos"));
        var stats = Compute(Job.Cor, Job.Nin, listed);
        WsAttacker.From(stats, listed).TpBonusMelee.Should().Be((int)stats[Stat.TPBonus]);

        var unlisted = Gear((GearSlot.Main, "Naegling"), (GearSlot.Ranged, "Fomalhaut R15"));
        var stats2 = Compute(Job.Cor, Job.Nin, unlisted);
        WsAttacker.From(stats2, unlisted).TpBonusMelee.Should().Be((int)stats2[Stat.TPBonus] - 500);

        var r = Calc.Physical(stats, listed, TargetA, Ws("Savage Blade"), 1000);
        r.Status.Should().Be(WsStatus.Ok, r.Message);
        r.EffectiveTp.Should().Be(Math.Min(3000, 1000 + (int)stats[Stat.TPBonus]));
        ((int)stats[Stat.TPBonus]).Should().BeGreaterThanOrEqualTo(1000);
    }

    [Fact]
    public void P13_ListedMainWeapon_CountsForRangedWs()
    {
        var listed = Gear((GearSlot.Main, "Thibron"), (GearSlot.Ranged, "Fomalhaut R15"), (GearSlot.Ammo, "Chrono Bullet"));
        var stats = Compute(Job.Cor, Job.Nin, listed);
        var attacker = WsAttacker.From(stats, listed);
        attacker.TpBonusRanged.Should().Be((int)stats[Stat.TPBonus]);

        var unlisted = Gear((GearSlot.Main, "Aeneas R15"), (GearSlot.Ranged, "Fomalhaut R15"), (GearSlot.Ammo, "Chrono Bullet"));
        var stats2 = Compute(Job.Cor, Job.Nin, unlisted);
        WsAttacker.From(stats2, unlisted).TpBonusRanged.Should().Be((int)stats2[Stat.TPBonus] - 500);

        var r = Calc.Physical(stats, listed, TargetA, Ws("Detonator"), 1000);
        r.Status.Should().Be(WsStatus.Ok, r.Message);
        r.EffectiveTp.Should().Be(Math.Min(3000, 1000 + attacker.TpBonusRanged));
    }

    [Fact]
    public void P13_ListedWeapons_CountForMagicalWs()
    {
        var gear = Gear((GearSlot.Main, "Naegling"), (GearSlot.Sub, "Thibron"), (GearSlot.Ranged, "Ataktos"));
        var stats = Compute(Job.Cor, Job.Nin, gear);
        WsCaster.From(stats, gear, Ws("Leaden Salute"), null).TpBonus.Should().Be((int)stats[Stat.TPBonus]);
        WsCaster.From(stats, gear, Ws("Red Lotus Blade"), null).TpBonus.Should().Be((int)stats[Stat.TPBonus]);
        ((int)stats[Stat.TPBonus]).Should().Be(2000);
    }

    // ---------------------------------------------------------------- data

    [Fact]
    public void Data_EveryEntryIsInTheExport_AndThibronIsListed()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(TestData.RebuiltDataDirectory, "tp_bonus_any_hand.json")));
        var items = doc.RootElement.GetProperty("items").EnumerateArray().ToList();
        items.Should().NotBeEmpty();
        foreach (var e in items)
        {
            string name = e.GetProperty("name").GetString()!;
            string file = e.GetProperty("file").GetString()!;
            file.Should().BeOneOf("weapons", "ranged");
            Game.Items.Items.Should().Contain(i => i.Name2 == name && i.SourceFile == file + ".json", $"'{name}' should be in {file}.json");
            e.GetProperty("url").GetString().Should().StartWith("https://www.bg-wiki.com/");
            e.GetProperty("revid").GetInt32().Should().BePositive();
            e.GetProperty("family").GetString().Should().BeOneOf("magian", "odyssey", "unity");
        }
        var thibron = items.Single(e => e.GetProperty("name").GetString() == "Thibron");
        thibron.GetProperty("tpBonus").GetInt32().Should().Be(1000);
        thibron.GetProperty("revid").GetInt32().Should().Be(760808);
        Game.Items.Find("Thibron")!.TpBonusAnyHand.Should().BeTrue();
        Game.Items.Find("Aeneas R15")!.TpBonusAnyHand.Should().BeFalse();
    }
}
