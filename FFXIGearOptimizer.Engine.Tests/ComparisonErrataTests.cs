using AwesomeAssertions;
using FFXIGearOptimizer.Engine.Buffs;
using FFXIGearOptimizer.Engine.Spells;

namespace FFXIGearOptimizer.Engine.Tests;

/// <summary>Spec 01 errata E14–E17 (side-by-side check): RDM, BLM and NIN Group 2 merits and the NIN elemental ninjutsu job points.</summary>
public class ComparisonErrataTests
{
    private const double Tol = 1e-9;
    private static GameData Game => TestData.Game;

    private static PlayerStats Compute(CharacterBuild build, GearSet? gear = null) =>
        StatCalculator.Compute(build, gear ?? new GearSet(Game), BuffSelection.None);

    /// <summary>The capped build with every Group 2 item of the job moved to "other" (no stat effect).</summary>
    private static CharacterBuild WithoutGroup2(Job main, Job sub, params Merit[] items)
    {
        var build = CharacterBuild.Capped(main, sub);
        var merits = build.Merits;
        foreach (var m in items) merits = merits.With(m, 0);
        return build with { Merits = merits };
    }

    // ---------------------------------------------------------------- E14: RDM Group 2, per level

    [Fact]
    public void E14_CappedRdm_Group2_Gives25MagicAccuracyAnd25Accuracy()
    {
        // Merit Points rev 777664, RDM Group 2 "Magic Accuracy +5", "Accuracy +5" per level; capped = 5 levels each → +25 each.
        var capped = Compute(CharacterBuild.Capped(Job.Rdm, Job.Nin));
        var none = Compute(WithoutGroup2(Job.Rdm, Job.Nin, Merit.RdmMagicAccuracy, Merit.RdmAccuracy));
        (capped[Stat.MagicAccuracy] - none[Stat.MagicAccuracy]).Should().BeApproximately(25, Tol);
        (capped[Stat.Accuracy] - none[Stat.Accuracy]).Should().BeApproximately(25, Tol);
    }

    [Fact]
    public void E14_RdmGroup2_ScalesPerLevel_AndNeedsRdmMain()
    {
        // 3 levels of Accuracy → +15; 2 levels of Magic Accuracy → +10.
        var none = Compute(WithoutGroup2(Job.Rdm, Job.Nin, Merit.RdmMagicAccuracy, Merit.RdmAccuracy));
        var partial = WithoutGroup2(Job.Rdm, Job.Nin, Merit.RdmMagicAccuracy, Merit.RdmAccuracy);
        partial = partial with { Merits = partial.Merits.With(Merit.RdmAccuracy, 3).With(Merit.RdmMagicAccuracy, 2) };
        var s = Compute(partial);
        (s[Stat.Accuracy] - none[Stat.Accuracy]).Should().BeApproximately(15, Tol);
        (s[Stat.MagicAccuracy] - none[Stat.MagicAccuracy]).Should().BeApproximately(10, Tol);

        // A WAR main holding the RDM items gets nothing from them (Group merits need the main job).
        var war = CharacterBuild.Capped(Job.War, Job.Rdm);
        var warWith = war with { Merits = MeritSet.None.With(Merit.RdmAccuracy, 5).With(Merit.RdmMagicAccuracy, 5) };
        var warWithout = war with { Merits = MeritSet.None };
        Compute(warWith)[Stat.Accuracy].Should().BeApproximately(Compute(warWithout)[Stat.Accuracy], Tol);
        Compute(warWith)[Stat.MagicAccuracy].Should().BeApproximately(Compute(warWithout)[Stat.MagicAccuracy], Tol);
    }

    // ---------------------------------------------------------------- E15: BLM elemental magic accuracy merit

    [Fact]
    public void E15_CappedBlm_ElementalMagicAccuracyMerit25_NotInMagicAccuracy()
    {
        // BLM Group 2 "Elemental Magic Magic Accuracy, M.Acc +5" per level × 5 = 25, elemental magic only.
        var blm = Compute(CharacterBuild.Capped(Job.Blm, Job.Rdm));
        blm[Stat.ElementalMagicAccuracyMerit].Should().Be(25);
        var none = Compute(WithoutGroup2(Job.Blm, Job.Rdm, Merit.BlmElementalMagicAccuracy));
        none[Stat.ElementalMagicAccuracyMerit].Should().Be(0);
        blm[Stat.MagicAccuracy].Should().BeApproximately(none[Stat.MagicAccuracy], Tol, "only spells read it (spec 08 S7)");

        Compute(CharacterBuild.Capped(Job.Rdm, Job.Blm))[Stat.ElementalMagicAccuracyMerit].Should().Be(0, "BLM sub: no merit");
        Compute(CharacterBuild.Capped(Job.Sch, Job.Blm))[Stat.ElementalMagicAccuracyMerit].Should().Be(0);
    }

