using FFXIGearOptimizer.Core.GearSwap.Models;
using FFXIGearOptimizer.Core.GearSwap.Services;
using FFXIGearOptimizer.Core.Settings;

namespace FFXIGearOptimizer.UI.Shared.Services.GearSwap;

/// <summary>Reads GearSwap Lua files from a folder on disk.</summary>
public sealed class FolderGearSwapSource(
    AppSettingsService settings, GearSwapParser parser, GearSwapImportService importService) : IGearSwapSource
{
    public GearSwapSourceMode Mode => GearSwapSourceMode.Folder;

    public Task<string?> GetDefaultFolderAsync() => settings.GetGearSwapFolderAsync();

    public async Task SetDefaultFolderAsync(string folder)
    {
        if (!Directory.Exists(folder))
            throw new DirectoryNotFoundException($"Folder not found: {folder}");
        await settings.SetGearSwapFolderAsync(folder);
    }

    public async Task<IReadOnlyList<string>> ListFilesAsync(string? folder = null)
    {
        var resolved = await ResolveFolderAsync(folder);
        if (string.IsNullOrEmpty(resolved) || !Directory.Exists(resolved))
            return [];

        return Directory.GetFiles(resolved, "*.lua")
            .Select(Path.GetFileName)
            .OfType<string>()
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<GearSwapFile?> ReadFileAsync(string name, string? folder = null)
    {
        var resolved = await ResolveFolderAsync(folder);
        if (string.IsNullOrEmpty(resolved))
            return null;

        var fullPath = Path.GetFullPath(Path.Combine(resolved, name));
        var normalizedFolder = Path.GetFullPath(resolved).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(normalizedFolder, StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException("Path is outside the GearSwap folder.");
        if (!File.Exists(fullPath))
            return null;

        var file = parser.Parse(fullPath);
        await importService.ResolveStatsAsync(file);
        return file;
    }

    public async Task<GearSwapFile> ParseContentAsync(string content, string fileName)
    {
        var file = parser.ParseContent(content, Path.GetFileNameWithoutExtension(fileName));
        await importService.ResolveStatsAsync(file);
        return file;
    }

    private async Task<string?> ResolveFolderAsync(string? folder) =>
        !string.IsNullOrEmpty(folder) ? folder : await settings.GetGearSwapFolderAsync();
}
