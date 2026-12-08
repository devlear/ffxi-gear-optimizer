namespace FFXIGearOptimizer.Core.Data.StaticData;

/// <summary>Reads bundled game-data text files by path relative to the data root (<c>GameData/</c>).</summary>
public interface IStaticDataSource
{
    /// <exception cref="FileNotFoundException">The file does not exist in this source.</exception>
    Task<string> ReadTextAsync(string relativePath, CancellationToken ct = default);
}
