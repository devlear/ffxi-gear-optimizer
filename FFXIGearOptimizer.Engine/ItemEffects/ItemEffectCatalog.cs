using System.Text.Json;
using FFXIGearOptimizer.Engine.Buffs;

namespace FFXIGearOptimizer.Engine.ItemEffects;

/// <summary>
/// Spec 07 §8.1: the effects of data/rebuilt/item_effects.json, compiled once per <see cref="Item"/> of an
/// <see cref="ItemCatalog"/> (matched by export <c>Name2</c> and file), plus the item export's <c>WeatherStats</c>
/// converted to weather-conditioned <see cref="StatEffect"/>s (§2.3).
/// </summary>
public sealed class ItemEffectCatalog
{
    private static readonly IReadOnlyList<ItemEffect> NoEffects = [];
    private static readonly IReadOnlySet<string> NoKeys = new HashSet<string>(StringComparer.Ordinal);
    private static readonly GearSlot[] AllSlots = Enum.GetValues<GearSlot>();

    private readonly Dictionary<Item, ItemEffect[]> _effects;
    private readonly Dictionary<Item, IReadOnlySet<string>> _replaced;

    private ItemEffectCatalog(Dictionary<Item, ItemEffect[]> effects, Dictionary<Item, IReadOnlySet<string>> replaced)
    {
        _effects = effects;
        _replaced = replaced;
    }

    /// <summary>The effects of <paramref name="item"/>; empty when it has none.</summary>
    public IReadOnlyList<ItemEffect> For(Item item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return _effects.TryGetValue(item, out var e) ? e : NoEffects;
    }

    /// <summary>§8.2: raw export keys of <paramref name="item"/> that spec 07 replaces (consumers must skip them).</summary>
    public IReadOnlySet<string> ReplacedRawKeys(Item item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return _replaced.TryGetValue(item, out var k) ? k : NoKeys;
    }

    /// <summary>Hot-path lookup without the null check (the resolver).</summary>
    internal ItemEffect[]? EffectsOf(Item item) => _effects.TryGetValue(item, out var e) ? e : null;

    internal bool Replaces(Item item, string key) => _replaced.TryGetValue(item, out var k) && k.Contains(key);

    /// <summary>Loads item_effects.json against <paramref name="items"/> and converts <c>WeatherStats</c> (§2.3).</summary>
    /// <exception cref="InvalidDataException">An entry names an item that is not in the catalog, or a value has the wrong shape.</exception>
    public static ItemEffectCatalog Load(string itemEffectsJsonPath, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(itemEffectsJsonPath);
        ArgumentNullException.ThrowIfNull(items);
        return Parse(FileSources.ReadText(itemEffectsJsonPath), items, itemEffectsJsonPath);
    }

    /// <summary>Spec 10: <see cref="Load(string, ItemCatalog)"/> from the text of item_effects.json.</summary>
    /// <exception cref="InvalidDataException">As <see cref="Load(string, ItemCatalog)"/>; messages name item_effects.json.</exception>
    public static ItemEffectCatalog Parse(string json, ItemCatalog items) => Parse(json, items, "item_effects.json");

    private static ItemEffectCatalog Parse(string json, ItemCatalog items, string itemEffectsJsonPath)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(items);

        var byKey = new Dictionary<(string File, string Name2), List<Item>>();
        foreach (var item in items.Items)
        {
            var key = (item.SourceFile.ToLowerInvariant(), item.Name2.ToLowerInvariant());
            if (!byKey.TryGetValue(key, out var list)) byKey[key] = list = [];
            list.Add(item);
        }

        var effects = new Dictionary<Item, List<ItemEffect>>();
        var replaced = new Dictionary<Item, IReadOnlySet<string>>();

