using AwesomeAssertions;
using FFXIGearOptimizer.Engine;
using FFXIGearOptimizer.Engine.Buffs;

namespace FFXIGearOptimizer.Engine.Tests;

/// <summary>Spec 02 (buffs): every worked example in section 6, the stacking rules of section 4 and validation (§2.8).</summary>
public class BuffTests
{
    private static readonly Lazy<BuffResolver> LazyResolver = new(() =>
        new BuffResolver(BuffData.Load(Path.Combine(TestData.RebuiltDataDirectory, "buffs.json"))));

    private static BuffResolver Resolver => LazyResolver.Value;
    private static GameData Game => TestData.Game;

    private static BuffEffects Resolve(BuffSelection s) => Resolver.Resolve(s);

    private static decimal Flat(BuffEffects e, BuffStat stat) => e.Flat.TryGetValue(stat, out var v) ? v : 0m;
    private static decimal Pct(BuffEffects e, BuffStat stat) => e.Percent.TryGetValue(stat, out var v) ? v : 0m;

    private static IEnumerable<FoodPercent> Foods(BuffEffects e, BuffStat stat) => e.FoodPercents.Where(f => f.Stat == stat);

    private static int Apply(BuffEffects e, int x0, BuffStat flat, BuffStat? pct = null, decimal multiplier = 1m) =>
        BuffMath.ApplyToStat(x0, (int)Flat(e, flat), pct is { } p ? Pct(e, p) : 0m, multiplier, Foods(e, flat));

    // ---------------------------------------------------------------- 6.1 two songs of one type

    [Fact]
    public void Example_6_1_TwoMinuets_MarcatoOnOne()
    {
        var sel = new BuffSelection
        {
            Songs =
            [
                new SongBuff(SongId.ValorMinuetV, 8, SongEnhancer.Marcato, 5, 20),
                new SongBuff(SongId.ValorMinuetIV, 8, SongEnhancer.None, 5, 20),
            ],
        };
        var e = Resolve(sel);
        Flat(e, BuffStat.AttackFlat).Should().Be(598);
        Flat(e, BuffStat.RangedAttackFlat).Should().Be(598);
        Apply(e, 1250, BuffStat.AttackFlat, BuffStat.AttackPct).Should().Be(1848);

        // The two songs separately: 372 and 226.
        Flat(Resolve(new BuffSelection { Songs = [new SongBuff(SongId.ValorMinuetV, 8, SongEnhancer.Marcato)] }), BuffStat.AttackFlat).Should().Be(372);
        Flat(Resolve(new BuffSelection { Songs = [new SongBuff(SongId.ValorMinuetIV, 8)] }), BuffStat.AttackFlat).Should().Be(226);
    }

    // ---------------------------------------------------------------- 6.2 roll and bubble on one stat

    [Fact]
    public void Example_6_2_ChaosRoll_And_IndiFury_Add()
    {
        var sel = new BuffSelection
        {
            Rolls = [new RollBuff(RollId.ChaosRoll, 11, RollBonus: 7, JobBonus: true)],
            Geomancy = [new GeoBuff(GeoSpell.Fury, GeoSource.Indi, 10)],
        };
        var e = Resolve(sel);
        Pct(e, BuffStat.AttackPct).Should().Be(1.24590625m);
        Pct(e, BuffStat.RangedAttackPct).Should().Be(1.24590625m);
        BuffMath.ApplyToStat(1400, 100, Pct(e, BuffStat.AttackPct), 1m, []).Should().Be(3368);

        Pct(Resolve(new BuffSelection { Rolls = sel.Rolls }), BuffStat.AttackPct).Should().Be(644m / 1024m);
        Pct(Resolve(new BuffSelection { Geomancy = sel.Geomancy }), BuffStat.AttackPct).Should().Be(0.617m);
    }

    // ---------------------------------------------------------------- 6.3 food + song on accuracy

    [Fact]
    public void Example_6_3_Madrigal_HuntersRoll_GrapeDaifuku()
    {
        var sel = new BuffSelection
        {
            Songs = [new SongBuff(SongId.BladeMadrigal, 3, MeritLevels: 5)],
            Rolls = [new RollBuff(RollId.HuntersRoll, 11)],
            Food = "Grape Daifuku",
        };
        var e = Resolve(sel);
        Flat(e, BuffStat.AccuracyFlat).Should().Be(83 + 50);
        Flat(e, BuffStat.RangedAccuracyFlat).Should().Be(50); // Madrigal is melee only
        Flat(e, BuffStat.STR).Should().Be(2);
        Apply(e, 1150, BuffStat.AccuracyFlat).Should().Be(1363);

        Flat(Resolve(new BuffSelection { Songs = sel.Songs }), BuffStat.AccuracyFlat).Should().Be(83);
    }

    // ---------------------------------------------------------------- 6.4 haste

