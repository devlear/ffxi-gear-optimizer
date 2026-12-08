using FFXIGearOptimizer.Engine;

namespace FFXIGearOptimizer.Engine.Tests;

/// <summary>
/// Finds the data folders in either repository layout by walking up from the test binaries:
/// the clean-room layout (<c>data</c>, <c>data/rebuilt</c>) or the main repository layout
/// (<c>FFXIGearOptimizer.Data/data</c>, <c>docs/engine-specs/data</c>).
/// </summary>
public static class TestData
{
    private static readonly Lazy<(string Gear, string Rebuilt)> Dirs = new(Locate);
    private static readonly Lazy<GameData> LazyGame = new(() => GameData.Load(GearDataDirectory, RebuiltDataDirectory));

    public static string GearDataDirectory => Dirs.Value.Gear;
    public static string RebuiltDataDirectory => Dirs.Value.Rebuilt;

    /// <summary>Spec 08's spell table in the rebuilt data folder (loaded by <see cref="GameData"/> as <c>GameData.Spells</c>).</summary>
    public static string SpellDamagePath => Path.Combine(RebuiltDataDirectory, "spell_damage.json");

    /// <summary>One shared, loaded copy of all data (loading takes a moment).</summary>
    public static GameData Game => LazyGame.Value;

    private static (string, string) Locate()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var pairs = new[]
            {
                (Path.Combine(dir.FullName, "data"), Path.Combine(dir.FullName, "data", "rebuilt")),
                (Path.Combine(dir.FullName, "FFXIGearOptimizer.Data", "data"), Path.Combine(dir.FullName, "docs", "engine-specs", "data")),
            };
            foreach (var (gear, rebuilt) in pairs)
            {
                if (File.Exists(Path.Combine(gear, "weapons.json")) && File.Exists(Path.Combine(rebuilt, "traits.json")))
                    return (gear, rebuilt);
            }
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not find the gear data and rebuilt data folders above " + AppContext.BaseDirectory);
    }
}
