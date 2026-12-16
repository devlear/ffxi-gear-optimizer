using System.Text.Json;

namespace FFXIGearOptimizer.Engine.Buffs;

/// <summary>Where a buff value goes: a <see cref="BuffStat"/>, magic haste (/1024) or Blitzer's delay reduction.</summary>
internal enum BuffTarget { Stat, MagicHaste, MeleeDelayReduction }

internal readonly record struct TargetStat(BuffTarget Target, BuffStat Stat)
{
    public static TargetStat Parse(string name, string context) => name switch
    {
        "MagicHaste" => new(BuffTarget.MagicHaste, default),
        "MeleeDelayReductionPct" => new(BuffTarget.MeleeDelayReduction, default),
        "EnmityFlat" => new(BuffTarget.Stat, BuffStat.Enmity),
        _ when Enum.TryParse<BuffStat>(name, out var s) => new(BuffTarget.Stat, s),
        _ => throw new InvalidDataException($"buffs.json: unknown stat '{name}' in {context}"),
    };
}

/// <summary>One stat of a song. <c>Table[n]</c> is the potency at Song+ n (capped skill), in /1024 for haste.</summary>
internal sealed record SongEffectDef(TargetStat Target, int CapPotency, int[] Table);

/// <summary><c>ExactPotency</c>: potency kept exact, no floors (erratum B9, Aria of Passion; B7).</summary>
internal sealed record SongDef(SongId Id, string Family, SongEffectDef[] Effects, int SongPlusMax, bool PercentRule,
                               int MeritPerLevel, int JobPointPerLevel, bool ExactPotency = false);

/// <summary>One stat of a roll. <c>Values[1..11]</c>, <c>Values[0]</c> = bust; fractions are numerators over 1024.</summary>
internal sealed record RollStatDef(TargetStat Target, int[] Values, int RollPlus, int JobBonus);

/// <summary><c>NegativeIsBetter</c>: the roll's effect is stronger when more negative (Choral Roll; erratum B2).</summary>
internal sealed record RollDef(RollId Id, RollStatDef[] Stats, bool Frac1024, bool NegativeIsBetter);

/// <summary>A Geomancy effect: potency in display units (flat, or tenths of a percent).</summary>
internal sealed record GeoDef(GeoSpell Id, TargetStat[] Stats, bool TenthsOfPercent, int MaxPotency, int PerGeomancyPlus);

internal sealed record StormDef(Element Element, BuffStat[] Stats, IReadOnlyDictionary<int, int> Bonus);

internal sealed record FoodDef(string Name, KeyValuePair<BuffStat, int>[] Flat, FoodPercent[] Percent);

/// <summary>The buff tables, loaded once from <c>data/rebuilt/buffs.json</c> (spec 02, data request buffs-and-traits).</summary>
public sealed class BuffData
{
    private BuffData() { }

    internal Dictionary<SongId, SongDef> Songs { get; } = [];
    internal Dictionary<RollId, RollDef> Rolls { get; } = [];
    internal Dictionary<GeoSpell, GeoDef> Geomancy { get; } = [];
    internal Dictionary<Element, StormDef> Storms { get; } = [];
    internal Dictionary<string, FoodDef> Foods { get; } = new(StringComparer.Ordinal);
    internal int Haste1024 { get; private set; }
    internal int HasteII1024 { get; private set; }
    internal int BoostMin { get; private set; } = int.MaxValue;
    internal int BoostMax { get; private set; } = int.MinValue;

    public static BuffData Load(string path) => Parse(FileSources.ReadText(path));

    /// <summary>Spec 10: reads buffs.json from its text.</summary>
    public static BuffData Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var data = new BuffData();
        data.LoadSongs(root.GetProperty("songs"));
        data.LoadRolls(root.GetProperty("rolls"));
        data.LoadGeomancy(root.GetProperty("geomancy"));
        data.LoadWhiteMagic(root.GetProperty("whiteMagic"));
        data.LoadStorms(root.GetProperty("storms"));
        data.LoadFoods(root.GetProperty("foods"));

