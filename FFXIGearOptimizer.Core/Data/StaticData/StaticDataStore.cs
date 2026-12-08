namespace FFXIGearOptimizer.Core.Data.StaticData;

/// <summary>In-memory copy of all static game data, loaded once from an <see cref="IStaticDataSource"/>.</summary>
public sealed class StaticDataStore
{
    private readonly object _gate = new();
    private volatile Dictionary<string, string>? _files;
    private Task? _loading;

    public bool IsLoaded => _files is not null;

    /// <summary>Idempotent; concurrent callers share one load. A failed load may be retried.</summary>
    public Task EnsureLoadedAsync(IStaticDataSource source, CancellationToken ct = default)
    {
        if (IsLoaded) return Task.CompletedTask;
        lock (_gate)
        {
            if (IsLoaded) return Task.CompletedTask;
            // Task.Run: the failure reset in LoadAsync must run after this assignment, never inline during it.
            _loading ??= Task.Run(() => LoadAsync(source, ct), CancellationToken.None);
            return _loading;
        }
    }

    private async Task LoadAsync(IStaticDataSource source, CancellationToken ct)
    {
        try
        {
            var manifest = StaticDataManifest.Files;
            var results = await Task.WhenAll(manifest.Select(f => TryReadAsync(source, f, ct))).ConfigureAwait(false);

            var missing = new List<string>();
            var loaded = new Dictionary<string, string>(StringComparer.Ordinal);
            for (var i = 0; i < manifest.Count; i++)
            {
                if (results[i] is { } text) loaded[manifest[i].Path] = text;
                else if (!manifest[i].Optional) missing.Add(manifest[i].Path);
            }
            if (missing.Count > 0)
                throw new InvalidOperationException("Missing required static data files: " + string.Join(", ", missing));

            _files = loaded;
        }
        catch
        {
            lock (_gate) _loading = null; // allow a retry
            throw;
        }
    }

    private static async Task<string?> TryReadAsync(IStaticDataSource source, StaticDataFile file, CancellationToken ct)
    {
        try { return await source.ReadTextAsync(file.Path, ct).ConfigureAwait(false); }
        catch (FileNotFoundException) { return null; }
    }

    public string GetText(string path)
    {
        var files = _files ?? throw new InvalidOperationException("Static data has not been loaded.");
        return files.TryGetValue(path, out var text)
            ? text
            : throw new KeyNotFoundException($"Static data file not found: {path}");
    }

    public bool TryGetText(string path, out string text)
    {
        var files = _files ?? throw new InvalidOperationException("Static data has not been loaded.");
        if (files.TryGetValue(path, out var t)) { text = t; return true; }
        text = string.Empty;
        return false;
    }

    public static StaticDataStore FromDictionary(IReadOnlyDictionary<string, string> files) =>
        new() { _files = new Dictionary<string, string>(files, StringComparer.Ordinal) };
}
