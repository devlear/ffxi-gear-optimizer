using FFXIGearOptimizer.Core.Data.StaticData;

namespace FFXIGearOptimizer.UI.Desktop.Services;

/// <summary>
/// Reads static data packaged with the app as <c>MauiAsset</c> items under <c>GameData/</c> (see the csproj).
/// </summary>
public sealed class MauiAssetStaticDataSource : IStaticDataSource
{
    public async Task<string> ReadTextAsync(string relativePath, CancellationToken ct = default)
    {
        var assetPath = "GameData/" + relativePath;

        // Platforms throw different exception types for a missing asset (Android throws Java.IO's), so check first.
        if (!await FileSystem.AppPackageFileExistsAsync(assetPath).ConfigureAwait(false))
            throw new FileNotFoundException($"Static data file not found: {relativePath}", assetPath);

        await using var stream = await FileSystem.OpenAppPackageFileAsync(assetPath).ConfigureAwait(false);
        using var reader = new StreamReader(stream);
        return await reader.ReadToEndAsync(ct).ConfigureAwait(false);
    }
}
