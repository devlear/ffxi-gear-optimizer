using System.Text.Json;
using FFXIGearOptimizer.Core.Data.StaticData;
using FFXIGearOptimizer.Core.Jobs.Models;

namespace FFXIGearOptimizer.Core.Jobs.Services;

public interface ITraitService
{
    Task<IEnumerable<JobTrait>> GetActiveTraitsAsync(string jobAbbr, int level);
}

/// <summary>
/// The job traits a job has at a level, from the engine's rebuilt traits.json (BG Wiki): for each trait the job is granted by
/// level, the highest tier whose level the job has reached. Tiers that come only from job points are not level traits and are
/// left out (the engine counts them itself).
/// </summary>
public class TraitService : ITraitService
{
    private const string DataFile = "engine/traits.json";

    // Per instance: tests build services over different stores, so a shared cache would leak between them.
    private readonly Lazy<List<TraitEntry>> _traits;

    public TraitService(StaticDataStore store)
    {
        // PublicationOnly: a read before the store has loaded throws without caching the exception.
        _traits = new(() => Parse(store.GetText(DataFile)), LazyThreadSafetyMode.PublicationOnly);
    }

    private sealed record TraitEntry(string Name, Dictionary<int, int> ValueByTier, Dictionary<string, List<(int Tier, int Level)>> LevelsByJob);

    private static List<TraitEntry> Parse(string json)
    {
        var result = new List<TraitEntry>();
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("traits", out var traits)) return result;
            foreach (var t in traits.EnumerateArray())
            {
                if (t.TryGetProperty("name", out var nameElement) && nameElement.GetString() is { } name)
                    result.Add(new TraitEntry(name, Values(t), Grants(t)));
            }
        }
        catch (JsonException) { }
        return result;
    }

    // A tier's value is a number, or for a trait with several stats (Fencer) an object of them: its first stat is shown.
    private static Dictionary<int, int> Values(JsonElement trait)
    {
        var values = new Dictionary<int, int>();
        if (!trait.TryGetProperty("tiers", out var tiers)) return values;
        foreach (var tier in tiers.EnumerateArray())
        {
            if (!tier.TryGetProperty("tier", out var n) || n.ValueKind != JsonValueKind.Number) continue;
            var value = tier.TryGetProperty("value", out var v) ? v : default;
            if (value.ValueKind == JsonValueKind.Object)
                value = value.EnumerateObject().Select(p => p.Value).FirstOrDefault(p => p.ValueKind == JsonValueKind.Number);
            values[n.GetInt32()] = value.ValueKind == JsonValueKind.Number ? (int)Math.Round(value.GetDouble(), MidpointRounding.AwayFromZero) : 0;
        }
        return values;
    }

    private static Dictionary<string, List<(int, int)>> Grants(JsonElement trait)
    {
        var byJob = new Dictionary<string, List<(int, int)>>(StringComparer.OrdinalIgnoreCase);
        if (!trait.TryGetProperty("grants", out var grants)) return byJob;
        foreach (var grant in grants.EnumerateArray())
        {
            // BLU grants from set blue magic: the engine does not model set spells and skips them, so skip them here too.
            if (grant.TryGetProperty("requiresSetSpells", out var setSpells) && setSpells.ValueKind == JsonValueKind.True) continue;
            if (!grant.TryGetProperty("job", out var job) || job.GetString() is not { } jobName || !grant.TryGetProperty("levels", out var levels)) continue;
            if (!byJob.TryGetValue(jobName, out var list)) byJob[jobName] = list = [];
            foreach (var l in levels.EnumerateArray())
                if (l.TryGetProperty("tier", out var tier) && tier.ValueKind == JsonValueKind.Number
                    && l.TryGetProperty("level", out var level) && level.ValueKind == JsonValueKind.Number)
                    list.Add((tier.GetInt32(), level.GetInt32()));
        }
        return byJob;
    }

    public Task<IEnumerable<JobTrait>> GetActiveTraitsAsync(string jobAbbr, int level)
    {
        var active = new List<JobTrait>();
        foreach (var trait in _traits.Value)
        {
            if (!trait.LevelsByJob.TryGetValue(jobAbbr ?? string.Empty, out var levels)) continue;
            var reached = levels.Where(l => l.Level <= level).OrderByDescending(l => l.Tier).ThenBy(l => l.Level).ToList();
            if (reached.Count == 0) continue;
            var (tier, at) = reached[0];
            active.Add(new JobTrait { Name = trait.Name, Level = at, Value = trait.ValueByTier.GetValueOrDefault(tier) });
        }
        return Task.FromResult<IEnumerable<JobTrait>>(active.OrderBy(t => t.Name).ToList());
    }
}
