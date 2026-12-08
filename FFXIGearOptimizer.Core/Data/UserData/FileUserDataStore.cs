using System.Text;

namespace FFXIGearOptimizer.Core.Data.UserData;

/// <summary>
/// Where a key's data lived before <see cref="FileUserDataStore"/>. <paramref name="KeyOrPrefix"/> is either a
/// key (then <paramref name="Path"/> is a file) or a prefix ending in <c>/</c> such as <c>profiles/</c> (then
/// <paramref name="Path"/> is a folder holding <c>&lt;name&gt;.json</c> files).
/// </summary>
public sealed record LegacyLocation(string KeyOrPrefix, string Path)
{
    public bool IsPrefix => KeyOrPrefix.EndsWith('/');
}

/// <summary>
/// Saved data as files: key <c>a/b</c> is <c>&lt;root&gt;/a/b.json</c>. Writes go to a temp file that is then
/// renamed over the target, so a failed or interrupted write never corrupts the existing document.
/// <para>
/// Legacy import: when a key has no stored value, its <see cref="LegacyLocation"/> is checked (on
/// <see cref="GetAsync"/>, and on <see cref="ListKeysAsync"/> for prefixes). A legacy file found there is copied
/// into the new layout and returned; the legacy file is never modified or deleted. Each key is imported at most
/// once (recorded in <c>&lt;root&gt;/.legacy-imports</c>), so deleting an imported value does not resurrect it.
/// </para>
/// </summary>
public sealed class FileUserDataStore : IUserDataStore
{
    private const string Extension = ".json";
    private const string ImportLogName = ".legacy-imports";

    private readonly string _root;
    private readonly IReadOnlyList<LegacyLocation> _legacy;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private HashSet<string>? _imported;

    public FileUserDataStore(string root, IReadOnlyList<LegacyLocation> legacy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        _root = Path.GetFullPath(root);
        _legacy = legacy ?? [];
    }

    public string Root => _root;

    /// <summary>Test seam: runs after the temp file is written and before it replaces the target.</summary>
    internal Action<string>? AfterTempFileWritten { get; set; }

    public async Task<string?> GetAsync(string key, CancellationToken ct = default)
    {
        var path = PathFor(key);
        await _gate.WaitAsync(ct);
        try
        {
            if (File.Exists(path)) return await File.ReadAllTextAsync(path, ct);
            return await TryImportLegacyAsync(key, ct);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new UserDataStoreException($"Could not read saved data '{key}': {ex.Message}", ex);
        }
        finally { _gate.Release(); }
    }

    public async Task SetAsync(string key, string json, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(json);
        var path = PathFor(key);
        await _gate.WaitAsync(ct);
        try
        {
            await WriteAtomicAsync(key, path, json, ct);
            await MarkLegacySupersededAsync(key, ct);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new UserDataStoreException($"Could not save '{key}': {ex.Message}", ex);
        }
        finally { _gate.Release(); }
    }

    public async Task DeleteAsync(string key, CancellationToken ct = default)
    {
        var path = PathFor(key);
        await _gate.WaitAsync(ct);
        try
        {
            if (File.Exists(path)) File.Delete(path);
            await MarkLegacySupersededAsync(key, ct);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new UserDataStoreException($"Could not delete '{key}': {ex.Message}", ex);
        }
        finally { _gate.Release(); }
    }

    public async Task<IReadOnlyList<string>> ListKeysAsync(string prefix, CancellationToken ct = default)
    {
        prefix ??= string.Empty;
        await _gate.WaitAsync(ct);
        try
        {
            await ImportLegacyForPrefixAsync(prefix, ct);

            var folder = FolderFor(prefix);
            if (folder == null || !Directory.Exists(folder)) return [];
            return Directory.EnumerateFiles(folder, "*" + Extension, SearchOption.AllDirectories)
                .Select(KeyFor)
                .Where(k => k != null && k.StartsWith(prefix, StringComparison.Ordinal))
                .Select(k => k!)
                .OrderBy(k => k, StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new UserDataStoreException($"Could not list saved data '{prefix}': {ex.Message}", ex);
        }
        finally { _gate.Release(); }
    }

    // ── Paths ───────────────────────────────────────────────────────────

    private string PathFor(string key)
    {
        ValidateKey(key);
        return Path.Combine(_root, key.Replace('/', Path.DirectorySeparatorChar) + Extension);
    }

    /// <summary>The folder a prefix implies ("profiles/" or "profiles/ab" → root/profiles); null if it cannot name one.</summary>
    private string? FolderFor(string prefix)
    {
        var slash = prefix.LastIndexOf('/');
        if (slash < 0) return _root;
        var segments = prefix[..slash].Split('/');
        if (segments.Any(IsInvalidSegment)) return null;
        return Path.Combine(_root, Path.Combine(segments));
    }

    private string? KeyFor(string fullPath)
    {
        var relative = Path.GetRelativePath(_root, fullPath);
        if (!relative.EndsWith(Extension, StringComparison.OrdinalIgnoreCase)) return null;
        return relative[..^Extension.Length].Replace(Path.DirectorySeparatorChar, '/');
    }

    private static readonly char[] InvalidNameChars =
        Path.GetInvalidFileNameChars().Concat(['\\', ':', '*', '?', '"', '<', '>', '|']).Distinct().ToArray();

    private static void ValidateKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
            throw new ArgumentException("A saved-data key must not be empty.", nameof(key));
        foreach (var segment in key.Split('/'))
        {
            if (IsInvalidSegment(segment))
                throw new ArgumentException($"'{key}' is not a valid saved-data key.", nameof(key));
        }
    }

