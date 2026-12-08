using System.Text.Json;
using AwesomeAssertions;
using FFXIGearOptimizer.Engine;
using FFXIGearOptimizer.Engine.Buffs;

namespace FFXIGearOptimizer.Engine.Tests;

/// <summary>Spec 01 (player stats): every worked example in section 6, plus the extra tests in section 7.</summary>
public class PlayerStatsTests
{
    private const double Tol = 1e-9;
    private static GameData Game => TestData.Game;

    // ---------------------------------------------------------------- helpers

    private static Item I(string name)
    {
        var item = Game.Items.Find(name);
        item.Should().NotBeNull($"item '{name}' should be in the catalog");
        return item!;
    }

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

    private static void Expect(PlayerStats s, Stat stat, double value) =>
        s[stat].Should().BeApproximately(value, Tol, $"{stat}");

    private static void ExpectUncapped(PlayerStats s, Stat stat, double value) =>
        s.Uncapped(stat).Should().BeApproximately(value, Tol, $"Uncapped({stat})");

    private static void ExpectAttributes(PlayerStats s, int str, int dex, int vit, int agi, int @int, int mnd, int chr)
    {
        Expect(s, Stat.STR, str); Expect(s, Stat.DEX, dex); Expect(s, Stat.VIT, vit); Expect(s, Stat.AGI, agi);
        Expect(s, Stat.INT, @int); Expect(s, Stat.MND, mnd); Expect(s, Stat.CHR, chr);
    }

    private static GearSet SakpataDtSet() => Gear(
        (GearSlot.Main, "Chango R15"), (GearSlot.Sub, "Khonsu"),
        (GearSlot.Head, "Sakpata's Helm"), (GearSlot.Body, "Sakpata's Breastplate"), (GearSlot.Hands, "Sakpata's Gauntlets"),
        (GearSlot.Legs, "Sakpata's Cuisses"), (GearSlot.Feet, "Sakpata's Leggings"),
        (GearSlot.Ring1, "Defending Ring"), (GearSlot.Ring2, "Gelatinous Ring +1"), (GearSlot.Waist, "Sailfi Belt +1"));

    private static GearSet NinDualWieldSet() => Gear(
        (GearSlot.Main, "Heishi Shorinken R15"), (GearSlot.Sub, "Kunimitsu R30"),
        (GearSlot.Head, "Ryuo Somen +1 (Path A)"), (GearSlot.Body, "Hachiya Chainmail +3"), (GearSlot.Hands, "Malignance Gloves"),
        (GearSlot.Legs, "Hachiya Hakama +3"), (GearSlot.Feet, "Malignance Boots"),
        (GearSlot.Ear1, "Eabani Earring"), (GearSlot.Ear2, "Hattori Earring +1"), (GearSlot.Waist, "Reiki Yotai"));

    private static GearSet WarGreatAxeSet() => Gear(
        (GearSlot.Main, "Chango R15"), (GearSlot.Sub, "Utu Grip"), (GearSlot.Ammo, "Knobkierrie"),
        (GearSlot.Head, "Sakpata's Helm"), (GearSlot.Body, "Sakpata's Breastplate"),
        (GearSlot.Ear1, "Moonshade Earring"), (GearSlot.Ear2, "Thrud Earring"),
        (GearSlot.Ring1, "Niqmaddu Ring"), (GearSlot.Ring2, "Regal Ring"), (GearSlot.Waist, "Sailfi Belt +1"));

    private static GearSet BlmCasterSet() => Gear(
        (GearSlot.Main, "Bunzi's Rod R30"), (GearSlot.Sub, "Ammurapi Shield"), (GearSlot.Ammo, "Pemphredo Tathlum"),
        (GearSlot.Head, "Agwu's Cap R30"), (GearSlot.Body, "Agwu's Robe R30"), (GearSlot.Neck, "Sibyl Scarf"),
        (GearSlot.Ear1, "Malignance Earring"), (GearSlot.Ear2, "Regal Earring"), (GearSlot.Ring1, "Freke Ring"),
        (GearSlot.Waist, "Sacro Cord"));

    // ---------------------------------------------------------------- section 6 worked examples