    [Fact]
    public void Example_6_4_HasteFromManySources_RawPerCategory()
    {
        var sel = new BuffSelection
        {
            Haste = HasteSpell.HasteII,
            Songs = [new SongBuff(SongId.VictoryMarch, 8), new SongBuff(SongId.AdvancingMarch, 8)],
            Geomancy = [new GeoBuff(GeoSpell.Haste, GeoSource.Geo, 10)],
            JobAbilities =
            [
                new JobAbilityBuff(JobAbility.Hasso),
                new JobAbilityBuff(JobAbility.HasteSamba, MeritLevels: 5),
                new JobAbilityBuff(JobAbility.LastResort),
                new JobAbilityBuff(JobAbility.DesperateBlows, MeritLevels: 5),
            ],
        };
        var e = Resolve(sel);
        // Erratum §4 item 10: BuffEffects reports each category raw; StatCalculator caps.
        e.MagicHaste1024.Should().Be(307 + 293 + 194 + 418);
        e.JobAbilityHaste1024.Should().Be(102 + 101 + 256);
        e.HassoRequiresTwoHanded.Should().BeTrue();

        Resolve(new BuffSelection { Geomancy = sel.Geomancy }).MagicHaste1024.Should().Be(418);

        // StatCalculator applies the caps (448 and 256 /1024) — a two-handed main keeps Hasso.
        var s = StatCalculator.Compute(CharacterBuild.Capped(Job.War, Job.Sam), TwoHandedGear(), sel);
        s[Stat.MagicHaste].Should().Be(448 * 100.0 / 1024);
        s.Uncapped(Stat.MagicHaste).Should().Be(1212 * 100.0 / 1024);
        s[Stat.JobAbilityHaste].Should().Be(25);
        s.Uncapped(Stat.JobAbilityHaste).Should().Be(459 * 100.0 / 1024);
    }

    [Fact]
    public void Example_6_4_UnderTheCap_NoClamp()
    {
        var e = Resolve(new BuffSelection { Haste = HasteSpell.Haste, Songs = [new SongBuff(SongId.AdvancingMarch)] });
        e.MagicHaste1024.Should().Be(258);
        var s = StatCalculator.Compute(CharacterBuild.Capped(Job.War, Job.Sam), TwoHandedGear(),
            new BuffSelection { Haste = HasteSpell.Haste, Songs = [new SongBuff(SongId.AdvancingMarch)] });
        s[Stat.MagicHaste].Should().Be(258 * 100.0 / 1024);
    }

    // ---------------------------------------------------------------- 6.5 Crooked Cards, job bonus, busts

    [Fact]
    public void Example_6_5_CrookedCards_JobBonus_Busts_LevelPenalty()
    {
        var hunter = Resolve(new BuffSelection { Rolls = [new RollBuff(RollId.HuntersRoll, 11, RollBonus: 7, CrookedCards: true, JobBonus: true)] });
        Flat(hunter, BuffStat.AccuracyFlat).Should().Be(120);
        Flat(hunter, BuffStat.RangedAccuracyFlat).Should().Be(120);

        var chaos = Resolve(new BuffSelection { Rolls = [new RollBuff(RollId.ChaosRoll, 11, RollBonus: 8, CrookedCards: true, JobBonus: true)] });
        Pct(chaos, BuffStat.AttackPct).Should().Be(811m / 1024m);

        var sam = Resolve(new BuffSelection { Rolls = [new RollBuff(RollId.SamuraiRoll, 1, Busted: true, RollBonus: 7, CrookedCards: true, JobBonus: true)] });
        Flat(sam, BuffStat.StoreTP).Should().Be(-12);

        var wiz = Resolve(new BuffSelection { Rolls = [new RollBuff(RollId.WizardsRoll, 11, CorsairLevel: 49)] });
        Flat(wiz, BuffStat.MagicAttackBonus).Should().Be(14);
    }

    // ---------------------------------------------------------------- 6.6 geomancy enhancers, same bubble twice

    [Fact]
    public void Example_6_6_GeomancyEnhancers_And_SameBubbleTwice()
    {
        decimal Fury(params GeoBuff[] g) => Pct(Resolve(new BuffSelection { Geomancy = g }), BuffStat.AttackPct);

        var geo = new GeoBuff(GeoSpell.Fury, GeoSource.Geo, 10, GeoEnhancer.BlazeAndEcliptic);
        var indi = new GeoBuff(GeoSpell.Fury, GeoSource.Indi, 10, GeoEnhancer.Bolster);
        Fury(geo).Should().Be(1.079m);
        Fury(indi).Should().Be(1.234m);
        Fury(geo, indi).Should().Be(1.234m);
        Fury(indi, geo).Should().Be(1.234m);
        Fury(new GeoBuff(GeoSpell.Fury, GeoSource.EntrustedIndi, 10)).Should().Be(0.347m);
        Fury(new GeoBuff(GeoSpell.Fury, GeoSource.Geo, 3, GeoEnhancer.BlazeOfGlory)).Should().Be(0.642m);
    }

    // ---------------------------------------------------------------- 6.7 warrior abilities

