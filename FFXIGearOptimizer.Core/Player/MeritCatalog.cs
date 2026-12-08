using System.Text.Json;

namespace FFXIGearOptimizer.Core.PlayerConfig;

/// <summary>One merit: the key a character stores its level under, its display name and its number of upgrades.</summary>
public record MeritDef(string Key, string Name, int MaxLevel);

/// <summary>
/// The static catalog of every merit (general, and Group 1 / Group 2 per job), embedded in Core
/// (<c>Player/merits.json</c>, from bg-wiki Merit_Points) so it also loads in the Web Worker app.
/// </summary>
public static class MeritCatalog
{
    private sealed record GeneralCategory(string Category, List<MeritDef> Merits);

    private sealed record Data(List<GeneralCategory> General, Dictionary<string, List<MeritDef>> Jobs);

    private sealed record Loaded(
        IReadOnlyList<(string Category, IReadOnlyList<MeritDef> Merits)> General,
        Dictionary<string, IReadOnlyList<MeritDef>> Jobs);

    private static readonly Lazy<Loaded> Cache = new(Load);

    /// <summary>The general merits by category.</summary>
    public static IReadOnlyList<(string Category, IReadOnlyList<MeritDef> Merits)> General => Cache.Value.General;

    /// <summary>The job's Group 1 then Group 2 merits (keys start "g1-" / "g2-"); empty for an unknown job. Case-insensitive.</summary>
    public static IReadOnlyList<MeritDef> ForJob(string jobId) =>
        Cache.Value.Jobs.TryGetValue(jobId, out var merits) ? merits : [];

    private static Loaded Load()
    {
        const string resourceName = "FFXIGearOptimizer.Core.Player.merits.json";
        var assembly = typeof(MeritCatalog).Assembly;
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded resource {resourceName} not found.");
        var data = JsonSerializer.Deserialize<Data>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

        var general = data.General
            .Select(c => (c.Category, (IReadOnlyList<MeritDef>)c.Merits))
            .ToList();
        var jobs = new Dictionary<string, IReadOnlyList<MeritDef>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (job, merits) in data.Jobs)
            jobs[job] = merits;
        return new Loaded(general, jobs);
    }
}