    [Fact]
    public void Example_a_EmptySlots_WarSam_ChangoOnly()
    {
        var s = Compute(Job.War, Job.Sam, Gear((GearSlot.Main, "Chango R15")));

        ExpectAttributes(s, 174, 170, 167, 168, 158, 158, 162);
        Expect(s, Stat.GreatAxeSkill, 490); Expect(s, Stat.SwordSkill, 464); Expect(s, Stat.EvasionSkill, 439);
        Expect(s, Stat.ParryingSkill, 434); Expect(s, Stat.ShieldSkill, 444);
        Expect(s, Stat.MainHandSkill, 759);
        Expect(s, Stat.Accuracy, 876);
        Expect(s, Stat.Attack, 1254);
        Expect(s, Stat.AccuracyOffHand, 0); Expect(s, Stat.AttackOffHand, 0);
        Expect(s, Stat.RangedAccuracy, 0); Expect(s, Stat.RangedAttack, 0); Expect(s, Stat.RangedSkill, 0);
        Expect(s, Stat.Evasion, 535);
        Expect(s, Stat.Defense, 477);
        Expect(s, Stat.MagicAccuracy, 66);
        Expect(s, Stat.MagicAttackBonus, 0); Expect(s, Stat.MagicDefenseBonus, 0); Expect(s, Stat.MagicEvasion, 36);
        Expect(s, Stat.MagicDamage, 155);
        Expect(s, Stat.HP, 680); Expect(s, Stat.MP, 0);
        Expect(s, Stat.GearHaste, 0); Expect(s, Stat.HasteTotal, 0);
        Expect(s, Stat.DelayMain, 480); Expect(s, Stat.DelayOffHand, 0);
        Expect(s, Stat.StoreTP, 30);
        Expect(s, Stat.DoubleAttack, 33); Expect(s, Stat.TripleAttack, 0); Expect(s, Stat.QuadAttack, 0);
        Expect(s, Stat.CritRate, 20);
        Expect(s, Stat.CritDamage, 18);
        Expect(s, Stat.WeaponSkillDamage, 3);
        Expect(s, Stat.TPBonus, 500);
        Expect(s, Stat.MagicAccuracySkill, 228);
        Expect(s, Stat.DamageTaken, 0); Expect(s, Stat.PhysicalDamageTaken, 0); Expect(s, Stat.MagicDamageTaken, 0);
    }

    [Fact]
    public void Example_b1_TwoHandedWithGrip_GripCounts()
    {
        var s = Compute(Job.War, Job.Sam, Gear((GearSlot.Main, "Chango R15"), (GearSlot.Sub, "Utu Grip")));
        Expect(s, Stat.Accuracy, 906);
        Expect(s, Stat.Attack, 1290);
        Expect(s, Stat.TPBonus, 500);
        Expect(s, Stat.CritRate, 20);
    }

    [Fact]
    public void Example_b2_OneHandedWithShield_ShieldCountsAndFencerIsActive()
    {
        var s = Compute(Job.War, Job.Sam, Gear((GearSlot.Main, "Naegling"), (GearSlot.Sub, "Genmei Shield")));
        Expect(s, Stat.DEX, 185); Expect(s, Stat.INT, 173); Expect(s, Stat.MND, 173);
        Expect(s, Stat.MainHandSkill, 714);
        Expect(s, Stat.Accuracy, 871);
        Expect(s, Stat.Attack, 1046);
        Expect(s, Stat.TPBonus, 730);
        Expect(s, Stat.CritRate, 30);
        Expect(s, Stat.PhysicalDamageTaken, -10);
        Expect(s, Stat.ParryingSkill, 684);
        Expect(s, Stat.MagicAccuracySkill, 250);
        Expect(s, Stat.MagicAttackBonus, 16); Expect(s, Stat.MagicAccuracy, 76); Expect(s, Stat.MagicDamage, 217);
        Expect(s, Stat.DelayMain, 240);
    }

    [Fact]
    public void Example_b3_OneHandedWithGrip_GripIgnored()
    {
        var s = Compute(Job.War, Job.Sam, Gear((GearSlot.Main, "Naegling"), (GearSlot.Sub, "Utu Grip")));
        Expect(s, Stat.Accuracy, 856);
        Expect(s, Stat.Attack, 1031);
        Expect(s, Stat.TPBonus, 730);
        Expect(s, Stat.CritRate, 30);
    }

