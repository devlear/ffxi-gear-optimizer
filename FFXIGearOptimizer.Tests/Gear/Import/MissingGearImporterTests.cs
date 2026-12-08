using System.Text.Json.Nodes;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Gear.Import;

namespace FFXIGearOptimizer.Tests.Gear.Import;

public class MissingGearImporterTests
{
    private const string AllJobs = "007FFFFE";

    private static ExportItem Armor(string name, string logName, string slots, string description = "",
        string level = "99", string jobs = AllJobs, string flags = "0800", string id = "100") =>
        new(name, logName, description, "ArmorDatExport.xml")
        {
            Slots = slots, Level = level, ILevel = "0", Jobs = jobs, Flags = flags, Id = id,
        };

    private static ExportItem Weapon(string name, string slots, string skill, string damage, string delay,
        string description = "") =>
        new(name, name.ToLowerInvariant(), description, "WeaponDatExport.xml")
        {
            Slots = slots, Level = "99", ILevel = "0", Jobs = AllJobs, Flags = "0800", Id = "200",
            Skill = skill, Damage = damage, Delay = delay,
        };

    private static Dictionary<string, JsonArray> EmptyFiles() =>
        MissingGearImporter.SlotFiles.Values.Distinct().ToDictionary(f => f, _ => new JsonArray());

    [Fact]
    public void Imports_Level99Items_IntoTheirSlotFile()
    {
        var files = EmptyFiles();

        var report = MissingGearImporter.Import(files,
        [
            Armor("Staunch Tathlum +1", "staunch tathlum +1", "0008", "Damage taken -3%"),
            Armor("Tantalic Cape", "tantalic cape", "8000"),
            Armor("Shneddick Ring", "shneddick ring", "6000"),
            Armor("Old Ring", "old ring", "6000", level: "75"),
        ]);

        files["ammo.json"].Should().ContainSingle();
        files["back.json"].Should().ContainSingle();
        files["rings.json"].Select(i => (string?)i!["Name"]).Should().Equal("Shneddick Ring");
        report.AddedPerFile.Should().BeEquivalentTo(new Dictionary<string, int>
        {
            ["ammo.json"] = 1, ["back.json"] = 1, ["rings.json"] = 1,
        });
    }

    [Fact]
    public void Skips_ItemsWithoutASlotOrAJob()
    {
        var files = EmptyFiles();

        MissingGearImporter.Import(files,
        [
            Armor("Key Item Thing", "key item thing", "0000"),
            Armor("Nobody's Cap", "nobody's cap", "0010", jobs: "00000000"),
            Armor("Odd Slot", "odd slot", "0011"),
        ]);

        files.Values.Should().AllSatisfy(a => a.Should().BeEmpty());
    }

    [Fact]
    public void Skips_ItemsAlreadyPresent_ByName_Name2_Alias_OrTitleCasedLogName_InAnyFile()
    {
        var files = EmptyFiles();
        files["head.json"] = (JsonArray)JsonNode.Parse("""
            [
              { "Name": "Alpha Cap", "Name2": "Alpha Cap R15" },
              { "Name": "Beta Cap", "Name2": "Beta Cap", "Aliases": [ "Bet. Cap" ] },
              { "Name": "Gamma Cap Of Testing", "Name2": "Gamma Cap Of Testing" }
            ]
            """)!;
        files["rings.json"] = (JsonArray)JsonNode.Parse("""[ { "Name": "Delta Ring", "Name2": "Delta Ring" } ]""")!;
        var before = files["head.json"].ToJsonString();

        MissingGearImporter.Import(files,
        [
            Armor("alpha cap", "alpha cap", "0010"),
            Armor("Alpha Cap R15", "alpha cap r15", "0010"),
            Armor("Bet. Cap", "beta cap", "0010"),
            Armor("Gamma Cap", "gamma cap of testing", "0010"),
            Armor("Delta Ring", "delta ring", "0010"), // present in another file
            Armor("Epsilon Cap", "epsilon cap", "0010"),
            Armor("Epsilon Cap", "epsilon cap", "0010", description: "STR+9"), // a second copy: first wins
        ]);

        files["head.json"].Select(i => (string?)i!["Name"]).Should()
            .Equal("Alpha Cap", "Beta Cap", "Gamma Cap Of Testing", "Epsilon Cap");
        files["head.json"].ToJsonString().Should().StartWith(before[..^1], "existing items are not touched");
        files["head.json"][3]!.AsObject().ContainsKey("STR").Should().BeFalse();
    }

