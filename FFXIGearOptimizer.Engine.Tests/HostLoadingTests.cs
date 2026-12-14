using System.Reflection;
using System.Reflection.Emit;
using AwesomeAssertions;
using FFXIGearOptimizer.Engine.Buffs;
using FFXIGearOptimizer.Engine.Enemies;
using FFXIGearOptimizer.Engine.ItemEffects;
using FFXIGearOptimizer.Engine.Spells;
using FFXIGearOptimizer.Engine.WeaponSkills;

namespace FFXIGearOptimizer.Engine.Tests;

/// <summary>Spec 10: loading the engine's data from in-memory sources instead of the file system.</summary>
public class HostLoadingTests
{
    // ---------------------------------------------------------------- sources

    /// <summary>An in-memory source: every *.json of a folder read once into a dictionary (the test's own file access).</summary>
    private static Dictionary<string, string> Snapshot(string dir) =>
        Directory.GetFiles(dir, "*.json").ToDictionary(f => Path.GetFileName(f), File.ReadAllText, StringComparer.Ordinal);

    private static readonly Lazy<Dictionary<string, string>> GearFiles = new(() => Snapshot(TestData.GearDataDirectory));
    private static readonly Lazy<Dictionary<string, string>> RebuiltFiles = new(() => Snapshot(TestData.RebuiltDataDirectory));

    private static Func<string, string?> Source(Dictionary<string, string> files, params string[] without) =>
        name => without.Contains(name) ? null : files.TryGetValue(name, out var text) ? text : null;

    private static readonly Lazy<GameData> FromMemory =
        new(() => GameData.Load(Source(GearFiles.Value), Source(RebuiltFiles.Value)));

    private static GameData FromDisk => TestData.Game;

    // ---------------------------------------------------------------- helpers

    private static GearSet Gear(GameData data, params (GearSlot Slot, string Name)[] pieces)
    {
        var gear = new GearSet(data);
        foreach (var (slot, name) in pieces)
        {
            var item = data.Items.Find(name, slot);
            item.Should().NotBeNull($"item '{name}' should be allowed in {slot}");
            gear[slot] = item;
        }
        return gear;
    }

    private static readonly (GearSlot, string)[] WarSet =
    [
        (GearSlot.Main, "Chango R15"), (GearSlot.Sub, "Utu Grip"), (GearSlot.Neck, "Fotia Gorget"),
        (GearSlot.Waist, "Sailfi Belt +1"), (GearSlot.Ammo, "Sroda Tathlum"),
    ];

    private static readonly (GearSlot, string)[] BlmSet =
    [
        (GearSlot.Head, "Pixie Hairpin +1"), (GearSlot.Ring1, "Archon Ring"), (GearSlot.Waist, "Orpheus's Sash"),
        (GearSlot.Ammo, "Sroda Tathlum"), (GearSlot.Back, "Twilight Cape"),
    ];

    private static void Same(PlayerStats a, PlayerStats b)
    {
        foreach (var stat in Enum.GetValues<Stat>())
        {
            a[stat].Should().Be(b[stat], stat.ToString());
            a.Uncapped(stat).Should().Be(b.Uncapped(stat), $"Uncapped({stat})");
        }
    }

    private static int EffectCount(ItemEffectCatalog c, ItemCatalog items) => items.Items.Sum(i => c.For(i).Count);

    private static EnemyStats Foe => EnemyCalculator.Apply(
        new Enemy("Target A", 135, 1000, 1000, 280, 260, 200, 200, 200, 600, 0, 0), DebuffSelection.None);

    // ---------------------------------------------------------------- §3 test 1: same result