    [Fact]
    public void Example_b4_TwoHandedWithShield_ShieldIgnored()
    {
        var s = Compute(Job.War, Job.Sam, Gear((GearSlot.Main, "Chango R15"), (GearSlot.Sub, "Genmei Shield")));
        Expect(s, Stat.Accuracy, 876);
        Expect(s, Stat.Attack, 1254);
        Expect(s, Stat.PhysicalDamageTaken, 0);

        // Erratum E10: every output equals example (a).
        var a = Compute(Job.War, Job.Sam, Gear((GearSlot.Main, "Chango R15")));
        foreach (var stat in Enum.GetValues<Stat>())
        {
            s[stat].Should().BeApproximately(a[stat], Tol, $"{stat}");
            s.Uncapped(stat).Should().BeApproximately(a.Uncapped(stat), Tol, $"Uncapped({stat})");
        }
    }

    [Fact]
    public void Example_c1_PastTheCaps_SakpataDtStack()
    {
        var s = Compute(Job.War, Job.Sam, SakpataDtSet());

        ExpectAttributes(s, 350, 270, 359, 272, 247, 282, 284);
        Expect(s, Stat.GearHaste, 25); ExpectUncapped(s, Stat.GearHaste, 29);
        Expect(s, Stat.HasteTotal, 25); ExpectUncapped(s, Stat.HasteTotal, 29);
        Expect(s, Stat.DelayMain, 360); ExpectUncapped(s, Stat.DelayMain, 360);
        Expect(s, Stat.DamageTaken, -50); ExpectUncapped(s, Stat.DamageTaken, -56);
        Expect(s, Stat.PhysicalDamageTaken, -50); ExpectUncapped(s, Stat.PhysicalDamageTaken, -63);
        Expect(s, Stat.MagicDamageTaken, -50); ExpectUncapped(s, Stat.MagicDamageTaken, -55);
        Expect(s, Stat.StoreTP, 30); ExpectUncapped(s, Stat.StoreTP, 30);
        Expect(s, Stat.DoubleAttack, 63); ExpectUncapped(s, Stat.DoubleAttack, 63);
        Expect(s, Stat.TripleAttack, 2); ExpectUncapped(s, Stat.TripleAttack, 2);
        Expect(s, Stat.PDL, 30); ExpectUncapped(s, Stat.PDL, 30);
        Expect(s, Stat.Accuracy, 1181);
        Expect(s, Stat.Attack, 1723);
        Expect(s, Stat.Defense, 1564);
        Expect(s, Stat.Evasion, 925);
        Expect(s, Stat.HP, 1215);
        Expect(s, Stat.MagicEvasion, 710); Expect(s, Stat.MagicDefenseBonus, 39); Expect(s, Stat.MagicAccuracy, 296);
        Expect(s, Stat.FastCast, 8); Expect(s, Stat.SubtleBlow, 8); Expect(s, Stat.Enmity, -5);
        Expect(s, Stat.CritRate, 20); Expect(s, Stat.TPBonus, 500);
    }

    [Fact]
    public void Example_c2_PastTheCaps_WithMagicAndJobAbilityHaste()
    {
        var effects = new BuffEffects { MagicHaste1024 = 520, JobAbilityHaste1024 = 300 };
        var s = StatCalculator.Compute(CharacterBuild.Capped(Job.War, Job.Sam), SakpataDtSet(), effects);

        Expect(s, Stat.MagicHaste, 43.75); ExpectUncapped(s, Stat.MagicHaste, 50.78125);
        Expect(s, Stat.JobAbilityHaste, 25); ExpectUncapped(s, Stat.JobAbilityHaste, 29.296875);
        Expect(s, Stat.HasteTotal, 93.75); ExpectUncapped(s, Stat.HasteTotal, 109.078125);
        Expect(s, Stat.DelayMain, 96); ExpectUncapped(s, Stat.DelayMain, 30);
        Expect(s, Stat.DelayReduction, 0.80); ExpectUncapped(s, Stat.DelayReduction, 0.9375);
    }

