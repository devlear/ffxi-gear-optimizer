using System.Xml.Linq;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Data.StaticData;

namespace FFXIGearOptimizer.Tests.Data.StaticData;

/// <summary>
/// The website fetches static data from <c>GameData/&lt;path&gt;</c> beside its index.html, so the WebAssembly
/// csproj must link every manifest file as a <c>Content</c> item at <c>wwwroot\GameData\&lt;path&gt;</c>.
/// </summary>
/// <remarks>
/// Parses the csproj the same way as <see cref="MauiAssetLayoutTests"/> (see that class for why). The links use the
/// same source globs as the desktop, so unlisted files such as data/gear_overrides.json may also be present.
/// </remarks>
public class WasmGameDataLayoutTests
{
    private const string LinkPrefix = @"wwwroot\GameData\";

    [Fact]
    [Trait("Category", "Data")]
    public void WasmCsproj_LinksEveryManifestFile_UnderWwwrootGameData()
    {
        var repoRoot = CsprojItemExpander.FindRepoRoot();
        repoRoot.Should().NotBeNull("the source tree is needed to read the WebAssembly csproj");
        var projectDir = Path.Combine(repoRoot!, "FFXIGearOptimizer.UI.Wasm");
        var csproj = XDocument.Load(Path.Combine(projectDir, "FFXIGearOptimizer.UI.Wasm.csproj"));

        var paths = new List<string>();
        foreach (var item in csproj.Descendants().Where(e => e.Name.LocalName == "Content"))
        {
            var include = (string?)item.Attribute("Include");
            var link = (string?)item.Attribute("Link");
            if (include is null || link is null || !link.StartsWith(LinkPrefix, StringComparison.Ordinal))
                continue;

            foreach (var (file, recursiveDir) in CsprojItemExpander.Expand(projectDir, include))
            {
                var name = link
                    .Replace("%(RecursiveDir)", recursiveDir)
                    .Replace("%(Filename)", Path.GetFileNameWithoutExtension(file))
                    .Replace("%(Extension)", Path.GetExtension(file));
                name.Should().NotContain("%(", "only RecursiveDir, Filename and Extension metadata are supported");
                paths.Add(name[LinkPrefix.Length..].Replace('\\', '/'));
            }
        }

        paths.Should().OnlyHaveUniqueItems("two linked files at the same path would collide in wwwroot");
        var required = StaticDataManifest.Files.Where(f => !f.Optional).Select(f => f.Path).ToList();
        required.Except(paths).Should().BeEmpty("every required manifest file must be linked at wwwroot/GameData/<path>");
    }
}