    [Fact]
    public void Example_6_7_BerserkWarcry_AttackRangedAttackDefense()
    {
        var e = Resolve(new BuffSelection { JobAbilities = [new JobAbilityBuff(JobAbility.Berserk), new JobAbilityBuff(JobAbility.Warcry)] });
        Flat(e, BuffStat.AttackFlat).Should().Be(100);
        Flat(e, BuffStat.RangedAttackFlat).Should().Be(0);
        Pct(e, BuffStat.AttackPct).Should().Be(118m / 256m);
        Pct(e, BuffStat.RangedAttackPct).Should().Be(118m / 256m);
        Pct(e, BuffStat.DefensePct).Should().Be(-0.25m);

        Apply(e, 1000, BuffStat.AttackFlat, BuffStat.AttackPct).Should().Be(1607);
        Apply(e, 900, BuffStat.RangedAttackFlat, BuffStat.RangedAttackPct).Should().Be(1314);
        BuffMath.ApplyToStat(800, (int)Flat(e, BuffStat.DefenseFlat), Pct(e, BuffStat.DefensePct), 1m, []).Should().Be(600);

        var sub = Resolve(new BuffSelection
        {
            JobAbilities = [new JobAbilityBuff(JobAbility.Berserk), new JobAbilityBuff(JobAbility.Warcry, Level: 49, JobPointLevels: 0)],
        });
        Pct(sub, BuffStat.AttackPct).Should().Be(106m / 256m);
        Apply(sub, 1000, BuffStat.AttackFlat, BuffStat.AttackPct).Should().Be(1470);
    }

    // ---------------------------------------------------------------- 6.8 one base stat from many sources

    [Fact]
    public void Example_6_8_StrFromManySources()
    {
        var sel = StrSelection();
        Flat(Resolve(sel), BuffStat.STR).Should().Be(127);
        Flat(Resolve(new BuffSelection { Songs = sel.Songs }), BuffStat.STR).Should().Be(48);
        Flat(Resolve(new BuffSelection { Storm = sel.Storm }), BuffStat.STR).Should().Be(7);
        Flat(Resolve(new BuffSelection { Geomancy = sel.Geomancy }), BuffStat.STR).Should().Be(45);
    }

    [Fact]
    public void Example_6_8_ThroughStatCalculator_StrAndAttackRiseBy127()
    {
        var build = CharacterBuild.Capped(Job.Blm, Job.Rdm); // no Smite: Attack rises 1:1 with STR
        var gear = OneHandedGear();
        var a = StatCalculator.Compute(build, gear, BuffSelection.None);
        // Grape Daifuku adds Attack +10% (cap 50) on top; remove the food to see STR alone.
        var sel = StrSelection();
        var noFood = new BuffSelection { Songs = sel.Songs, Boost = sel.Boost, Gain = sel.Gain, Storm = sel.Storm, Geomancy = sel.Geomancy };
        var b = StatCalculator.Compute(build, gear, noFood);
        (b[Stat.STR] - a[Stat.STR]).Should().Be(125);
        (b[Stat.Attack] - a[Stat.Attack]).Should().Be(125);

        var c = StatCalculator.Compute(build, gear, sel);
        (c[Stat.STR] - a[Stat.STR]).Should().Be(127);
        double atkB = a[Stat.Attack] + 127;
        c[Stat.Attack].Should().Be(atkB + Math.Min(Math.Floor(atkB * 0.10), 50));
    }

    private static BuffSelection StrSelection() => new()
    {
        Songs = [new SongBuff(SongId.HerculeanEtude, 9, SongEnhancer.SoulVoice)],
        Boost = new StatBoost(BaseStat.STR, 25),
        Gain = new StatBoost(BaseStat.STR, 20),
        Storm = new StormBuff(Element.Fire, 5),
        Geomancy = [new GeoBuff(GeoSpell.STR, GeoSource.Indi, 10)],
        Food = "Grape Daifuku",
    };

    // ---------------------------------------------------------------- 6.9 defense

    [Fact]
    public void Example_6_9_Defense_Minne_Gallants_Barrier_Counterstance_MisoRamen()
    {
        var e = Resolve(new BuffSelection
        {
            Songs = [new SongBuff(SongId.KnightsMinneV, 9, SongEnhancer.Marcato, 5, 20)],
            Rolls = [new RollBuff(RollId.GallantsRoll, 11, JobBonus: true)],
            Geomancy = [new GeoBuff(GeoSpell.Barrier, GeoSource.Indi, 0)],
            JobAbilities = [new JobAbilityBuff(JobAbility.Counterstance)],
            Food = "Miso Ramen",
        });
        Flat(e, BuffStat.DefenseFlat).Should().Be(625);
        Pct(e, BuffStat.DefensePct).Should().Be(0.2495625m);
        Flat(e, BuffStat.Counter).Should().Be(45);
        Apply(e, 700, BuffStat.DefenseFlat, BuffStat.DefensePct).Should().Be(1787);
    }

    // ---------------------------------------------------------------- §4 stacking

