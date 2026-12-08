using System.Text.Json;
using FFXIGearOptimizer.Engine.Buffs;

namespace FFXIGearOptimizer.Engine.WeaponSkills;

/// <summary>The <c>kind</c> of a weapon skill in weaponskills.json (spec 04 §2.1).</summary>
public enum WsKind { Physical, Magical, Hybrid, None }

/// <summary>The <c>type</c> of a weapon skill effect. Only the first four are read by spec 04 (§4.3, A38).</summary>
public enum WsEffectType { CritRate, Accuracy, AttackMultiplier, DefenseIgnored, Other }

/// <summary>A TP-scaled effect: its value at 1000, 2000 and 3000 TP (null where BG Wiki has none).</summary>
public sealed record WsEffect(WsEffectType Type, IReadOnlyList<decimal?> ByTp);

/// <summary>One entry of data/rebuilt/weaponskills.json, loaded as-is (spec 04 §2.1, §7).</summary>
/// <param name="Wsc">Attribute ("STR".."CHR") → fraction; null when any value in the data is null.</param>
public sealed record WeaponSkill(
    string Name, string WeaponType, string Url, int Revid, WsKind Kind, bool Ranged,
    IReadOnlyList<decimal?> Ftp, bool? FtpReplicates, int? Hits,
    IReadOnlyDictionary<string, decimal>? Wsc,
    IReadOnlyList<WsEffect> Effects, IReadOnlyList<string> Flags, string Notes)
{
    /// <summary>Spec 05 §2.1: the WS element; <c>"Thunder"</c> loads as <see cref="Buffs.Element.Lightning"/>. Null when the data has none.</summary>
    public Element? Element { get; init; }

    /// <summary>Spec 05 §2.1: the <c>magical</c> block (dSTAT, base-from-weapon-level), or null.</summary>
    public MagicalWsData? Magical { get; init; }

    /// <summary>Spec 07 §3.12: the WS's <c>skillchain</c> properties (gorget/belt condition). Empty when the data has none.</summary>
    public IReadOnlyList<string> Skillchain { get; init; } = [];
}

/// <summary>Spec 05 §6.1: the <c>magical</c> block of a weaponskills.json entry.</summary>
/// <param name="BaseFromWeaponLevel">Null = general weapon-level formula; false = player level + 2 (Starburst, Sunburst).</param>
public sealed record MagicalWsData(WsDStat? DStat, bool? BaseFromWeaponLevel);

/// <summary>Spec 05 §2.1, §3.5: <c>dSTAT = floor(Coefficient × (player PlayerAttribute − monster MonsterAttribute)) + Offset</c>, capped at <see cref="Cap"/> when not null.</summary>
public sealed record WsDStat(BaseStat PlayerAttribute, BaseStat MonsterAttribute, decimal Coefficient, int Offset, int? Cap, string Text);

/// <summary>All weapon skills of weaponskills.json (spec 04 §7).</summary>
public sealed class WeaponSkillCatalog
{
    private readonly Dictionary<string, WeaponSkill> _byName;

    private WeaponSkillCatalog(List<WeaponSkill> all)
    {
        All = all;
        _byName = new Dictionary<string, WeaponSkill>(StringComparer.OrdinalIgnoreCase);
        foreach (var ws in all) _byName.TryAdd(ws.Name, ws);
    }

    public IReadOnlyList<WeaponSkill> All { get; }

    /// <summary>Ordinal, case-insensitive lookup by name.</summary>
    public WeaponSkill? Find(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return _byName.TryGetValue(name, out var ws) ? ws : null;
    }

    /// <summary>Loads data/rebuilt/weaponskills.json.</summary>
    public static WeaponSkillCatalog Load(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return Parse(FileSources.ReadText(path), path);
    }

    /// <summary>Spec 10: <see cref="Load(string)"/> from the text of weaponskills.json; data errors name weaponskills.json.</summary>
    public static WeaponSkillCatalog Parse(string json) => Parse(json, "weaponskills.json");

