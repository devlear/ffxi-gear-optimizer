using AwesomeAssertions;
using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Spells;
using FFXIGearOptimizer.Core.Spells.Models;

namespace FFXIGearOptimizer.Tests.Spells;

/// <summary>
/// Casting time and recast of the selected spell (the hill climb's "Cast Time" and "Recast" goals), with the rules the
/// user confirmed: Fast Cast + the spell's casting-time gear capped at 80%; Celerity/Alacrity halve what is left past
/// the cap; recast is FC/2 + gear haste (25% cap) + magic haste (43.75% cap) + recast gear, capped at 80%.
/// </summary>
public class SpellTimingTests
{
    private static Spell Spell(string name, string skill, string magic, double cast, double recast) =>
        new() { Name = name, Type = SpellType.Other, Skill = skill, Magic = magic, CastTime = cast, Recast = recast };

    private static readonly Spell CureIv = Spell("Cure IV", "Healing Magic", "WhiteMagic", 2.5, 8);
    private static readonly Spell StoneVi = Spell("Stone VI", "Elemental Magic", "BlackMagic", 10.5, 60);
    private static readonly Spell Ballad = Spell("Mage's Ballad III", "Singing", "BardSong", 8, 24);
    private static readonly Spell UtsusemiNi = Spell("Utsusemi: Ni", "Ninjutsu", "Ninjutsu", 1.5, 45);
    private static readonly Spell DotonIchi = Spell("Doton: Ichi", "Ninjutsu", "Ninjutsu", 4, 30);

    private static Dictionary<string, double> Stats(params (string Key, double Value)[] stats) => stats.ToDictionary(s => s.Key, s => s.Value);

    [Fact]
    public void CastTime_AddsFastCastAndTheSpellsOwnGear()
    {
        var stats = Stats(("Fast Cast", 40), ("Cure Spellcasting Time%", -10), ("Healing Magic Spellcasting Time%", -5));

        SpellTiming.CastTime(stats, CureIv, null).Should().BeApproximately(2.5 * (1 - 0.55), 1e-9);
    }

    [Fact]
    public void CastTime_IgnoresAnotherSpellTypesGear()
    {
        var stats = Stats(("Fast Cast", 20), ("Cure Spellcasting Time%", -10), ("Song Spellcasting Time%", -15));

        SpellTiming.CastTime(stats, StoneVi, null).Should().BeApproximately(10.5 * 0.8, 1e-9);
    }

    [Fact]
    public void CastTime_CapsAt80Percent()
    {
        var stats = Stats(("Fast Cast", 80), ("Cure Spellcasting Time%", -10));

        SpellTiming.CastTime(stats, CureIv, null).Should().BeApproximately(0.5, 1e-9);
    }

    [Fact]
    public void Celerity_HalvesWhiteMagicPastTheCap_AndAlacrityBlackMagic()
    {
        var stats = Stats(("Fast Cast", 80));
        var celerity = new BuffState { Celerity = true };
        var alacrity = new BuffState { Alacrity = true };

        SpellTiming.CastTime(stats, CureIv, celerity).Should().BeApproximately(0.25, 1e-9);
        SpellTiming.CastTime(stats, StoneVi, celerity).Should().BeApproximately(2.1, 1e-9, "Celerity is white magic only");
        SpellTiming.CastTime(stats, StoneVi, alacrity).Should().BeApproximately(1.05, 1e-9);
    }

    [Fact]
    public void CastTime_UtsusemiGear_OnlyForUtsusemi()
    {
        var stats = Stats(("Utsusemi Spellcasting Time%", -14));

        SpellTiming.CastTime(stats, UtsusemiNi, null).Should().BeApproximately(1.5 * 0.86, 1e-9);
        SpellTiming.CastTime(stats, DotonIchi, null).Should().Be(4);
    }

    [Fact]
    public void Recast_HalfFastCast_PlusCappedHastes()
    {
        // FC 40 -> 20%, gear haste 26% -> capped 25%, magic haste 30%: 75% off an 8 s recast.
        var stats = Stats(("Fast Cast", 40), ("Gear Haste", 26 * 1.024), ("Magic Haste", 0.30));

        SpellTiming.Recast(stats, CureIv).Should().BeApproximately(2.0, 1e-9);
    }

