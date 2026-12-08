using System.Collections.Concurrent;

namespace FFXIGearOptimizer.Core.Data.UserData;

/// <summary>Non-persistent store, for tests and as a safe default registration.</summary>
public sealed class InMemoryUserDataStore : IUserDataStore
{
    private readonly ConcurrentDictionary<string, string> _docs = new(StringComparer.Ordinal);

    public Task<string?> GetAsync(string key, CancellationToken ct = default) =>
        Task.FromResult(_docs.TryGetValue(key, out var json) ? json : null);

    public Task SetAsync(string key, string json, CancellationToken ct = default)
    {
        _docs[key] = json;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(string key, CancellationToken ct = default)
    {
        _docs.TryRemove(key, out _);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<string>> ListKeysAsync(string prefix, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<string>>(
            _docs.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal).ToList());
}
