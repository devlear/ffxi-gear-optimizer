using System.Text.Json;
using FFXIGearOptimizer.Engine.Buffs;

namespace FFXIGearOptimizer.Engine.Spells;

/// <summary>Spec 08 §1: the damage formula a spell uses.</summary>
public enum SpellFamily { Nuke, Ja, Helix, Kaustra, Impact, Ninjutsu, QuickDraw }

/// <summary>The magic skill a spell uses for magic accuracy (spec 08 §3.6); <see cref="None"/> for Quick Draw.</summary>
public enum SpellSkill { Elemental, Dark, Ninjutsu, None }

/// <summary>One dINT band of S1's tables: from dINT <paramref name="From"/>, D = V + (dINT − From) × M. Null = blank on BG Wiki.</summary>
public sealed record DIntBand(int From, decimal? V, decimal? M);

/// <summary>Category:Ninjutsu's coefficients for one tier (spec 08 §3.4). Null = not given on BG Wiki.</summary>
public sealed record NinjutsuCoefficients(int? V, decimal? M, int? SkillMin, int? SkillMax);

/// <summary>Kaustra's formula constants (spec 08 §3.3). Null = not given on BG Wiki.</summary>
public sealed record KaustraCoefficients(decimal? LevelFactor, int? Constant, decimal? DIntFactor, int? DIntCap);

/// <summary>One entry of <c>spell_damage.json</c> (data request spell-damage §2).</summary>
/// <param name="DIntBands">Nuke, Ja, Helix, Impact; null for the other families.</param>
/// <param name="QuickDrawGearMultiplier">Quick Draw: the multiplier on gun + bullet DMG (S10: 2).</param>
public sealed record Spell(string Name, Element Element, SpellSkill Skill, SpellFamily Family, int Tier, bool Aoe,
    int MagicAccuracyBonus, IReadOnlyList<DIntBand>? DIntBands, NinjutsuCoefficients? Ninjutsu,
    KaustraCoefficients? Kaustra, int? QuickDrawGearMultiplier, string Url, int Revid);

/// <summary>The 76 damage spells of <c>data/rebuilt/spell_damage.json</c> (spec 08 §7). Names are case-insensitive.</summary>
public sealed class SpellCatalog
{
    private readonly Dictionary<string, Spell> _byName;

    private SpellCatalog(List<Spell> spells)
    {
        All = spells;
        _byName = new Dictionary<string, Spell>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in spells)
            if (!_byName.TryAdd(s.Name, s)) throw new InvalidDataException($"Duplicate spell name '{s.Name}'.");
    }

    public IReadOnlyList<Spell> All { get; }

    /// <summary>The spell with this name, or null.</summary>
    public Spell? Find(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return _byName.TryGetValue(name, out var s) ? s : null;
    }

    /// <summary>Reads <c>spell_damage.json</c>. BG Wiki's "Thunder" becomes <see cref="Element.Lightning"/>.</summary>
    public static SpellCatalog Load(string spellDamageJsonPath)
    {
        ArgumentNullException.ThrowIfNull(spellDamageJsonPath);
        return Parse(FileSources.ReadText(spellDamageJsonPath), spellDamageJsonPath);
    }

    /// <summary>Spec 10: <see cref="Load(string)"/> from the text of spell_damage.json; data errors name spell_damage.json.</summary>
    public static SpellCatalog Parse(string json) => Parse(json, "spell_damage.json");

    private static SpellCatalog Parse(string json, string spellDamageJsonPath)
    {
        ArgumentNullException.ThrowIfNull(json);
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("spells", out var arr) || arr.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"{spellDamageJsonPath}: no 'spells' array.");
        var spells = new List<Spell>();
        foreach (var e in arr.EnumerateArray()) spells.Add(Parse(e, spellDamageJsonPath));
        return new SpellCatalog(spells);
    }

    private static Spell Parse(JsonElement e, string path)
    {
        string name = Str(e, "name") ?? throw new InvalidDataException($"{path}: a spell has no name.");
        InvalidDataException Bad(string field) => new($"{path}: {name} has an invalid '{field}'.");

        var element = Str(e, "element") switch
        {
            "Thunder" or "Lightning" => Element.Lightning,
            var x when x is not null && Enum.TryParse<Element>(x, ignoreCase: false, out var el) && Enum.IsDefined(el) => el,
            _ => throw Bad("element"),
        };
        var skill = Str(e, "skill") switch
        {
            "Elemental" => SpellSkill.Elemental, "Dark" => SpellSkill.Dark, "Ninjutsu" => SpellSkill.Ninjutsu, "None" => SpellSkill.None,
            _ => throw Bad("skill"),
        };
        var family = Str(e, "family") switch
        {
            "nuke" => SpellFamily.Nuke, "ja" => SpellFamily.Ja, "helix" => SpellFamily.Helix, "kaustra" => SpellFamily.Kaustra,
            "impact" => SpellFamily.Impact, "ninjutsu" => SpellFamily.Ninjutsu, "quickDraw" => SpellFamily.QuickDraw,
            _ => throw Bad("family"),
        };

        List<DIntBand>? bands = null;
        if (e.TryGetProperty("dInt", out var d) && d.ValueKind == JsonValueKind.Array)
        {
            bands = [];
            foreach (var b in d.EnumerateArray())
            {
                int from = Int(b, "from") ?? throw Bad("dInt.from");
                if (bands.Count == 0 ? from != 0 : from <= bands[^1].From) throw Bad("dInt.from");
                bands.Add(new DIntBand(from, Dec(b, "v"), Dec(b, "m")));
            }
        }

        NinjutsuCoefficients? nin = Obj(e, "ninjutsu") is { } n
            ? new NinjutsuCoefficients(Int(n, "v"), Dec(n, "m"), Int(n, "skillMin"), Int(n, "skillMax")) : null;
        KaustraCoefficients? kaustra = Obj(e, "kaustra") is { } k
            ? new KaustraCoefficients(Dec(k, "levelFactor"), Int(k, "constant"), Dec(k, "dIntFactor"), Int(k, "dIntCap")) : null;
        int? qd = Obj(e, "quickDraw") is { } q ? Int(q, "gearMultiplier") : null;

        return new Spell(name, element, skill, family, Int(e, "tier") ?? 0,
            e.TryGetProperty("aoe", out var aoe) && aoe.ValueKind == JsonValueKind.True,
            Int(e, "magicAccuracyBonus") ?? 0, bands, nin, kaustra, qd, Str(e, "url") ?? "", Int(e, "revid") ?? 0);
    }

    private static JsonElement? Obj(JsonElement e, string key) =>
        e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Object ? v : null;

    private static string? Str(JsonElement e, string key) =>
        e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static decimal? Dec(JsonElement e, string key) =>
        e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDecimal() : null;

    /// <summary>An integer, also when written as 2.0; null when absent, null in the file or fractional.</summary>
    private static int? Int(JsonElement e, string key)
    {
        if (!e.TryGetProperty(key, out var v) || v.ValueKind != JsonValueKind.Number) return null;
        if (v.TryGetInt32(out int i)) return i;
        return v.TryGetDecimal(out var x) && x == decimal.Truncate(x) && x >= int.MinValue && x <= int.MaxValue ? (int)x : null;
    }
}
