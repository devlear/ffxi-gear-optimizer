using AwesomeAssertions;
using FFXIGearOptimizer.Core.Data;
using FFXIGearOptimizer.Core.Data.StaticData;
using FFXIGearOptimizer.Core.Jobs.Models;

namespace FFXIGearOptimizer.Tests.Data.StaticData;

public class GameDataLayoutTests
{
    [Fact]
    [Trait("Category", "Data")]
    public void EveryHost_OutputContainsEveryManifestFile()
    {
        // The test project references Core and Data, so it receives the same GameData copies the hosts get.
        var root = Path.Combine(AppContext.BaseDirectory, "GameData");

        var missing = StaticDataManifest.Files
            .Where(f => !f.Optional)
            .Where(f => !File.Exists(Path.Combine(root, f.Path.Replace('/', Path.DirectorySeparatorChar))))
            .Select(f => f.Path)
            .ToList();

        missing.Should().BeEmpty();
    }

    // JSON files in FFXIGearOptimizer.Data/data that are deliberately NOT in the manifest. Each needs a reason;
    // anything else found there must be shipped (listed in StaticDataManifest) or added here.
    private static readonly string[] DataFolderExemptions =
    [
        "gear_overrides.json", // read only by the GearStatEnricher tool, which bakes it into the gear files
    ];

    [Fact]
    [Trait("Category", "Data")]
    public void Manifest_CoversEveryDataFileCoreReads()
    {
        var repoRoot = FindRepoRoot();
        repoRoot.Should().NotBeNull("the source tree is needed to compare the data folders with the manifest");

        var manifest = StaticDataManifest.Files.Select(f => f.Path).ToHashSet(StringComparer.Ordinal);

        // Every data/<name>.json that Core reads by name: the DataPaths repositories plus the job
        // services and PlayerState. (Weapon skills and traits come from the engine's rebuilt data, engine/.)
        string[] readByCore =
        [
            "jobs", "enemies", "weapons", "shields", "grip", "ammo", "ranged", "head", "neck", "earrings",
            "body", "hands", "rings", "back", "waist", "legs", "feet", "spells",
            "job_skills", "job_gifts", "job_mastery_bonuses", "job_base_stats"
        ];
        foreach (var name in readByCore)
            manifest.Should().Contain($"data/{name}.json");

        // And each job file is actually referenced somewhere in Core source.
        var coreRoot = Path.Combine(repoRoot!, "FFXIGearOptimizer.Core");
        var source = string.Join('\n', Directory.EnumerateFiles(coreRoot, "*.cs", SearchOption.AllDirectories)
            .Where(p => !p.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .Select(File.ReadAllText));
        foreach (var name in readByCore.Where(n => n.StartsWith("job_")))
            source.Should().Contain($"{name}.json");

        // Every JSON in FFXIGearOptimizer.Data/data is shipped as data/<name> or explicitly exempted.
        var dataDir = Path.Combine(repoRoot!, "FFXIGearOptimizer.Data", "data");
        var dataJson = Directory.EnumerateFiles(dataDir, "*.json").Select(Path.GetFileName).ToList();
        dataJson.Should().NotBeEmpty();
        dataJson.Where(n => !manifest.Contains($"data/{n}") && !DataFolderExemptions.Contains(n))
            .Should().BeEmpty("every data/*.json must be in StaticDataManifest or in DataFolderExemptions");
        DataFolderExemptions.Where(n => !dataJson.Contains(n))
            .Should().BeEmpty("stale exemptions should be removed");
        DataFolderExemptions.Where(n => manifest.Contains($"data/{n}"))
            .Should().BeEmpty("a file cannot be both shipped and exempt");

        // Every engine data file (docs/engine-specs/data/*.json) is shipped as engine/<name>, and nothing else is under engine/.
        var engineDir = Path.Combine(repoRoot!, "docs", "engine-specs", "data");
        var engineJson = Directory.EnumerateFiles(engineDir, "*.json").Select(Path.GetFileName).ToList();
        engineJson.Should().NotBeEmpty();
        engineJson.Where(n => !manifest.Contains($"engine/{n}"))
            .Should().BeEmpty("every docs/engine-specs/data/*.json must be in StaticDataManifest as engine/<name>");
        manifest.Where(p => p.StartsWith("engine/", StringComparison.Ordinal) && !engineJson.Contains(p["engine/".Length..]))
            .Should().BeEmpty("every engine/ manifest entry must come from docs/engine-specs/data");

        // And the reverse: every required manifest file exists in the source tree.
        var sourceFor = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["data/"] = dataDir,
            ["static/"] = Path.Combine(repoRoot!, "FFXIGearOptimizer.Data", "StaticData"),
            ["engine/"] = engineDir,
        };
        var missingSources = StaticDataManifest.Files
            .Where(f => !f.Optional)
            .Where(f =>
            {
                var prefix = sourceFor.Keys.Where(f.Path.StartsWith).OrderByDescending(k => k.Length).First();
                return !File.Exists(Path.Combine(sourceFor[prefix], f.Path[prefix.Length..]));
            })
            .Select(f => f.Path)
            .ToList();
        missingSources.Should().BeEmpty();
    }

    [Fact]
    public async Task JsonRepository_ReadsFromStore()
    {
        var store = StaticDataStore.FromDictionary(new Dictionary<string, string>
        {
            ["data/jobs.json"] = """[{"abbr":"war","name":"Warrior"},{"abbr":"mnk","name":"Monk"}]"""
        });

        var repo = new JsonRepository<Job>(store, "jobs.json");
        var jobs = (await repo.GetAllAsync()).ToList();

        jobs.Select(j => j.Name).Should().Equal("Warrior", "Monk");
    }

    [Fact]
    public async Task GearSetRepository_ReadsFromStore()
    {
        var store = StaticDataStore.FromDictionary(new Dictionary<string, string>
        {
            ["static/gear-sets.json"] = """[{"SetName":"Test Set"}]"""
        });

        var sets = await new GearSetDefinitionRepository(store).GetAllAsync();

        sets.Should().ContainSingle();
        sets[0].SetName.Should().Be("Test Set");
    }

    private static string? FindRepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "FFXIGearOptimizer.sln"))) return dir.FullName;
        return null;
    }
}