    [Fact]
    public void Example_d_WarSam_GreatAxeTpSet()
    {
        var s = Compute(Job.War, Job.Sam, WarGreatAxeSet());

        ExpectAttributes(s, 279, 235, 279, 224, 201, 209, 209);
        Expect(s, Stat.Accuracy, 1039);
        Expect(s, Stat.Attack, 1581);
        Expect(s, Stat.RangedAttack, 0);
        Expect(s, Stat.Evasion, 700);
        Expect(s, Stat.Defense, 999);
        Expect(s, Stat.HP, 907);
        Expect(s, Stat.GearHaste, 15); Expect(s, Stat.DelayMain, 408);
        Expect(s, Stat.StoreTP, 30);
        Expect(s, Stat.DoubleAttack, 46); Expect(s, Stat.TripleAttack, 2); Expect(s, Stat.QuadAttack, 3);
        Expect(s, Stat.CritRate, 20); Expect(s, Stat.CritDamage, 18);
        Expect(s, Stat.WeaponSkillDamage, 12);
        Expect(s, Stat.TPBonus, 750);
        Expect(s, Stat.PDL, 13);
        Expect(s, Stat.DamageTaken, -17); Expect(s, Stat.PhysicalDamageTaken, -17); Expect(s, Stat.MagicDamageTaken, -17);
        Expect(s, Stat.MagicAccuracy, 146); Expect(s, Stat.MagicEvasion, 298); Expect(s, Stat.MagicDefenseBonus, 17);
        Expect(s, Stat.SubtleBlowII, 5); Expect(s, Stat.SubtleBlowTotal, 5);
        Expect(s, Stat.FastCast, 8);
        Expect(s, Stat.MP, 0);
    }

    [Fact]
    public void Example_e_NinWar_DualWield()
    {
        var s = Compute(Job.Nin, Job.War, NinDualWieldSet());

        ExpectAttributes(s, 318, 347, 286, 346, 260, 282, 284);
        Expect(s, Stat.KatanaSkill, 501);
        Expect(s, Stat.MainHandSkill, 770); Expect(s, Stat.OffHandSkill, 749);
        Expect(s, Stat.Accuracy, 1378);
        Expect(s, Stat.AccuracyOffHand, 1359);
        Expect(s, Stat.Attack, 1251);
        Expect(s, Stat.AttackOffHand, 1071);
        Expect(s, Stat.GearHaste, 25); ExpectUncapped(s, Stat.GearHaste, 26);
        Expect(s, Stat.DualWield, 70); ExpectUncapped(s, Stat.DualWield, 70);
        Expect(s, Stat.DelayMain, 51.075); ExpectUncapped(s, Stat.DelayMain, 51.075);
        Expect(s, Stat.DelayOffHand, 51.075);
        Expect(s, Stat.DelayReduction, 0.775); ExpectUncapped(s, Stat.DelayReduction, 0.775);
        Expect(s, Stat.StoreTP, 57);
        Expect(s, Stat.DoubleAttack, 12);
        Expect(s, Stat.SubtleBlow, 50); ExpectUncapped(s, Stat.SubtleBlow, 50);
        Expect(s, Stat.CritRate, 18); Expect(s, Stat.CritRateOffHand, 18);
        Expect(s, Stat.WeaponSkillDamage, 10);
        Expect(s, Stat.TPBonus, 500);
        Expect(s, Stat.PDL, 14);
        Expect(s, Stat.DamageTaken, -9); Expect(s, Stat.PhysicalDamageTaken, -9); Expect(s, Stat.MagicDamageTaken, -9);
        Expect(s, Stat.Evasion, 1121);
        Expect(s, Stat.Defense, 745);
        Expect(s, Stat.HP, 856); Expect(s, Stat.MP, 0);
        Expect(s, Stat.MagicAccuracy, 248); Expect(s, Stat.MagicAttackBonus, 48);
        Expect(s, Stat.MagicEvasion, 525); Expect(s, Stat.MagicDefenseBonus, 20);
        Expect(s, Stat.MagicDamage, 403);
        Expect(s, Stat.MagicBurstDamage, 17);
        Expect(s, Stat.MagicAccuracySkill, 242);
        Expect(s, Stat.ThrowingSkill, 501); Expect(s, Stat.NinjutsuSkill, 519); Expect(s, Stat.ParryingSkill, 483);
        Expect(s, Stat.Enmity, -8);
        Expect(s, Stat.Daken, 59); // erratum E1: gear 5 + NIN trait 54

        Expect(s, Stat.RangedAccuracy, 0);
    }

