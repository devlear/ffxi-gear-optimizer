using FFXIGearOptimizer.Core.Data.StaticData;
using System.Text.Json;

namespace FFXIGearOptimizer.Core.Jobs.Services;

public interface IMasteryBonusService
{
    Task<Dictionary<string, int>> GetMasteryBonusesAsync(string job);
    Dictionary<string, int> GetMasteryBonuses(string job);
}

public class MasteryBonusService : IMasteryBonusService
{
    private const string DataFile = "data/job_mastery_bonuses.json";

    // Per instance: tests build services over different stores, so a shared cache would leak between them.
    private readonly Lazy<Dictionary<string, Dictionary<string, int>>> _data;

    public MasteryBonusService(StaticDataStore store)
    {
        // PublicationOnly: a read before the store has loaded throws without caching the exception.
        _data = new(() => Parse(store.GetText(DataFile)), LazyThreadSafetyMode.PublicationOnly);
    }

    private static Dictionary<string, Dictionary<string, int>> Parse(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, int>>>(json) ?? new();
        }
        catch (JsonException)
        {
            return new();
        }
    }

    public Dictionary<string, int> GetMasteryBonuses(string job)
    {
        _data.Value.TryGetValue(job.ToLowerInvariant(), out var bonuses);
        return bonuses ?? new();
    }

    public Task<Dictionary<string, int>> GetMasteryBonusesAsync(string job) => Task.FromResult(GetMasteryBonuses(job));
}