    // ---------------------------------------------------------------- E16: NIN Group 2

    [Fact]
    public void E16_CappedNin_NinjutsuMerits_25MagicAccuracy_20MagicAttack()
    {
        // Category:Ninjutsu rev 777033: Group 2 "magic attack by 4 and accuracy by 5" per level; 5 levels → +20 / +25.
        var nin = Compute(CharacterBuild.Capped(Job.Nin, Job.War));
        nin[Stat.NinjutsuMagicAccuracyMerit].Should().Be(25);
        nin[Stat.NinjutsuMagicAttack].Should().Be(20, "empty gear: the merit only");

        var none = Compute(WithoutGroup2(Job.Nin, Job.War, Merit.NinElementalNinjutsu));
        none[Stat.NinjutsuMagicAccuracyMerit].Should().Be(0);
        none[Stat.NinjutsuMagicAttack].Should().Be(0);
        nin[Stat.MagicAccuracy].Should().BeApproximately(none[Stat.MagicAccuracy], Tol, "ninjutsu only");
        nin[Stat.MagicAttackBonus].Should().BeApproximately(none[Stat.MagicAttackBonus], Tol, "ninjutsu only");

        var war = Compute(CharacterBuild.Capped(Job.War, Job.Nin));
        war[Stat.NinjutsuMagicAccuracyMerit].Should().Be(0);
        war[Stat.NinjutsuMagicAttack].Should().Be(0);
    }

    [Fact]
    public void E16_NinjutsuMagicAttack_AddsGearKeyToMerit()
    {
        // Hattori Tekko +3 carries "Ninjutsu Magic Attack"; the stat is G[Ninjutsu Magic Attack] + 20 for a capped NIN.
        var gear = new GearSet(Game);
        gear[GearSlot.Hands] = Game.Items.Find("Hattori Tekko +3", GearSlot.Hands);
        double g = gear[GearSlot.Hands]!.GetStat("Ninjutsu Magic Attack");
        g.Should().BePositive();
        Compute(CharacterBuild.Capped(Job.Nin, Job.War), gear)[Stat.NinjutsuMagicAttack].Should().Be(g + 20);
        Compute(CharacterBuild.Capped(Job.War, Job.Nin), gear)[Stat.NinjutsuMagicAttack].Should().Be(g);
    }

    // ---------------------------------------------------------------- E17: NIN elemental ninjutsu job points

    [Fact]
    public void E17_NinjutsuMagicDamageJp_TwoPerLevel_MainNinOnly()
    {
        // Ninja rev 697034 "Elemental Ninjutsu Effect … Increase magic damage by 2" per level: capped 20 levels → 40.
        var capped = CharacterBuild.Capped(Job.Nin, Job.War);
        var nin = Compute(capped);
        nin[Stat.NinjutsuMagicDamageJp].Should().Be(40);
        nin[Stat.MagicDamage].Should().Be(0, "elemental ninjutsu only, not general Magic Damage");

        // "Elemental Ninjutsu Effect" is NIN's 8th category (index 7) in job_gifts.json; level 7 → 14.
        var partial = capped with { JobPoints = JobPointSet.None.WithCategory(Job.Nin, 7, 7) };
        Compute(partial)[Stat.NinjutsuMagicDamageJp].Should().Be(14);
        // Another NIN category at 20 gives nothing here.
        Compute(capped with { JobPoints = JobPointSet.None.WithCategory(Job.Nin, 4, 20) })[Stat.NinjutsuMagicDamageJp].Should().Be(0);

        Compute(CharacterBuild.Capped(Job.War, Job.Nin))[Stat.NinjutsuMagicDamageJp].Should().Be(0);
    }

    // ---------------------------------------------------------------- spec 08 S7/S8 through SpellCaster.From

    [Fact]
    public void S7_S8_SpellCasterFrom_CarriesTheMeritAndJobPointTerms()
    {
        var gear = new GearSet(Game);
        var blmBuild = CharacterBuild.Capped(Job.Blm, Job.Rdm);
        var blm = SpellCaster.From(Compute(blmBuild), gear, blmBuild);
        blm.ElementalMagicAccuracyMerit.Should().Be(25);
        (blm.NinjutsuMagicAccuracyMerit, blm.NinjutsuMagicDamageJp, blm.NinjutsuMagicAttack).Should().Be((0, 0, 0));

        var ninBuild = CharacterBuild.Capped(Job.Nin, Job.War);
        var nin = SpellCaster.From(Compute(ninBuild), gear, ninBuild);
        nin.ElementalMagicAccuracyMerit.Should().Be(0);
        nin.NinjutsuMagicAccuracyMerit.Should().Be(25);
        nin.NinjutsuMagicDamageJp.Should().Be(40);
        nin.NinjutsuMagicAttack.Should().Be(20);
    }
}
