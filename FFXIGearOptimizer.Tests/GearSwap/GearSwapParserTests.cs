using FFXIGearOptimizer.Core.GearSwap.Services;
using AwesomeAssertions;
using Xunit;

namespace FFXIGearOptimizer.Tests.GearSwap;

public class GearSwapParserTests : IDisposable
{
    private readonly GearSwapParser _parser = new();
    private readonly List<string> _tempFiles = new();

    [Fact]
    public void Parse_InfersCharacterAndJobFromFilename()
    {
        var file = Lua("Staesse_Rdm_Gear.lua", "function init_gear_sets() end");
        var result = _parser.Parse(file);
        result.CharacterName.Should().Be("Staesse");
        result.Job.Should().Be("Rdm");
    }

    [Fact]
    public void Parse_SimpleDirectSet()
    {
        var file = Lua("Test_War_Gear.lua", """
            function init_gear_sets()
                sets.precast.FC = {head="Nahtirah Hat",body="Inyanga Jubbah +2"}
            end
            """);
        var result = _parser.Parse(file);
        var set = result.Sets.Should().ContainSingle(s => s.Name == "sets.precast.FC").Which;
        set.Slots["head"]!.ItemName.Should().Be("Nahtirah Hat");
        set.Slots["body"]!.ItemName.Should().Be("Inyanga Jubbah +2");
        set.IsPartial.Should().BeFalse();
    }

    [Fact]
    public void Parse_LeftEarIsEar1_RightEarIsEar2()
    {
        // GearSwap's left_ear/right_ear are ear1/ear2 (and left_ring/right_ring ring1/ring2); right-ear stats need ear2.
        var file = Lua("Test_War_Gear.lua", """
            function init_gear_sets()
                sets.engaged = {left_ear="Telos Earring",right_ear="Boii Earring",left_ring="Chirich Ring",right_ring="Niqmaddu Ring"}
            end
            """);
        var set = _parser.Parse(file).Sets.Should().ContainSingle(s => s.Name == "sets.engaged").Which;
        set.Slots["ear1"]!.ItemName.Should().Be("Telos Earring");
        set.Slots["ear2"]!.ItemName.Should().Be("Boii Earring");
        set.Slots["ring1"]!.ItemName.Should().Be("Chirich Ring");
        set.Slots["ring2"]!.ItemName.Should().Be("Niqmaddu Ring");
    }

    [Fact]
    public void Parse_NamedVariantBracketNotation()
    {
        var file = Lua("Test_Rdm_Gear.lua", """
            function init_gear_sets()
                sets.precast.WS['Requiescat'] = {head="Viti. Chapeau +4",neck="Fotia gorget"}
            end
            """);
        var result = _parser.Parse(file);
        result.Sets.Should().ContainSingle(s => s.Name == "sets.precast.WS['Requiescat']");
    }

    [Fact]
    public void Parse_SetCombine_MergesBaseWithOverrides()
    {
        var file = Lua("Test_War_Gear.lua", """
            function init_gear_sets()
                sets.precast.FC = {head="Nahtirah Hat",body="Base Body"}
                sets.precast.FC.Impact = set_combine(sets.precast.FC, {body="Twilight Cloak"})
            end
            """);
        var result = _parser.Parse(file);
        var impact = result.Sets.Should().ContainSingle(s => s.Name == "sets.precast.FC.Impact").Which;
        impact.Slots["head"]!.ItemName.Should().Be("Nahtirah Hat");
        impact.Slots["body"]!.ItemName.Should().Be("Twilight Cloak");
        impact.IsPartial.Should().BeFalse();
    }