        foreach (var id in Enum.GetValues<SongId>())
            if (!data.Songs.ContainsKey(id)) throw new InvalidDataException($"buffs.json: song {id} missing");
        foreach (var id in Enum.GetValues<RollId>())
            if (!data.Rolls.ContainsKey(id)) throw new InvalidDataException($"buffs.json: roll {id} missing");
        foreach (var id in Enum.GetValues<GeoSpell>())
            if (!data.Geomancy.ContainsKey(id)) throw new InvalidDataException($"buffs.json: geomancy {id} missing");
        foreach (var e in Enum.GetValues<Element>())
            if (!data.Storms.ContainsKey(e)) throw new InvalidDataException($"buffs.json: storm {e} missing");
        if (data.Haste1024 == 0 || data.HasteII1024 == 0) throw new InvalidDataException("buffs.json: Haste / Haste II missing");
        return data;
    }

    // ---------------------------------------------------------------- songs

    private void LoadSongs(JsonElement songs)
    {
        foreach (var s in songs.EnumerateArray())
        {
            if (!Enum.TryParse<SongId>(s.GetProperty("id").GetString(), out var id)) continue; // Carols: out of scope
            string family = s.GetProperty("family").GetString()!;
            int max = s.GetProperty("songPlusMax").GetInt32();
            bool percentRule = s.GetProperty("songPlusRule").GetString() == "percent10";
            var table = s.GetProperty("songPlusTable");
            var effects = new List<SongEffectDef>();
            foreach (var e in s.GetProperty("effects").EnumerateArray())
            {
                var target = TargetStat.Parse(e.GetProperty("stat").GetString()!, id.ToString());
                int cap = Number1024(e.GetProperty("capPotency"));
                int[] rows = table.ValueKind switch
                {
                    JsonValueKind.Object => table.GetProperty(HonorTableKey(target, id)).EnumerateArray().Select(Number1024).ToArray(),
                    JsonValueKind.Array => table.EnumerateArray().Select(Number1024).ToArray(),
                    _ => [], // no Song+ table on BG Wiki: §3.1 step 1 rule for every Song+ (Aria of Passion, erratum B9)
                };
                effects.Add(new(target, cap, rows));
            }
            Songs[id] = new(id, family, effects.ToArray(), max, percentRule,
                IntOrZero(s, "meritPerLevel"), IntOrZero(s, "jobPointPerLevel"),
                s.TryGetProperty("exactPotency", out var exact) && exact.ValueKind == JsonValueKind.True);
        }
    }

    // Honor March's Song+ table is keyed by effect ("Haste", "Attack", "Accuracy").
    private static string HonorTableKey(TargetStat t, SongId id) => t switch
    {
        { Target: BuffTarget.MagicHaste } => "Haste",
        { Stat: BuffStat.AttackFlat or BuffStat.RangedAttackFlat } => "Attack",
        { Stat: BuffStat.AccuracyFlat or BuffStat.RangedAccuracyFlat } => "Accuracy",
        _ => throw new InvalidDataException($"buffs.json: no Song+ table for {t.Stat} on {id}"),
    };

    // ---------------------------------------------------------------- rolls

    private void LoadRolls(JsonElement rolls)
    {
        foreach (var r in rolls.EnumerateArray())
        {
            if (r.TryGetProperty("excluded", out var ex) && ex.ValueKind == JsonValueKind.True) continue;
            if (!Enum.TryParse<RollId>(r.GetProperty("id").GetString(), out var id)) continue;
            bool frac = r.GetProperty("unit").GetString() == "frac1024";
            var values = r.GetProperty("values");
            var rollPlus = r.GetProperty("rollPlusPerPoint");
            var jobBonus = r.GetProperty("jobBonus");
            var stats = new List<RollStatDef>();
            foreach (var statEl in r.GetProperty("stats").EnumerateArray())
            {
                string name = statEl.GetString()!;
                var target = TargetStat.Parse(name, id.ToString());
                var arr = new int[12];
                for (int n = 1; n <= 11; n++) arr[n] = PerStat(values.GetProperty(n.ToString()), name) ?? 0;
                arr[0] = PerStat(values.GetProperty("bust"), name) ?? 0;       // a blank BUST cell is 0 (§3.2.1)
                int plus = PerStat(rollPlus, name) ?? 0;                        // Scholar's Roll+1 cell is blank: 0
                int bonus = jobBonus.ValueKind == JsonValueKind.Object ? PerStat(jobBonus.GetProperty("value"), name) ?? 0 : 0;
                stats.Add(new(target, arr, plus, bonus));
            }
            // Erratum B2: a roll whose XI value is negative (Choral: "mod11=-50%") is stronger when more negative.
            Rolls[id] = new(id, stats.ToArray(), frac, stats[0].Values[11] < 0);
        }
    }

    // A roll cell is a number, a {num,den} fraction, or (Companion's) an object keyed by stat name.
    private static int? PerStat(JsonElement cell, string stat)
    {
        if (cell.ValueKind == JsonValueKind.Null) return null;
        if (cell.ValueKind == JsonValueKind.Object && !cell.TryGetProperty("num", out _))
            return cell.TryGetProperty(stat, out var v) && v.ValueKind != JsonValueKind.Null ? Number1024(v) : null;
        return Number1024(cell);
    }

    // ---------------------------------------------------------------- geomancy

    private void LoadGeomancy(JsonElement geo)
    {
        foreach (var g in geo.EnumerateArray())
        {
            if (g.GetProperty("target").GetString() != "player") continue;
            if (!Enum.TryParse<GeoSpell>(g.GetProperty("id").GetString(), out var id)) continue;
            string unit = g.GetProperty("unit").GetString()!;
            if (unit is not ("flat" or "pctTenths")) throw new InvalidDataException($"buffs.json: geomancy {id} unit {unit}");
            int max = g.GetProperty("maxPotency").GetInt32();

            // §3.3: the step per Geomancy+ is the table's "+10" column ÷ 10, which must equal every other column ÷ its value.
            var table = g.GetProperty("geomancyPlusTable");
            int ten = table.GetProperty("10").GetInt32();
            if (ten % 10 != 0) throw new InvalidDataException($"buffs.json: geomancy {id} +10 column {ten} not a multiple of 10");
            int step = ten / 10;
            foreach (var col in table.EnumerateObject())
                if (col.Value.GetInt32() != step * int.Parse(col.Name))
                    throw new InvalidDataException($"buffs.json: geomancy {id} Geomancy+{col.Name} column is not {step} per point");

            var stats = g.GetProperty("stats").EnumerateArray().Select(s => TargetStat.Parse(s.GetString()!, id.ToString())).ToArray();
            Geomancy[id] = new(id, stats, unit == "pctTenths", max, step);
        }
    }

    // ---------------------------------------------------------------- white magic, storms, food

    private void LoadWhiteMagic(JsonElement wm)
    {
        foreach (var w in wm.EnumerateArray())
        {
            string id = w.GetProperty("id").GetString()!;
            if (id == "Haste") Haste1024 = Number1024(w.GetProperty("maxPotency"));
            else if (id == "HasteII") HasteII1024 = Number1024(w.GetProperty("maxPotency"));
            else if (id.StartsWith("Boost", StringComparison.Ordinal) || id.StartsWith("Gain", StringComparison.Ordinal))
            {
                BoostMin = Math.Min(BoostMin, w.GetProperty("minPotency").GetInt32());
                BoostMax = Math.Max(BoostMax, w.GetProperty("maxPotency").GetInt32());
            }
        }
    }

    private void LoadStorms(JsonElement storms)
    {
        foreach (var s in storms.EnumerateArray())
        {
            if (s.GetProperty("tier").GetInt32() != 1) continue; // tier I and II give the same stat bonus (§2.5)
            var element = Enum.Parse<Element>(s.GetProperty("element").GetString()!);
            var stats = s.GetProperty("stats").EnumerateArray().Select(x => Enum.Parse<BuffStat>(x.GetString()!)).ToArray();
            var bonus = s.GetProperty("stormsurgeBonus").EnumerateObject().ToDictionary(p => int.Parse(p.Name), p => p.Value.GetInt32());
            Storms[element] = new(element, stats, bonus);
        }
    }

    private void LoadFoods(JsonElement foods)
    {
        foreach (var f in foods.EnumerateArray())
        {
            string name = f.GetProperty("name").GetString()!;
            JsonElement flatEl = f.GetProperty("flat"), pctEl = f.GetProperty("percent");
            // §2.6 / §8 A9: foods with party-size variants use the Solo values.
            if (f.TryGetProperty("partySizeVariants", out var variants) && variants.ValueKind == JsonValueKind.Array)
            {
                foreach (var v in variants.EnumerateArray())
                    if (v.GetProperty("partySize").GetString() == "1") { flatEl = v.GetProperty("flat"); pctEl = v.GetProperty("percent"); }
            }

            var flat = new Dictionary<BuffStat, int>();
            foreach (var p in flatEl.EnumerateObject())
            {
                var t = TargetStat.Parse(p.Name, name);
                flat[t.Stat] = flat.GetValueOrDefault(t.Stat) + p.Value.GetInt32();
            }
            var percent = new List<FoodPercent>();
            foreach (var p in pctEl.EnumerateArray())
            {
                var t = TargetStat.Parse(p.GetProperty("stat").GetString()!, name);
                decimal pct = p.GetProperty("pct").GetDecimal();
                int? cap = p.TryGetProperty("cap", out var c) && c.ValueKind == JsonValueKind.Number ? c.GetInt32() : null;
                // "Double Attack +1%" / "Triple Attack +1%" are rates, not a percentage of a stat: add them flat.
                if (t.Stat is BuffStat.DoubleAttack or BuffStat.TripleAttack && cap is null)
                    flat[t.Stat] = flat.GetValueOrDefault(t.Stat) + (int)pct;
                else
                {
                    // Review M7: every food percentage must have a consumer in StatCalculator, or loading fails.
                    if (!FoodPercentStats.Contains(t.Stat))
                        throw new InvalidDataException($"buffs.json: food '{name}' has a percentage on {t.Stat}, which nothing applies");
                    percent.Add(new(t.Stat, pct, cap));
                }
            }
            Foods[name] = new(name, flat.ToArray(), percent.ToArray());
        }
    }

    /// <summary>Stats whose food percentages StatCalculator applies (§5 step 5; HP/MP in step 1).</summary>
    internal static readonly HashSet<BuffStat> FoodPercentStats =
    [
        BuffStat.AttackFlat, BuffStat.RangedAttackFlat, BuffStat.AccuracyFlat, BuffStat.RangedAccuracyFlat,
        BuffStat.DefenseFlat, BuffStat.EvasionFlat, BuffStat.MagicAccuracy, BuffStat.MagicEvasion,
        BuffStat.MagicAttackBonus, BuffStat.MagicDefenseBonus, BuffStat.HP, BuffStat.MP,
    ];

    // ---------------------------------------------------------------- helpers

    /// <summary>An integer, or a {num, den} fraction with den 1024 (returns the numerator).</summary>
    private static int Number1024(JsonElement e)
    {
        if (e.ValueKind == JsonValueKind.Number) return e.GetInt32();
        int den = e.GetProperty("den").GetInt32();
        if (den != 1024) throw new InvalidDataException($"buffs.json: fraction with denominator {den}");
        return e.GetProperty("num").GetInt32();
    }

    private static int IntOrZero(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : 0;
}
