using FFXIGearOptimizer.Core.Data.StaticData;

namespace FFXIGearOptimizer.Tests;

/// <summary>
/// Builds <see cref="StaticDataStore"/> instances for tests. Unit tests use <see cref="From"/> or
/// <see cref="JobData"/> with literal JSON; only <c>[Trait("Category","Data")]</c> tests may call <see cref="Real"/>.
/// </summary>
public static class TestStaticData
{
    private static readonly Lazy<StaticDataStore> RealStore = new(() =>
    {
        var store = new StaticDataStore();
        var source = new FileStaticDataSource(Path.Combine(AppContext.BaseDirectory, "GameData"));
        Task.Run(() => store.EnsureLoadedAsync(source)).GetAwaiter().GetResult();
        return store;
    });

    /// <summary>A store holding exactly <paramref name="files"/> (paths like <c>data/job_skills.json</c>).</summary>
    public static StaticDataStore From(IReadOnlyDictionary<string, string> files) => StaticDataStore.FromDictionary(files);

    /// <summary>The real shipped <c>GameData</c> (Category=Data tests only). Read-only, so it is shared.</summary>
    public static StaticDataStore Real() => RealStore.Value;

    /// <summary>
    /// The five job data files the job services and <c>PlayerState</c> read (the traits are the engine's traits.json), each
    /// defaulting to "no data".
    /// Pass a literal for the files a test depends on.
    /// </summary>
    public static StaticDataStore JobData(
        string baseStats = "{}",
        string mastery = "{}",
        string skills = "{}",
        string gifts = "[]",
        string traits = """{"traits": []}""") =>
        From(new Dictionary<string, string>
        {
            ["data/job_base_stats.json"] = baseStats,
            ["data/job_mastery_bonuses.json"] = mastery,
            ["data/job_skills.json"] = skills,
            ["data/job_gifts.json"] = gifts,
            ["engine/traits.json"] = traits,
        });

    // Entries copied verbatim from FFXIGearOptimizer.Data/data/job_base_stats.json.
    public const string WarBaseStats = """
        "war": {"base": {"STR": 97, "DEX": 93, "VIT": 90, "AGI": 93, "INT": 84, "MND": 84, "CHR": 87}, "sub_bonus": {"STR": 15, "DEX": 12, "VIT": 10, "AGI": 12, "INT": 7, "MND": 7, "CHR": 9}}
        """;
    public const string ThfBaseStats = """
        "thf": {"base": {"STR": 90, "DEX": 97, "VIT": 90, "AGI": 95, "INT": 93, "MND": 81, "CHR": 81}, "sub_bonus": {"STR": 10, "DEX": 15, "VIT": 10, "AGI": 13, "INT": 12, "MND": 6, "CHR": 6}}
        """;
    public const string MnkBaseStats = """
        "mnk": {"base": {"STR": 93, "DEX": 95, "VIT": 97, "AGI": 84, "INT": 81, "MND": 90, "CHR": 87}, "sub_bonus": {"STR": 12, "DEX": 13, "VIT": 15, "AGI": 7, "INT": 6, "MND": 10, "CHR": 9}}
        """;
    public const string SamBaseStats = """
        "sam": {"base": {"STR": 93, "DEX": 93, "VIT": 93, "AGI": 90, "INT": 87, "MND": 87, "CHR": 90}, "sub_bonus": {"STR": 12, "DEX": 12, "VIT": 12, "AGI": 10, "INT": 9, "MND": 9, "CHR": 10}}
        """;

    // Entry copied verbatim from FFXIGearOptimizer.Data/data/job_mastery_bonuses.json.
    public const string WarMastery = """
        "war": {"Accuracy": 26, "Ranged Accuracy": 26, "Attack": 70, "Ranged Attack": 70, "Magic Accuracy": 36, "Fencer TP Bonus": 230, "Crit Rate": 10, "Crit Damage": 10, "Double Attack": 10, "Evasion": 36, "Magic Evasion": 36, "Weapon Skill Damage": 3}
        """;

    /// <summary>Wraps comma-joined entries (e.g. <see cref="WarBaseStats"/>) into a JSON object.</summary>
    public static string Obj(params string[] entries) => "{" + string.Join(",", entries) + "}";
}
