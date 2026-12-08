using Microsoft.AspNetCore.Components.Forms;

namespace FFXIGearOptimizer.UI.Shared.Services.GearSwap;

/// <summary>What a pick did: how many .lua files were loaded, and the names skipped for being too large.</summary>
public sealed record GearSwapPickResult(int Loaded, IReadOnlyList<string> Skipped)
{
    /// <summary>A one-line notice naming the skipped files, or null when none were skipped.</summary>
    public string? SkippedMessage => Skipped.Count == 0
        ? null
        : $"Skipped (larger than {PickedFilesGearSwapSource.MaxFileBytes / (1024 * 1024)} MB): {string.Join(", ", Skipped)}";
}

/// <summary>Reads the .lua files a visitor picked in the browser.</summary>
public static class GearSwapPickReader
{
    /// <summary>
    /// Reads every <c>*.lua</c> file as text (name = <see cref="IBrowserFile.Name"/>). Other files are ignored; .lua files
    /// larger than <paramref name="maxBytes"/> are not opened (the stream would throw) and are returned in Skipped.
    /// </summary>
    public static async Task<(List<PickedGearSwapFile> Files, List<string> Skipped)> ReadAsync(
        IEnumerable<IBrowserFile> picked, long maxBytes)
    {
        var files = new List<PickedGearSwapFile>();
        var skipped = new List<string>();
        foreach (var file in picked)
        {
            if (!file.Name.EndsWith(".lua", StringComparison.OrdinalIgnoreCase))
                continue;
            if (file.Size > maxBytes)
            {
                skipped.Add(file.Name);
                continue;
            }

            await using var stream = file.OpenReadStream(maxBytes);
            using var reader = new StreamReader(stream);
            files.Add(new PickedGearSwapFile(file.Name, await reader.ReadToEndAsync()));
        }
        return (files, skipped);
    }
}