    [Fact]
    public void Stacking_SameSongTwice_OnlyHigherApplies()
    {
        var e = Resolve(new BuffSelection
        {
            Songs = [new SongBuff(SongId.ValorMinuetV, 0), new SongBuff(SongId.ValorMinuetV, 8, SongEnhancer.Marcato)],
        });
        Flat(e, BuffStat.AttackFlat).Should().Be(372);

        var march = Resolve(new BuffSelection { Songs = [new SongBuff(SongId.VictoryMarch, 8), new SongBuff(SongId.VictoryMarch, 0)] });
        march.MagicHaste1024.Should().Be(293);
    }

    [Fact]
    public void Stacking_TwoMarches_DifferentSongs_BothApply()
    {
        Resolve(new BuffSelection { Songs = [new SongBuff(SongId.VictoryMarch, 8), new SongBuff(SongId.AdvancingMarch, 8)] })
            .MagicHaste1024.Should().Be(293 + 194);
    }

    [Fact]
    public void Stacking_SameRollTwice_OnlyHigherApplies()
    {
        var e = Resolve(new BuffSelection
        {
            Rolls = [new RollBuff(RollId.ChaosRoll, 3), new RollBuff(RollId.ChaosRoll, 11, RollBonus: 8, JobBonus: true)],
        });
        Pct(e, BuffStat.AttackPct).Should().Be(676m / 1024m);
    }

    [Fact]
    public void Stacking_RollAndBubbleOnFlatStat_BothAdd()
    {
        var e = Resolve(new BuffSelection
        {
            Rolls = [new RollBuff(RollId.HuntersRoll, 11)],
            Geomancy = [new GeoBuff(GeoSpell.Precision, GeoSource.Geo, 10)],
        });
        Flat(e, BuffStat.AccuracyFlat).Should().Be(50 + 100);
        Flat(e, BuffStat.RangedAccuracyFlat).Should().Be(50 + 100);

        var eva = Resolve(new BuffSelection { Rolls = [new RollBuff(RollId.NinjaRoll, 4)], Geomancy = [new GeoBuff(GeoSpell.Voidance, GeoSource.Indi)] });
        Flat(eva, BuffStat.EvasionFlat).Should().Be(40 + 65);
    }

    [Fact]
    public void Stacking_FoodPercentUsesValueIncludingSong()
    {
        // Sword Madrigal +0 (45 + 5 merits = 50); Grape Daifuku Accuracy +10% (cap 80) on B = 500 + 50 = 550 → +55.
        var e = Resolve(new BuffSelection { Songs = [new SongBuff(SongId.SwordMadrigal)], Food = "Grape Daifuku" });
        Apply(e, 500, BuffStat.AccuracyFlat).Should().Be(550 + 55);
        // Without the song the food gives +50.
        Apply(Resolve(new BuffSelection { Food = "Grape Daifuku" }), 500, BuffStat.AccuracyFlat).Should().Be(550);
    }

    [Fact]
    public void Stacking_FoodPercentIsBeforePercentBuffs()
    {
        // B = 1000; Berserk (k=5) 89/256 → floor(1000 × 345/256) = 1347; food Attack 10% of B (cap 50) = +50.
        var e = Resolve(new BuffSelection { JobAbilities = [new JobAbilityBuff(JobAbility.Berserk, JobPointLevels: 0)], Food = "Grape Daifuku" });
        Apply(e, 1000, BuffStat.AttackFlat, BuffStat.AttackPct).Should().Be(1347 + 50);
    }

    [Fact]
    public void Stacking_BoostAndGain_SameStatLargerOnly_DifferentStatsBoth()
    {
        Flat(Resolve(new BuffSelection { Boost = new StatBoost(BaseStat.DEX, 10), Gain = new StatBoost(BaseStat.DEX, 22) }), BuffStat.DEX).Should().Be(22);
        var both = Resolve(new BuffSelection { Boost = new StatBoost(BaseStat.DEX, 10), Gain = new StatBoost(BaseStat.STR, 22) });
        Flat(both, BuffStat.DEX).Should().Be(10);
        Flat(both, BuffStat.STR).Should().Be(22);
    }

    [Fact]
    public void Stacking_VoidstormGivesAllSevenStats()
    {
        var e = Resolve(new BuffSelection { Storm = new StormBuff(Element.Dark, 4) });
        foreach (var s in new[] { BuffStat.STR, BuffStat.DEX, BuffStat.VIT, BuffStat.AGI, BuffStat.INT, BuffStat.MND, BuffStat.CHR })
            Flat(e, s).Should().Be(3);
        Flat(Resolve(new BuffSelection { Storm = new StormBuff(Element.Fire, 0) }), BuffStat.STR).Should().Be(0);
    }

