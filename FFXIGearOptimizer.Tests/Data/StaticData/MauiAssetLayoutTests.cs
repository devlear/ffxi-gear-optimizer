using System.Xml.Linq;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Data.StaticData;

namespace FFXIGearOptimizer.Tests.Data.StaticData;

/// <summary>
/// The desktop app reads static data through <c>FileSystem.OpenAppPackageFileAsync("GameData/&lt;path&gt;")</c>, so
/// its csproj must package every manifest file as a <c>MauiAsset</c> whose LogicalName is <c>GameData\&lt;path&gt;</c>.
/// </summary>
/// <remarks>
/// Method: parse the desktop csproj and expand its <c>MauiAsset</c> items against the source tree. The test project
/// cannot reference a MAUI project, and reading a desktop build output would depend on a prior windows build (and on
/// that output also holding the GameData copies from Core/Data, which would hide a missing asset). Parsing keeps the
/// test fast and exact for the simple item forms used: a literal file, <c>dir\*.ext</c> or <c>dir\**\*</c> with
/// <c>%(RecursiveDir)</c>, <c>%(Filename)</c> and <c>%(Extension)</c> in LogicalName. Any other form fails the test.
/// </remarks>
public class MauiAssetLayoutTests
{
    [Fact]
    [Trait("Category", "Data")]
    public void DesktopCsproj_PackagesEveryManifestFile_AtItsGameDataPath()
    {
        var repoRoot = CsprojItemExpander.FindRepoRoot();
        repoRoot.Should().NotBeNull("the source tree is needed to read the desktop csproj");
        var projectDir = Path.Combine(repoRoot!, "FFXIGearOptimizer.UI.Desktop");
        var csproj = XDocument.Load(Path.Combine(projectDir, "FFXIGearOptimizer.UI.Desktop.csproj"));

        var logicalNames = new List<string>();
        foreach (var item in csproj.Descendants().Where(e => e.Name.LocalName == "MauiAsset"))
        {
            var include = (string?)item.Attribute("Include");
            var logicalName = (string?)item.Attribute("LogicalName");
            if (include is null || logicalName is null || !logicalName.StartsWith(@"GameData\", StringComparison.Ordinal))
                continue;

            foreach (var (file, recursiveDir) in CsprojItemExpander.Expand(projectDir, include))
            {
                var name = logicalName
                    .Replace("%(RecursiveDir)", recursiveDir)
                    .Replace("%(Filename)", Path.GetFileNameWithoutExtension(file))
                    .Replace("%(Extension)", Path.GetExtension(file));
                name.Should().NotContain("%(", "only RecursiveDir, Filename and Extension metadata are supported");
                logicalNames.Add(name.Replace('\\', '/')["GameData/".Length..]);
            }
        }

        logicalNames.Should().OnlyHaveUniqueItems("two assets with the same LogicalName would collide in the package");
        var missing = StaticDataManifest.Files
            .Where(f => !f.Optional)
            .Select(f => f.Path)
            .Where(p => !logicalNames.Contains(p))
            .ToList();
        missing.Should().BeEmpty("every required manifest file must be packaged as MauiAsset GameData\\<path>");
    }
}
