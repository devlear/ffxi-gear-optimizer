namespace FFXIGearOptimizer.Engine;

/// <summary>
/// Spec 10: the engine's only file system access. It is used by <see cref="GameData.Load(string, string)"/> (a directory
/// source) and by the path-based loader wrappers (<see cref="ReadText"/>). Everything else loads from text or a
/// <c>Func&lt;string, string?&gt;</c> source.
/// </summary>
internal static class FileSources
{
    /// <summary>The full text of a file (the path wrappers keep their old behaviour, including the exception for a missing file).</summary>
    public static string ReadText(string path) => File.ReadAllText(path);

    /// <summary>A source over one folder: <c>Path.Combine(directory, name)</c> if that file exists, else null.</summary>
    public static Func<string, string?> Directory(string directory)
    {
        ArgumentNullException.ThrowIfNull(directory);
        return name =>
        {
            string path = Path.Combine(directory, name);
            return File.Exists(path) ? File.ReadAllText(path) : null;
        };
    }

    /// <summary>The text of a required file, or <see cref="FileNotFoundException"/> naming the set and the file (spec 10 §2).</summary>
    public static string Require(Func<string, string?> source, string set, string name) =>
        source(name) ?? throw new FileNotFoundException($"The {set} data source has no {name}.", name);
}
