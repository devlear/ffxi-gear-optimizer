using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Gear.Import;

namespace FFXIGearOptimizer.Tests.Gear.Import;

public class GearJsonEnricherTests
{
    private static readonly string FixtureDir = Path.Combine(AppContext.BaseDirectory, "Gear", "Import", "Fixtures");

    private static JsonArray Arr(string json) => (JsonArray)JsonNode.Parse(json)!;

    private static Dictionary<string, JsonArray> Files(JsonArray head) => new() { ["head.json"] = head };

    private static ExportItem Export(string name, string logName, string description) =>
        new(name, logName, description, "test.xml");

    private static string Serialize(JsonArray array) => array.ToJsonString(new JsonSerializerOptions
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    });

    private static JsonArray LoadFixtureHead() => Arr(File.ReadAllText(Path.Combine(FixtureDir, "head.json")));

    private static IReadOnlyList<GearOverride> LoadFixtureOverrides() =>
        GearOverride.Load(Path.Combine(FixtureDir, "overrides.json"));

    // JSON integers are int-backed nodes, so GetValue<double> would throw; read through the text.
    private static double Num(JsonNode? node) =>
        double.Parse(node!.ToJsonString(), System.Globalization.CultureInfo.InvariantCulture);

    private const string CureDescription = "\"Cure\" potency +5%";

    [Fact]
    public void Matches_ByName_ThenTitleCasedLogName_ThenName2_ThenAlias()
    {
        var head = Arr("""
            [
              { "Name": "Alpha Cap", "Name2": "x1" },
              { "Name": "Beta Cap Of Testing", "Name2": "x2" },
              { "Name": "Gamma Hat Plus", "Name2": "Gamma Hat +1" },
              { "Name": "Delta Cap", "Name2": "x4", "Aliases": [ "Delt. Cap" ] }
            ]
            """);
        var exports = new[]
        {
            Export("alpha cap", "alpha cap", CureDescription),                     // Name, case-insensitive
            Export("Beta Cap", "beta cap of testing", CureDescription),            // title-cased log name
            Export("Gamma Hat +1", "gamma hat +1", CureDescription),               // Name2
            Export("Delt. Cap", "delt. cap", CureDescription),                     // alias
        };

        var report = new GearJsonEnricher().Enrich(Files(head), exports, []);

        foreach (var item in head)
            Num(item!["Cure Potency"]).Should().Be(5, item["Name"]!.ToString());
        report.EnrichedPerFile["head.json"].Should().Be(4);
        report.UnmatchedExportNames.Should().BeEmpty();
    }

    [Fact]
    public void PreservesOtherKeysAndOrder()
    {
        var head = Arr("""[ { "Name": "Alpha Cap", "HP": 10, "Jobs": [ "whm" ], "Name2": "Alpha Cap" } ]""");

        new GearJsonEnricher().Enrich(Files(head), [Export("Alpha Cap", "alpha cap", CureDescription)], []);

        ((JsonObject)head[0]!).Select(p => p.Key)
            .Should().Equal("Name", "HP", "Jobs", "Name2", "Cure Potency");
        head[0]!["HP"]!.GetValue<int>().Should().Be(10);
    }

    [Fact]
    public void NormalizesDamageTakenSign_FromDescription()
    {
        var head = Arr("""
            [
              { "Name": "Alpha Cap", "PDT": 4 },
              { "Name": "Unmatched Cap", "PDT": 3 },
              { "Name": "Fine Cap", "PDT": -2 }
            ]
            """);

        var report = new GearJsonEnricher().Enrich(
            Files(head), [Export("Alpha Cap", "alpha cap", "Physical Damage taken-4%")], []);

        Num(head[0]!["PDT"]).Should().Be(-4);
        Num(head[1]!["PDT"]).Should().Be(3);
        report.PositiveDamageTakenUnverified.Should().ContainSingle().Which.Should().Contain("Unmatched Cap");
    }

    [Fact]
    public void PositiveDamageTaken_OnMatchedItem_IsListedUnlessVerifiedByDescription()
    {
        var head = Arr("""
            [
              { "Name": "No Dt Cap", "PDT": 4 },
              { "Name": "Increase Cap", "PDT": 3 }
            ]
            """);
        var exports = new[]
        {
            Export("No Dt Cap", "no dt cap", "DEF:10 HP+5"),
            Export("Increase Cap", "increase cap", "Physical Damage taken +3%"),
        };

        var report = new GearJsonEnricher().Enrich(Files(head), exports, []);

        Num(head[1]!["PDT"]).Should().Be(3);
        report.PositiveDamageTakenUnverified.Should().ContainSingle().Which.Should().Contain("No Dt Cap");
    }

    [Fact]
    public void DescriptionKeysOverwrite_AbsentKeysUntouched()
    {
        var head = Arr("""
            [
              { "Name": "Alpha Cap", "SIRD": 5 },
              { "Name": "Other Cap", "Fast Cast": 4 }
            ]
            """);

        new GearJsonEnricher().Enrich(
            Files(head), [Export("Alpha Cap", "alpha cap", "Spell interruption rate down 10%")], []);

        Num(head[0]!["SIRD"]).Should().Be(10);
        Num(head[1]!["Fast Cast"]).Should().Be(4);
    }

    [Fact]
    public void WritesUnquantified_AsStringArray()
    {
        var head = Arr("""[ { "Name": "Alpha Cap" } ]""");

        var report = new GearJsonEnricher().Enrich(
            Files(head), [Export("Alpha Cap", "alpha cap", "Enhances \"Resist Silence\" effect")], []);

        head[0]!["Unquantified"].Should().BeAssignableTo<JsonArray>();
        ((JsonArray)head[0]!["Unquantified"]!).Select(n => n!.GetValue<string>()).Should().Equal("Resist Silence");
        head[0]!.AsObject().ContainsKey("Resist Silence").Should().BeFalse();
        report.UnquantifiedCount.Should().Be(1);
    }

    [Fact]
    public void Override_PatchesStats()
    {
        var head = LoadFixtureHead();

        new GearJsonEnricher().Enrich(Files(head), [], LoadFixtureOverrides());

        var ebers = head.Single(n => n!["Name"]!.ToString() == "Ebers Cap")!;
        Num(ebers["Resist Silence"]).Should().Be(5);
        ebers["MND"]!.GetValue<int>().Should().Be(40);
    }

    [Fact]
    public void Override_PatchedStat_RemovesItFromUnquantified()
    {
        var head = Arr("""[ { "Name": "Ebers Cap" } ]""");
        var exports = new[] { Export("Ebers Cap", "ebers cap", "Enhances \"Resist Silence\" effect") };
        GearOverride[] overrides = [new("Ebers Cap", null, new() { ["Resist Silence"] = 5 })];

        new GearJsonEnricher().Enrich(Files(head), exports, overrides);

        Num(head[0]!["Resist Silence"]).Should().Be(5);
        head[0]!.AsObject().ContainsKey("Unquantified").Should().BeFalse();
    }

    [Fact]
    public void Override_WithBaseItem_CreatesVariantInSameFile()
    {
        var head = LoadFixtureHead();
        var exports = new[] { Export("Kaykaus Cap +1", "kaykaus cap +1", "\"Cure\" potency +10%") };

        new GearJsonEnricher().Enrich(Files(head), exports, LoadFixtureOverrides());

        head.Should().HaveCount(3);
        var variant = (JsonObject)head.Single(n => n!["Name"]!.ToString() == "Kaykaus Cap +1 (Path D)")!;
        variant["Name2"]!.ToString().Should().Be("Kaykaus Cap +1 (Path D)");
        ((JsonArray)variant["Aliases"]!).Should().BeEmpty();
        variant["HP"]!.GetValue<int>().Should().Be(50);          // copied from base
        variant["IconId"]!.GetValue<int>().Should().Be(1);       // copied from base
        Num(variant["Cure Potency"]).Should().Be(11); // override beats description
        Num(variant["Fast Cast"]).Should().Be(3);
        var baseItem = head.Single(n => n!["Name"]!.ToString() == "Kaykaus Cap +1")!;
        Num(baseItem["Cure Potency"]).Should().Be(10);
        baseItem["Aliases"]!.AsArray().Should().ContainSingle();
    }

    [Fact]
    public void Override_UnknownName_Throws()
    {
        var head = Arr("""[ { "Name": "Alpha Cap" } ]""");
        GearOverride[] overrides = [new("Nonexistent Cap", null, new() { ["Fast Cast"] = 1 })];

        var act = () => new GearJsonEnricher().Enrich(Files(head), [], overrides);

        act.Should().Throw<InvalidOperationException>().WithMessage("*Nonexistent Cap*");
    }

    [Fact]
    public void PercentHp_ReplacesTheImportsMisreadFlatHp_OnlyWhenItIsTheMisreadValue()
    {
        var head = Arr("""[ { "Name": "Pct Cap", "HP": 10 }, { "Name": "Augmented Cap", "HP": 60 } ]""");
        var exports = new[]
        {
            Export("Pct Cap", "pct cap", "HP+10% MP+20"),
            Export("Augmented Cap", "augmented cap", "HP+10%"),
        };

        new GearJsonEnricher().Enrich(Files(head), exports, []);

        var pct = head[0]!.AsObject();
        pct.ContainsKey("HP").Should().BeFalse();
        Num(pct["HP%"]).Should().Be(10);
        Num(head[1]!["HP"]).Should().Be(60); // not the misread 10: kept
        Num(head[1]!["HP%"]).Should().Be(10);
    }

    [Fact]
    public void Override_WithSlot_CreatesNewItemOnce_AndPatchesItOnRerun()
    {
        var path = Path.Combine(Path.GetTempPath(), $"overrides-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, """
            [ { "Name": "New Belt", "Slot": "waist", "Jobs": [ "all" ],
                "Stats": { "DT": -3, "HP%": 10, "Magic Evasion": 15 } } ]
            """);
        IReadOnlyList<GearOverride> overrides;
        try { overrides = GearOverride.Load(path); }
        finally { File.Delete(path); }
        var waist = Arr("""[ { "Name": "Old Belt", "HP": 5 } ]""");
        var files = new Dictionary<string, JsonArray> { ["head.json"] = LoadFixtureHead(), ["waist.json"] = waist };

        new GearJsonEnricher().Enrich(files, [], overrides);
        new GearJsonEnricher().Enrich(files, [], overrides);

        waist.Should().HaveCount(2);
        var belt = (JsonObject)waist.Single(n => n!["Name"]!.ToString() == "New Belt")!;
        belt["Name2"]!.ToString().Should().Be("New Belt");
        belt["Jobs"]!.AsArray().Select(j => j!.ToString()).Should().Equal("all");
        Num(belt["DT"]).Should().Be(-3);
        Num(belt["HP%"]).Should().Be(10);
        Num(belt["Magic Evasion"]).Should().Be(15);
    }

    [Fact]
    public void Override_WithSlot_PatchesTheExistingItemInThatFile()
    {
        var waist = Arr("""[ { "Name": "Plat. Belt", "HP": 10, "IconId": 7, "Jobs": [ "whm" ] } ]""");
        var files = new Dictionary<string, JsonArray> { ["waist.json"] = waist };
        GearOverride[] overrides =
            [new("Plat. Belt", null, new() { ["HP"] = 0, ["HP%"] = 10 }) { Slot = "waist.json", Jobs = ["all"] }];

        new GearJsonEnricher().Enrich(files, [], overrides);

        var belt = waist.Should().ContainSingle().Subject!;
        Num(belt["HP"]).Should().Be(0);
        Num(belt["HP%"]).Should().Be(10);
        Num(belt["IconId"]).Should().Be(7);
        belt["Jobs"]!.AsArray().Select(j => j!.ToString()).Should().Equal("all");
    }

    [Fact]
    public void Override_WithBaseItemAndAdd_AddsAugmentsToTheBaseValues_AndKeepsTheBase()
    {
        var head = Arr("""[ { "Name": "Kaykaus Mitra +1", "MP": 38, "MND": 19, "Cure Potency": 11 } ]""");
        GearOverride[] overrides =
        [
            new("Kaykaus Mitra +1 (Path A)", "Kaykaus Mitra +1",
                new() { ["MP"] = 80, ["MND"] = 12, ["Magic Accuracy"] = 20, ["Cure Spellcasting Time%"] = -7 }) { Add = true },
        ];

        new GearJsonEnricher().Enrich(Files(head), [], overrides);
        new GearJsonEnricher().Enrich(Files(head), [], overrides); // a rerun re-copies the base: no double add

        head.Should().HaveCount(2);
        Num(head[0]!["MP"]).Should().Be(38);
        var a = head[1]!;
        Num(a["MP"]).Should().Be(118);
        Num(a["MND"]).Should().Be(31);
        Num(a["Magic Accuracy"]).Should().Be(20);
        Num(a["Cure Spellcasting Time%"]).Should().Be(-7);
        Num(a["Cure Potency"]).Should().Be(11); // not augmented: the base value
    }

    [Fact]
    public void Override_WithSlot_NewItemWithoutJobs_Throws()
    {
        var files = new Dictionary<string, JsonArray> { ["waist.json"] = Arr("[]") };
        GearOverride[] overrides = [new("Jobless Belt", null, new() { ["DT"] = -1 }) { Slot = "waist" }];

        var act = () => new GearJsonEnricher().Enrich(files, [], overrides);

        act.Should().Throw<InvalidOperationException>().WithMessage("*Jobless Belt*jobs*");
    }

    [Fact]
    public void Override_UnknownBaseItem_Throws()
    {
        var head = Arr("""[ { "Name": "Alpha Cap" } ]""");
        GearOverride[] overrides = [new("Variant", "Missing Base", new())];

        var act = () => new GearJsonEnricher().Enrich(Files(head), [], overrides);

        act.Should().Throw<InvalidOperationException>().WithMessage("*Missing Base*");
    }

    [Fact]
    public void Enrich_IsIdempotent()
    {
        var head = LoadFixtureHead();
        var exports = new[]
        {
            Export("Kaykaus Cap +1", "kaykaus cap +1", "\"Cure\" potency +10% Physical Damage taken-3%"),
            Export("Ebers Cap", "ebers cap", "Enhances \"Resist Silence\" effect"),
        };
        var enricher = new GearJsonEnricher();

        enricher.Enrich(Files(head), exports, LoadFixtureOverrides());
        var first = Serialize(head);
        var reparsed = Arr(first);
        enricher.Enrich(Files(reparsed), exports, LoadFixtureOverrides());

        Serialize(reparsed).Should().Be(first);
    }

    [Fact]
    public void FormatOnly_ChangesNoValues()
    {
        var head = LoadFixtureHead();
        var before = Serialize(head);
        var exports = new[] { Export("Kaykaus Cap +1", "kaykaus cap +1", "\"Cure\" potency +10%") };

        new GearJsonEnricher().Enrich(Files(head), exports, LoadFixtureOverrides(), formatOnly: true);

        Serialize(head).Should().Be(before);
    }

    [Fact]
    public void ConflictingDescriptions_KeepFirst_AndAreReported()
    {
        var head = Arr("""[ { "Name": "Alpha Cap" } ]""");
        var exports = new[]
        {
            Export("Alpha Cap", "alpha cap", "\"Cure\" potency +5%"),
            Export("Alpha Cap", "alpha cap", "\"Cure\" potency +6%"),
            Export("Alpha Cap", "alpha cap", "\"Cure\" potency +5%"),
        };

        var report = new GearJsonEnricher().Enrich(Files(head), exports, []);

        Num(head[0]!["Cure Potency"]).Should().Be(5);
        report.ConflictingDescriptions.Should().ContainSingle().Which.Should().Contain("Alpha Cap");
    }

    [Fact]
    public void UnmatchedExportWithStats_IsReported_ButEmptyOnesAreNot()
    {
        var head = Arr("""[ { "Name": "Alpha Cap" } ]""");
        var exports = new[]
        {
            Export("Mystery Cap", "mystery cap", CureDescription),
            Export("Plain Cap", "plain cap", "DEF:10 HP+5"),
        };

        var report = new GearJsonEnricher().Enrich(Files(head), exports, []);

        report.UnmatchedExportNames.Should().Equal("Mystery Cap");
    }

    [Theory]
    [InlineData("kaykaus cap +1", "Kaykaus Cap +1")]
    [InlineData("ebers cap", "Ebers Cap")]
    [InlineData("", "")]
    public void ToTitleCase_MatchesPowerShellBehaviour(string input, string expected) =>
        GearJsonEnricher.ToTitleCase(input).Should().Be(expected);

    [Fact]
    public void RenderReport_ListsSections()
    {
        var report = new EnrichmentReport(
            new() { ["head.json"] = 3 }, ["Mystery Cap"], 2, ["head.json: Foo (PDT 3)"], ["Alpha Cap: x"]);

        var markdown = GearJsonEnricher.RenderReport(report);

        markdown.Should().Contain("head.json").And.Contain("Mystery Cap").And.Contain("Foo").And.Contain("Alpha Cap");
    }

    [Fact]
    public void ExportItemReader_ReadsMultilineDescription()
    {
        var items = ExportItemReader.Read(Path.Combine(FixtureDir, "export.xml")).ToList();

        var multi = items.Single(i => i.Name == "Multi Cap");
        multi.Description.Should().Contain("DEF:10").And.Contain("Enmity-2");
        multi.LogNameSingular.Should().Be("multi cap");
        multi.SourceFile.Should().Be("export.xml");
    }

    [Fact]
    public void ExportItemReader_SkipsInvalidAndHexedItems_AndIgnoresNestedFields()
    {
        var items = ExportItemReader.Read(Path.Combine(FixtureDir, "export.xml")).ToList();

        items.Select(i => i.Name).Should().Equal("Multi Cap", "Kaykaus Cap +1");
    }

    [Fact]
    public void UnityAndWeather_AreWritten_StaleWeatherBaseStatsRemoved_AndARerunChangesNothing()
    {
        // As an older import left them: the weather line read as base Accuracy/Attack, the Unity line's bottom value.
        var head = Arr("""
            [
              { "Name": "Rain Kote", "Accuracy": 30, "Attack": 30, "Subtle Blow": 1, "DEX": 34 },
              { "Name": "Ranked Cloak", "Name2": "Ranked Cloak R15", "Magic Accuracy": 118 }
            ]
            """);
        var exports = new[]
        {
            Export("Rain Kote", "rain kote",
                "DEX+34\nUnity Ranking: \"Subtle Blow\"+1～7\nRainy weather: Accuracy+30 Attack+30"),
            Export("Ranked Cloak", "ranked cloak", "HP+91\nUnity Ranking: Magic Accuracy+10～20"),
        };

        var report = new GearJsonEnricher().Enrich(Files(head), exports, []);
        var first = Serialize(head);

        var kote = head[0]!.AsObject();
        kote.ContainsKey("Accuracy").Should().BeFalse();
        kote.ContainsKey("Attack").Should().BeFalse();
        Num(kote["Subtle Blow"]).Should().Be(7);
        Num(kote["DEX"]).Should().Be(34);
        Num(kote[GearJsonEnricher.WeatherStatsKey]!["Water"]!["Accuracy"]).Should().Be(30);
        Num(kote[GearJsonEnricher.WeatherStatsKey]!["Water"]!["Attack"]).Should().Be(30);

        // The augmented entry already has more than the description's Unity value: it is kept and reported.
        Num(head[1]!["Magic Accuracy"]).Should().Be(118);
        report.UnityKeptExisting.Should().ContainSingle().Which.Should().Contain("Ranked Cloak");
        report.UnityItemCount.Should().Be(2);
        report.WeatherItemsPerElement.Should().BeEquivalentTo(new Dictionary<string, int> { ["Water"] = 1 });

        new GearJsonEnricher().Enrich(Files(head), exports, []);
        Serialize(head).Should().Be(first);
    }

    [Fact]
    public void SlotAndAbilityStats_AreWritten_StaleBaseStatsRemoved_AndARerunChangesNothing()
    {
        // As an older import left them: Boii Earring's right-ear stats and a Grimoire casting time as base stats.
        var head = Arr("""
            [
              { "Name": "Boii Earring", "DA": 7, "Subtle Blow": 5 },
              { "Name": "Peda. Hat", "INT": 30, "Grimoire Spellcasting Time%": -12 }
            ]
            """);
        var exports = new[]
        {
            Export("Boii Earring", "boii earring", "Right ear: \"Double Attack\"+7%\n\"Subtle Blow\"+5"),
            Export("Peda. Hat", "peda. hat", "INT+30\nGrimoire: Spellcasting time -12%"),
        };

        var report = new GearJsonEnricher().Enrich(Files(head), exports, []);
        var first = Serialize(head);

        var earring = head[0]!.AsObject();
        earring.ContainsKey("DA").Should().BeFalse();
        earring.ContainsKey("Subtle Blow").Should().BeFalse();
        Num(earring[GearJsonEnricher.SlotStatsKey]!["ear2"]!["DA"]).Should().Be(7);
        Num(earring[GearJsonEnricher.SlotStatsKey]!["ear2"]!["Subtle Blow"]).Should().Be(5);

        var hat = head[1]!.AsObject();
        hat.ContainsKey("Grimoire Spellcasting Time%").Should().BeFalse();
        Num(hat[GearJsonEnricher.AbilityStatsKey]!["Grimoire"]!["Spellcasting Time%"]).Should().Be(-12);
        Num(hat["INT"]).Should().Be(30);

        report.SlotItemsPerSlot.Should().BeEquivalentTo(new Dictionary<string, int> { ["ear2"] = 1 });
        report.AbilityItemsPerAbility.Should().BeEquivalentTo(new Dictionary<string, int> { ["Grimoire"] = 1 });

        new GearJsonEnricher().Enrich(Files(head), exports, []);
        Serialize(head).Should().Be(first);
    }

    [Fact]
    public void FillIfMissing_AddsDroppedStats_ButKeepsExistingValues()
    {
        var head = Arr("""
            [
              { "Name": "Plain Hat", "INT": 10 },
              { "Name": "Augmented Hat", "Magic Attack": 50 }
            ]
            """);
        var exports = new[]
        {
            Export("Plain Hat", "plain hat", "INT+10 \"Magic Atk. Bonus\"+35 Magic Damage+32"),
            Export("Augmented Hat", "augmented hat", "\"Magic Atk. Bonus\"+40 Magic Damage+20"),
        };

        new GearJsonEnricher().Enrich(Files(head), exports, []);
        new GearJsonEnricher().Enrich(Files(head), exports, []); // a rerun changes nothing

        Num(head[0]!["Magic Attack"]).Should().Be(35);
        Num(head[0]!["Magic Damage"]).Should().Be(32);
        Num(head[1]!["Magic Attack"]).Should().Be(50, "a hand-entered (augmented) value is kept");
        Num(head[1]!["Magic Damage"]).Should().Be(20);
    }
}
