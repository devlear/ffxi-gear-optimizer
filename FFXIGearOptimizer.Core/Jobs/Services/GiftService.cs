using FFXIGearOptimizer.Core.Data.StaticData;
using FFXIGearOptimizer.Core.Jobs.Models;
using System.Text.Json;

namespace FFXIGearOptimizer.Core.Jobs.Services;

public interface IGiftService
{
    Task<IEnumerable<JobGift>> GetGiftsAsync();
    Task<IEnumerable<JobGift>> GetActiveGiftsAsync(int jobPoints);
    IEnumerable<JobGift> GetGifts();
    IEnumerable<JobGift> GetActiveGifts(int jobPoints);
}

public class GiftService : IGiftService
{
    private const string DataFile = "data/job_gifts.json";

    // Per instance: tests build services over different stores, so a shared cache would leak between them.
    private readonly Lazy<List<JobGift>> _giftsData;

    public GiftService(StaticDataStore store)
    {
        // PublicationOnly: a read before the store has loaded throws without caching the exception.
        _giftsData = new(() => Parse(store.GetText(DataFile)), LazyThreadSafetyMode.PublicationOnly);
    }

    private static List<JobGift> Parse(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<JobGift>>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
        }
        catch (JsonException)
        {
            return new();
        }
    }

    public IEnumerable<JobGift> GetGifts() => _giftsData.Value;

    public IEnumerable<JobGift> GetActiveGifts(int jobPoints) =>
        _giftsData.Value.Where(g => g.RequiredJP <= jobPoints).OrderBy(g => g.RequiredJP);

    public Task<IEnumerable<JobGift>> GetGiftsAsync() => Task.FromResult(GetGifts());

    public Task<IEnumerable<JobGift>> GetActiveGiftsAsync(int jobPoints) => Task.FromResult(GetActiveGifts(jobPoints));
}
