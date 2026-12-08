using FFXIGearOptimizer.Core.Data.StaticData;
using FFXIGearOptimizer.Core.Repositories;
using System.Text.Json;

namespace FFXIGearOptimizer.Core.Data;

public class JsonRepository<T> : IRepository<T> where T : class
{
    // One instance for every read: System.Text.Json caches its type metadata per options instance, and building it
    // again on each read is slow in the browser.
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    private readonly StaticDataStore _store;
    private readonly string _path;

    /// <param name="dataFileName">Bare file name under the store's <c>data/</c> folder, e.g. "jobs.json".</param>
    public JsonRepository(StaticDataStore store, string dataFileName)
    {
        _store = store;
        _path = "data/" + dataFileName;
    }

    public Task<IEnumerable<T>> GetAllAsync()
    {
        var json = _store.GetText(_path);
        IEnumerable<T> result = JsonSerializer.Deserialize<List<T>>(json, Options) ?? new List<T>();
        return Task.FromResult(result);
    }

    public async Task<T?> GetByIdAsync(int id)
    {
        var all = await GetAllAsync();
        if (all is IEnumerable<IIdentifiable> identifiables)
        {
            return identifiables.FirstOrDefault(i => i.Id == id) as T;
        }
        return null;
    }
}