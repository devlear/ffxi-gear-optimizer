using System.Collections.Concurrent;
using System.Text.Json;
using FFXIGearOptimizer.Core.Data.StaticData;
using FFXIGearOptimizer.Engine;
using FFXIGearOptimizer.Engine.Buffs;

namespace FFXIGearOptimizer.Core.Engine;

/// <summary>
/// Owns the one <see cref="GameData"/> the app computes with, built once from the static data store's text (spec 10
/// <see cref="GameData.Load(Func{string, string?}, Func{string, string?})"/>): the engine's gear set is the store's
/// <c>data/&lt;name&gt;</c> files and its rebuilt set the <c>engine/&lt;name&gt;</c> files (see <see cref="StaticDataManifest"/>).
/// Register as a singleton. The store must be loaded before <see cref="Data"/> is first read.
/// </summary>
public sealed class EngineHost
{
    /// <summary>Store path prefix of the engine's gear set (item files, set_bonuses.json, job_base_stats.json).</summary>
    public const string GearPrefix = "data/";

    /// <summary>Store path prefix of the engine's rebuilt set (traits, skill caps, buffs, weapon skills, ...).</summary>
    public const string RebuiltPrefix = "engine/";

    private readonly StaticDataStore _store;
    private readonly object _gate = new();
    private volatile Loaded? _loaded;
    private int _builds;

    // Item lookups by slot, then name (the engine's own lookup is case-insensitive, so the cache is too). Misses are cached
    // as null so an unknown saved item costs one catalog search per run, not one per evaluation.
    private readonly ConcurrentDictionary<string, Item?>[] _items =
        Enumerable.Range(0, Enum.GetValues<GearSlot>().Length)
            .Select(_ => new ConcurrentDictionary<string, Item?>(StringComparer.OrdinalIgnoreCase))
            .ToArray();

    public EngineHost(StaticDataStore store) => _store = store ?? throw new ArgumentNullException(nameof(store));

    /// <summary>The game data, built on first use and then shared. A failed build (store not loaded yet) is retried next time.</summary>
    public GameData Data => Load().Data;

    /// <summary>How many times this host has built its <see cref="GameData"/> (tests: once per host, whatever the use).</summary>
    internal int BuildCount => Volatile.Read(ref _builds);

    /// <summary>Builds a <see cref="GameData"/> from a loaded store (no caching; <see cref="Data"/> caches).</summary>
    public static GameData Build(StaticDataStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        return GameData.Load(Source(store, GearPrefix), Source(store, RebuiltPrefix));
    }

    private static Func<string, string?> Source(StaticDataStore store, string prefix) =>
        name => store.TryGetText(prefix + name, out var text) ? text : null;

