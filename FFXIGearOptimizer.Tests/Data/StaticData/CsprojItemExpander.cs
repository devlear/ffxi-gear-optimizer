using System.Text.RegularExpressions;
using AwesomeAssertions;

namespace FFXIGearOptimizer.Tests.Data.StaticData;

/// <summary>
/// Expands csproj item Includes against the source tree, for tests that check how a host project lays out the
/// static game data. Supports a literal file, <c>dir\*.ext</c> and <c>dir\**\*</c> (with %(RecursiveDir)).
/// </summary>
internal static class CsprojItemExpander
{
    /// <summary>Expands an item Include (';'-separated) into files with their %(RecursiveDir) values.</summary>
    public static IEnumerable<(string File, string RecursiveDir)> Expand(string projectDir, string include)
    {
        foreach (var raw in include.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var spec = raw.Replace('/', '\\');
            var starStar = spec.IndexOf(@"**\", StringComparison.Ordinal);
            if (starStar < 0 && spec.EndsWith("**", StringComparison.Ordinal)) starStar = spec.Length - 2;

            if (starStar >= 0)
            {
                var baseDir = Path.GetFullPath(Path.Combine(projectDir, spec[..starStar]));
                var pattern = spec[starStar..].TrimStart('*').TrimStart('\\');
                if (pattern.Length == 0) pattern = "*";
                Directory.Exists(baseDir).Should().BeTrue($"Item base folder {baseDir} must exist");
                foreach (var f in Directory.EnumerateFiles(baseDir, pattern, SearchOption.AllDirectories))
                {
                    var rel = Path.GetRelativePath(baseDir, Path.GetDirectoryName(f)!);
                    yield return (f, rel == "." ? "" : rel + "\\");
                }
            }
            else if (spec.Contains('*') || spec.Contains('?'))
            {
                var dir = Path.GetFullPath(Path.Combine(projectDir, Path.GetDirectoryName(spec)!));
                Regex.IsMatch(Path.GetDirectoryName(spec)!, @"[*?]").Should().BeFalse($"unsupported wildcard folder in '{spec}'");
                Directory.Exists(dir).Should().BeTrue($"Item folder {dir} must exist");
                foreach (var f in Directory.EnumerateFiles(dir, Path.GetFileName(spec)))
                    yield return (f, "");
            }
            else
            {
                var f = Path.GetFullPath(Path.Combine(projectDir, spec));
                File.Exists(f).Should().BeTrue($"Item file {f} must exist");
                yield return (f, "");
            }
        }
    }

    public static string? FindRepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "FFXIGearOptimizer.sln"))) return dir.FullName;
        return null;
    }
}
