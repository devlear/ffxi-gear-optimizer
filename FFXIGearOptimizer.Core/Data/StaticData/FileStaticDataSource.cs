namespace FFXIGearOptimizer.Core.Data.StaticData;

/// <summary>Reads static data from a directory on disk. <paramref name="rootDirectory"/> is the <c>GameData</c> folder.</summary>
public sealed class FileStaticDataSource(string rootDirectory) : IStaticDataSource
{
    public async Task<string> ReadTextAsync(string relativePath, CancellationToken ct = default)
    {
        var full = Path.Combine(rootDirectory, relativePath.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(full))
            throw new FileNotFoundException($"Static data file not found: {relativePath}", full);
        return await File.ReadAllTextAsync(full, ct).ConfigureAwait(false);
    }
}
