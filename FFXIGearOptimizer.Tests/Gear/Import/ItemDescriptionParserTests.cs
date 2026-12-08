using AwesomeAssertions;
using FFXIGearOptimizer.Core.Gear.Import;

namespace FFXIGearOptimizer.Tests.Gear.Import;

public class ItemDescriptionParserTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(".")]
    public void Parse_EmptyInput_ReturnsEmpty(string? description)
    {
        var result = ItemDescriptionParser.Parse(description);

        result.Stats.Should().BeEmpty();
        result.Unquantified.Should().BeEmpty();
    }

    [Fact]
    public void Parse_TheophanyMitts3()
    {
        // Theophany Mitts +3 (Armor2DatExport.xml)
        const string description =
            "DEF:103 HP+43 MP+83 STR+21\nDEX+38 VIT+35 AGI+15\nINT+29 MND+48 CHR+29\nMagic Accuracy+48\n" +
            "Evasion+42 Magic Evasion+57\n\"Magic Def. Bonus\"+5\nHealing magic skill +21\n" +
            "Haste+3% Enmity-7\n\"Cure\" potency II +4%\nSet: Increases Accuracy,\nRanged Accuracy, and Magic Accuracy";

        var stats = ItemDescriptionParser.Parse(description).Stats;

        stats["Cure Potency II"].Should().Be(4);
        stats["Healing Magic Skill"].Should().Be(21);
        stats["Enmity"].Should().Be(-7);
        stats["Magic Evasion"].Should().Be(57);
        stats["Evasion"].Should().Be(42);
        stats["Evasion"].Should().NotBe(57);
        stats.Should().NotContainKey("Cure Potency");
    }

    [Fact]
    public void Parse_DomainInvasionBlock_IsNeverTheItemsStats()
    {
        // Angantyr Beret (ArmorDatExport.xml): the Domain Invasion block holds Fast Cast and bigger attributes.
        const string description =
            "DEF:95 HP+41 MP+53 STR+15\nDEX+15 VIT+15 AGI+15\nINT+21 MND+21 CHR+21\nAccuracy+15 Magic Accuracy+25\n" +
            "Evasion+44 Magic Evasion+102\n\"Magic Def. Bonus\"+5 Haste+6%\nDomain Invasion: STR+20\nDEX+20 VIT+20 AGI+20\n" +
            "INT+30 MND+30 CHR+30\n\"Fast Cast\"+50%\nTrust: Lv.+1";

        var parsed = ItemDescriptionParser.Parse(description);

        parsed.Stats.Should().NotContainKey("Fast Cast");
        parsed.Cleared.Should().Contain("Fast Cast", "an older import read the Domain Invasion block as base stats");
        parsed.Cleared.Should().NotContain("INT", "the main text has its own INT+21");
    }

    [Theory]
    [InlineData("Reives: Magic Damage+80\n\"Cure\" potency +25%\n\"Regen\"+10 \"Refresh\"+10", "Magic Damage")]
    [InlineData("Besieged:\nMagic Accuracy+50\n\"Refresh\"+5", "Refresh")]
    [InlineData("Salvage:\nHealing magic skill +3", "Healing Magic Skill")]
    [InlineData("In Dynamis: \"Fast Cast\"+5%", "Fast Cast")]
    public void Parse_ContentOnlyBlocks_ClearTheirStats(string block, string key)
    {
        var parsed = ItemDescriptionParser.Parse("DEF:10 HP+20\n" + block);

        parsed.Stats.Should().NotContainKey(key);
        parsed.Cleared.Should().Contain(key);
    }

    [Fact]
    public void Parse_CurePotency()
    {
        // Tethyan Trews +3 (ArmorDatExport.xml)
        var stats = ItemDescriptionParser.Parse("DEF:41 HP+3% MP+3% MND+13 \n\"Cure\" potency +5%").Stats;

        stats["Cure Potency"].Should().Be(5);
        stats.Should().NotContainKey("Cure Potency II");
    }

    [Fact]
    public void Parse_CureMpConversion()
    {
        // Orsn. Pantaln. +1 (ArmorDatExport.xml)
        var stats = ItemDescriptionParser.Parse(
            "DEF:39 MND+5\nHealing magic casting time -8%\nConverts 2% of \"Cure\" amount to MP\n\"Divine Benison\"+1").Stats;

        stats["Cure MP Conversion"].Should().Be(2);
        stats["Divine Benison"].Should().Be(1);
    }

    [Fact]
    public void Parse_CurePotencyReceived()
    {
        // Phalaina Locket (ArmorDatExport.xml): both Cure Potency and Cure Potency Received
        var stats = ItemDescriptionParser.Parse(
            "MND+3\n\"Cure\" potency +4%\nPotency of \"Cure\" effect received +4%").Stats;

        stats["Cure Potency Received"].Should().Be(4);
        stats["Cure Potency"].Should().Be(4);
    }

    [Fact]
    public void Parse_CurePotencyReceived_WrappedAcrossLines()
    {
        // Gishdubar Sash (Armor2DatExport.xml)
        var stats = ItemDescriptionParser.Parse(
            "Potency of \"Cure\"\neffect received +10%\nPotency of \"Cursna\"\neffects received +10\n" +
            "Duration of Refresh\neffects received +20").Stats;

        stats["Cure Potency Received"].Should().Be(10);
        stats.Should().NotContainKey("Cure Potency");
    }

    [Fact]
    public void Parse_CurePotencyReceived_WithDamageTaken()
    {
        // Vocane Ring +1 (Armor2DatExport.xml)
        var stats = ItemDescriptionParser.Parse(
            "Potency of \"Cure\" effect received +6%\nDamage taken-8%\nReduces distance knocked back +2").Stats;

        stats["Cure Potency Received"].Should().Be(6);
        stats["DT"].Should().Be(-8);
    }

    [Fact]
    public void Parse_CastingStats()
    {
        // Adhara Turban, Hedera Cotehardie, Lethargy Earring (ArmorDatExport.xml / Armor2DatExport.xml)
        ItemDescriptionParser.Parse("DEF:38 Magic Accuracy+7\n\"Magic Atk. Bonus\"+7 \nEnmity-6 Haste+3%\nSpell interruption rate down 20%")
            .Stats["SIRD"].Should().Be(20);
        // Staunch Tathlum +1 (WeaponDatExport.xml): the reduction is stored as a positive SIRD.
        ItemDescriptionParser.Parse("Resistance to all status ailments +11\nSpell interruption rate -11%\nDamage taken -3%")
            .Stats["SIRD"].Should().Be(11);
        ItemDescriptionParser.Parse("DEF:52 HP+60 MP+60\nMagic Accuracy+10\n\"Conserve MP\"+6\nHaste+5%")
            .Stats["Conserve MP"].Should().Be(6);
        // Lethargy Earring: a right-ear stat is the right ear's only.
        ItemDescriptionParser.Parse("Right ear: \"Fast Cast\"+7%\nEnhancing magic duration +7%")
            .Slot["ear2"]["Fast Cast"].Should().Be(7);
    }

    [Fact]
    public void Parse_EnhancesFastCast_IsUnquantified()
    {
        // Witful Belt (ArmorDatExport.xml)
        var witful = ItemDescriptionParser.Parse(
            "DEF:8 \nEnhances \"Fast Cast\" effect\nHaste+3%\nOcc. quickens spellcasting +3%");
        witful.Unquantified.Should().Contain("Fast Cast");
        witful.Stats.Should().NotContainKey("Fast Cast");

        // Gendewitha Gages (Armor2DatExport.xml)
        ItemDescriptionParser.Parse(
                "DEF:69 HP+23 MP+21 STR+5 DEX+22\nVIT+20 AGI+4 INT+15 MND+26 CHR+15\nMag. Acc.+15 Eva.+15\n" +
                "Mag. Eva.+30\n\"Magic Def. Bonus\"+2\nEnhances \"Fast Cast\" effect")
            .Unquantified.Should().Contain("Fast Cast");
    }

    [Fact]
    public void Parse_EnhancesCurePotencyII_IsUnquantified_OutsideSetBlocks()
    {
        // No export item carries this outside a Set: block (all five are like Kaykaus Mitra +1 below),
        // so the bare line is synthetic.
        var bare = ItemDescriptionParser.Parse("Enhances \"Cure\" potency II effect");
        bare.Unquantified.Should().Contain("Cure Potency II");
        bare.Stats.Should().NotContainKey("Cure Potency II");

        // Kaykaus Mitra +1 (Armor2DatExport.xml): the line is a set bonus and must be ignored
        var kaykaus = ItemDescriptionParser.Parse(
            "DEF:96 HP+34 MP+38 STR+11 DEX+14\nVIT+14 AGI+14 INT+19 MND+19 CHR+19\nMagic Accuracy+32\n" +
            "Evasion+36 Magic Evasion+75\n\"Magic Def. Bonus\"+6\nHealing magic skill +16\n" +
            "Haste+6% \"Cure\" potency +11%\nMagic Damage taken-3%\nSet:\nEnhances \"Cure\" potency II effect");
        kaykaus.Unquantified.Should().NotContain("Cure Potency II");
        kaykaus.Stats["Cure Potency"].Should().Be(11);
        kaykaus.Stats["MDT"].Should().Be(-3);
    }

    [Fact]
    public void Parse_AddsRefreshEffect_IsRefreshOne()
    {
        // Gendewitha Bliaut (Armor2DatExport.xml)
        var stats = ItemDescriptionParser.Parse(
            "DEF:103 HP+37 MP+53 STR+19 DEX+19\nVIT+19 AGI+19 INT+25 MND+25 CHR+25\nEvasion+28 Magic Evasion+65\n" +
            "\"Magic Def. Bonus\"+4\n\"Cure\" potency +8%\nAdds \"Refresh\" effect").Stats;

        stats["Refresh"].Should().Be(1);
        stats["Cure Potency"].Should().Be(8);
    }

    [Fact]
    public void Parse_AddsRegenEffect_IsRegenOne()
    {
        // Khepri Jacket (ArmorDatExport.xml)
        var stats = ItemDescriptionParser.Parse(
            "DEF:64 STR+15 DEX+15 AGI+15\nAccuracy+18 Ranged Accuracy+22\nAdds \"Regen\" effect").Stats;

        stats["Regen"].Should().Be(1);
    }

    [Fact]
    public void Parse_AddsEffect_ExplicitNumberWins_AndSetBlocksAreIgnored()
    {
        // Synthetic: no export item has both forms outside a conditional block
        ItemDescriptionParser.Parse("\"Refresh\"+3\nAdds \"Refresh\" effect").Stats["Refresh"].Should().Be(3);
        ItemDescriptionParser.Parse("Adds \"Regen\" effect \"Regen\"+2").Stats["Regen"].Should().Be(2);

        // Ogier's Surcoat (ArmorDatExport.xml): the Refresh is a set bonus
        var ogier = ItemDescriptionParser.Parse(
            "DEF:78 Accuracy+20 Haste+4% \nMagic Damage taken-5% Enmity+8\nSet: Adds \"Refresh\" effect").Stats;
        ogier.Should().NotContainKey("Refresh");
        ogier["MDT"].Should().Be(-5);
    }

    [Fact]
    public void Parse_RegenFamily()
    {
        // Turms Cap (Armor2DatExport.xml)
        ItemDescriptionParser.Parse(
                "DEF:115 HP+79 STR+21\nDEX+37 VIT+20 AGI+38\nINT+20 MND+20 CHR+28\nAccuracy+40 Evasion+84\n" +
                "Magic Evasion+99\n\"Magic Def. Bonus\"+6\nHaste+6% \"Regen\"+6 \"Regain\"+4")
            .Stats["Regen"].Should().Be(6);

        // Sacro Gorget (Armor2DatExport.xml)
        var potency = ItemDescriptionParser.Parse("DEF:30 HP+50 Enmity+5\n\"Cure\" potency +10%\n\"Regen\" potency +10%").Stats;
        potency["Regen Potency"].Should().Be(10);
        potency.Should().NotContainKey("Regen");

        // Synthetic: no export item states a numeric "Regen" effect duration
        var duration = ItemDescriptionParser.Parse("\"Regen\" effect duration +12").Stats;
        duration["Regen Duration"].Should().Be(12);
        duration.Should().NotContainKey("Regen");

        // Cleric's Bliaut (ArmorDatExport.xml)
        var cleric = ItemDescriptionParser.Parse(
            "DEF:42 MP+24 Enmity-2\nAdds \"Refresh\" effect\nEnhances potency of \"Regen\"");
        cleric.Unquantified.Should().Contain("Regen Potency");
        cleric.Stats.Should().NotContainKey("Regen Potency");
        cleric.Stats["Refresh"].Should().Be(1);
    }

    [Fact]
    public void Parse_EnhancingDuration()
    {
        // Leth. Earring +1 (Armor2DatExport.xml): right ear only; a main-text duration is a base stat.
        ItemDescriptionParser.Parse("Right ear: \"Fast Cast\"+8%\nEnhancing magic duration +8%")
            .Slot["ear2"]["Enhancing Magic Duration"].Should().Be(8);
        ItemDescriptionParser.Parse("DEF:20 MND+5\nEnhancing magic duration +10%")
            .Stats["Enhancing Magic Duration"].Should().Be(10);
    }

    [Fact]
    public void Parse_SynergyDamageTaken_IsNotDt()
    {
        // Carpenter's Smock (ArmorDatExport.xml): a crafting-synergy stat, not combat damage taken
        var stats = ItemDescriptionParser.Parse(
            "DEF:3 ≺Element: Air≻+2 ≺Element: Earth≻+2\nWoodworking skill +1\nSynergy Damage taken-25%").Stats;

        stats.Should().NotContainKey("DT");
        stats["Wind Resist"].Should().Be(2);
    }

    [Theory]
    [InlineData("Damage taken-5%", "DT", -5)]
    [InlineData("Damage taken -5%", "DT", -5)]
    [InlineData("damage taken +3%", "DT", 3)]
    [InlineData("Physical Damage taken-4%", "PDT", -4)]
    [InlineData("Magic Damage taken-3%", "MDT", -3)]
    [InlineData("Breath Damage taken-6%", "BDT", -6)]
    // Dux Scale Mail, Feverish Korazin (ArmorDatExport.xml)
    [InlineData("DEF:68 STR+9 VIT+9 Attack+15\nPhysical Damage taken-4%\nEnmity+6", "PDT", -4)]
    [InlineData("DEF:71 HP+90 STR+15 ≺Element: Fire≻+30\nAttack+15\nBreath Damage taken-5%", "BDT", -5)]
    public void Parse_DamageTakenVariants(string description, string key, double expected)
    {
        var stats = ItemDescriptionParser.Parse(description).Stats;

        stats[key].Should().Be(expected);
        foreach (var other in new[] { "DT", "PDT", "MDT", "BDT" }.Where(k => k != key))
            stats.Should().NotContainKey(other);
    }

    [Fact]
    public void Parse_AbsorbsDamageTaken_IsNotDt()
    {
        // Peltast's Mezail +3 (Armor2DatExport.xml): heal-from-damage effect, not extra damage taken
        var stats = ItemDescriptionParser.Parse("Absorbs damage taken +18%").Stats;

        stats.Should().NotContainKey("DT");
    }

    [Fact]
    public void Parse_CurePotencyII_WithoutSpace()
    {
        // Peda. Bracers +4 (Armor2DatExport.xml)
        var stats = ItemDescriptionParser.Parse("Haste+3% Enmity-7 \"Cure\" potencyII +3%").Stats;

        stats["Cure Potency II"].Should().Be(3);
        stats.Should().NotContainKey("Cure Potency");
    }

    [Fact]
    public void Parse_ElementResists()
    {
        // Warder's Charm +1 (Armor2DatExport.xml)
        const string description =
            "≺Element: Fire≻+20 ≺Element: Ice≻+20 ≺Element: Air≻+20\n" +
            "≺Element: Earth≻+20 ≺Element: Thunder≻+20 ≺Element: Water≻+20\n" +
            "Occasionally absorbs magic\ndamage taken\nUnity Ranking: Enmity+1～8";

        var stats = ItemDescriptionParser.Parse(description).Stats;

        foreach (var element in new[] { "Fire", "Ice", "Wind", "Earth", "Lightning", "Water" })
            stats[$"{element} Resist"].Should().Be(20);
        stats.Should().NotContainKey("Air Resist");
        stats.Should().NotContainKey("Thunder Resist");
        stats["Enmity"].Should().Be(8, "the Unity Ranking counts its top value");
        stats.Should().NotContainKey("MDT");
    }

    [Fact]
    public void Parse_StatusResists()
    {
        // Shrieker's Cuffs (Armor2DatExport.xml)
        ItemDescriptionParser.Parse(
                "DEF:89 HP+22 MP+59 STR+6 DEX+28\nVIT+25 AGI+5 INT+19 MND+33 CHR+19\nEvasion+22 Magic Evasion+57\n" +
                "\"Magic Def. Bonus\"+3 Haste+3%\n\"Conserve MP\"+7 \"Resist Silence\"+25")
            .Stats["Resist Silence"].Should().Be(25);
        ItemDescriptionParser.Parse("Resistance to all status ailments +8").Stats["Resist All Status"].Should().Be(8);

        // Urja Jerkin (ArmorDatExport.xml)
        var unquantified = ItemDescriptionParser.Parse("DEF:60 AGI+9 Attack+10\nEnhances \"Resist Paralyze\" effect");
        unquantified.Unquantified.Should().Contain("Resist Paralyze");
        unquantified.Stats.Should().NotContainKey("Resist Paralyze");
    }

    [Fact]
    public void Parse_IgnoresConditionalLines()
    {
        var darksday = ItemDescriptionParser.Parse("DEF:15\nOn Darksdays: VIT+20").Stats;
        darksday.Should().NotContainKey("VIT");

        var set = ItemDescriptionParser.Parse("Set: Adds \"Refresh\" effect").Stats;
        set.Should().NotContainKey("Refresh");
    }

    // ---- Unity Ranking: the top value counts as a base stat ----

    [Theory]
    [InlineData("Unity Ranking: Enmity+1～8", "Enmity", 8)]                       // Warder's Charm +1
    [InlineData("Unity Ranking: Enmity-3～7", "Enmity", -7)]                      // Mephitas's Ring +1
    [InlineData("Unity Ranking: \"Subtle Blow\"+1～7", "Subtle Blow", 7)]         // Shigure Tekko +1
    [InlineData("Unity Ranking:≺Element: Light≻+15～25", "Light Resist", 25)]      // Arete del Luna +1
    [InlineData("Unity Ranking: DEF:+10～15", "Defense", 15)]                     // Loricate Torque +1
    [InlineData("Unity Ranking:\nCritical hit rate +1～5%", "Crit Rate", 5)]      // Gae Derg +1
    [InlineData("Unity Ranking: \"Cure\"\npotency +3～4%", "Cure Potency", 4)]    // Nourish. Earring
    [InlineData("Unity Ranking: \"Refresh\"+1", "Refresh", 1)]                    // Asteria Mitts
    [InlineData("Unity Ranking:\n\"Magic Atk. Bonus\"+15～25", "Magic Attack", 25)] // Pixquizpan
    [InlineData("Unity Ranking: \"Double Attack\"+1～5%", "DA", 5)]              // Zoar Subligar
    public void Parse_UnityRanking_CountsTheTopValue(string description, string key, double expected)
    {
        var parsed = ItemDescriptionParser.Parse(description);

        parsed.Stats[key].Should().Be(expected);
        parsed.Unity[key].Should().Be(expected);
        parsed.Weather.Should().BeEmpty();
    }

    [Fact]
    public void Parse_UnityRanking_AddsToTheMainTextValue()
    {
        // Gazu Bracelets +1 (Armor2DatExport.xml)
        var parsed = ItemDescriptionParser.Parse(
            "DEF:91 HP+27 STR+10 DEX+32 VIT+32\nAGI+6 INT+14 MND+29 CHR+19\nAccuracy+31 Attack-17\n" +
            "Evasion+22 Magic Evasion+43\n\"Magic Def. Bonus\"+2 Haste+5%\nUnity Ranking: Accuracy+10～15");

        parsed.Stats["Accuracy"].Should().Be(46);
        parsed.Unity["Accuracy"].Should().Be(15);
        parsed.Stats.Should().NotContainKey("Attack", "only the stats the Unity line names are re-read");

        // Nourishing Earring +1: "Cure" potency +3% in the main text, +4% at the top Unity rank.
        ItemDescriptionParser.Parse("\"Cure\" potency +3%\nUnity Ranking: \"Cure\"\npotency +3～4%")
            .Stats["Cure Potency"].Should().Be(7);
    }

    [Theory]
    [InlineData("Unity Ranking:\nAvatar: \"Magic Atk. Bonus\"+25～30")] // Shomonjijoe
    [InlineData("Unity Ranking: VIT+5～10\nPet: Physical Damage taken-5%")]
    [InlineData("Unity Ranking: STR+3～7\nAdditional effect: HP Drain")]
    public void Parse_UnityRanking_IgnoresPetAndAvatarValues(string description)
    {
        var parsed = ItemDescriptionParser.Parse(description);

        parsed.Stats.Should().NotContainKey("Magic Attack");
        parsed.Stats.Should().NotContainKey("PDT");
        parsed.Stats.Should().NotContainKey("HP");
    }

    // ---- Weather lines: stats per storm element, never base stats ----

    [Theory]
    [InlineData("Rainy weather: Accuracy+30 Attack+30", "Water", "Accuracy", 30)]
    [InlineData("Sunny weather: \"Regen\"+3", "Light", "Regen", 3)]
    [InlineData("Sunny Weather: \"Regen\"+2", "Light", "Regen", 2)]
    [InlineData("Dark weather: Accuracy+13 Attack+13", "Dark", "Attack", 13)]
    [InlineData("Windy weather: Haste+6%", "Wind", "Gear Haste", 6)]
    [InlineData("Fire elemental weather:\nAttack+20", "Fire", "Attack", 20)]
    [InlineData("Ice weather: \"Store TP\"+5", "Ice", "Store TP", 5)]
    [InlineData("Light weather:\nPhysical Damage taken-2%", "Light", "PDT", -2)]
    [InlineData("Snowy weather: STR+4", "Ice", "STR", 4)]
    [InlineData("Sandy weather: VIT+4", "Earth", "VIT", 4)]
    [InlineData("Thundery weather: DEX+4", "Thunder", "DEX", 4)]
    [InlineData("Rainy weather: Adds \"Regen\" effect", "Water", "Regen", 1)]
    public void Parse_WeatherLine_IsAWeatherStat(string line, string element, string key, double expected)
    {
        var parsed = ItemDescriptionParser.Parse("DEF:10\n" + line);

        parsed.Weather.Keys.Should().Equal(element);
        parsed.Weather[element][key].Should().Be(expected);
        parsed.Stats.Should().NotContainKey(key, "a weather stat is not a base stat");
        parsed.Cleared.Should().Contain(key, "the item has no base value for a stat only its weather line names");
    }

    [Fact]
    public void Parse_ShigureTekko1()
    {
        // Shigure Tekko +1 (Armor2DatExport.xml)
        var parsed = ItemDescriptionParser.Parse(
            "DEF:89 HP+25 STR+10 DEX+34 VIT+28\nAGI+6 INT+10 MND+28 CHR+16\nEvasion+22 Magic Evasion+26\n" +
            "\"Magic Def. Bonus\"+1 Haste+5%\nUnity Ranking: \"Subtle Blow\"+1～7\nRainy weather: Accuracy+30 Attack+30");

        parsed.Stats["Subtle Blow"].Should().Be(7);
        parsed.Stats.Should().NotContainKey("Accuracy");
        parsed.Stats.Should().NotContainKey("Attack");
        parsed.Weather.Should().ContainSingle();
        parsed.Weather["Water"].Should().BeEquivalentTo(new Dictionary<string, double> { ["Accuracy"] = 30, ["Attack"] = 30 });
        parsed.Cleared.Should().BeEquivalentTo(["Accuracy", "Attack"], "an older import read the weather line as base stats");
    }

    [Fact]
    public void Parse_WeatherLine_KeepsTheMainTextValueAndTheStatsAfterIt()
    {
        // Diabolos's Earring: Accuracy+3 in the main text, a different value under dark weather.
        var earring = ItemDescriptionParser.Parse("Accuracy+3\nDark weather:\nAccuracy-3 Magic Accuracy+2");
        earring.Weather["Dark"].Should().BeEquivalentTo(new Dictionary<string, double> { ["Accuracy"] = -3, ["Magic Accuracy"] = 2 });
        earring.Cleared.Should().Equal("Magic Accuracy");

        // Colossus's Earring: the main text's PDT stays a base stat.
        var colossus = ItemDescriptionParser.Parse("HP+10 MP+10\nPhysical Damage taken-1%\nLight weather:\nPhysical Damage taken-2%");
        colossus.Stats["PDT"].Should().Be(-1);
        colossus.Weather["Light"]["PDT"].Should().Be(-2);
        colossus.Cleared.Should().BeEmpty();

        // Poroggo Coat +1: the weather line is one line; "Refresh"+1 after it is a base stat.
        var coat = ItemDescriptionParser.Parse("Cannot equip headgear\nDEF:2 Rainy weather: \"Regen\"+1\n\"Refresh\"+1 Movement speed +12%");
        coat.Stats["Refresh"].Should().Be(1);
        coat.Stats.Should().NotContainKey("Regen");
        coat.Weather["Water"]["Regen"].Should().Be(1);
    }

    [Theory]
    [InlineData("DEF:15\nOn Darksdays: VIT+20")]
    [InlineData("DEF:23 MP+50\nDepending on day or weather:\nHalves avatar perpetuation cost")]
    [InlineData("DEF:13 MP+20 Healing magic skill +7\nWeather: Enhances \"Celerity\"\nand \"Alacrity\" effect")]
    [InlineData("Acc.+30 Magic Acc.+10\nSame elemental magic as weather:\nEnmity-20 \"Omniscience\"")]
    public void Parse_DayAndNonElementalWeatherLines_NeverCount(string description)
    {
        var parsed = ItemDescriptionParser.Parse(description);

        parsed.Weather.Should().BeEmpty();
        parsed.Stats.Should().NotContainKey("VIT");
        parsed.Stats.Should().NotContainKey("Enmity");
    }

    [Fact]
    public void Parse_PercentHp_IsHpPercent_AndFlagsTheImportsMisreadFlatHp()
    {
        // Platinum Moogle Belt: the import read "HP+10%" as HP 10.
        var belt = ItemDescriptionParser.Parse("HP+10% Magic Evasion+15\nDamage taken-3%");

        belt.Stats["HP%"].Should().Be(10);
        belt.Stats.Should().NotContainKey("HP");
        belt.Misread.Should().Equal(new Dictionary<string, double> { ["HP"] = 10 });
    }

    [Fact]
    public void Parse_FlatAndPercentHpMp_KeepsBoth_WithNoMisread()
    {
        var result = ItemDescriptionParser.Parse("DEF:10 HP+15 HP+1% MP+15 MP+1%");

        result.Stats["HP%"].Should().Be(1);
        result.Stats["MP%"].Should().Be(1);
        result.Misread.Should().BeEmpty(); // the import's first "HP+N" was the flat 15
    }

    [Fact]
    public void Parse_PercentFirst_ThenFlat_GivesTheFlatValue()
    {
        var result = ItemDescriptionParser.Parse("HP+5% MP-2% HP+30");

        result.Stats["HP%"].Should().Be(5);
        result.Stats["HP"].Should().Be(30); // the import read the 5%; the text's flat HP replaces it
        result.Misread["HP"].Should().Be(5);
        result.Stats["MP%"].Should().Be(-2);
        result.Misread["MP"].Should().Be(-2);
        result.Stats.Should().NotContainKey("MP");
    }

    [Fact]
    public void Parse_DayEffectPercent_IsIgnored_ButStillFlagsTheMisread()
    {
        // Fire Ring: "On Firesdays: HP-15%" is a day effect; the import stored HP -15.
        var result = ItemDescriptionParser.Parse("DEF:2\nOn Firesdays:\nHP-15% Attack+15 Ranged Attack+15");

        result.Stats.Should().NotContainKey("HP%");
        result.Misread.Should().Equal(new Dictionary<string, double> { ["HP"] = -15 });
    }

    // ---- Stats the imports dropped: "Magic Atk. Bonus" (read as "Magic Att. Bonus") and Magic Damage ----

    [Fact]
    public void Parse_SwornCrown_ReadsMagicAttackBonusAndMagicDamage()
    {
        // Sworn Crown (Armor2DatExport.xml)
        var parsed = ItemDescriptionParser.Parse(
            "DEF:161 HP+141 MP+121 STR+36\nDEX+29 VIT+49 AGI+26 INT+26\nMND+34 CHR+24 Accuracy+42\n" +
            "Attack+42 Magic Accuracy+42\n\"Magic Atk. Bonus\"+35\nMagic Damage+32\nEvasion+82 Magic Evasion+137\n" +
            "\"Magic Def. Bonus\"+6\nHaste+5% \"Fast Cast\"+7%\nSword enhancement spell damage+8\nDamage taken-7%");

        parsed.FillIfMissing.Should().Equal(new Dictionary<string, double> { ["Magic Attack"] = 35, ["Magic Damage"] = 32 });
        parsed.Stats.Should().NotContainKey("Magic Attack");
    }

    [Theory]
    [InlineData("Magic Damage taken-5%")]
    [InlineData("DEF:10\nAvatar: \"Magic Atk. Bonus\"+20")]
    [InlineData("DEF:10\nPet: Magic Damage+10")]
    [InlineData("Reives: Magic Damage+10")]
    [InlineData("Right ear: \"Magic Atk. Bonus\"+3")]
    [InlineData("Enhances \"Magic Atk. Bonus\" effect")]
    public void Parse_FillIfMissing_SkipsConditionalAndOtherStats(string description) =>
        ItemDescriptionParser.Parse(description).FillIfMissing.Should().BeEmpty();

    // ---- Casting speed: spellcasting time, recast and Quick Cast ----

    [Theory]
    [InlineData("DEF:14 MND+5\n\"Stoneskin\" spellcasting time -15%", "Stoneskin Spellcasting Time%", -15)]
    [InlineData("DEF:9 CHR+5\nSong spellcasting time -9%", "Song Spellcasting Time%", -9)]
    [InlineData("DEF:9 CHR+5\nSong casting time -10%", "Song Spellcasting Time%", -10)]
    [InlineData("DEF:9 Haste+3%\n\"Cure\" casting time -7%", "Cure Spellcasting Time%", -7)]
    [InlineData("DEF:9 MND+7\n\"Cure\" spellcasting time -14%", "Cure Spellcasting Time%", -14)]
    [InlineData("DEF:9 Haste+5%\nElemental magic casting time -5%", "Elemental Magic Spellcasting Time%", -5)]
    [InlineData("DEF:9 MND+7\nHealing magic casting time -12%", "Healing Magic Spellcasting Time%", -12)]
    [InlineData("DEF:9 Haste+5%\nEnhancing magic casting time -14%", "Enhancing Magic Spellcasting Time%", -14)]
    [InlineData("DEF:9 Haste+5%\nEnfeebling magic spellcasting time -14%", "Enfeebling Magic Spellcasting Time%", -14)]
    [InlineData("DEF:9 Haste+5%\nDark magic casting time -11%", "Dark Magic Spellcasting Time%", -11)]
    [InlineData("DEF:9 Haste+5%\nBlue magic spellcasting time -15%", "Blue Magic Spellcasting Time%", -15)]
    [InlineData("DEF:35 HP+42\nBlack magic casting time -8%", "Black Magic Spellcasting Time%", -8)]
    [InlineData("DEF:14\nSummoning magic casting time -1", "Summoning Magic Spellcasting Time (s)", -1)]
    [InlineData("DEF:9 Dual Wield+8\n\"Utsusemi\" spellcasting time -12%", "Utsusemi Spellcasting Time%", -12)]
    [InlineData("DEF:9 Dual Wield+6\nUtsusemi spellcasting time -8%", "Utsusemi Spellcasting Time%", -8)]
    [InlineData("DEF:9 Dual Wield+9\n\"Utsusemi\" casting time -14%", "Utsusemi Spellcasting Time%", -14)]
    [InlineData("DEF:9\nSpellcasting time -4%", "Spellcasting Time%", -4)]
    public void Parse_SpellcastingTime(string description, string key, double expected) =>
        ItemDescriptionParser.Parse(description).Stats[key].Should().Be(expected);

    [Theory]
    [InlineData("DEF:19 MP+12 CHR+5\nSong recast delay -2", "Song Recast (s)", -2)]
    [InlineData("DEF:9 Magic Evasion+5\nNinjutsu recast delay -1", "Ninjutsu Recast (s)", -1)]
    [InlineData("Haste+2%\nElemental magic recast delay -13%\n\"Refresh\"+2", "Elemental Magic Recast%", -13)]
    [InlineData("Enmity-4\nBlue magic recast delay -13%", "Blue Magic Recast%", -13)]
    public void Parse_Recast(string description, string key, double expected) =>
        ItemDescriptionParser.Parse(description).Stats[key].Should().Be(expected);

    [Theory]
    [InlineData("DEF:19 Magic Accuracy+10\nOcc. quickens spellcasting +2%", 2)]
    [InlineData("Enhances \"Fast Cast\" effect\nHaste+3%\nOcc. quickens spellcasting +3%", 3)]
    public void Parse_QuickCast(string description, double expected) =>
        ItemDescriptionParser.Parse(description).Stats["Quick Cast%"].Should().Be(expected);

    [Fact]
    public void Parse_QuickCast_IgnoresLegionLine()
    {
        var stats = ItemDescriptionParser.Parse(
            "Occ. quickens spellcasting +1%\nLegion: Magic Accuracy+4 Occ. quickens spellcasting +2%").Stats;

        stats["Quick Cast%"].Should().Be(1);
    }

    [Fact]
    public void Parse_SeveralCastingStatsOnOneItem()
    {
        var stats = ItemDescriptionParser.Parse(
            "Haste+5% \"Cure\" spellcasting time -15%\n\"Stoneskin\" spellcasting time -10%\nSong spellcasting time -8%\nSong recast delay -5").Stats;

        stats["Cure Spellcasting Time%"].Should().Be(-15);
        stats["Stoneskin Spellcasting Time%"].Should().Be(-10);
        stats["Song Spellcasting Time%"].Should().Be(-8);
        stats["Song Recast (s)"].Should().Be(-5);
    }

    [Theory]
    [InlineData("DEF:10\nLatent effect: Song spellcasting time -25%")]
    [InlineData("DEF:18 CHR+5\nBesieged: Song recast delay -4")]
    [InlineData("DEF:10\nCampaign: \"Cure\" spellcasting time -15%")]
    [InlineData("DEF:10\nAvatar: Haste+9% \"Blood Pact\" recast delay -8")]
    [InlineData("DEF:10\n\"Blood Pact\" recast delay -10")]
    [InlineData("DEF:10\nReduces \"Reward\" recast time")]
    [InlineData("DEF:10\n\"Waltz\" recast delay -2")]
    [InlineData("Skillchain: Reduces \"Sekkanoki\" cast time by 1 second")]
    public void Parse_CastingStats_SkipConditionalAndJobAbilityLines(string description) =>
        ItemDescriptionParser.Parse(description).Stats.Keys
            .Where(k => k.Contains("Spellcasting") || k.Contains("Recast") || k.Contains("Quick Cast"))
            .Should().BeEmpty();

    [Fact]
    public void Parse_GrimoireWithoutAmount_IsUnquantified()
    {
        var parsed = ItemDescriptionParser.Parse("DEF:10 MP+15 Enmity-2\nGrimoire: Reduces spellcasting time");

        parsed.Stats.Should().NotContainKey("Grimoire Spellcasting Time%");
        parsed.Unquantified.Should().Contain("Grimoire Spellcasting Time%");
    }

    [Fact]
    public void Parse_UnquantifiedRecast_Elemental()
    {
        var parsed = ItemDescriptionParser.Parse("DEF:20 Haste+5%\nDecreases elemental magic recast delay\n\"Blood Pact\" recast delay -8");

        parsed.Unquantified.Should().Contain("Elemental Magic Recast%");
    }

    // ---- Labeled sections: ignored, ability-only and slot-specific (the user's rulings) ----

    [Theory]
    // Fenrir's Earring, Mindmelter, Lugra Earring +1, Melee Fists, Atlaua's Ring, Ankylosis Wand (export text).
    [InlineData("Daytime: Attack+10\r\nNighttime: Ranged Attack+10", "Attack")]
    [InlineData("Daytime: Attack+10\r\nNighttime: Ranged Attack+10", "Ranged Attack")]
    [InlineData("DMG:100 Delay:216\r\nPoison: INT+20 MND+20\r\nMagic Accuracy+15\r\n\"Magic Atk. Bonus\"+43\r\n\"Conserve MP\"+4", "Conserve MP")]
    [InlineData("Dusk to dawn: STR+8 DEX+8 VIT+8\r\nINT+8\r\nUnity Ranking: \"Double Attack\"+1～3%", "STR")]
    [InlineData("DMG:+190 Delay:+126 HP+130\r\nDamage taken -5%\r\nDynamis (D): Accuracy+10\r\nMagic Accuracy+10", "Magic Accuracy")]
    [InlineData("Vs. amorphs: \"Charm\"+4\r\nVs. aquans: \"Store TP\"+4", "Store TP")]
    [InlineData("DMG:91 Delay:216\r\nBind: Magic Accuracy+20\r\n\"Magic Atk. Bonus\"+20\r\n", "Magic Attack")]
    [InlineData("DEF:10\r\nCitizen of San d'Oria: \"Regen\"+3", "Regen")]
    [InlineData("DEF:10\r\nIn areas outside own nation's control: \r\nMP+50", "MP")]
    [InlineData("DEF:10\r\nFull Moon + Darksday + Nighttime:\r\n\"Fast Cast\"+5%", "Fast Cast")]
    [InlineData("STR+2 DEX+2\r\n\"Madrigal\": Attack+17", "Attack")]
    public void Parse_IgnoredSections_AreNeverBaseStats(string description, string key)
    {
        var parsed = ItemDescriptionParser.Parse(description);

        parsed.Stats.Should().NotContainKey(key);
        parsed.Cleared.Should().Contain(key, "an older import read the section as base stats");
        parsed.Ability.Should().BeEmpty();
        parsed.Slot.Should().BeEmpty();
    }

    [Fact]
    public void Parse_LugraEarring_DuskToDawnIsCut_ButTheUnityLineStillCounts()
    {
        var parsed = ItemDescriptionParser.Parse("Dusk to dawn: STR+8 DEX+8 VIT+8\r\nINT+8\r\nUnity Ranking: \"Double Attack\"+1～3%");

        parsed.Stats["DA"].Should().Be(3);
        parsed.Cleared.Should().Contain(["STR", "DEX", "VIT", "INT"]);
    }

    [Fact]
    public void Parse_SakonjiHaidate3_ThirdEyeLineIsCutOut_AndTheStatsAfterItStay()
    {
        // The "Third Eye" line sits before the item's Magic Damage taken.
        var parsed = ItemDescriptionParser.Parse(
            "DEF:145 HP+70 STR+43\r\nVIT+29 AGI+25 INT+36\r\nMND+26 CHR+22\r\nAccuracy+39 Attack+82\r\nMagic Accuracy+39\r\n" +
            "Evasion+60 Magic Evasion+95\r\n\"Magic Def. Bonus\"+5\r\nHaste+5%\r\n\"Third Eye\": \"Counter\" rate +35\r\n" +
            "\"Counter\" damage +25\r\nMagic Damage taken-7%");

        parsed.Stats["MDT"].Should().Be(-7);
        parsed.Cleared.Should().BeEmpty();
    }

    [Fact]
    public void Parse_HattoriHakama3_YoninLineIsCut()
    {
        var parsed = ItemDescriptionParser.Parse(
            "DEF:143 HP+80 STR+44 VIT+27\r\nAGI+35 INT+45 MND+27 CHR+21\r\nAccuracy+63 Attack+63\r\nKatana skill +33\r\n" +
            "Haste+8% Damage taken-12%\r\n\"Yonin\": \"Counter\"+18\r\nSet: Augments \"Dual Wield\"");

        parsed.Stats["DT"].Should().Be(-12);
        parsed.Cleared.Should().Equal("Counter");
    }

    [Fact]
    public void Parse_ComposersMitts_MadrigalLineIsCut_TheMainTextBeforeItStays()
    {
        var parsed = ItemDescriptionParser.Parse(
            "DEF:107 HP+27 STR+8 DEX+32 VIT+32\r\nAccuracy+30 Attack+20\r\nHaste+4% \"Madrigal\": Accuracy+50");

        parsed.Cleared.Should().BeEmpty("the main text has its own Accuracy");
        parsed.Ability.Should().BeEmpty();
    }

    [Fact]
    public void Parse_BoiiEarring_IsRightEarOnly()
    {
        var parsed = ItemDescriptionParser.Parse("Right ear: \"Double Attack\"+7%\r\n\"Subtle Blow\"+5");

        parsed.Stats.Should().BeEmpty();
        parsed.Slot.Keys.Should().Equal("ear2");
        parsed.Slot["ear2"].Should().BeEquivalentTo(new Dictionary<string, double> { ["DA"] = 7, ["Subtle Blow"] = 5 });
        parsed.Cleared.Should().BeEquivalentTo(["DA", "Subtle Blow"]);
    }

    [Theory]
    [InlineData("Right ear: Axe skill +12\r\nPhysical damage limit+9%\r\nSummoned Pet: Lv.+1", "Axe Skill", 12)]
    [InlineData("Right ear: Axe skill +12\r\nPhysical damage limit+9%\r\nSummoned Pet: Lv.+1", "PDL", 9)]
    [InlineData("Right ear: Hand-to-Hand skill +12\r\n\"Subtle Blow\"+7 Automaton: Lv.+1", "Hand-to-Hand Skill", 12)]
    [InlineData("Right ear: Hand-to-Hand skill +12\r\n\"Subtle Blow\"+7 Automaton: Lv.+1", "Subtle Blow", 7)]
    [InlineData("Right ear: Katana skill +12\r\nThrowing skill +12\r\nPhysical damage limit+9%", "Throwing Skill", 12)]
    [InlineData("Right ear: \"Store TP\"+9\r\n\"Skillchain Bonus\"+7", "Skillchain Bonus", 7)]
    [InlineData("Right ear: \"Fast Cast\"+9%\r\nEnhancing magic duration +9%", "Enhancing Magic Duration", 9)]
    [InlineData("Right ear: Magic Evasion+12\r\nPotency of \"Regen\" effects\r\nreceived +12", "Regen Potency Received", 12)]
    [InlineData("Right ear: DEF:+25\r\nShield skill +12\r\n\"Cure\" potency +12%", "Defense", 25)]
    [InlineData("Right ear: Enmity-9\r\n\"Recycle\"+12", "Recycle", 12)]
    public void Parse_SortieEarrings_RightEarStats(string description, string key, double expected)
    {
        var parsed = ItemDescriptionParser.Parse(description);

        parsed.Slot["ear2"][key].Should().Be(expected);
        parsed.Stats.Should().NotContainKey(key);
        parsed.Cleared.Should().Contain(key);
    }

    [Fact]
    public void Parse_BeckonersEarring_TheAvatarLineEndsTheRightEarBlock()
    {
        var parsed = ItemDescriptionParser.Parse("Right ear: \"Refresh\"+3\r\nAvatar: Lv.+1\r\n\"Blood Pact\" damage +5");

        parsed.Slot["ear2"].Should().BeEquivalentTo(new Dictionary<string, double> { ["Refresh"] = 3 });
    }

    [Fact]
    public void Parse_LeftEar_IsEar1()
    {
        var parsed = ItemDescriptionParser.Parse("Left ear: \"Store TP\"+5");

        parsed.Slot.Keys.Should().Equal("ear1");
        parsed.Slot["ear1"]["Store TP"].Should().Be(5);
    }

    [Fact]
    public void Parse_KajaKnife_MainHandBlockKeepsTheMainText()
    {
        var parsed = ItemDescriptionParser.Parse(
            "DMG:117 Delay:180 DEX+10 INT+10\r\nMND+10 Accuracy+35 Attack+25\r\nMagic Accuracy+35\r\n\"Magic Atk. Bonus\"+13\r\n" +
            "Magic Damage +217\r\nDagger skill +242\r\nParrying skill +242\r\nMagic Accuracy skill +242\r\n" +
            "Main hand: \"Evisceration\"\r\n\"Evisceration\" damage +50%");

        parsed.FillIfMissing["Magic Attack"].Should().Be(13);
        parsed.Cleared.Should().BeEmpty();
        parsed.Slot.Should().BeEmpty("the main-hand block names no stat the gear data keeps");
    }

    [Fact]
    public void Parse_MainHand_StatIsMainSlotOnly()
    {
        var parsed = ItemDescriptionParser.Parse("DMG:30 Delay:224\r\nMain hand: Accuracy+5");

        parsed.Slot.Keys.Should().Equal("main");
        parsed.Slot["main"]["Accuracy"].Should().Be(5);
        parsed.Cleared.Should().Contain("Accuracy");
    }

    [Fact]
    public void Parse_Rhomphaia_JumpBlockIsAbilityOnly()
    {
        var parsed = ItemDescriptionParser.Parse(
            "DMG:268 Delay:492 Attack+20\r\nPolearm skill +242\r\nParrying skill +242\r\nMagic Accuracy skill +188\r\n" +
            "\"Dragon Killer\"+10\r\nJump: \"Double Attack\"+7%\r\n\"TP Bonus\"+50");

        parsed.Ability.Keys.Should().Equal("Jump");
        parsed.Ability["Jump"].Should().BeEquivalentTo(new Dictionary<string, double> { ["DA"] = 7, ["TP Bonus"] = 50 });
        parsed.Cleared.Should().Contain(["DA", "TP Bonus"]);
        parsed.Cleared.Should().NotContain("Attack");
    }

    [Fact]
    public void Parse_VishapBrais3_HighJumpLineIsCutOut_WeaponSkillDamageStays()
    {
        var parsed = ItemDescriptionParser.Parse(
            "DEF:141 HP+85 STR+43 DEX+20\r\nHaste+5% \"Ancient Circle\"+1\r\n\"High Jump\": Enmity reduction +29%\r\n" +
            "Weapon skill damage +10%\r\nWyvern: HP+27%");

        parsed.Cleared.Should().NotContain("Weapon Skill Damage");
        parsed.Stats.Should().NotContainKey("Enmity");
    }

    [Fact]
    public void Parse_PeltastsSchynbalds3_SpiritJumpLineIsCutOut_DamageTakenStays()
    {
        var parsed = ItemDescriptionParser.Parse(
            "DEF:108 HP+45 STR+31\r\nHaste+6% \"Spirit Jump\": TP+90\r\nDamage taken-11%\r\nWyvern: Accuracy+60");

        parsed.Stats["DT"].Should().Be(-11);
    }

    [Fact]
    public void Parse_MaculeleTiara3_ClimacticFlourishBlock()
    {
        var parsed = ItemDescriptionParser.Parse(
            "DEF:131 HP+71 STR+31\r\nAccuracy+61 Attack+71\r\nHaste+8% \"Store TP\"+10\r\nWeapon skill damage +12%\r\n" +
            "Climactic Flourish: Critical hit rate+1\r\nCritical hit damage +31%\r\nSet: Augments \"Samba\"");

        parsed.Ability["Climactic Flourish"].Should().BeEquivalentTo(
            new Dictionary<string, double> { ["Crit Rate"] = 1, ["Crit Damage"] = 31 });
        parsed.Cleared.Should().Contain(["Crit Rate", "Crit Damage"]);
        parsed.Cleared.Should().NotContain("Weapon Skill Damage");
    }

    [Fact]
    public void Parse_ArbatelPants2_GrimoireLineIsCutOut_TheStatsAfterItStay()
    {
        var parsed = ItemDescriptionParser.Parse(
            "DEF:124 HP+58 MP+64\r\nAccuracy+53 Magic Accuracy+53\r\nEnfeebling magic skill +23\r\n" +
            "\"Penury\" and \"Parsimony\"+5\r\nGrimoire: Magic Accuracy+31\r\nHaste+5% Damage taken-11%\r\nSet: Augments grimoire");

        parsed.Ability["Grimoire"].Should().BeEquivalentTo(new Dictionary<string, double> { ["Magic Accuracy"] = 31 });
        parsed.Stats["DT"].Should().Be(-11);
        parsed.Cleared.Should().BeEmpty("the main text has its own Magic Accuracy");
    }

    [Theory]
    // Pedagogy Mortarboard +4, Pedagogy Mortarboard +2, Academic's Loafers +4.
    [InlineData("Magic burst damage II +4\r\nArts: casting time -13%", "Arts", -13)]
    [InlineData("Magic burst damage II +2\r\nGrimoire: Spellcasting time -12%", "Grimoire", -12)]
    [InlineData("DEF:88 Haste+3% Enmity-8\r\nArts casting time -12%\r\nArts: Magic Accuracy+20", "Arts", -12)]
    public void Parse_ArtsAndGrimoireCastingTime_AreAbilityStats(string description, string ability, double expected)
    {
        var parsed = ItemDescriptionParser.Parse(description);

        parsed.Ability[ability]["Spellcasting Time%"].Should().Be(expected);
        parsed.Stats.Keys.Should().NotContain(k => k.Contains("Spellcasting"));
        parsed.Cleared.Should().Contain(ability + " Spellcasting Time%", "the old flat key is replaced by the ability stat");
    }

    [Fact]
    public void Parse_AcademicsLoafers4_BothArtsLinesGoToArts()
    {
        var parsed = ItemDescriptionParser.Parse("DEF:88 Haste+3% Enmity-8\r\nArts casting time -12%\r\nArts: Magic Accuracy+20");

        parsed.Ability["Arts"].Should().BeEquivalentTo(
            new Dictionary<string, double> { ["Spellcasting Time%"] = -12, ["Magic Accuracy"] = 20 });
        parsed.Stats["Enmity"].Should().Be(-8);
    }

    [Fact]
    public void Parse_TurmsMittens_ParryLine()
    {
        var parsed = ItemDescriptionParser.Parse(
            "DEF:113 HP+74 STR+12\r\nAccuracy+49 Evasion+80\r\nHaste+4% \"Regen\"+6\r\nParry: Recover HP+100");

        parsed.Ability.Keys.Should().Equal("Parry");
        parsed.Stats["Regen"].Should().Be(6);
    }
}