    [Fact]
    public void Parse_SetCombine_EmptySlotStoredAsNull()
    {
        var file = Lua("Test_War_Gear.lua", """
            function init_gear_sets()
                sets.precast.FC = {head="Nahtirah Hat",body="Base Body"}
                sets.precast.FC.Impact = set_combine(sets.precast.FC, {head=empty})
            end
            """);
        var result = _parser.Parse(file);
        var impact = result.Sets.First(s => s.Name == "sets.precast.FC.Impact");
        impact.Slots.ContainsKey("head").Should().BeTrue();
        impact.Slots["head"].Should().BeNull();
    }

    [Fact]
    public void Parse_SetCombine_ForwardRefMarksPartial()
    {
        var file = Lua("Test_War_Gear.lua", """
            function init_gear_sets()
                sets.precast.FC.Impact = set_combine(sets.precast.FC, {body="Twilight Cloak"})
                sets.precast.FC = {head="Nahtirah Hat"}
            end
            """);
        var result = _parser.Parse(file);
        var impact = result.Sets.First(s => s.Name == "sets.precast.FC.Impact");
        impact.IsPartial.Should().BeTrue();
    }

    [Fact]
    public void Parse_GearVariable_SubstitutedInSet()
    {
        var file = Lua("Test_War_Gear.lua", """
            function user_job_setup()
                gear.wsd_jse_back = { name="Sucellos's Cape", augments={'STR+20','Accuracy+20',}}
            end
            function init_gear_sets()
                sets.precast.WS = {back=gear.wsd_jse_back,head="Test Hat"}
            end
            """);
        var result = _parser.Parse(file);
        var ws = result.Sets.First(s => s.Name == "sets.precast.WS");
        ws.Slots["back"]!.ItemName.Should().Be("Sucellos's Cape");
        ws.Slots["back"]!.Augments.Should().Contain("STR+20");
    }

    [Fact]
    public void Parse_Alias_CopiesSlotsFromSource()
    {
        var file = Lua("Test_Rdm_Gear.lua", """
            function init_gear_sets()
                sets.precast.WS['Chant Du Cygne'] = {head="Blistering Sallet +1",body="Malignance Tabard"}
                sets.precast.WS['Evisceration'] = sets.precast.WS['Chant Du Cygne']
            end
            """);
        var result = _parser.Parse(file);
        var evis = result.Sets.First(s => s.Name == "sets.precast.WS['Evisceration']");
        evis.Slots["head"]!.ItemName.Should().Be("Blistering Sallet +1");
    }

    [Fact]
    public void Parse_MultilineSet_AllSlotsExtracted()
    {
        var file = Lua("Test_War_Gear.lua", """
            function init_gear_sets()
                sets.precast.WS = {ammo="Oshasha's treatise",
                    head="Viti. Chapeau +4",neck="Fotia gorget",ear1="Moonshade Earring",
                    body="Nyame mail",hands="Atrophy Gloves +4",
                    back="Sucellos's Cape",waist="Sailfi Belt +1",legs="Nyame flanchard",feet="Leth. houseaux +3"}
            end
            """);
        var result = _parser.Parse(file);
        var ws = result.Sets.First(s => s.Name == "sets.precast.WS");
        ws.Slots["head"]!.ItemName.Should().Be("Viti. Chapeau +4");
        ws.Slots["legs"]!.ItemName.Should().Be("Nyame flanchard");
        ws.Slots["ammo"]!.ItemName.Should().Be("Oshasha's treatise");
    }

    [Fact]
    public void Parse_ExtractsCategoryFromSetPath()
    {
        var file = Lua("Test_War_Gear.lua", """
            function init_gear_sets()
                sets.midcast.Cure = {head="Gende. Caubeen"}
            end
            """);
        var result = _parser.Parse(file);
        result.Sets.First(s => s.Name == "sets.midcast.Cure").Category.Should().Be("midcast");
    }

    [Fact]
    public void Parse_RangeSlot_NormalizedToRanged()
    {
        var file = Lua("Test_War_Gear.lua", """
            function init_gear_sets()
                sets.precast.WS = {range=empty,head="Test Hat"}
            end
            """);
        var result = _parser.Parse(file);
        var ws = result.Sets.First(s => s.Name == "sets.precast.WS");
        ws.Slots.ContainsKey("ranged").Should().BeTrue();
        ws.Slots["ranged"].Should().BeNull();
    }