    [Fact]
    public void Example_f_BlmRdm_Caster()
    {
        var s = Compute(Job.Blm, Job.Rdm, BlmCasterSet());

        ExpectAttributes(s, 218, 222, 188, 192, 332, 281, 235);
        Expect(s, Stat.MagicAttackBonus, 358);
        Expect(s, Stat.MagicAccuracy, 291);
        Expect(s, Stat.MagicDamage, 356);
        Expect(s, Stat.MagicBurstDamage, 83); ExpectUncapped(s, Stat.MagicBurstDamage, 83);
        Expect(s, Stat.FastCast, 37);
        Expect(s, Stat.MagicDefenseBonus, 41);
        Expect(s, Stat.MagicEvasion, 272);
        Expect(s, Stat.ElementalMagicSkill, 526); Expect(s, Stat.DarkMagicSkill, 519);
        Expect(s, Stat.ClubSkill, 444); Expect(s, Stat.EvasionSkill, 366);
        Expect(s, Stat.MagicAccuracySkill, 255);
        Expect(s, Stat.HP, 599); Expect(s, Stat.MP, 437);
        Expect(s, Stat.MainHandSkill, 686);
        Expect(s, Stat.Accuracy, 948);
        Expect(s, Stat.Attack, 912);
        Expect(s, Stat.Evasion, 600);
        Expect(s, Stat.Defense, 684);
        Expect(s, Stat.GearHaste, 9); Expect(s, Stat.DelayMain, 196.56);
        Expect(s, Stat.Enmity, -21);
        Expect(s, Stat.CritRate, 10); Expect(s, Stat.TPBonus, 0);
    }

    [Fact]
    public void Example_g1_SetBonus_TwoAdhemarPieces()
    {
        var s = Compute(Job.Nin, Job.War, Gear(
            (GearSlot.Main, "Heishi Shorinken R15"),
            (GearSlot.Head, "Adhemar Bonnet +1 (Path B)"), (GearSlot.Body, "Adhemar Jacket +1 (Path A)")));
        Expect(s, Stat.CritRate, 19);
        Expect(s, Stat.TripleAttack, 8);
        Expect(s, Stat.DualWield, 41);
        Expect(s, Stat.CritDamage, 6);
        Expect(s, Stat.TPBonus, 800);
    }

    [Fact]
    public void Example_g2_SetBonus_OnePieceGivesNoTier()
    {
        var s = Compute(Job.Nin, Job.War, Gear(
            (GearSlot.Main, "Heishi Shorinken R15"), (GearSlot.Head, "Adhemar Bonnet +1 (Path B)")));
        Expect(s, Stat.CritRate, 15);
        Expect(s, Stat.TripleAttack, 4);
        Expect(s, Stat.DualWield, 35);
        Expect(s, Stat.CritDamage, 6);
        Expect(s, Stat.TPBonus, 800);
    }

    [Fact]
    public void Example_g3_SetBonus_MainJobNotInSetJobs()
    {
        var s = Compute(Job.War, Job.Nin, Gear(
            (GearSlot.Main, "Heishi Shorinken R15"),
            (GearSlot.Head, "Adhemar Bonnet +1 (Path B)"), (GearSlot.Body, "Adhemar Jacket +1 (Path A)")));
        Expect(s, Stat.CritRate, 30);
        Expect(s, Stat.TripleAttack, 8);
        Expect(s, Stat.DualWield, 31);
        Expect(s, Stat.CritDamage, 24);
        Expect(s, Stat.TPBonus, 1230);
    }

    // ---------------------------------------------------------------- (a) slot pairing rules

    [Fact]
    public void Pairing_OneHandedWithWeaponInSub_WithoutDualWield_SubIgnored()
    {
        // WAR/SAM has no Dual Wield trait: Kunimitsu in Sub contributes nothing, Fencer stays active.
        var alone = Compute(Job.War, Job.Sam, Gear((GearSlot.Main, "Naegling")));
        var withSub = Compute(Job.War, Job.Sam, Gear((GearSlot.Main, "Naegling"), (GearSlot.Sub, "Kunimitsu R30")));
        foreach (var stat in Enum.GetValues<Stat>())
            withSub[stat].Should().BeApproximately(alone[stat], Tol, $"{stat}");
        Expect(withSub, Stat.OffHandSkill, 0);
        Expect(withSub, Stat.DelayOffHand, 0);
        Expect(withSub, Stat.TPBonus, 730);
    }