    [Fact]
    public void Stacking_HonorMarch_SongPlusTable_AllThreeEffects()
    {
        var e = Resolve(new BuffSelection { Songs = [new SongBuff(SongId.HonorMarch, 2, SongEnhancer.SoulVoice)] });
        e.MagicHaste1024.Should().Be(300);
        Flat(e, BuffStat.AttackFlat).Should().Be(400);
        Flat(e, BuffStat.RangedAttackFlat).Should().Be(400);
        Flat(e, BuffStat.AccuracyFlat).Should().Be(100);
        Flat(e, BuffStat.RangedAccuracyFlat).Should().Be(100);
    }

    [Fact]
    public void Blitzers_IsCappedAt15()
    {
        Resolve(new BuffSelection { Rolls = [new RollBuff(RollId.BlitzersRoll, 11, RollBonus: 8, JobBonus: true)] })
            .MeleeDelayReductionPct.Should().Be(15);
    }

    [Fact]
    public void SaberDance_SuppressesTrait_MightyStrikesFlag_VelocityShotMultipliers()
    {
        var e = Resolve(new BuffSelection
        {
            JobAbilities = [new JobAbilityBuff(JobAbility.SaberDance), new JobAbilityBuff(JobAbility.MightyStrikes), new JobAbilityBuff(JobAbility.VelocityShot)],
        });
        e.SuppressDoubleAttackTrait.Should().BeTrue();
        e.AllMeleeHitsCritical.Should().BeTrue();
        Flat(e, BuffStat.DoubleAttack).Should().Be(50);
        e.MeleeAttackMultiplier.Should().Be(0.85m);
        e.RangedAttackMultiplier.Should().Be(1.15m);
        Flat(e, BuffStat.RangedAttackFlat).Should().Be(40);
    }

    // ---------------------------------------------------------------- StatCalculator integration

    [Fact]
    public void BuffSelectionNone_GivesBuffFreeSheet()
    {
        var build = CharacterBuild.Capped(Job.War, Job.Sam);
        var gear = TwoHandedGear();
        var a = StatCalculator.Compute(build, gear, BuffSelection.None);
        var b = StatCalculator.Compute(build, gear, new BuffSelection());
        foreach (var stat in Enum.GetValues<Stat>())
        {
            b[stat].Should().Be(a[stat], $"{stat}");
            b.Uncapped(stat).Should().Be(a.Uncapped(stat), $"Uncapped({stat})");
        }
        BuffEffects.None.Flat.Should().BeEmpty();
        BuffEffects.None.MeleeAttackMultiplier.Should().Be(1m);
    }

    [Fact]
    public void StatCalculator_AccuracyFromSongRollAndFood_MatchesBuffMath()
    {
        var build = CharacterBuild.Capped(Job.War, Job.Sam);
        var gear = TwoHandedGear();
        var a = StatCalculator.Compute(build, gear, BuffSelection.None);
        var sel = new BuffSelection
        {
            Songs = [new SongBuff(SongId.BladeMadrigal, 3)],
            Rolls = [new RollBuff(RollId.HuntersRoll, 11)],
            Food = "Rolanberry Daifuku", // DEX +2 changes Accuracy through spec 01 too
        };
        var s = StatCalculator.Compute(build, gear, sel);
        double x0 = a[Stat.Accuracy] + Math.Floor((a[Stat.DEX] + 2) * 0.75) - Math.Floor(a[Stat.DEX] * 0.75);
        double b = x0 + 133;
        s[Stat.Accuracy].Should().Be(b + Math.Min(Math.Floor(b * 0.10), 80));
        s[Stat.MagicAccuracy].Should().Be(a[Stat.MagicAccuracy] + 50);
    }

    [Fact]
    public void StatCalculator_WarriorAbilities_AttackAndDefense()
    {
        var build = CharacterBuild.Capped(Job.War, Job.Sam);
        var gear = TwoHandedGear();
        var a = StatCalculator.Compute(build, gear, BuffSelection.None);
        var sel = new BuffSelection { JobAbilities = [new JobAbilityBuff(JobAbility.Berserk), new JobAbilityBuff(JobAbility.Warcry)] };
        var s = StatCalculator.Compute(build, gear, sel);
        s[Stat.Attack].Should().Be(Math.Floor((a[Stat.Attack] + 100) * (1 + 118.0 / 256)));
        s[Stat.Defense].Should().Be(Math.Floor(a[Stat.Defense] * 0.75));
    }

    [Fact]
    public void Hasso_AppliesOnlyWithTwoHandedMain()
    {
        var build = CharacterBuild.Capped(Job.Sam, Job.War);
        var sel = new BuffSelection { JobAbilities = [new JobAbilityBuff(JobAbility.Hasso)] }; // STR 14 + 20, Acc +10, JA haste 102
        var twoH = TwoHandedGear();
        var a2 = StatCalculator.Compute(build, twoH, BuffSelection.None);
        var b2 = StatCalculator.Compute(build, twoH, sel);
        (b2[Stat.STR] - a2[Stat.STR]).Should().Be(34);
        b2.Uncapped(Stat.JobAbilityHaste).Should().Be(102 * 100.0 / 1024);

        var oneH = OneHandedGear();
        var a1 = StatCalculator.Compute(build, oneH, BuffSelection.None);
        var b1 = StatCalculator.Compute(build, oneH, sel);
        foreach (var stat in Enum.GetValues<Stat>())
            b1[stat].Should().Be(a1[stat], $"{stat}");
    }

