using AwesomeAssertions;
using FFXIGearOptimizer.Engine;
using FFXIGearOptimizer.Engine.Buffs;

namespace FFXIGearOptimizer.Engine.Tests;

/// <summary>Spec 01 §9 errata (E1–E10) and the fix-round-1 review findings.</summary>
public class PlayerStatsErrataTests
{
    private const double Tol = 1e-9;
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

    private static PlayerStats Empty(Job main, Job sub) => Compute(main, sub, new GearSet(Game));

    private static void ExpectSameSheet(PlayerStats actual, PlayerStats expected)
    {
        foreach (var stat in Enum.GetValues<Stat>())
        {
            actual[stat].Should().BeApproximately(expected[stat], Tol, $"{stat}");
            actual.Uncapped(stat).Should().BeApproximately(expected.Uncapped(stat), Tol, $"Uncapped({stat})");
        }
    }

    // ---------------------------------------------------------------- E8 (critical): Sub-slot validity

    [Fact]
    public void E8_TwoHandedWeaponInSub_WithDualWield_IsIgnored()
    {
        // WAR/NIN has Dual Wield III from the sub job; Chango (Great Axe) in Sub must not become an off hand.
        var alone = Compute(Job.War, Job.Nin, Gear((GearSlot.Main, "Naegling")));
        var withGreatAxe = Compute(Job.War, Job.Nin, Gear((GearSlot.Main, "Naegling"), (GearSlot.Sub, "Chango R15")));
        ExpectSameSheet(withGreatAxe, alone);
        withGreatAxe[Stat.OffHandSkill].Should().Be(0);
        withGreatAxe[Stat.DelayOffHand].Should().Be(0);
    }

    [Fact]
    public void E8_HandToHandWeapon_OccupiesMainOnly()
    {
        var gear = new GearSet(Game);
        var act = () => gear[GearSlot.Sub] = Game.Items.Find("Karambit");
        act.Should().Throw<ArgumentException>();
        Game.Items.Find("Karambit", GearSlot.Sub).Should().BeNull();
    }

    [Fact]
    public void E8_OneHandedWeaponInSub_WithDualWield_StillCounts()
    {
        var dw = Compute(Job.War, Job.Nin, Gear((GearSlot.Main, "Naegling"), (GearSlot.Sub, "Kunimitsu R30")));
        dw[Stat.OffHandSkill].Should().BeGreaterThan(0);
        dw[Stat.DelayOffHand].Should().BeGreaterThan(0);
    }

    // ---------------------------------------------------------------- E1 Daken, E2 Zanshin/Counter

    [Fact]
    public void E1_Daken_IsGearPlusTrait()
    {
        Empty(Job.Nin, Job.War)[Stat.Daken].Should().Be(54);
    }

    [Fact]
    public void E2_SamZanshin_Is65_AndMnkCounter_Is22()
    {
        Empty(Job.Sam, Job.War)[Stat.Zanshin].Should().Be(65); // trait V 50 + gifts 2/2/3/3 + merits 5
        Empty(Job.Mnk, Job.War)[Stat.Counter].Should().Be(22); // trait with JP tiers; the gifts are those tiers
    }

    [Fact]
    public void E2_SamZanshin_PartialJobPoints_AddsOnlyReachedGifts()
    {
        var build = new CharacterBuild(Job.Sam, Job.War, 50, MeritSet.Capped(Job.Sam), JobPointSet.None.WithSpent(Job.Sam, 405));
        var s = StatCalculator.Compute(build, new GearSet(Game), BuffSelection.None);
        s[Stat.Zanshin].Should().Be(50 + 2 + 2 + 5);
    }

    // ---------------------------------------------------------------- E3 crit rate on ammo

    [Fact]
    public void E3_CritRateOnAmmo_CountsForBothHands_RangedWeaponCritDoesNot()
    {
        var baseGear = Gear((GearSlot.Main, "Heishi Shorinken R15"), (GearSlot.Sub, "Kunimitsu R30"));
        var before = Compute(Job.Nin, Job.War, baseGear);
        var withAmmo = Compute(Job.Nin, Job.War, baseGear.With(GearSlot.Ammo, Game.Items.Find("Yetshila +1", GearSlot.Ammo)));
        (withAmmo[Stat.CritRate] - before[Stat.CritRate]).Should().Be(2);
        (withAmmo[Stat.CritRateOffHand] - before[Stat.CritRateOffHand]).Should().Be(2);

        // Nobility (Best Roll) has Crit Rate 4 as a ranged weapon: it does not raise melee crit.
        var withBow = Compute(Job.Nin, Job.War, baseGear.With(GearSlot.Ranged, Game.Items.Find("Nobility (Best Roll)", GearSlot.Ranged)));
        withBow[Stat.CritRate].Should().Be(before[Stat.CritRate]);
        withBow[Stat.CritRateOffHand].Should().Be(before[Stat.CritRateOffHand]);
    }

    // ---------------------------------------------------------------- E4 traits

    [Fact]
    public void E4_SkillchainBonus_TraitPlusGift_UnderOneCap()
    {
        var s = Empty(Job.Sam, Job.War);
        s[Stat.SkillchainBonus].Should().Be(24); // SAM trait III (98) 16 + gift 8
    }

