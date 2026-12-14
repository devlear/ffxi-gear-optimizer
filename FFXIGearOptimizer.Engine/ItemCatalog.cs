using System.Text.Json;

namespace FFXIGearOptimizer.Engine;

/// <summary>The 16 equipment slots.</summary>
public enum GearSlot { Main, Sub, Ranged, Ammo, Head, Neck, Ear1, Ear2, Body, Hands, Ring1, Ring2, Back, Waist, Legs, Feet }

/// <summary>
/// All items from the item files in one data directory (spec 01 §2.3), with set membership precomputed (§2.5).
/// gear_overrides.json is already baked into the item files and is never read.
/// </summary>
public sealed class ItemCatalog
{
    // Spec 01 §2.3: duplicate names resolve in this file order.
    private static readonly (string File, ItemFamily Family)[] FileOrder =
    [
        ("weapons.json", ItemFamily.Weapon), ("grip.json", ItemFamily.Grip), ("shields.json", ItemFamily.Shield),
        ("ranged.json", ItemFamily.Ranged), ("ammo.json", ItemFamily.Ammo), ("head.json", ItemFamily.Head),
        ("neck.json", ItemFamily.Neck), ("earrings.json", ItemFamily.Earring), ("body.json", ItemFamily.Body),
        ("hands.json", ItemFamily.Hands), ("rings.json", ItemFamily.Ring), ("back.json", ItemFamily.Back),
        ("waist.json", ItemFamily.Waist), ("legs.json", ItemFamily.Legs), ("feet.json", ItemFamily.Feet),
    ];

    private const int PassName2 = 0, PassName = 1, PassAlias = 2;

    // [file index][pass] → name → item
    private readonly Dictionary<string, Item>[][] _index;
    private readonly List<Item> _items = [];

    private ItemCatalog(Func<string, string?> gear)
    {
        _index = new Dictionary<string, Item>[FileOrder.Length][];
        for (int f = 0; f < FileOrder.Length; f++)
        {
            var (file, family) = FileOrder[f];
            var passes = new Dictionary<string, Item>[3];
            for (int p = 0; p < 3; p++) passes[p] = new Dictionary<string, Item>(StringComparer.OrdinalIgnoreCase);
            _index[f] = passes;

            using var doc = JsonDocument.Parse(FileSources.Require(gear, GameData.GearSet, file));
            int i = 0;
            foreach (var element in doc.RootElement.EnumerateArray())
            {
                var raw = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
                foreach (var p in element.EnumerateObject()) raw[p.Name] = p.Value.Clone();
                var item = new Item(file, i++, family, raw);
                _items.Add(item);
                AddKey(passes[PassName2], item.Name2, item);
                AddKey(passes[PassName], item.Name, item);
                foreach (var alias in item.Aliases) AddKey(passes[PassAlias], alias, item);
            }
        }
        Sets = LoadSets(FileSources.Require(gear, GameData.GearSet, "set_bonuses.json"));
    }

    /// <summary>Every loaded item, in file order.</summary>
    public IReadOnlyList<Item> Items => _items;

    internal IReadOnlyList<SetBonus> Sets { get; }

    /// <summary>Reads every item file listed in spec 01 §2.2 plus set_bonuses.json from <paramref name="dataDirectory"/>.</summary>
    public static ItemCatalog Load(string dataDirectory) => new(FileSources.Directory(dataDirectory));

    /// <summary>Spec 10: as <see cref="Load(string)"/>, reading each file from <paramref name="gear"/> (file name → text, or null if absent).</summary>
    /// <exception cref="FileNotFoundException">The source returns null for one of the item files or set_bonuses.json.</exception>
    public static ItemCatalog Load(Func<string, string?> gear)
    {
        ArgumentNullException.ThrowIfNull(gear);
        return new(gear);
    }

    /// <summary>Name2, then Name, then Aliases; ordinal, case-insensitive; first file in file order wins.</summary>
    public Item? Find(string name)
    {
        for (int pass = 0; pass < 3; pass++)
            for (int f = 0; f < _index.Length; f++)
                if (_index[f][pass].TryGetValue(name, out var item)) return item;
        return null;
    }

    /// <summary>Like <see cref="Find(string)"/>, searching only the files allowed in <paramref name="slot"/>.</summary>
    public Item? Find(string name, GearSlot slot)
    {
        for (int pass = 0; pass < 3; pass++)
            for (int f = 0; f < _index.Length; f++)
            {
                if (!GearSet.FamilyFitsSlotFamily(FileOrder[f].Family, slot)) continue;
                if (_index[f][pass].TryGetValue(name, out var item) && GearSet.Fits(item, slot)) return item;
            }
        return null;
    }

    /// <summary>
    /// Erratum E9: reads data/rebuilt/ranged_skill_types.json (<c>{ "&lt;item Name&gt;": { "skillType": …, "url": … } }</c>)
    /// and gives each ranged item without a <c>Skill Type</c> its BG Wiki skill. Returns how many items were typed.
    /// </summary>
    public int ApplyRangedSkillTypes(string path) => ApplyRangedSkillTypesJson(FileSources.ReadText(path));