    private static WeaponSkillCatalog Parse(string json, string path)
    {
        ArgumentNullException.ThrowIfNull(json);
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"{path}: the root must be an array.");
        var list = new List<WeaponSkill>();
        foreach (var e in doc.RootElement.EnumerateArray()) list.Add(Parse(e, path));
        return new WeaponSkillCatalog(list);
    }

    private static WeaponSkill Parse(JsonElement e, string path)
    {
        string name = Str(e, "name") ?? throw new InvalidDataException($"{path}: an entry has no name.");
        var kind = Str(e, "kind") switch
        {
            "physical" => WsKind.Physical,
            "magical" => WsKind.Magical,
            "hybrid" => WsKind.Hybrid,
            "none" => WsKind.None,
            var k => throw new InvalidDataException($"{path}: {name} has unknown kind '{k}'."),
        };

        var ftp = NullableDecimals(e, "ftp");
        bool? replicates = e.TryGetProperty("ftpReplicates", out var r) && r.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? r.GetBoolean() : null;
        int? hits = e.TryGetProperty("hits", out var h) ? WholeNumber(h) : null;

        Dictionary<string, decimal>? wsc = new(StringComparer.Ordinal);
        if (e.TryGetProperty("wsc", out var w) && w.ValueKind == JsonValueKind.Object)
        {
            foreach (var p in w.EnumerateObject())
            {
                if (p.Name is not ("STR" or "DEX" or "VIT" or "AGI" or "INT" or "MND" or "CHR"))
                    throw new InvalidDataException($"{path}: {name} has an unknown wsc attribute '{p.Name}'.");
                if (p.Value.ValueKind != JsonValueKind.Number) { wsc = null; break; }
                wsc[p.Name] = p.Value.GetDecimal();
            }
        }
        else wsc = null;

        var effects = new List<WsEffect>();
        if (e.TryGetProperty("effects", out var effs) && effs.ValueKind == JsonValueKind.Array)
        {
            foreach (var eff in effs.EnumerateArray())
            {
                var type = Str(eff, "type") switch
                {
                    "critRate" => WsEffectType.CritRate,
                    "accuracy" => WsEffectType.Accuracy,
                    "attackMultiplier" => WsEffectType.AttackMultiplier,
                    "defenseIgnored" => WsEffectType.DefenseIgnored,
                    _ => WsEffectType.Other,
                };
                effects.Add(new WsEffect(type, NullableDecimals(eff, "byTp")));
            }
        }

        var flags = new List<string>();
        if (e.TryGetProperty("flags", out var f) && f.ValueKind == JsonValueKind.Array)
            foreach (var x in f.EnumerateArray())
                if (x.ValueKind == JsonValueKind.String) flags.Add(x.GetString()!);

        var element = Str(e, "element") switch
        {
            null => (Element?)null,
            "Thunder" or "Lightning" => Buffs.Element.Lightning,
            var x when Enum.TryParse<Element>(x, ignoreCase: false, out var el) && Enum.IsDefined(el) => el,
            var x => throw new InvalidDataException($"{path}: {name} has unknown element '{x}'."),
        };
        MagicalWsData? magical = e.TryGetProperty("magical", out var mg) && mg.ValueKind == JsonValueKind.Object
            ? ParseMagical(mg, name, path) : null;

        var skillchain = new List<string>();
        if (e.TryGetProperty("skillchain", out var sc) && sc.ValueKind == JsonValueKind.Array)
            foreach (var x in sc.EnumerateArray())
                if (x.ValueKind == JsonValueKind.String) skillchain.Add(x.GetString()!);

        return new WeaponSkill(
            name,
            Str(e, "weaponType") ?? "",
            Str(e, "url") ?? "",
            e.TryGetProperty("revid", out var rv) ? WholeNumber(rv) ?? 0 : 0,
            kind,
            e.TryGetProperty("ranged", out var rg) && rg.ValueKind == JsonValueKind.True,
            ftp, replicates, hits, wsc, effects, flags,
            Str(e, "notes") ?? "")
        {
            Element = element,
            Magical = magical,
            Skillchain = skillchain,
        };
    }

    /// <summary>Spec 05 §2.1: the <c>magical</c> object (dstat may be null).</summary>
    private static MagicalWsData ParseMagical(JsonElement m, string name, string path)
    {
        bool? fromLevel = m.TryGetProperty("baseFromWeaponLevel", out var b) && b.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? b.GetBoolean() : null;
        WsDStat? dstat = null;
        if (m.TryGetProperty("dstat", out var d) && d.ValueKind == JsonValueKind.Object)
        {
            BaseStat Attr(string key) =>
                Str(d, key) is { } v && Enum.TryParse<BaseStat>(v, ignoreCase: false, out var a) && Enum.IsDefined(a)
                    ? a : throw new InvalidDataException($"{path}: {name} has an invalid magical.dstat.{key}.");
            decimal coefficient = d.TryGetProperty("coefficient", out var c) && c.ValueKind == JsonValueKind.Number
                ? c.GetDecimal() : throw new InvalidDataException($"{path}: {name} has no magical.dstat.coefficient.");
            int offset = d.TryGetProperty("offset", out var o) && o.ValueKind == JsonValueKind.Number ? o.GetInt32() : 0;
            int? cap = d.TryGetProperty("cap", out var cp) && cp.ValueKind == JsonValueKind.Number ? cp.GetInt32() : null;
            dstat = new WsDStat(Attr("playerAttribute"), Attr("monsterAttribute"), coefficient, offset, cap, Str(d, "text") ?? "");
        }
        return new MagicalWsData(dstat, fromLevel);
    }

    /// <summary>An integer, also when written as 2.0 (F6); null when absent, fractional or out of range.</summary>
    private static int? WholeNumber(JsonElement v)
    {
        if (v.ValueKind != JsonValueKind.Number) return null;
        if (v.TryGetInt32(out int i)) return i;
        return v.TryGetDecimal(out var d) && d == decimal.Truncate(d) && d >= int.MinValue && d <= int.MaxValue ? (int)d : null;
    }

    private static string? Str(JsonElement e, string key) =>
        e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    /// <summary>A three-value list (1000/2000/3000 TP); missing or non-numeric values are null.</summary>
    private static decimal?[] NullableDecimals(JsonElement e, string key)
    {
        var result = new decimal?[3];
        if (e.TryGetProperty(key, out var a) && a.ValueKind == JsonValueKind.Array)
        {
            int i = 0;
            foreach (var x in a.EnumerateArray())
            {
                if (i >= 3) break;
                result[i++] = x.ValueKind == JsonValueKind.Number ? x.GetDecimal() : null;
            }
        }
        return result;
    }
}