    [Fact]
    public void E4_Recycle_Refresh_Regen_Traits()
    {
        Empty(Job.Rng, Job.War)[Stat.Recycle].Should().Be(30);  // RNG III (50)
        Empty(Job.Cor, Job.War)[Stat.Recycle].Should().Be(38);  // COR III + JP tiers to VII (1900 JP)
        var smn = Empty(Job.Smn, Job.Whm);
        smn[Stat.Refresh].Should().Be(2);                       // SMN Auto Refresh II (90)
        smn[Stat.Regen].Should().Be(1);                         // WHM sub 59: Auto Regen I (25), II is 76
        Empty(Job.Run, Job.War)[Stat.Regen].Should().Be(3);     // RUN Auto Regen III (95)
    }

    // ---------------------------------------------------------------- E5 sub-job skill caps by rank

    [Fact]
    public void E5_SubSkillCap_RankF_AtLevel59_Is154()
    {
        // THF Shield is rank F with no Skill Caps column; BLM has no Shield skill of its own.
        Empty(Job.Blm, Job.Thf)[Stat.ShieldSkill].Should().Be(154);
        var ml0 = CharacterBuild.Capped(Job.Blm, Job.Thf) with { MasterLevel = 0 };
        StatCalculator.Compute(ml0, new GearSet(Game), BuffSelection.None)[Stat.ShieldSkill].Should().Be(114);
    }

    [Fact]
    public void E5_SubSkillCap_MagicSkill_UsesRankTable()
    {
        // RDM Enfeebling is A+ (424 at 99); at sub level 59 the A+ row gives 198. WAR has no magic.
        Empty(Job.War, Job.Rdm)[Stat.EnfeeblingMagicSkill].Should().Be(198);
    }

    // ---------------------------------------------------------------- E6 gifts and JP

    [Fact]
    public void E6_PldFlatCureGift_RngDoubleShot_CorTripleShot_AreNotAdded()
    {
        Empty(Job.Pld, Job.War)[Stat.CurePotency].Should().Be(0);
        Empty(Job.Rng, Job.War)[Stat.DoubleShot].Should().Be(0);
        Empty(Job.Cor, Job.War)[Stat.TripleShot].Should().Be(0);
        Empty(Job.Whm, Job.Sch)[Stat.CurePotency].Should().Be(23); // WHM percent gifts still count
    }

    // ---------------------------------------------------------------- E9 ranged skill types

    [Fact]
    public void E9_RangedWeaponWithoutSkillType_UsesBgWikiSkillType()
    {
        var nobility = Game.Items.Find("Nobility", GearSlot.Ranged)!;
        nobility.SkillType.Should().BeNull("ranged.json has no Skill Type for Nobility");
        nobility.WeaponSkill.Should().Be(Skill.Archery);

        var s = Compute(Job.Rng, Job.War, Gear((GearSlot.Ranged, "Nobility")));
        s[Stat.RangedSkill].Should().Be(s[Stat.ArcherySkill]);
        s[Stat.RangedSkill].Should().BeGreaterThan(0);
        s[Stat.RangedAccuracy].Should().BeGreaterThan(0);
        s[Stat.RangedAttack].Should().BeGreaterThan(0);
        s[Stat.DelayRanged].Should().Be(600);
    }

    [Fact]
    public void E9_InstrumentStaysWithoutRangedSkill()
    {
        var s = Compute(Job.Brd, Job.War, Gear((GearSlot.Ranged, "Gjallarhorn")));
        s[Stat.RangedSkill].Should().Be(0);
        s[Stat.RangedAccuracy].Should().Be(0);
    }

    // ---------------------------------------------------------------- M2 / M3

    [Fact]
    public void JobPointSet_WithCategory_RaisesSpentToCoverCost()
    {
        var jp = JobPointSet.None.WithCategory(Job.War, 0, 20);
        jp.Spent(Job.War).Should().Be(210);
        JobPointSet.None.Spent(Job.War).Should().Be(0);
        var act = () => jp.WithSpent(Job.War, 100);
        act.Should().Throw<ArgumentException>();
        JobPointSet.Capped(Job.War).Should().Be(JobPointSet.Capped(Job.War));
        JobPointSet.Capped(Job.War).GetHashCode().Should().Be(JobPointSet.Capped(Job.War).GetHashCode());
    }

    // ---------------------------------------------------------------- E12: hand-to-hand STR ratio 0.75

    [Fact]
    public void E12_HandToHandMain_Attack_UsesFloorStrTimes075()
    {
        // MNK/WAR, Godhands: STR 173, MainHandSkill 759, flat attack 66, Smite 38/256.
        // floor(173 × 0.75) = 129; pre = 8 + 759 + 129 + 66 = 962; Attack = floor(962 × 294 / 256) = floor(1104.8) = 1104
        // (was floor(1006 × 294 / 256) = 1155 with STR at 1.0).
        var s = Compute(Job.Mnk, Job.War, Gear((GearSlot.Main, "Godhands R15")));
        s[Stat.STR].Should().Be(173);
        s[Stat.Attack].Should().BeApproximately(1104, Tol);
    }

    [Fact]
    public void E12_UnarmedMnk_Attack_UsesFloorStrTimes075()
    {
        // Unarmed MNK/WAR: STR 173, skill 490, flat attack 66, Smite 38/256. floor(173 × 0.75) = 129;
        // pre = 8 + 490 + 129 + 66 = 693; Attack = floor(693 × 294 / 256) = floor(795.9) = 795 (was 846).
        var s = Empty(Job.Mnk, Job.War);
        s[Stat.STR].Should().Be(173);
        s[Stat.Attack].Should().BeApproximately(795, Tol);
    }
}