    [Fact]
    public void Imports_NamedLowerLevelItems_OnlyWhenTheyAreAskedFor()
    {
        var files = EmptyFiles();
        var wanted = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Tatsumaki Sitagoromo" };

        var report = MissingGearImporter.Import(files,
        [
            Armor("Tatsu. Sitagoromo", "tatsumaki sitagoromo", "0080", "DEF:31 INT+2", level: "75"),
            Armor("Old Ring", "old ring", "6000", level: "75"),
        ], wanted);

        files["legs.json"].Select(i => (string?)i!["Name"]).Should().Equal("Tatsumaki Sitagoromo");
        files["rings.json"].Should().BeEmpty();
        report.AddedNames.Should().ContainSingle();
    }

    [Fact]
    public void BuildsArmor_LikeTheImportScript()
    {
        var files = EmptyFiles();

        MissingGearImporter.Import(files,
        [
            Armor("Taru. Shorts +1", "tarutaru shorts +1", "0080",
                "DEF:20 HP+15 STR+3 dex-2\nAccuracy+5 Attack+6 Ranged Accuracy+4\nHaste-3% \"Store TP\"+2\nPhysical Damage taken -4%",
                jobs: "00000006", flags: "F840", id: "15000"),
        ]);

        var item = files["legs.json"].Single()!.AsObject();
        item.Select(p => p.Key).Should().Equal(
            "Name", "IconId", "Defense", "HP", "STR", "DEX", "Ranged Accuracy", "Accuracy", "Attack", "Store TP",
            "Gear Haste", "Jobs", "Name2", "Aliases", "Rare");
        ((string?)item["Name"]).Should().Be("Tarutaru Shorts +1");
        ((string?)item["Name2"]).Should().Be("Tarutaru Shorts +1");
        item["Aliases"]!.AsArray().Select(a => (string?)a).Should().Equal("Taru. Shorts +1");
        item["Jobs"]!.AsArray().Select(j => (string?)j).Should().Equal("war", "mnk");
        ((int)item["IconId"]!).Should().Be(15000);
        ((int)item["DEX"]!).Should().Be(-2, "PowerShell -match ignores case");
        ((int)item["Gear Haste"]!).Should().Be(3, "the script stores haste as a positive number");
        item.ContainsKey("PDT").Should().BeFalse("\"taken -4%\" has a space, which the script's pattern does not allow");
        item.ContainsKey("DMG").Should().BeFalse("armor exports have no damage or delay");
        ((bool)item["Rare"]!).Should().BeTrue();
    }

    [Fact]
    public void SubSlotItems_AreTypedGripFromWeaponExports_AndShieldFromArmorExports()
    {
        var files = EmptyFiles();

        MissingGearImporter.Import(files,
        [
            Weapon("Test Strap", "0002", "00", "0", "0"),
            Armor("Test Shield", "test shield", "0002"),
        ]);

        var byName = files["shields.json"].ToDictionary(i => (string)i!["Name"]!, i => (string?)i!["Type"]);
        byName["Test Strap"].Should().Be("Grip", "a grip needs a two-handed weapon in main");
        byName["Test Shield"].Should().Be("Shield");
    }

    [Fact]
    public void BuildsWeapons_WithSkillType_Damage_AndDelay()
    {
        var files = EmptyFiles();

        MissingGearImporter.Import(files,
        [
            Weapon("Test Knife", "0003", "02", "100", "190"),
            Weapon("Test Gun", "0004", "1A", "200", "480"),
            Weapon("Test Tathlum", "0008", "00", "0", "999"),
        ]);

        var knife = files["weapons.json"].Single()!;
        ((string?)knife["Skill Type"]).Should().Be("Dagger");
        ((int)knife["DMG"]!).Should().Be(100);
        ((int)knife["Delay"]!).Should().Be(190);
        ((string?)files["ranged.json"].Single()!["Skill Type"]).Should().Be("Marksmanship");
        var tathlum = files["ammo.json"].Single()!.AsObject();
        tathlum.ContainsKey("Skill Type").Should().BeFalse();
        ((int)tathlum["Delay"]!).Should().Be(999);
        tathlum.ContainsKey("Rare").Should().BeFalse();
        tathlum["Aliases"]!.AsArray().Should().BeEmpty();
    }

    [Theory]
    [InlineData("007FFFFE", new[] { "all" })]
    [InlineData("001FFFFE", new[] { "all" })] // 20 of 22 jobs
    [InlineData("00000080", new[] { "pld" })]
    [InlineData("00400002", new[] { "war", "run" })]
    [InlineData("00000001", new string[0])] // bit 0 is not a job
    [InlineData("", new string[0])]
    public void DecodeJobs_MatchesTheScript(string hex, string[] expected) =>
        MissingGearImporter.DecodeJobs(hex).Should().Equal(expected);
}