    [Fact]
    public void Pairing_OneHandedWithWeaponInSub_WithDualWield_SubCounts()
    {
        // WAR/NIN: NIN sub 59 gives Dual Wield III (25), so Kunimitsu counts (DEX 15, Accuracy 55, Attack 75 ...).
        var alone = Compute(Job.War, Job.Nin, Gear((GearSlot.Main, "Naegling")));
        var dw = Compute(Job.War, Job.Nin, Gear((GearSlot.Main, "Naegling"), (GearSlot.Sub, "Kunimitsu R30")));
        (dw[Stat.DEX] - alone[Stat.DEX]).Should().Be(15);
        Expect(dw, Stat.DualWield, 25);
        dw[Stat.OffHandSkill].Should().BeGreaterThan(0);
        dw[Stat.AttackOffHand].Should().BeGreaterThan(0);
        // Fencer is off while dual wielding: Naegling has no TP Bonus of its own.
        Expect(dw, Stat.TPBonus, 0);
        Expect(alone, Stat.TPBonus, 730);
    }

    [Fact]
    public void Pairing_HandToHandIgnoresSub_AndUsesHandToHandDelay()
    {
        var bare = Compute(Job.War, Job.Sam, Gear((GearSlot.Main, "Karambit")));
        var withGrip = Compute(Job.War, Job.Sam, Gear((GearSlot.Main, "Karambit"), (GearSlot.Sub, "Utu Grip")));
        Expect(withGrip, Stat.Accuracy, bare[Stat.Accuracy]);
        Expect(withGrip, Stat.Attack, bare[Stat.Attack]);
        // WAR has no Martial Arts: 480 + Karambit 96.
        Expect(bare, Stat.DelayMain, 576);
    }

    [Fact]
    public void Pairing_EmptyGear_IsUnarmedHandToHand()
    {
        var s = Compute(Job.War, Job.Sam, new GearSet(Game));
        // WAR Hand-to-Hand 334 + 50 + 16 = 400; Attack = floor((8 + 400 + floor(174 * 0.75) + 35 + 70) * 307 / 256)
        // = floor(643 * 307 / 256) = floor(771.1) (erratum E12)
        Expect(s, Stat.MainHandSkill, 400);
        Expect(s, Stat.Attack, 771);
        Expect(s, Stat.DelayMain, 480);
        Expect(s, Stat.TPBonus, 0);
        Expect(s, Stat.CritRate, 20);
    }

    // ---------------------------------------------------------------- (b) sub job level and sub-job traits

    [Fact]
    public void SubJob_MasterLevel0_IsLevel49_MasterLevel50_IsLevel59()
    {
        var gear = Gear((GearSlot.Main, "Chango R15"));
        var capped = CharacterBuild.Capped(Job.War, Job.Sam);
        var ml0 = capped with { MasterLevel = 0 };

        var s50 = StatCalculator.Compute(capped, gear, BuffSelection.None);
        var s0 = StatCalculator.Compute(ml0, gear, BuffSelection.None);

        // SAM Store TP: tier II at 30, III at 50, so 15 at sub 49 and 20 at sub 59 (plus Chango's 10).
        Expect(s0, Stat.StoreTP, 25);
        Expect(s50, Stat.StoreTP, 30);
        // Sub-job skill the main job lacks: SAM Great Katana cap 150 at 49, 198 at 59 (Skill Caps/Samurai).
        Expect(s0, Stat.GreatKatanaSkill, 150);
        Expect(s50, Stat.GreatKatanaSkill, 198);
        // Master level adds to attributes and main-job skill caps.
        Expect(s0, Stat.STR, 97 + 12 + 15);
        Expect(s0, Stat.GreatAxeSkill, 424 + 16);
        Expect(s0, Stat.HP, 150 + 180);
    }

    [Fact]
    public void SubJob_TraitsFollowSubLevel_NotMainLevel_AndIgnoreJobPointTiers()
    {
        // SAM sub at 59 gets Store TP III (20), not SAM's level-99 tier V (30).
        var s = Compute(Job.War, Job.Sam, new GearSet(Game));
        Expect(s, Stat.StoreTP, 20);
        // WAR as sub: Double Attack II (level 50) = 12, never the job point tiers (WAR main gets 28).
        var nin = Compute(Job.Nin, Job.War, new GearSet(Game));
        Expect(nin, Stat.DoubleAttack, 12);
        var war = Compute(Job.War, Job.Nin, new GearSet(Game));
        Expect(war, Stat.DoubleAttack, 33);
        // Highest tier wins, never added: NIN Max HP Boost V 240 vs WAR sub II 60.
        Expect(nin, Stat.HP, 150 + 350 + 240);
    }