    [Fact]
    public void Recast_CapsAt80Percent_AndMagicHasteAt43_75()
    {
        var stats = Stats(("Fast Cast", 80), ("Gear Haste", 300), ("Magic Haste", 0.6), ("Healing Magic Recast%", -10));

        SpellTiming.RecastReduction(stats, CureIv).Should().Be(80);
        SpellTiming.Recast(stats, CureIv).Should().BeApproximately(1.6, 1e-9);
        SpellTiming.RecastReduction(Stats(("Magic Haste", 0.6)), CureIv).Should().BeApproximately(43.75, 1e-9);
    }

    [Fact]
    public void Recast_SongSecondsComeOffTheBaseFirst()
    {
        var stats = Stats(("Song Recast (s)", -5), ("Fast Cast", 20));

        SpellTiming.Recast(stats, Ballad).Should().BeApproximately((24 - 5) * 0.9, 1e-9);
    }

    // Arts gear ("Arts: casting time -13%") counts under Light Arts or Dark Arts, for any spell; Grimoire gear
    // ("Grimoire: Spellcasting time -12%") for white magic under Light Arts and black magic under Dark Arts.
    private static readonly Dictionary<string, double> ScholarGear =
        Stats(("Fast Cast", 30), ("Arts: Spellcasting Time%", -13), ("Grimoire: Spellcasting Time%", -12));

    [Fact]
    public void CastTime_ArtsAndGrimoireGear_CountNothingWithoutArts()
    {
        SpellTiming.CastTime(ScholarGear, CureIv, new BuffState()).Should().BeApproximately(2.5 * 0.70, 1e-9);
        SpellTiming.CastTime(ScholarGear, StoneVi, null).Should().BeApproximately(10.5 * 0.70, 1e-9);
    }

    [Fact]
    public void CastTime_LightArts_ArtsForEverySpell_GrimoireForWhiteMagicOnly()
    {
        var light = new BuffState { LightArts = true };

        SpellTiming.CastTime(ScholarGear, CureIv, light).Should().BeApproximately(2.5 * (1 - 0.55), 1e-9);
        SpellTiming.CastTime(ScholarGear, StoneVi, light).Should().BeApproximately(10.5 * (1 - 0.43), 1e-9);
        SpellTiming.CastTimeReduction(ScholarGear, CureIv, light).Should().BeApproximately(55, 1e-9);
    }

    [Fact]
    public void CastTime_DarkArts_GrimoireForBlackMagicOnly()
    {
        var dark = new BuffState { DarkArts = true };

        SpellTiming.CastTime(ScholarGear, StoneVi, dark).Should().BeApproximately(10.5 * (1 - 0.55), 1e-9);
        SpellTiming.CastTime(ScholarGear, CureIv, dark).Should().BeApproximately(2.5 * (1 - 0.43), 1e-9);
    }

    [Fact]
    public void CastTime_ArtsAndGrimoire_StayUnderThe80PercentCap()
    {
        var stats = Stats(("Fast Cast", 70), ("Arts: Spellcasting Time%", -13), ("Grimoire: Spellcasting Time%", -12));
        var light = new BuffState { LightArts = true, Celerity = true };

        SpellTiming.CastTimeReduction(stats, CureIv, light).Should().Be(80);
        SpellTiming.CastTime(stats, CureIv, light).Should().BeApproximately(2.5 * 0.2 * 0.5, 1e-9, "Celerity still halves past the cap");
    }

    [Fact]
    public void AllCastTimeKeys_IncludeTheArtsAndGrimoireKeys() =>
        SpellTiming.AllCastTimeKeys.Should().Contain(["Arts: Spellcasting Time%", "Grimoire: Spellcasting Time%"]);

    [Fact]
    public void NoBaseTimes_ScoreZero()
    {
        var quickDraw = new Spell { Name = "Fire Shot", Type = SpellType.QuickDraw };

        SpellTiming.CastTime(Stats(("Fast Cast", 50)), quickDraw, null).Should().Be(0);
        SpellTiming.Recast(Stats(("Fast Cast", 50)), quickDraw).Should().Be(0);
    }
}