        using (var doc = JsonDocument.Parse(json))
        {
            if (!doc.RootElement.TryGetProperty("items", out var arr) || arr.ValueKind != JsonValueKind.Array)
                throw new InvalidDataException($"{itemEffectsJsonPath}: no 'items' array.");
            foreach (var entry in arr.EnumerateArray())
            {
                string name = Str(entry, "name") ?? throw new InvalidDataException($"{itemEffectsJsonPath}: an entry has no name.");
                string file = (Str(entry, "file") ?? throw new InvalidDataException($"{itemEffectsJsonPath}: {name} has no file.")) + ".json";
                if (!byKey.TryGetValue((file.ToLowerInvariant(), name.ToLowerInvariant()), out var matched))
                    throw new InvalidDataException($"{itemEffectsJsonPath}: '{name}' is not an item Name2 in {file}.");

                var parsed = new List<ItemEffect>();
                if (entry.TryGetProperty("effects", out var effs) && effs.ValueKind == JsonValueKind.Array)
                    foreach (var e in effs.EnumerateArray()) parsed.Add(ParseEffect(e, name, inner: false));

                var keys = new HashSet<string>(StringComparer.Ordinal);
                if (entry.TryGetProperty("replacesRawKeys", out var rk) && rk.ValueKind == JsonValueKind.Array)
                    foreach (var k in rk.EnumerateArray())
                        if (k.ValueKind == JsonValueKind.String) keys.Add(k.GetString()!);

                foreach (var item in matched)
                {
                    if (!effects.TryGetValue(item, out var list)) effects[item] = list = [];
                    list.AddRange(parsed);
                    if (keys.Count > 0) replaced[item] = keys;
                }
            }
        }

        // §2.3: WeatherStats → stat effects with a weather condition, in whatever slot the item is worn.
        foreach (var item in items.Items)
        {
            if (!item.Raw.TryGetValue("WeatherStats", out var ws) || ws.ValueKind != JsonValueKind.Object) continue;
            foreach (var byElement in ws.EnumerateObject())
            {
                if (ParseElement(byElement.Name) is not { } element || byElement.Value.ValueKind != JsonValueKind.Object) continue;
                foreach (var s in byElement.Value.EnumerateObject())
                {
                    if (WeatherStatKey(s.Name) is not { } stat || s.Value.ValueKind != JsonValueKind.Number) continue;
                    if (!effects.TryGetValue(item, out var list)) effects[item] = list = [];
                    list.Add(new StatEffect(AllSlots, new EffectCondition(Weather: element), stat,
                        new ConstantEffectValue(s.Value.GetDecimal()), EffectPhase.Always, EffectHand.Both));
                }
            }
        }