    [Fact]
    public void SubJob_DualWieldFromSub_UsesSubLevelTier()
    {
        // NIN sub at 49 (ML 0): Dual Wield III at 45 = 25; WAR has none of its own.
        var build = CharacterBuild.Capped(Job.War, Job.Nin) with { MasterLevel = 0 };
        var s = StatCalculator.Compute(build, new GearSet(Game), BuffSelection.None);
        Expect(s, Stat.DualWield, 25);
    }

    // ---------------------------------------------------------------- (c) past the caps

    [Fact]
    public void Caps_StoreTP_HasNoCap_UncappedEqualsValue()
    {
        var s = Compute(Job.Nin, Job.War, NinDualWieldSet());
        s[Stat.StoreTP].Should().Be(s.Uncapped(Stat.StoreTP));
    }

    [Fact]
    public void Caps_CappedValueUsed_UncappedKeepsRawTotal()
    {
        var s = Compute(Job.War, Job.Sam, SakpataDtSet());
        s[Stat.GearHaste].Should().BeLessThan(s.Uncapped(Stat.GearHaste));
        s[Stat.HasteTotal].Should().BeLessThan(s.Uncapped(Stat.HasteTotal));
        s[Stat.DamageTaken].Should().BeGreaterThan(s.Uncapped(Stat.DamageTaken));
        s[Stat.PhysicalDamageTaken].Should().BeGreaterThan(s.Uncapped(Stat.PhysicalDamageTaken));
    }

    [Fact]
    public void Uncapped_EqualsValue_ForEveryStatWithoutACap()
    {
        var capped = new HashSet<Stat>
        {
            Stat.GearHaste, Stat.MagicHaste, Stat.JobAbilityHaste, Stat.HasteTotal, Stat.DualWield,
            Stat.DelayMain, Stat.DelayOffHand, Stat.DelayReduction, Stat.CritDamage,
            Stat.DamageTaken, Stat.PhysicalDamageTaken, Stat.MagicDamageTaken, Stat.BreathDamageTaken,
            Stat.SubtleBlow, Stat.SubtleBlowII, Stat.SubtleBlowTotal, Stat.Enmity, Stat.FastCast,
            Stat.SkillchainBonus, Stat.MagicBurstDamage,
        };
        var sheets = new[]
        {
            Compute(Job.War, Job.Sam, SakpataDtSet()),
            Compute(Job.Nin, Job.War, NinDualWieldSet()),
            Compute(Job.Blm, Job.Rdm, BlmCasterSet()),
            Compute(Job.War, Job.Sam, WarGreatAxeSet()),
        };
        foreach (var s in sheets)
            foreach (var stat in Enum.GetValues<Stat>())
                if (!capped.Contains(stat))
                    s.Uncapped(stat).Should().Be(s[stat], $"{stat} has no cap");
    }

    // ---------------------------------------------------------------- buffs seam

    [Fact]
    public void BuffSelectionNone_EqualsBuffFreeEffects()
    {
        var build = CharacterBuild.Capped(Job.Nin, Job.War);
        var gear = NinDualWieldSet();
        var a = StatCalculator.Compute(build, gear, BuffSelection.None);
        var b = StatCalculator.Compute(build, gear, BuffEffects.None);
        foreach (var stat in Enum.GetValues<Stat>())
        {
            a[stat].Should().Be(b[stat], $"{stat}");
            a.Uncapped(stat).Should().Be(b.Uncapped(stat), $"Uncapped({stat})");
        }
    }

    // ---------------------------------------------------------------- catalog

    [Fact]
    public void Catalog_Duplicates_FollowFileOrderAndKeyCount()
    {
        var utu = I("Utu Grip");
        utu.SourceFile.Should().Be("grip.json");
        Game.Items.Find("Utu Grip", GearSlot.Sub)!.SourceFile.Should().Be("grip.json");
        Game.Items.Find("Utu Grip", GearSlot.Head).Should().BeNull();

        var stikini = I("Stikini Ring +1");
        stikini.Raw.ContainsKey("Refresh").Should().BeTrue("the entry with more stat keys wins");

        Game.Items.Find("no such item").Should().BeNull();
        Game.Items.Find("chango r15")!.Name2.Should().Be("Chango R15");
        // Neo Animator is in ammo.json and ranged.json; Find(name, slot) searches only that slot's files.
        Game.Items.Find("Seki Shuriken", GearSlot.Ammo)!.SourceFile.Should().Be("ammo.json");
        Game.Items.Find("Seki Shuriken", GearSlot.Ranged)!.SourceFile.Should().Be("ranged.json");
    }

