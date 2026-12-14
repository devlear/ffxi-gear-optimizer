using System.Text.Json;

namespace FFXIGearOptimizer.Engine;

/// <summary>The item file an item came from (spec 01 §2.3: its slot family).</summary>
public enum ItemFamily { Weapon, Grip, Shield, Ranged, Ammo, Head, Neck, Earring, Body, Hands, Ring, Back, Waist, Legs, Feet }

/// <summary>Weapon handedness from the item's <c>Skill Type</c> (spec 01 §5.3).</summary>
public enum WeaponClass { None, OneHanded, TwoHanded, HandToHand }

/// <summary>One piece of equipment as loaded from the item files (the files already contain gear_overrides.json).</summary>
public sealed class Item
{
    internal Item(string sourceFile, int sourceIndex, ItemFamily family, Dictionary<string, JsonElement> raw)
    {
        SourceFile = sourceFile;
        SourceIndex = sourceIndex;
        Raw = raw;
        Name = GetString("Name") ?? GetString("Name2") ?? "";
        Name2 = GetString("Name2") ?? Name;
        var aliases = new List<string>();
        if (raw.TryGetValue("Aliases", out var a) && a.ValueKind == JsonValueKind.Array)
            foreach (var e in a.EnumerateArray())
                if (e.ValueKind == JsonValueKind.String) aliases.Add(e.GetString()!);
        Aliases = aliases;

        SkillType = GetString("Skill Type");
        Type = GetString("Type");
        if (family == ItemFamily.Shield && Type == "Grip") family = ItemFamily.Grip;
        Family = family;

        Damage = GetStat("DMG");
        Delay = GetStat("Delay");
        MainHandOnly = GetBool("MainHandOnly");
        SubHandOnly = GetBool("SubHandOnly");

        if ((family is ItemFamily.Weapon or ItemFamily.Ranged or ItemFamily.Ammo) && SkillInfo.TryFromSkillType(SkillType, out var skill))
            WeaponSkill = skill;
        if (family == ItemFamily.Weapon && WeaponSkill is null)
            throw new InvalidDataException($"{sourceFile}: weapon '{Name2}' has no combat Skill Type ('{SkillType}').");
        WeaponClass =family != ItemFamily.Weapon || WeaponSkill is null ? WeaponClass.None : WeaponSkill.Value switch
        {
            Engine.Skill.HandToHand => WeaponClass.HandToHand,
            Engine.Skill.GreatSword or Engine.Skill.GreatAxe or Engine.Skill.Scythe or Engine.Skill.Polearm
                or Engine.Skill.GreatKatana or Engine.Skill.Staff => WeaponClass.TwoHanded,
            _ => WeaponClass.OneHanded,
        };

        Stats = StatVector.From(NumericStats(raw));
        if (raw.TryGetValue("SlotStats", out var slotStats) && slotStats.ValueKind == JsonValueKind.Object
            && slotStats.TryGetProperty("ear2", out var ear2) && ear2.ValueKind == JsonValueKind.Object)
        {
            var dict = new Dictionary<string, JsonElement>();
            foreach (var p in ear2.EnumerateObject()) dict[p.Name] = p.Value;
            Ear2Stats = StatVector.From(NumericStats(dict));
        }
        else Ear2Stats = StatVector.Empty;

        var name = Name;
        int paren = name.EndsWith(')') ? name.LastIndexOf(" (", StringComparison.Ordinal) : -1;
        BaseName = paren > 0 ? name[..paren] : name;
    }

    /// <summary>"Name" in the file (e.g. "Chango").</summary>
    public string Name { get; }
    /// <summary>"Name2" in the file (e.g. "Chango R15").</summary>
    public string Name2 { get; }
    public IReadOnlyList<string> Aliases { get; }
    /// <summary>The data file the item was read from, e.g. "weapons.json".</summary>
    public string SourceFile { get; }
    /// <summary>The item's position in <see cref="SourceFile"/>.</summary>
    public int SourceIndex { get; }
    public ItemFamily Family { get; }
    public string? SkillType { get; }
    public string? Type { get; }
    /// <summary>The combat skill of a weapon, ranged weapon or ammunition, if any.</summary>
    public Skill? WeaponSkill { get; private set; }

    /// <summary>
    /// Erratum E9: a ranged item whose file entry has no <c>Skill Type</c> takes it from
    /// data/rebuilt/ranged_skill_types.json (BG Wiki). An explicit file value is never replaced.
    /// </summary>
    internal void ApplyRangedSkillType(Skill skill)
    {
        if (Family == ItemFamily.Ranged && WeaponSkill is null && SkillType is null
            && skill is Engine.Skill.Archery or Engine.Skill.Marksmanship or Engine.Skill.Throwing)
            WeaponSkill = skill;
    }
    /// <summary>
    /// Spec 01 erratum E18, spec 04 erratum P13: the item is listed in data/rebuilt/tp_bonus_any_hand.json, so its TP Bonus
    /// (an augment) counts from the Sub slot and for every weapon skill.
    /// </summary>
    public bool TpBonusAnyHand { get; private set; }

    internal void MarkTpBonusAnyHand() => TpBonusAnyHand = true;

    public WeaponClass WeaponClass { get; }
    public double Damage { get; }
    public double Delay { get; }
    public bool MainHandOnly { get; }
    public bool SubHandOnly { get; }
    /// <summary>Every key/value of the item as in the file, including keys spec 01 ignores.</summary>
    public IReadOnlyDictionary<string, JsonElement> Raw { get; }

    /// <summary>The numeric value of a raw key, or 0.</summary>
    public double GetStat(string key) =>
        Raw.TryGetValue(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;

    public override string ToString() => Name2;

    internal StatVector Stats { get; }
    internal StatVector Ear2Stats { get; }
    /// <summary>Name with one trailing " (…)" removed (spec 01 §2.5).</summary>
    internal string BaseName { get; }
    /// <summary>Tiered set ids this item belongs to (set at catalog load).</summary>
    internal int[] SetIds { get; set; } = [];
    internal bool IsWeapon => Family == ItemFamily.Weapon;

    private string? GetString(string key) =>
        Raw.TryGetValue(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private bool GetBool(string key) => Raw.TryGetValue(key, out var v) && v.ValueKind == JsonValueKind.True;

    private static IEnumerable<KeyValuePair<string, double>> NumericStats(Dictionary<string, JsonElement> raw)
    {
        foreach (var (k, v) in raw)
            if (v.ValueKind == JsonValueKind.Number) yield return new(k, v.GetDouble());
    }
}
