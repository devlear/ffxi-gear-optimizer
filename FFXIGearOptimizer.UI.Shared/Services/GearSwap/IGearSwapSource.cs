using FFXIGearOptimizer.Core.GearSwap.Models;

namespace FFXIGearOptimizer.UI.Shared.Services.GearSwap;

public enum GearSwapSourceMode { Folder, PickedFiles }

/// <summary>A GearSwap Lua file the visitor picked in the browser. Name is the file name as picked.</summary>
public sealed record PickedGearSwapFile(string Name, string Content);

/// <summary>Where GearSwap Lua files come from: a folder on disk (desktop) or files the visitor picked (browser).</summary>
public interface IGearSwapSource
{
    GearSwapSourceMode Mode { get; }

    /// <summary>The saved default folder. Picked-files sources always return null.</summary>
    Task<string?> GetDefaultFolderAsync();

    /// <summary>Saves the default folder. Throws DirectoryNotFoundException if missing (folder source) or NotSupportedException (picked files).</summary>
    Task SetDefaultFolderAsync(string folder);

    /// <summary>File names sorted ordinal-ignore-case. The folder argument is ignored by picked-files sources.</summary>
    Task<IReadOnlyList<string>> ListFilesAsync(string? folder = null);

    /// <summary>Parsed file with stats resolved, or null when not found.</summary>
    Task<GearSwapFile?> ReadFileAsync(string name, string? folder = null);

    /// <summary>Parses pasted text; stats resolved.</summary>
    Task<GearSwapFile> ParseContentAsync(string content, string fileName);
}

public static class GearSwapFiles
{
    /// <summary>Names that look like "{Character}_*.lua" (spaces in the character name become underscores).</summary>
    public static IEnumerable<string> FilesForCharacter(IEnumerable<string> names, string characterName)
    {
        var prefix = characterName.Replace(" ", "_") + "_";
        return names.Where(n =>
            n.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
            n.EndsWith(".lua", StringComparison.OrdinalIgnoreCase));
    }
}
