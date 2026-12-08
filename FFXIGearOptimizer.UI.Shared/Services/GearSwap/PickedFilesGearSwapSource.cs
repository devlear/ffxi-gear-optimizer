using FFXIGearOptimizer.Core.GearSwap.Models;
using FFXIGearOptimizer.Core.GearSwap.Services;

namespace FFXIGearOptimizer.UI.Shared.Services.GearSwap;

/// <summary>Serves GearSwap Lua files the visitor picked in the browser.</summary>
public sealed class PickedFilesGearSwapSource(GearSwapParser parser, GearSwapImportService importService) : IGearSwapSource
{
    public const long MaxFileBytes = 5 * 1024 * 1024;

    private Dictionary<string, string> _files = new(StringComparer.OrdinalIgnoreCase);
    private List<string> _ordered = [];

    public GearSwapSourceMode Mode => GearSwapSourceMode.PickedFiles;

    public int Count => _files.Count;

    /// <summary>Replaces the picked set. Keeps *.lua only; a repeated name becomes "Name (2).lua", "Name (3).lua", ...</summary>
    public void SetPickedFiles(IEnumerable<PickedGearSwapFile> files)
    {
        var next = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var ordered = new List<(string Name, string Picked)>();
        foreach (var file in files)
        {
            if (!file.Name.EndsWith(".lua", StringComparison.OrdinalIgnoreCase))
                continue;

            var name = file.Name;
            var stem = Path.GetFileNameWithoutExtension(file.Name);
            var ext = Path.GetExtension(file.Name);
            for (var n = 2; next.ContainsKey(name); n++)
                name = $"{stem} ({n}){ext}";
            next[name] = file.Content;
            ordered.Add((name, file.Name));
        }
        _files = next;
        // Sort by the name as picked (stable), so "x (2).lua" stays beside its original rather than jumping ahead of it.
        _ordered = ordered.OrderBy(o => o.Picked, StringComparer.OrdinalIgnoreCase).Select(o => o.Name).ToList();
    }

    public Task<string?> GetDefaultFolderAsync() => Task.FromResult<string?>(null);

    public Task SetDefaultFolderAsync(string folder) =>
        throw new NotSupportedException("A default folder is not supported for picked files.");

    public Task<IReadOnlyList<string>> ListFilesAsync(string? folder = null) =>
        Task.FromResult<IReadOnlyList<string>>(_ordered);

    public async Task<GearSwapFile?> ReadFileAsync(string name, string? folder = null)
    {
        if (!_files.TryGetValue(name, out var content))
            return null;
        return await ParseContentAsync(content, name);
    }

    public async Task<GearSwapFile> ParseContentAsync(string content, string fileName)
    {
        var file = parser.ParseContent(content, Path.GetFileNameWithoutExtension(fileName));
        await importService.ResolveStatsAsync(file);
        return file;
    }
}