    [Fact]
    public void Parse_SetAliasWithSubPath_CopiesAllSlots()
    {
        // sets.midcast.Temper = sets.EnhancingSkill (alias)
        // sets.midcast.Temper.DW = set_combine(sets.midcast.Temper, {...}) (sub-path)
        // ear2 slot from EnhancingSkill must survive both
        var result = _parser.ParseContent("""
            sets.EnhancingSkill = {main="Pukulatmuj +1",
                head="Befouled Crown",neck="Incanter's Torque",ear2="Mimir Earring",
                body="Viti. Tabard +4",hands="Viti. Gloves +4",
                waist="Olympus Sash",legs="Atrophy Tights +4"}
            sets.midcast.Refresh = {head="Amalric Coif +1",body="Atrophy Tabard +4",legs="Leth. Fuseau +3"}
            sets.midcast.Aquaveil = {head="Amalric Coif +1",hands="Regal Cuffs",waist="Emphatikos Rope",legs="Shedir Seraweels"}
            sets.midcast.BarElement = {legs="Shedir Seraweels"}
            sets.midcast.Temper = sets.EnhancingSkill
            sets.midcast.Temper.DW = set_combine(sets.midcast.Temper, {sub="Pukulatmuj"})
            sets.midcast.Enspell = sets.midcast.Temper
            """, "Test_Rdm");

        var enhancing = result.Sets.Should().ContainSingle(s => s.Name == "sets.EnhancingSkill").Which;
        enhancing.Slots["ear2"]!.ItemName.Should().Be("Mimir Earring");

        var temper = result.Sets.Should().ContainSingle(s => s.Name == "sets.midcast.Temper").Which;
        temper.Slots.Should().ContainKey("ear2");
        temper.Slots["ear2"]!.ItemName.Should().Be("Mimir Earring");

        var dw = result.Sets.Should().ContainSingle(s => s.Name == "sets.midcast.Temper.DW").Which;
        dw.Slots.Should().ContainKey("ear2");
        dw.Slots["ear2"]!.ItemName.Should().Be("Mimir Earring");

        var enspell = result.Sets.Should().ContainSingle(s => s.Name == "sets.midcast.Enspell").Which;
        enspell.Slots.Should().ContainKey("ear2");
        enspell.Slots["ear2"]!.ItemName.Should().Be("Mimir Earring");
    }

    [Fact]
    public void Parse_ReassignedSet_LastDefinitionWins()
    {
        // Real-world pattern: sets.midcast.Temper first defined with a full table (no ear2),
        // then later reassigned to an alias that includes ear2.
        // The UI should show ONE "Temper" entry with the final definition (ear2 present).
        var result = _parser.ParseContent("""
            sets.midcast.Temper = {head="First Head",body="First Body"}
            sets.EnhancingSkill = {head="Befouled Crown",ear2="Mimir Earring",body="Viti. Tabard +4"}
            sets.midcast.Temper = sets.EnhancingSkill
            """, "Test_Rdm");

        result.Sets.Should().ContainSingle(s => s.Name == "sets.midcast.Temper",
            "reassigned sets should appear only once (last definition wins)");
        var temper = result.Sets.First(s => s.Name == "sets.midcast.Temper");
        temper.Slots.Should().ContainKey("ear2");
        temper.Slots["ear2"]!.ItemName.Should().Be("Mimir Earring");
    }

    private string Lua(string filename, string content)
    {
        var path = Path.Combine(Path.GetTempPath(), filename);
        File.WriteAllText(path, content);
        _tempFiles.Add(path);
        return path;
    }

    public void Dispose()
    {
        foreach (var f in _tempFiles)
            if (File.Exists(f)) File.Delete(f);
    }
}