    [Fact]
    public void SameResult_StatsWsAndSpell_DiskVsMemory()
    {
        var war = CharacterBuild.Capped(Job.War, Job.Sam);
        var blm = CharacterBuild.Capped(Job.Blm, Job.Rdm);
        var warDisk = Gear(FromDisk, WarSet);
        var warMem = Gear(FromMemory.Value, WarSet);
        var blmDisk = Gear(FromDisk, BlmSet);
        var blmMem = Gear(FromMemory.Value, BlmSet);

        var sWarDisk = StatCalculator.Compute(war, warDisk, BuffSelection.None);
        var sWarMem = StatCalculator.Compute(war, warMem, BuffSelection.None);
        Same(sWarMem, sWarDisk);
        var sBlmDisk = StatCalculator.Compute(blm, blmDisk, BuffSelection.None);
        var sBlmMem = StatCalculator.Compute(blm, blmMem, BuffSelection.None);
        Same(sBlmMem, sBlmDisk);

        // A physical WS (Upheaval, Great Axe) from each GameData's own weapon skill catalog.
        var wsDisk = WeaponSkillCalculator.Physical(sWarDisk, warDisk, Foe, FromDisk.WeaponSkills!.Find("Upheaval")!, 2000);
        var wsMem = WeaponSkillCalculator.Physical(sWarMem, warMem, Foe, FromMemory.Value.WeaponSkills!.Find("Upheaval")!, 2000);
        wsDisk.Status.Should().Be(WsStatus.Ok, wsDisk.Message);
        wsMem.Status.Should().Be(WsStatus.Ok);
        wsMem.ExpectedDamage.Should().Be(wsDisk.ExpectedDamage);
        wsMem.ExpectedTpReturn.Should().Be(wsDisk.ExpectedTpReturn);
        wsMem.HitGroups.Should().Equal(wsDisk.HitGroups);

        // A spell.
        var spellDisk = SpellCalculator.Compute(FromDisk, "Fire VI", SpellCaster.From(sBlmDisk, blmDisk, blm), Foe, SpellConditions.None);
        var spellMem = SpellCalculator.Compute(FromMemory.Value, "Fire VI", SpellCaster.From(sBlmMem, blmMem, blm), Foe, SpellConditions.None);
        spellDisk.Status.Should().Be(SpellStatus.Ok, spellDisk.Reason);
        spellMem.ExpectedDamage.Should().Be(spellDisk.ExpectedDamage);
        spellMem.ExpectedDamage.Should().BePositive();

        // Buffs and item effects loaded from memory work the same.
        FromMemory.Value.Resolver.Should().NotBeNull();
        EffectCount(FromMemory.Value.ItemEffects!, FromMemory.Value.Items).Should().Be(EffectCount(FromDisk.ItemEffects!, FromDisk.Items)).And.BePositive();
    }

    // ---------------------------------------------------------------- §3 test 2: optional files

    [Theory]
    [InlineData("buffs.json")]
    [InlineData("item_effects.json")]
    [InlineData("spell_damage.json")]
    [InlineData("weaponskills.json")]
    public void OptionalRebuiltFile_Null_GivesNullCatalog(string file)
    {
        var data = GameData.Load(Source(GearFiles.Value), Source(RebuiltFiles.Value, file));
        (file switch
        {
            "buffs.json" => (object?)data.Buffs,
            "item_effects.json" => data.ItemEffects,
            "spell_damage.json" => data.Spells,
            _ => data.WeaponSkills,
        }).Should().BeNull();
        if (file == "buffs.json") data.Resolver.Should().BeNull();
        // Everything else still loads.
        data.Items.Find("Chango R15").Should().NotBeNull();
    }

    // ---------------------------------------------------------------- §3 test 3: required file

    [Theory]
    [InlineData("weapons.json", true)]
    [InlineData("set_bonuses.json", true)]
    [InlineData("job_base_stats.json", true)]
    [InlineData("traits.json", false)]
    [InlineData("ranged_skill_types.json", false)]
    [InlineData("tp_bonus_any_hand.json", false)]
    public void RequiredFile_Null_ThrowsFileNotFound_NamingIt(string file, bool gearSet)
    {
        var act = () => GameData.Load(Source(GearFiles.Value, gearSet ? [file] : []), Source(RebuiltFiles.Value, gearSet ? [] : [file]));
        var e = act.Should().Throw<FileNotFoundException>().Which;
        e.Message.Should().Contain(file).And.Contain(gearSet ? "gear" : "rebuilt");
        e.FileName.Should().Be(file);
    }

    // ---------------------------------------------------------------- §3 test 4: no file access outside the wrappers

    /// <summary>The one type allowed to touch the file system (the directory source and the path wrappers' reader).</summary>
    private const string AllowedType = "FFXIGearOptimizer.Engine.FileSources";

    private static readonly Dictionary<short, OpCode> OpCodesByValue = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(f => (OpCode)f.GetValue(null)!)
        .ToDictionary(o => o.Value);

    /// <summary>Every member token an IL body references (call, callvirt, newobj, ldftn, ldtoken, field access …).</summary>
    private static IEnumerable<MemberInfo> ReferencedMembers(MethodBase method)
    {
        var il = method.GetMethodBody()?.GetILAsByteArray();
        if (il is null) yield break;
        var module = method.Module;
        Type[]? typeArgs = method.DeclaringType is { IsGenericType: true } t ? t.GetGenericArguments() : null;
        Type[]? methodArgs = method.IsGenericMethod ? method.GetGenericArguments() : null;
        int i = 0;
        while (i < il.Length)
        {
            short value = il[i] == 0xFE ? (short)(0xFE00 | il[i + 1]) : il[i];
            var op = OpCodesByValue[value];
            i += op.Size;
            switch (op.OperandType)
            {
                case OperandType.InlineMethod:
                case OperandType.InlineField:
                case OperandType.InlineTok:
                case OperandType.InlineType:
                {
                    int token = BitConverter.ToInt32(il, i);
                    MemberInfo? m = null;
                    try { m = module.ResolveMember(token, typeArgs, methodArgs); } catch (ArgumentException) { }
                    if (m is not null) yield return m;
                    i += 4;
                    break;
                }
                case OperandType.InlineSwitch:
                    i += 4 + 4 * BitConverter.ToInt32(il, i);
                    break;
                case OperandType.InlineNone: break;
                case OperandType.ShortInlineBrTarget:
                case OperandType.ShortInlineI:
                case OperandType.ShortInlineVar: i += 1; break;
                case OperandType.InlineVar: i += 2; break;
                case OperandType.InlineI8:
                case OperandType.InlineR: i += 8; break;
                default: i += 4; break;
            }
        }
    }