    [Fact]
    public void SaberDance_DropsDoubleAttackTrait_KeepsGear()
    {
        var build = CharacterBuild.Capped(Job.War, Job.Dnc);
        var gear = TwoHandedGear();
        var a = StatCalculator.Compute(build, gear, BuffSelection.None);
        var s = StatCalculator.Compute(build, gear, new BuffSelection { JobAbilities = [new JobAbilityBuff(JobAbility.SaberDance, Level: 49, JobPointLevels: 0)] });
        s[Stat.DoubleAttack].Should().BeLessThan(a[Stat.DoubleAttack] + 50);
        s[Stat.DoubleAttack].Should().BeGreaterThanOrEqualTo(50);
    }

    // ---------------------------------------------------------------- §2.8 validation

    [Fact]
    public void Invalid_BerserkWithDefender_Throws() =>
        Invalid(new BuffSelection { JobAbilities = [new JobAbilityBuff(JobAbility.Berserk), new JobAbilityBuff(JobAbility.Defender)] });

    [Fact]
    public void Invalid_WarcryWithBloodRage_Throws() =>
        Invalid(new BuffSelection { JobAbilities = [new JobAbilityBuff(JobAbility.Warcry), new JobAbilityBuff(JobAbility.BloodRage)] });

    [Fact]
    public void Invalid_MoreThan12SongsAndRolls_Throws()
    {
        var songs = Enum.GetValues<SongId>().Take(10).Select(s => new SongBuff(s)).ToArray();
        Invalid(new BuffSelection { Songs = songs, Rolls = [new RollBuff(RollId.ChaosRoll, 1), new RollBuff(RollId.SamuraiRoll, 1), new RollBuff(RollId.HuntersRoll, 1)] });
        Resolve(new BuffSelection { Songs = songs, Rolls = [new RollBuff(RollId.ChaosRoll, 1), new RollBuff(RollId.SamuraiRoll, 1)] });
    }

    [Fact]
    public void Invalid_OutOfRangeAndUnknownInputs_Throw()
    {
        Invalid(new BuffSelection { Songs = [new SongBuff(SongId.HonorMarch, 5)] });
        Invalid(new BuffSelection { Songs = [new SongBuff(SongId.ValorMinuetV, 9)] });
        Invalid(new BuffSelection { Rolls = [new RollBuff(RollId.ChaosRoll, 12)] });
        Invalid(new BuffSelection { Rolls = [new RollBuff(RollId.ChaosRoll, 5, RollBonus: 9)] });
        Invalid(new BuffSelection { Geomancy = [new GeoBuff(GeoSpell.Fury, GeoSource.Geo, 11)] });
        Invalid(new BuffSelection { Geomancy = [new GeoBuff(GeoSpell.Fury, GeoSource.EntrustedIndi, 0, GeoEnhancer.Bolster)] });
        Invalid(new BuffSelection { Geomancy = [new GeoBuff(GeoSpell.Fury, GeoSource.Indi, 0, GeoEnhancer.BlazeOfGlory)] });
        Invalid(new BuffSelection { Storm = new StormBuff(Element.Fire, 2) });
        Invalid(new BuffSelection { Boost = new StatBoost(BaseStat.STR, 26) });
        Invalid(new BuffSelection { Food = "Not A Food" });
        Invalid(new BuffSelection { JobAbilities = [new JobAbilityBuff(JobAbility.Warcry, Level: 49)] }); // JP needs main job
        Invalid(new BuffSelection { JobAbilities = [new JobAbilityBuff(JobAbility.Innin, Level: 49, JobPointLevels: 0)] });
    }

    private static void Invalid(BuffSelection s)
    {
        var act = () => Resolve(s);
        act.Should().Throw<ArgumentException>();
    }

    // ---------------------------------------------------------------- fix round 1 (errata B1–B5, review minors)

    [Fact]
    public void B1_B9_FortyThreeSongIds_AllInData()
    {
        Enum.GetValues<SongId>().Should().HaveCount(43); // erratum B9: Aria of Passion makes 43
        foreach (var id in Enum.GetValues<SongId>())
            Resolve(new BuffSelection { Songs = [new SongBuff(id)] }); // every id resolves from buffs.json
    }