    private static bool IsInvalidSegment(string segment) =>
        segment.Length == 0 || segment == "." || segment == ".." || segment.IndexOfAny(InvalidNameChars) >= 0
        || IsReservedDeviceName(segment);

    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    /// <summary>Windows device names are reserved with or without an extension ("nul", "NUL.txt").</summary>
    private static bool IsReservedDeviceName(string segment)
    {
        var dot = segment.IndexOf('.');
        return ReservedNames.Contains(dot < 0 ? segment : segment[..dot]);
    }

    // ── Atomic write ────────────────────────────────────────────────────

    private async Task WriteAtomicAsync(string key, string path, string json, CancellationToken ct)
    {
        var dir = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(dir);
        // ".tmp" (not ".json"), so a leftover temp file is never listed as a key.
        var temp = Path.Combine(dir, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                             bufferSize: 4096, useAsync: true))
            {
                await stream.WriteAsync(new UTF8Encoding(false).GetBytes(json), ct);
                await stream.FlushAsync(ct);
                stream.Flush(flushToDisk: true);
            }
            AfterTempFileWritten?.Invoke(temp);
            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            try { if (File.Exists(temp)) File.Delete(temp); } catch { /* best effort */ }
        }
    }

    // ── Legacy import ───────────────────────────────────────────────────

    private string? LegacyFileFor(string key)
    {
        foreach (var loc in _legacy)
        {
            if (!loc.IsPrefix && string.Equals(loc.KeyOrPrefix, key, StringComparison.Ordinal))
                return loc.Path;
            if (loc.IsPrefix && key.StartsWith(loc.KeyOrPrefix, StringComparison.Ordinal) && key.Length > loc.KeyOrPrefix.Length)
                return Path.Combine(loc.Path, key[loc.KeyOrPrefix.Length..].Replace('/', Path.DirectorySeparatorChar) + Extension);
        }
        return null;
    }

    private async Task<string?> TryImportLegacyAsync(string key, CancellationToken ct)
    {
        var legacyFile = LegacyFileFor(key);
        if (legacyFile == null || !File.Exists(legacyFile)) return null;
        if ((await ImportedAsync(ct)).Contains(key)) return null;

        var json = await File.ReadAllTextAsync(legacyFile, ct);
        await WriteAtomicAsync(key, PathFor(key), json, ct);
        await RecordImportedAsync(key, ct);
        return json;
    }

    private async Task ImportLegacyForPrefixAsync(string prefix, CancellationToken ct)
    {
        foreach (var loc in _legacy)
        {
            if (!loc.IsPrefix)
            {
                if (loc.KeyOrPrefix.StartsWith(prefix, StringComparison.Ordinal) && !File.Exists(PathFor(loc.KeyOrPrefix)))
                    await TryImportLegacyAsync(loc.KeyOrPrefix, ct);
                continue;
            }

            var overlaps = loc.KeyOrPrefix.StartsWith(prefix, StringComparison.Ordinal)
                        || prefix.StartsWith(loc.KeyOrPrefix, StringComparison.Ordinal);
            if (!overlaps || !Directory.Exists(loc.Path)) continue;

            foreach (var file in Directory.EnumerateFiles(loc.Path, "*" + Extension, SearchOption.TopDirectoryOnly))
            {
                var key = loc.KeyOrPrefix + Path.GetFileNameWithoutExtension(file);
                if (!key.StartsWith(prefix, StringComparison.Ordinal)) continue;
                try { ValidateKey(key); } catch (ArgumentException) { continue; }
                if (!File.Exists(PathFor(key)))
                    await TryImportLegacyAsync(key, ct);
            }
        }
    }

    /// <summary>A key written or deleted in the new store must never be re-imported from its legacy file.</summary>
    private async Task MarkLegacySupersededAsync(string key, CancellationToken ct)
    {
        if (LegacyFileFor(key) == null) return;
        if ((await ImportedAsync(ct)).Contains(key)) return;
        await RecordImportedAsync(key, ct);
    }

    private async Task<HashSet<string>> ImportedAsync(CancellationToken ct)
    {
        if (_imported != null) return _imported;
        var log = Path.Combine(_root, ImportLogName);
        _imported = File.Exists(log)
            ? new HashSet<string>((await File.ReadAllLinesAsync(log, ct)).Where(l => l.Length > 0), StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
        return _imported;
    }

    private async Task RecordImportedAsync(string key, CancellationToken ct)
    {
        var imported = await ImportedAsync(ct);
        if (!imported.Add(key)) return;
        Directory.CreateDirectory(_root);
        await File.AppendAllTextAsync(Path.Combine(_root, ImportLogName), key + Environment.NewLine, ct);
    }
}