        var compiled = new Dictionary<Item, ItemEffect[]>(effects.Count);
        foreach (var (item, list) in effects) compiled[item] = [.. list];
        return new ItemEffectCatalog(compiled, replaced);
    }

    /// <summary>Export WeatherStats keys that map to an <see cref="ItemEffectStat"/>; others (PDT, Gear Haste, Regen) are out of scope.</summary>
    private static ItemEffectStat? WeatherStatKey(string key) => key switch
    {
        "Accuracy" => ItemEffectStat.Accuracy,
        "Attack" => ItemEffectStat.Attack,
        "Ranged Accuracy" => ItemEffectStat.RangedAccuracy,
        "Ranged Attack" => ItemEffectStat.RangedAttack,
        "Magic Accuracy" => ItemEffectStat.MagicAccuracy,
        "Magic Attack Bonus" => ItemEffectStat.MagicAttackBonus,
        "Store TP" => ItemEffectStat.StoreTP,
        _ => null,
    };

    // ================================================================ parsing

    private static ItemEffect ParseEffect(JsonElement e, string item, bool inner)
    {
        string kind = Str(e, "kind") ?? throw Bad(item, "an effect has no kind");
        IReadOnlyList<GearSlot> slots = inner ? [] : ParseSlots(e, item);
        var when = ParseWhen(e, item);
        string? gap = null;

        switch (kind)
        {
            case "wsDamage":
            {
                decimal? pct = Num(e, "percent");
                if (pct is null) gap = "percent is null";
                return new WsDamageEffect(slots, when, Strings(e, "ws") ?? [], pct ?? 0, Bool(e, "augmented") ?? false) { Gap = gap };
            }
            case "ftp":
            {
                decimal? v = Num(e, "value");
                if (v is null) gap = "value is null";
                return new FtpEffect(slots, when, v ?? 0, Strings(e, "ws")) { Gap = gap };
            }
            case "stat":
            {
                var stat = Enum.TryParse<ItemEffectStat>(Str(e, "stat"), false, out var st) && Enum.IsDefined(st)
                    ? st : throw Bad(item, $"unknown stat '{Str(e, "stat")}'");
                var hand = ParseHand(Str(e, "hand"), item);
                if (hand == EffectHand.Self && stat != ItemEffectStat.CritRate) // erratum I7
                    throw Bad(item, $"stat effect with hand: self must be CritRate, not {stat}");
                var value = ParseValue(e, item, out gap);
                return new StatEffect(slots, when, stat, value, ParsePhase(Str(e, "during"), item), hand) { Gap = gap };
            }
            case "occasionalAttacks":
            {
                var dist = new Dictionary<int, decimal>();
                if (e.TryGetProperty("distribution", out var d) && d.ValueKind == JsonValueKind.Object)
                    foreach (var p in d.EnumerateObject())
                    {
                        if (!int.TryParse(p.Name, out int n) || n < 2 || n > 8) throw Bad(item, $"bad occasionalAttacks key '{p.Name}'");
                        if (p.Value.ValueKind == JsonValueKind.Number) dist[n] = p.Value.GetDecimal();
                        else gap = $"rate for {n} attacks is null";
                    }
                var oaWs = Str(e, "weaponSkills") == "oncePerWeaponSkill" ? OaOnWs.OncePerWeaponSkill : OaOnWs.Never;
                return new OccasionalAttacksEffect(slots, when, dist, ParseHand(Str(e, "hand"), item), oaWs) { Gap = gap };
            }
            case "occasionalDamage":
            {
                var mult = new Dictionary<decimal, decimal>();
                if (e.TryGetProperty("multipliers", out var m) && m.ValueKind == JsonValueKind.Object)
                    foreach (var p in m.EnumerateObject())
                    {
                        if (!decimal.TryParse(p.Name, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var k))
                            throw Bad(item, $"bad occasionalDamage key '{p.Name}'");
                        if (p.Value.ValueKind == JsonValueKind.Number) mult[k] = p.Value.GetDecimal();
                        else gap = $"rate for ×{p.Name} is null";
                    }
                var hits = Str(e, "hits") switch
                {
                    "firstMainHandSwing" => OccasionalDamageHits.FirstMainHandSwing,
                    "allHitsOfWeapon" => OccasionalDamageHits.AllHitsOfWeapon,
                    "firstHitOfWeaponMainHand" => OccasionalDamageHits.FirstHitOfWeaponMainHand,
                    "firstRangedShot" => OccasionalDamageHits.FirstRangedShot,
                    "allRangedShots" => OccasionalDamageHits.AllRangedShots,
                    var h => throw Bad(item, $"unknown hits '{h}'"),
                };
                return new OccasionalDamageEffect(slots, when, mult, hits) { Gap = gap };
            }
            case "aftermath":
            {
                var family = Str(e, "family") switch
                {
                    "relic" => AftermathFamily.Relic, "mythic" => AftermathFamily.Mythic, "empyrean" => AftermathFamily.Empyrean,
                    "aeonic" => AftermathFamily.Aeonic, "prime" => AftermathFamily.Prime,
                    var f => throw Bad(item, $"unknown aftermath family '{f}'"),
                };
                var levels = new List<AftermathLevel>();
                if (e.TryGetProperty("levels", out var ls) && ls.ValueKind == JsonValueKind.Array)
                    foreach (var l in ls.EnumerateArray())
                    {
                        var inside = new List<ItemEffect>();
                        if (l.TryGetProperty("effects", out var le) && le.ValueKind == JsonValueKind.Array)
                            foreach (var x in le.EnumerateArray()) inside.Add(ParseEffect(x, item, inner: true));
                        levels.Add(new AftermathLevel((int)(Num(l, "level") ?? 0), (int)(Num(l, "minTp") ?? throw Bad(item, "aftermath minTp")),
                            (int)(Num(l, "maxTp") ?? throw Bad(item, "aftermath maxTp")), inside));
                    }
                return new AftermathEffect(slots, when, family, Str(e, "ws") ?? "", levels);
            }
            case "forceDayWeather":
                return new ForceDayWeatherEffect(slots, when, ParseElements(e, "elements", item));
            case "dayWeatherBonus":
            {
                decimal? v = Num(e, "value");
                if (v is null) gap = "value is null";
                return new DayWeatherBonusEffect(slots, when, (int)(v ?? 0)) { Gap = gap };
            }
            case "affinity":
            {
                var elements = e.TryGetProperty("elements", out var el) && el.ValueKind == JsonValueKind.String && el.GetString() == "all"
                    ? (IReadOnlyList<Element>)Enum.GetValues<Element>() : ParseElements(e, "elements", item);
                e.TryGetProperty("near", out var near);
                e.TryGetProperty("far", out var far);
                decimal? ny = Num(near, "yalms"), nv = Num(near, "value"), fy = Num(far, "yalms"), fv = Num(far, "value");
                if (ny is null || nv is null || fy is null || fv is null) gap = "a near/far value is null";
                return new AffinityEffect(slots, when, elements, ny ?? 0, (int)(nv ?? 0), fy ?? 0, (int)(fv ?? 0)) { Gap = gap };
            }
            case "storeTpToMultiAttack":
            {
                var tiers = new List<StoreTpTier>();
                if (e.TryGetProperty("tiers", out var ts) && ts.ValueKind == JsonValueKind.Array)
                    foreach (var t in ts.EnumerateArray())
                    {
                        var stat = Enum.TryParse<ItemEffectStat>(Str(t, "stat"), false, out var st) && Enum.IsDefined(st)
                            ? st : throw Bad(item, $"unknown tier stat '{Str(t, "stat")}'");
                        tiers.Add(new StoreTpTier((int)(Num(t, "from") ?? throw Bad(item, "tier from")), (int?)Num(t, "to"), stat));
                    }
                return new StoreTpToMultiAttackEffect(slots, when, tiers);
            }
            case "restrictTpBonus":
                return new RestrictTpBonusEffect(slots, when, Strings(e, "skills") ?? []);
            default:
                throw Bad(item, $"unknown effect kind '{kind}'");
        }
    }

    private static EffectValue ParseValue(JsonElement e, string item, out string? gap)
    {
        gap = null;
        if (e.TryGetProperty("value", out var v))
        {
            if (v.ValueKind == JsonValueKind.Number) return new ConstantEffectValue(v.GetDecimal());
            gap = "value is null";
            return new UnknownEffectValue();
        }
        if (e.TryGetProperty("tpFormula", out var f) && f.ValueKind == JsonValueKind.Object)
        {
            decimal? slope = Num(f, "slope"), intercept = Num(f, "intercept");
            if (slope is null || intercept is null) { gap = "tpFormula value is null"; return new UnknownEffectValue(); }
            return new TpFormulaEffectValue(slope.Value, intercept.Value, Bool(f, "floor") ?? false);
        }
        if (e.TryGetProperty("tpAnchors", out var a) && a.ValueKind == JsonValueKind.Array)
        {
            var anchors = new List<(int, decimal)>();
            foreach (var pair in a.EnumerateArray())
            {
                if (pair.ValueKind != JsonValueKind.Array || pair.GetArrayLength() != 2) throw Bad(item, "bad tpAnchors pair");
                if (pair[0].ValueKind != JsonValueKind.Number || pair[1].ValueKind != JsonValueKind.Number)
                { gap = "tpAnchors value is null"; return new UnknownEffectValue(); }
                anchors.Add((pair[0].GetInt32(), pair[1].GetDecimal()));
            }
            anchors.Sort((x, y) => x.Item1.CompareTo(y.Item1));
            return new TpAnchorsEffectValue(anchors);
        }
        if (e.TryGetProperty("perUnit", out var u) && u.ValueKind == JsonValueKind.Object)
        {
            var unit = Str(u, "unit") switch
            {
                "buffCount" => EffectUnit.BuffCount,
                "skillchainSteps" => EffectUnit.SkillchainSteps,
                "currentHp" => EffectUnit.CurrentHp,
                var x => throw Bad(item, $"unknown perUnit unit '{x}'"),
            };
            decimal? uv = Num(u, "unitValue");
            if (uv is null) { gap = "perUnit unitValue is null"; return new UnknownEffectValue(); }
            return new PerUnitEffectValue(unit, uv.Value, Num(u, "cap"), Bool(u, "floor") ?? false); // cap null = no cap
        }
        throw Bad(item, "a stat effect has no value form");
    }

    private static IReadOnlyList<GearSlot> ParseSlots(JsonElement e, string item)
    {
        var list = new List<GearSlot>();
        if (e.TryGetProperty("slots", out var s) && s.ValueKind == JsonValueKind.Array)
            foreach (var x in s.EnumerateArray())
                list.Add(x.ValueKind == JsonValueKind.String && Enum.TryParse<GearSlot>(x.GetString(), false, out var slot) && Enum.IsDefined(slot)
                    ? slot : throw Bad(item, $"unknown slot '{x}'"));
        return list;
    }

    private static EffectCondition? ParseWhen(JsonElement e, string item)
    {
        if (!e.TryGetProperty("when", out var w) || w.ValueKind != JsonValueKind.Object) return null;
        Element? weather = null;
        if (Str(w, "weather") is { } ws) weather = ParseElement(ws) ?? throw Bad(item, $"unknown weather '{ws}'");
        return new EffectCondition(Strings(w, "ws"), Strings(w, "wsSkills"), Bool(w, "rangedWs"), Strings(w, "skillchain"), weather,
            Bool(w, "inFrontOfTarget"), Bool(w, "criticalHitsOnly"));
    }

    private static EffectPhase ParsePhase(string? s, string item) => s switch
    {
        null or "always" => EffectPhase.Always,
        "weaponSkill" => EffectPhase.WeaponSkill,
        "autoAttack" => EffectPhase.AutoAttack,
        _ => throw Bad(item, $"unknown during '{s}'"),
    };

    private static EffectHand ParseHand(string? s, string item) => s switch
    {
        null or "both" => EffectHand.Both,
        "self" => EffectHand.Self,
        "offHandOnly" => EffectHand.OffHandOnly,
        _ => throw Bad(item, $"unknown hand '{s}'"),
    };

    private static IReadOnlyList<Element> ParseElements(JsonElement e, string key, string item)
    {
        var list = new List<Element>();
        if (e.TryGetProperty(key, out var a) && a.ValueKind == JsonValueKind.Array)
            foreach (var x in a.EnumerateArray())
                list.Add(x.ValueKind == JsonValueKind.String && ParseElement(x.GetString()!) is { } el ? el : throw Bad(item, $"unknown element '{x}'"));
        return list;
    }

    /// <summary>Spec 02 element names; "Thunder" = Lightning (spec 05 A19).</summary>
    internal static Element? ParseElement(string name) => name switch
    {
        "Thunder" or "Lightning" => Element.Lightning,
        _ => Enum.TryParse<Element>(name, false, out var el) && Enum.IsDefined(el) ? el : null,
    };

    private static InvalidDataException Bad(string item, string what) => new($"item_effects.json: {item}: {what}.");

    private static string? Str(JsonElement e, string key) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static decimal? Num(JsonElement e, string key) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDecimal() : null;

    private static bool? Bool(JsonElement e, string key) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(key, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? v.GetBoolean() : null;

    private static IReadOnlyList<string>? Strings(JsonElement e, string key)
    {
        if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(key, out var a) || a.ValueKind != JsonValueKind.Array) return null;
        var list = new List<string>();
        foreach (var x in a.EnumerateArray())
            if (x.ValueKind == JsonValueKind.String) list.Add(x.GetString()!);
        return list;
    }
}