    private static bool IsAllowed(Type? t)
    {
        for (; t is not null; t = t.DeclaringType)
            if (t.FullName == AllowedType) return true;
        return false;
    }

    [Fact]
    public void NoFileSystemAccess_OutsideFileSources()
    {
        var forbidden = new[] { typeof(File), typeof(Directory), typeof(Path) };
        var asm = typeof(GameData).Assembly;
        asm.GetType(AllowedType).Should().NotBeNull("the wrappers' file access lives in one type");
        var offenders = new List<string>();
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static
                                 | BindingFlags.DeclaredOnly;
        foreach (var type in asm.GetTypes())
        {
            if (IsAllowed(type)) continue;
            var methods = type.GetMethods(all).Cast<MethodBase>().Concat(type.GetConstructors(all)).Concat(type.TypeInitializer is { } ti ? [ti] : []);
            foreach (var method in methods)
                foreach (var m in ReferencedMembers(method))
                {
                    var owner = m as Type ?? m.DeclaringType;
                    if (forbidden.Contains(owner)) offenders.Add($"{type.FullName}.{method.Name} → {owner!.Name}.{m.Name}");
                }
        }
        offenders.Should().BeEmpty();
    }

    [Fact]
    public void IlScanner_FindsFileAccess_InTheAllowedType()
    {
        // Guard against a scanner that finds nothing: FileSources itself must show File/Path references.
        var t = typeof(GameData).Assembly.GetType(AllowedType)!;
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        var types = new[] { t }.Concat(t.GetNestedTypes(all));
        types.SelectMany(x => x.GetMethods(all | BindingFlags.DeclaredOnly)).SelectMany(ReferencedMembers)
            .Select(m => m.DeclaringType).Should().Contain(typeof(File)).And.Contain(typeof(Path));
    }

    // ---------------------------------------------------------------- §3 test 5 and the text-based loaders

    [Fact]
    public void GameData_WeaponSkills_FromWorkspaceData()
    {
        FromDisk.WeaponSkills!.Find("Savage Blade").Should().NotBeNull();
        FromMemory.Value.WeaponSkills!.Find("Savage Blade").Should().NotBeNull();
        FromDisk.WeaponSkills.All.Should().HaveCount(220);
    }

    [Fact]
    public void TextLoaders_MatchPathLoaders()
    {
        string rebuilt = TestData.RebuiltDataDirectory;
        WeaponSkillCatalog.Parse(RebuiltFiles.Value["weaponskills.json"]).All
            .Should().Equal(WeaponSkillCatalog.Load(Path.Combine(rebuilt, "weaponskills.json")).All,
                (a, b) => a.Name == b.Name && a.Hits == b.Hits && a.Kind == b.Kind);
        SpellCatalog.Parse(RebuiltFiles.Value["spell_damage.json"]).All.Select(s => s.Name)
            .Should().Equal(SpellCatalog.Load(Path.Combine(rebuilt, "spell_damage.json")).All.Select(s => s.Name));
        BuffData.Parse(RebuiltFiles.Value["buffs.json"]).Foods.Count
            .Should().Be(BuffData.Load(Path.Combine(rebuilt, "buffs.json")).Foods.Count);
        EffectCount(ItemEffectCatalog.Parse(RebuiltFiles.Value["item_effects.json"], FromDisk.Items), FromDisk.Items)
            .Should().Be(EffectCount(ItemEffectCatalog.Load(Path.Combine(rebuilt, "item_effects.json"), FromDisk.Items), FromDisk.Items));
        ItemCatalog.Load(Source(GearFiles.Value)).Items.Count.Should().Be(ItemCatalog.Load(TestData.GearDataDirectory).Items.Count);
    }

    [Fact]
    public void TextLoaders_ReportTheSourceName_InDataErrors()
    {
        ((Action)(() => WeaponSkillCatalog.Parse("{}"))).Should().Throw<InvalidDataException>().WithMessage("*weaponskills.json*");
        ((Action)(() => SpellCatalog.Parse("{}"))).Should().Throw<InvalidDataException>().WithMessage("*spell_damage.json*");
        ((Action)(() => ItemEffectCatalog.Parse("{}", FromDisk.Items))).Should().Throw<InvalidDataException>().WithMessage("*item_effects.json*");
    }
}