    [Fact]
    public void Catalog_DoesNotReapplyGearOverrides()
    {
        var overrides = JsonDocument.Parse(File.ReadAllText(Path.Combine(TestData.GearDataDirectory, "gear_overrides.json")));
        var fileCache = new Dictionary<string, JsonElement>();
        int checkedItems = 0, differsFromFilePlusOverride = 0;

        foreach (var ov in overrides.RootElement.EnumerateArray())
        {
            if (!ov.TryGetProperty("Name", out var nameEl) || nameEl.ValueKind != JsonValueKind.String) continue;
            var item = Game.Items.Find(nameEl.GetString()!);
            if (item is null || !ov.TryGetProperty("Stats", out var stats)) continue;

            if (!fileCache.TryGetValue(item.SourceFile, out var file))
                fileCache[item.SourceFile] = file =
                    JsonDocument.Parse(File.ReadAllText(Path.Combine(TestData.GearDataDirectory, item.SourceFile))).RootElement;
            var source = file[item.SourceIndex];

            foreach (var stat in stats.EnumerateObject())
            {
                if (stat.Value.ValueKind != JsonValueKind.Number) continue;
                double fileValue = source.TryGetProperty(stat.Name, out var fv) && fv.ValueKind == JsonValueKind.Number ? fv.GetDouble() : 0;
                double loaded = item.GetStat(stat.Name);
                loaded.Should().Be(fileValue, $"{item.Name2}.{stat.Name} must be the item file's value");
                if (stat.Value.GetDouble() != 0 && loaded != fileValue + stat.Value.GetDouble()) differsFromFilePlusOverride++;
            }
            checkedItems++;
        }
        checkedItems.Should().BeGreaterThan(1000);
        differsFromFilePlusOverride.Should().BeGreaterThan(0);
    }

    [Fact]
    public void SetsWithEmptyTiers_ContributeNothingAndDoNotThrow()
    {
        // Sakpata is in no tiered set; the Pummeler +3 armour is in S01-war with empty Tiers.
        var s = Compute(Job.War, Job.Sam, Gear((GearSlot.Head, "Pummeler's Mask +3"), (GearSlot.Body, "Pummeler's Lorica +3")));
        s[Stat.Accuracy].Should().BeGreaterThan(0);
    }

    // ---------------------------------------------------------------- invalid input

    [Fact]
    public void Invalid_MasterLevel51_Throws()
    {
        var act = () => new CharacterBuild(Job.War, Job.Sam, 51, MeritSet.Capped(Job.War), JobPointSet.Capped(Job.War));
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Invalid_SubEqualsMain_Throws()
    {
        var act = () => CharacterBuild.Capped(Job.War, Job.War);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Invalid_BodyItemInHead_Throws()
    {
        var gear = new GearSet(Game);
        var act = () => gear[GearSlot.Head] = I("Sakpata's Breastplate");
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Invalid_MainHandOnlyItemInSub_Throws()
    {
        var gear = new GearSet(Game);
        var act = () => gear[GearSlot.Sub] = I("Crocea Mors R25C");
        act.Should().Throw<ArgumentException>();
        var act2 = () => gear[GearSlot.Main] = I("Barfawc (sub)");
        act2.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Invalid_MeritOverLimit_Throws()
    {
        var act = () => MeritSet.None.With(Merit.STR, 16);
        act.Should().Throw<ArgumentException>();
        var act2 = () => MeritSet.None.With(Merit.HP, 15).With(Merit.MP, 15).With(Merit.CriticalHitRate, 5)
            .With(Merit.EnemyCriticalHitRate, 5).With(Merit.Enmity, 1);
        act2.Should().Throw<ArgumentException>("the Other category holds 10 levels");
    }

    // ---------------------------------------------------------------- hot path

    [Fact]
    public void Compute_AllocatesOnlyTheResult()
    {
        var build = CharacterBuild.Capped(Job.Nin, Job.War);
        var gear = NinDualWieldSet();
        StatCalculator.Compute(build, gear, BuffSelection.None); // warm the build cache and JIT

        int statCount = Enum.GetValues<Stat>().Length;
        long oneResult = 24 + (24 + statCount * 2 * 8); // PlayerStats object + its double[]

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++)
            StatCalculator.Compute(build, gear, BuffSelection.None);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        allocated.Should().BeLessThanOrEqualTo(1000 * oneResult);
    }
}