    /// <summary>
    /// The catalog item called <paramref name="name"/> (Name2, Name or an alias, as <see cref="ItemCatalog.Find(string, GearSlot)"/>)
    /// that may go in <paramref name="slot"/>, or null. Cached.
    /// </summary>
    public Item? FindItem(string name, GearSlot slot)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        var byName = _items[(int)slot];
        if (byName.TryGetValue(name, out var item)) return item;
        return byName.GetOrAdd(name, n => Data.Items.Find(n, slot));
    }

    /// <summary>The highest Song+ bonus <paramref name="song"/> takes (buffs.json <c>songPlusMax</c>), or 0 if the song is unknown.</summary>
    public int SongPlusMax(SongId song) => Load().SongPlusMax.GetValueOrDefault(song);

    /// <summary>Whether buffs.json gives <paramref name="song"/> a Song+ maximum (without one the adapter cannot apply Song+).</summary>
    public bool HasSongPlusMax(SongId song) => Load().SongPlusMax.ContainsKey(song);

    /// <summary>
    /// Whether a job at <paramref name="jobLevel"/> has <paramref name="ability"/> (buffs.json <c>jobAbilities</c>: <c>type</c> and
    /// <c>levelObtained</c>). A "Level" ability needs the level; an SP or merit ability needs the job as the main job. An
    /// ability buffs.json does not list is never available.
    /// </summary>
    public bool CanUseJobAbility(JobAbility ability, int jobLevel, bool isMainJob)
    {
        if (!Load().Abilities.TryGetValue(ability, out var a)) return false;
        if (!a.LevelType && !isMainJob) return false;
        return a.LevelObtained is not { } level || level <= jobLevel;
    }

    /// <summary>Whether <paramref name="food"/> is a food name the engine knows (buffs.json <c>foods[].name</c>, ordinal).</summary>
    public bool IsKnownFood(string food) => Load().Foods.Contains(food);

    /// <summary>
    /// The index of <paramref name="job"/>'s job point category called <paramref name="category"/> ("Quick Draw Effect"), as
    /// <see cref="JobPointSet.CategoryLevel"/> numbers them (the order of <c>allJobPointCategories</c> in the rebuilt
    /// job_gifts.json), and its value per level; null when the job has no such category. Spell conditions the engine takes as
    /// caller inputs (Quick Draw and Futae job points) are read through it.
    /// </summary>
    public (int Index, int PerLevel)? JobPointCategory(Job job, string category) =>
        Load().JobPointCategories.TryGetValue((job, category), out var c) ? c : null;

    private Loaded Load()
    {
        if (_loaded is { } loaded) return loaded;
        lock (_gate)
        {
            // Not Lazy<T>: it would cache the exception of a read before the store has loaded.
            if (_loaded is { } built) return built;
            Interlocked.Increment(ref _builds);
            return _loaded = new Loaded(Build(_store), ReadBuffTables(_store), ReadJobPointCategories(_store));
        }
    }

    // The engine keeps songPlusMax, the food names and the job abilities' levels internal (BuffResolver rejects a Song+ above the song's maximum and an
    // unknown food), so the adapter reads them from the same buffs.json text to clamp and check before resolving.
    private static BuffTables ReadBuffTables(StaticDataStore store)
    {
        var songs = new Dictionary<SongId, int>();
        var foods = new HashSet<string>(StringComparer.Ordinal);
        var abilities = new Dictionary<JobAbility, AbilityInfo>();
        var tables = new BuffTables(songs, foods, abilities);
        if (!store.TryGetText(RebuiltPrefix + "buffs.json", out var json)) return tables;

        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.TryGetProperty("songs", out var songArray))
            foreach (var s in songArray.EnumerateArray())
                if (Enum.TryParse<SongId>(s.GetProperty("id").GetString(), out var id) && s.TryGetProperty("songPlusMax", out var max))
                    songs[id] = max.GetInt32();
        if (doc.RootElement.TryGetProperty("foods", out var foodArray))
            foreach (var f in foodArray.EnumerateArray())
                if (f.GetProperty("name").GetString() is { } name) foods.Add(name);
        if (doc.RootElement.TryGetProperty("jobAbilities", out var abilityArray))
            foreach (var a in abilityArray.EnumerateArray())
                if (Enum.TryParse<JobAbility>(a.GetProperty("id").GetString(), out var id))
                    abilities[id] = new AbilityInfo(
                        a.TryGetProperty("levelObtained", out var lvl) && lvl.ValueKind == JsonValueKind.Number ? lvl.GetInt32() : null,
                        a.TryGetProperty("type", out var type) && type.GetString() == "Level");
        return tables;
    }

    private static Dictionary<(Job, string), (int, int)> ReadJobPointCategories(StaticDataStore store)
    {
        var result = new Dictionary<(Job, string), (int, int)>();
        if (!store.TryGetText(RebuiltPrefix + "job_gifts.json", out var json)) return result;
        using var doc = JsonDocument.Parse(json);
        foreach (var job in doc.RootElement.EnumerateObject())
        {
            if (!JobInfo.TryParse(job.Name, out var j) || job.Value.ValueKind != JsonValueKind.Object
                || !job.Value.TryGetProperty("allJobPointCategories", out var all)) continue;
            int index = 0;
            foreach (var c in all.EnumerateArray())
            {
                if (c.GetProperty("category").GetString() is { } name)
                    result[(j, name)] = (index, c.TryGetProperty("perLevel", out var per) && per.ValueKind == JsonValueKind.Number ? per.GetInt32() : 0);
                index++;
            }
        }
        return result;
    }

    private sealed record AbilityInfo(int? LevelObtained, bool LevelType);

    private sealed record BuffTables(Dictionary<SongId, int> SongPlusMax, HashSet<string> Foods, Dictionary<JobAbility, AbilityInfo> Abilities);

    private sealed record Loaded(GameData Data, Dictionary<SongId, int> SongPlusMax, HashSet<string> Foods, Dictionary<JobAbility, AbilityInfo> Abilities,
        Dictionary<(Job, string), (int Index, int PerLevel)> JobPointCategories)
    {
        public Loaded(GameData data, BuffTables tables, Dictionary<(Job, string), (int, int)> jobPoints)
            : this(data, tables.SongPlusMax, tables.Foods, tables.Abilities, jobPoints) { }
    }
}