    [Fact]
    public void B2_SameRollTwice_StrongerWins_NegativeIsBetterForChoral()
    {
        // Choral II = −42, XI = −50: the more negative is stronger, in either order.
        decimal Sird(params RollBuff[] r) => Flat(Resolve(new BuffSelection { Rolls = r }), BuffStat.SpellInterruptionPct);
        Sird(new RollBuff(RollId.ChoralRoll, 2), new RollBuff(RollId.ChoralRoll, 11)).Should().Be(-50);
        Sird(new RollBuff(RollId.ChoralRoll, 11), new RollBuff(RollId.ChoralRoll, 2)).Should().Be(-50);
        // Choral bust (+25) loses to any normal Choral value.
        Sird(new RollBuff(RollId.ChoralRoll, 1, Busted: true), new RollBuff(RollId.ChoralRoll, 1)).Should().Be(-8);
        // Positive-is-better rolls still keep the higher value.
        Flat(Resolve(new BuffSelection { Rolls = [new RollBuff(RollId.SamuraiRoll, 11), new RollBuff(RollId.SamuraiRoll, 1, Busted: true)] }),
            BuffStat.StoreTP).Should().Be(40);
    }

    [Fact]
    public void B3_DiabolicEye_HpNotApplied_ReportedAsHpPercent()
    {
        var build = CharacterBuild.Capped(Job.Drk, Job.Sam);
        var gear = TwoHandedGear();
        var a = StatCalculator.Compute(build, gear, BuffSelection.None);
        var s = StatCalculator.Compute(build, gear, new BuffSelection { JobAbilities = [new JobAbilityBuff(JobAbility.DiabolicEye, MeritLevels: 5)] });
        s[Stat.HP].Should().Be(a[Stat.HP]);
        s[Stat.HPPercent].Should().Be(a[Stat.HPPercent] - 15);
        s[Stat.Accuracy].Should().Be(a[Stat.Accuracy] + 40);
    }

    [Fact]
    public void B4_FoodEnmity_ReportedNotApplied_TripleAttackIsFlatRate()
    {
        var dorado = Resolve(new BuffSelection { Food = "Dorado Sushi" });
        Flat(dorado, BuffStat.Enmity).Should().Be(4);
        var build = CharacterBuild.Capped(Job.War, Job.Sam);
        var gear = TwoHandedGear();
        var a = StatCalculator.Compute(build, gear, BuffSelection.None);
        var s = StatCalculator.Compute(build, gear, new BuffSelection { Food = "Dorado Sushi" });
        s[Stat.Enmity].Should().Be(a[Stat.Enmity]);
        s.Uncapped(Stat.Enmity).Should().Be(a.Uncapped(Stat.Enmity));

        var steak = Resolve(new BuffSelection { Food = "Behemoth Steak" });
        Flat(steak, BuffStat.TripleAttack).Should().Be(1);
        steak.FoodPercents.Should().NotContain(f => f.Stat == BuffStat.TripleAttack);
        StatCalculator.Compute(build, gear, new BuffSelection { Food = "Behemoth Steak" })[Stat.TripleAttack].Should().Be(a[Stat.TripleAttack] + 1);
    }

    [Fact]
    public void B5_SameJobAbilityTwice_Throws_DiabolicEyeZeroMerits_Throws()
    {
        Invalid(new BuffSelection { JobAbilities = [new JobAbilityBuff(JobAbility.Warcry), new JobAbilityBuff(JobAbility.Warcry, Level: 49, JobPointLevels: 0)] });
        Invalid(new BuffSelection { JobAbilities = [new JobAbilityBuff(JobAbility.Hasso), new JobAbilityBuff(JobAbility.Hasso)] });
        Invalid(new BuffSelection { JobAbilities = [new JobAbilityBuff(JobAbility.DiabolicEye, MeritLevels: 0)] });
    }

    [Fact]
    public void B5_DifferentJobAbilitiesOnOneStat_Add()
    {
        // Aggressor 25 + 20 JP, Souleater 25, Diabolic Eye 20 + 5 × 4 → Accuracy +110.
        var e = Resolve(new BuffSelection
        {
            JobAbilities = [new JobAbilityBuff(JobAbility.Aggressor), new JobAbilityBuff(JobAbility.Souleater), new JobAbilityBuff(JobAbility.DiabolicEye)],
        });
        Flat(e, BuffStat.AccuracyFlat).Should().Be(45 + 25 + 40);
        Flat(e, BuffStat.HPPct).Should().Be(-15);
    }

    [Fact]
    public void M5_EffectsDictionariesAreReadOnly()
    {
        var e = Resolve(new BuffSelection { Songs = [new SongBuff(SongId.ValorMinuetV)] });
        (e.Flat is Dictionary<BuffStat, int>).Should().BeFalse();
        (e.Percent is Dictionary<BuffStat, decimal>).Should().BeFalse();
    }

    // ---------------------------------------------------------------- fix round 2 (errata B6, B7)

