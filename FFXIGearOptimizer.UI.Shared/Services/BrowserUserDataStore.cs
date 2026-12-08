using FFXIGearOptimizer.Core.Data.UserData;
using Microsoft.JSInterop;

namespace FFXIGearOptimizer.UI.Shared.Services;

/// <summary>
/// Saved data in the visitor's browser <c>localStorage</c>, keys prefixed with <c>ffxigo:</c>. Register scoped
/// (one per circuit, like <see cref="IJSRuntime"/>). Usable only once the page is interactive: call it from
/// <c>OnAfterRenderAsync</c> or an event handler, never during prerender.
/// </summary>
public sealed class BrowserUserDataStore(IJSRuntime js) : IUserDataStore, IAsyncDisposable
{
    public const string KeyPrefix = "ffxigo:";
    public const string ModulePath = "./_content/FFXIGearOptimizer.UI.Shared/js/userDataStore.js";

    private IJSObjectReference? _module;

    public async Task<string?> GetAsync(string key, CancellationToken ct = default)
    {
        var module = await ModuleAsync(ct);
        try
        {
            return await Interop(() => module.InvokeAsync<string?>("get", ct, KeyPrefix + key));
        }
        catch (JSException ex)
        {
            throw new UserDataStoreException($"Could not read from browser storage: {ex.Message}", ex);
        }
    }

    public async Task SetAsync(string key, string json, CancellationToken ct = default)
    {
        var module = await ModuleAsync(ct);
        try
        {
            await Interop(async () => { await module.InvokeVoidAsync("set", ct, KeyPrefix + key, json); return true; });
        }
        catch (JSException ex)
        {
            var message = ex.Message.Contains("Quota", StringComparison.OrdinalIgnoreCase)
                ? "Could not save: your browser's storage is full for this site. Your changes are kept until you close the page."
                : $"Could not save to browser storage: {ex.Message}";
            throw new UserDataStoreException(message, ex);
        }
    }

    public async Task DeleteAsync(string key, CancellationToken ct = default)
    {
        var module = await ModuleAsync(ct);
        try
        {
            await Interop(async () => { await module.InvokeVoidAsync("remove", ct, KeyPrefix + key); return true; });
        }
        catch (JSException ex)
        {
            throw new UserDataStoreException($"Could not delete from browser storage: {ex.Message}", ex);
        }
    }

    public async Task<IReadOnlyList<string>> ListKeysAsync(string prefix, CancellationToken ct = default)
    {
        var module = await ModuleAsync(ct);
        string[]? keys;
        try
        {
            keys = await Interop(() => module.InvokeAsync<string[]>("keys", ct, KeyPrefix + (prefix ?? string.Empty)));
        }
        catch (JSException ex)
        {
            throw new UserDataStoreException($"Could not list browser storage: {ex.Message}", ex);
        }
        return (keys ?? [])
            .Where(k => k.StartsWith(KeyPrefix, StringComparison.Ordinal))
            .Select(k => k[KeyPrefix.Length..])
            .OrderBy(k => k, StringComparer.Ordinal)
            .ToList();
    }

    private async Task<IJSObjectReference> ModuleAsync(CancellationToken ct)
    {
        // Not cached on failure: an import attempted during prerender throws, and a later interactive call must work.
        return _module ??= await Interop(() => js.InvokeAsync<IJSObjectReference>("import", ct, ModulePath));
    }

    private static async Task<T> Interop<T>(Func<ValueTask<T>> call)
    {
        try
        {
            return await call();
        }
        catch (InvalidOperationException ex)
        {
            throw new InvalidOperationException(
                "Browser saved data is not available yet: the page is not interactive (prerendering). " +
                "Load saved data from OnAfterRenderAsync(firstRender) or an event handler.", ex);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_module == null) return;
        try { await _module.DisposeAsync(); }
        catch (JSDisconnectedException) { /* circuit already gone */ }
        catch (InvalidOperationException) { /* not interactive */ }
        _module = null;
    }
}
