using System.Text.RegularExpressions;
using AwesomeAssertions;
using Xunit;

namespace FFXIGearOptimizer.Tests;

/// <summary>
/// The static website has no server, so no shared component may call the API: no "/api/" URL and no injected
/// <see cref="HttpClient"/> anywhere in <c>FFXIGearOptimizer.UI.Shared</c>.
/// </summary>
public class UiSharedNoApiCallsTests
{
    private static readonly Regex InjectHttpClient = new(@"@inject\s+HttpClient\b", RegexOptions.Compiled);
    private static readonly Regex HttpClientProperty = new(@"\bHttpClient\s+\w+\s*\{\s*get;", RegexOptions.Compiled);

    [Fact]
    public void NoSharedFile_CallsTheApi()
    {
        var repoRoot = FindRepoRoot();
        repoRoot.Should().NotBeNull("the source tree is needed to read the shared UI files");
        var projectDir = Path.Combine(repoRoot!, "FFXIGearOptimizer.UI.Shared");

        var files = Directory.EnumerateFiles(projectDir, "*.*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".razor", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            .Where(f => !IsUnder(projectDir, f, "bin") && !IsUnder(projectDir, f, "obj"))
            .ToList();
        files.Should().NotBeEmpty();

        var offending = files
            .Where(f =>
            {
                var content = File.ReadAllText(f);
                return content.Contains("/api/", StringComparison.Ordinal)
                       || InjectHttpClient.IsMatch(content)
                       || HttpClientProperty.IsMatch(content);
            })
            .Select(f => Path.GetRelativePath(projectDir, f))
            .ToList();

        offending.Should().BeEmpty("shared UI must not call the API or inject HttpClient; offending files: {0}",
            string.Join(", ", offending));
    }

    private static bool IsUnder(string projectDir, string file, string folder)
    {
        var relative = Path.GetRelativePath(projectDir, file);
        var first = relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0];
        return string.Equals(first, folder, StringComparison.OrdinalIgnoreCase);
    }

    private static string? FindRepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "FFXIGearOptimizer.sln"))) return dir.FullName;
        return null;
    }
}