    /// <summary>Spec 10: <see cref="ApplyRangedSkillTypes(string)"/> from the file's text.</summary>
    public int ApplyRangedSkillTypesJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        using var doc = JsonDocument.Parse(json);
        var map = new Dictionary<string, Skill>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in doc.RootElement.EnumerateObject())
        {
            if (p.Name.StartsWith('_') || p.Value.ValueKind != JsonValueKind.Object) continue;
            if (p.Value.TryGetProperty("skillType", out var st) && SkillInfo.TryFromSkillType(st.GetString(), out var skill))
                map[p.Name] = skill;
        }
        int typed = 0;
        foreach (var item in _items)
        {
            if (item.Family != ItemFamily.Ranged || item.WeaponSkill is not null) continue;
            if (!map.TryGetValue(item.Name, out var skill)) continue;
            item.ApplyRangedSkillType(skill);
            if (item.WeaponSkill is not null) typed++;
        }
        return typed;
    }

    /// <summary>
    /// Spec 01 erratum E18: reads data/rebuilt/tp_bonus_any_hand.json (<c>{ "items": [ { "name": &lt;Name2&gt;, "file": "weapons" | "ranged", … } ] }</c>)
    /// and marks each listed item <see cref="Item.TpBonusAnyHand"/>. Returns how many items were marked.
    /// </summary>
    public int ApplyTpBonusAnyHand(string path) => ApplyTpBonusAnyHandJson(FileSources.ReadText(path));

    /// <summary>Spec 10: <see cref="ApplyTpBonusAnyHand(string)"/> from the file's text.</summary>
    public int ApplyTpBonusAnyHandJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        using var doc = JsonDocument.Parse(json);
        var listed = new HashSet<(string File, string Name)>();
        if (doc.RootElement.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array)
            foreach (var e in items.EnumerateArray())
                if (e.TryGetProperty("name", out var n) && n.GetString() is { } name
                    && e.TryGetProperty("file", out var f) && f.GetString() is { } file)
                    listed.Add((file + ".json", name));
        int marked = 0;
        foreach (var item in _items)
        {
            if (!listed.Contains((item.SourceFile, item.Name2))) continue;
            item.MarkTpBonusAnyHand();
            marked++;
        }
        return marked;
    }

    private static void AddKey(Dictionary<string, Item> index, string key, Item item)
    {
        if (string.IsNullOrEmpty(key)) return;
        // Within one file, the entry with more stat keys wins (spec 01 §2.3: Stikini Ring +1).
        if (!index.TryGetValue(key, out var existing) || item.Raw.Count > existing.Raw.Count)
            index[key] = item;
    }

    private List<SetBonus> LoadSets(string json)
    {
        var sets = new List<SetBonus>();
        using var doc = JsonDocument.Parse(json);
        var members = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in doc.RootElement.EnumerateArray())
        {
            var tiers = new List<(int Count, StatVector Stats)>();
            foreach (var t in s.GetProperty("Tiers").EnumerateObject())
            {
                var stats = new List<KeyValuePair<string, double>>();
                foreach (var st in t.Value.EnumerateObject())
                    if (st.Value.ValueKind == JsonValueKind.Number) stats.Add(new(st.Name, st.Value.GetDouble()));
                tiers.Add((int.Parse(t.Name, System.Globalization.CultureInfo.InvariantCulture), StatVector.From(stats)));
            }
            if (tiers.Count == 0) continue; // empty Tiers: contributes nothing (spec 01 §2.5)

            int jobMask = 0;
            foreach (var j in s.GetProperty("Jobs").EnumerateArray())
                if (JobInfo.TryParse(j.GetString() ?? "", out var job)) jobMask |= 1 << (int)job;
            if (jobMask == 0) jobMask = (1 << JobInfo.Count) - 1; // empty Jobs list: every job

            tiers.Sort((a, b) => a.Count.CompareTo(b.Count));
            int id = sets.Count;
            sets.Add(new SetBonus(s.GetProperty("Id").GetString() ?? "", jobMask,
                tiers.Select(t => t.Count).ToArray(), tiers.Select(t => t.Stats).ToArray()));
            foreach (var name in s.GetProperty("Items").EnumerateArray())
            {
                var key = name.GetString() ?? "";
                if (!members.TryGetValue(key, out var list)) members[key] = list = [];
                if (!list.Contains(id)) list.Add(id);
            }
        }
        foreach (var item in _items)
            if (members.TryGetValue(item.BaseName, out var ids)) item.SetIds = ids.ToArray();
        return sets;
    }
}

/// <summary>A set with non-empty tiers. Tier stats are totals at that piece count (spec 01 §2.5).</summary>
internal sealed class SetBonus(string id, int jobMask, int[] tierCounts, StatVector[] tierStats)
{
    public string Id { get; } = id;
    public int JobMask { get; } = jobMask;
    public int[] TierCounts { get; } = tierCounts;
    public StatVector[] TierStats { get; } = tierStats;
}