    [Fact]
    public void B6_FoodHpMpPercent_GoToHpMpPercent_NotApplied_FlatStillAdds()
    {
        var build = CharacterBuild.Capped(Job.Pld, Job.War); // PLD has MP
        var gear = TwoHandedGear();
        var a = StatCalculator.Compute(build, gear, BuffSelection.None);

        // Egg Sandwich: HP +10% (cap 100), no flat HP.
        var egg = StatCalculator.Compute(build, gear, new BuffSelection { Food = "Egg Sandwich" });
        egg[Stat.HP].Should().Be(a[Stat.HP]);
        egg[Stat.HPPercent].Should().Be(a[Stat.HPPercent] + 10);

        // Cotton Candy: MP +10% (no cap).
        var candy = StatCalculator.Compute(build, gear, new BuffSelection { Food = "Cotton Candy" });
        candy[Stat.MP].Should().Be(a[Stat.MP]);
        candy[Stat.MPPercent].Should().Be(a[Stat.MPPercent] + 10);

        // Grape Daifuku: flat HP +20 still adds to HP.
        StatCalculator.Compute(build, gear, new BuffSelection { Food = "Grape Daifuku" })[Stat.HP].Should().Be(a[Stat.HP] + 20);
    }

    [Fact]
    public void B7_FocusCritRate_KeptExact()
    {
        var sel = new BuffSelection { JobAbilities = [new JobAbilityBuff(JobAbility.Focus, Level: 53, JobPointLevels: 0)] };
        var e = Resolve(sel);
        Flat(e, BuffStat.CriticalHitRate).Should().Be(10.8m);
        Flat(e, BuffStat.AccuracyFlat).Should().Be(54);
        Flat(Resolve(new BuffSelection { JobAbilities = [new JobAbilityBuff(JobAbility.Focus)] }), BuffStat.CriticalHitRate).Should().Be(20m);

        var build = CharacterBuild.Capped(Job.War, Job.Mnk);
        var gear = TwoHandedGear();
        var a = StatCalculator.Compute(build, gear, BuffSelection.None);
        StatCalculator.Compute(build, gear, sel)[Stat.CritRate].Should().BeApproximately(a[Stat.CritRate] + 10.8, 1e-9);
    }

    // ---------------------------------------------------------------- gear helpers

    private static GearSet TwoHandedGear()
    {
        var gear = new GearSet(Game);
        gear[GearSlot.Main] = Game.Items.Find("Chango R15", GearSlot.Main);
        return gear;
    }

    private static GearSet OneHandedGear()
    {
        var gear = new GearSet(Game);
        gear[GearSlot.Main] = Game.Items.Find("Heishi Shorinken R15", GearSlot.Main);
        return gear;
    }

    // ---------------------------------------------------------------- erratum B9: Aria of Passion

    [Fact]
    public void B9_AriaOfPassion_SongPlus2_Pdl15_6_Exact()
    {
        Flat(Resolve(new BuffSelection { Songs = [new SongBuff(SongId.AriaOfPassion, 2)] }), BuffStat.PDL).Should().Be(15.6m);
    }

    [Fact]
    public void B9_AriaOfPassion_Marcato_Pdl23_4_NotFloored()
    {
        Flat(Resolve(new BuffSelection { Songs = [new SongBuff(SongId.AriaOfPassion, 2, SongEnhancer.Marcato)] }), BuffStat.PDL)
            .Should().Be(23.4m);
    }

    [Theory]
    [InlineData(0, "13")]
    [InlineData(1, "14.3")]
    [InlineData(3, "16.9")]
    [InlineData(4, "18.2")]
    [InlineData(5, "19.5")]
    [InlineData(6, "20.8")]
    [InlineData(7, "22.1")]
    public void B9_AriaOfPassion_PageTable_TenPercentPerSongPlus(int songBonus, string pdl)
    {
        Flat(Resolve(new BuffSelection { Songs = [new SongBuff(SongId.AriaOfPassion, songBonus)] }), BuffStat.PDL)
            .Should().Be(decimal.Parse(pdl, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void B9_AriaOfPassion_SoulVoice_Doubles_Exact()
    {
        Flat(Resolve(new BuffSelection { Songs = [new SongBuff(SongId.AriaOfPassion, 3, SongEnhancer.SoulVoice)] }), BuffStat.PDL)
            .Should().Be(33.8m);
    }

    [Fact]
    public void B9_AriaOfPassion_SongBonusAbove7_IsError()
    {
        Invalid(new BuffSelection { Songs = [new SongBuff(SongId.AriaOfPassion, 8)] });
    }

    [Fact]
    public void B9_AriaOfPassion_NoMeritsOrJobPoints()
    {
        Flat(Resolve(new BuffSelection { Songs = [new SongBuff(SongId.AriaOfPassion, 2, MeritLevels: 5, JobPointLevels: 20)] }), BuffStat.PDL)
            .Should().Be(15.6m);
    }

    [Fact]
    public void B9_AriaOfPassion_AddsToPlayerPdl_LikeGearPdl()
    {
        var build = CharacterBuild.Capped(Job.War, Job.Sam);
        var none = StatCalculator.Compute(build, new GearSet(Game), BuffSelection.None)[Stat.PDL];
        var aria = StatCalculator.Compute(build, new GearSet(Game),
            new BuffSelection { Songs = [new SongBuff(SongId.AriaOfPassion, 2)] })[Stat.PDL];
        ((decimal)(aria - none)).Should().BeApproximately(15.6m, 1e-9m);
    }
}
