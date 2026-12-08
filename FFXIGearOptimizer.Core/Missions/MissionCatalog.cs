using System.Reflection;
using System.Text.Json;
using FFXIGearOptimizer.Core.Gear;

namespace FFXIGearOptimizer.Core.Missions;

/// <summary>One mission of a storyline. <see cref="Number"/> is the wiki's label ("5-5-1", "Epilogue").</summary>
public record Mission(string Id, string Number, string Name);

/// <summary>A storyline: its missions in play order.</summary>
public record Storyline(string Id, string Name, IReadOnlyList<Mission> Missions);

/// <summary>A mission that grants a reward.</summary>
public record MissionRef(string StorylineId, string MissionId);

/// <summary>
/// A reward item and the missions it needs, all of them (Apocalypse Nigh needs both the RoZ and CoP epilogues, ruling R9):
/// picking it raises every listed storyline to its mission, and lowering any one of them below its mission clears the pick.
/// Empty for a quest reward.
/// </summary>
public record RewardItem(string Name, IReadOnlyList<MissionRef> GrantedBy);

/// <summary>"One of the following" rewards: a character gets at most one item of the group. A group whose items have no <c>GrantedBy</c> is a quest.</summary>
public record RewardGroup(string Id, string Label, IReadOnlyList<RewardItem> Items);

/// <summary>
/// The static catalog of storylines and exclusive reward groups, embedded in Core (<c>Missions/missions.json</c>) so it
/// also loads in the Web Worker app, which has no static-data repositories.
/// </summary>
public static class MissionCatalog
{
    private sealed record Data(List<Storyline> Storylines, List<RewardGroup> Groups);

    private static readonly Lazy<Loaded> Cache = new(Load);

    private sealed record Loaded(
        IReadOnlyList<Storyline> Storylines,
        IReadOnlyList<RewardGroup> Groups,
        Dictionary<string, RewardGroup> ByItem,
        Dictionary<(string, string), int> Index);

    public static IReadOnlyList<Storyline> Storylines => Cache.Value.Storylines;

    public static IReadOnlyList<RewardGroup> Groups => Cache.Value.Groups;

    /// <summary>The group the item belongs to, matched by <see cref="SetBonusCatalog.BaseName"/> (case-insensitive); null when it is in none.</summary>
    public static RewardGroup? GroupOf(string itemName) =>
        Cache.Value.ByItem.TryGetValue(SetBonusCatalog.BaseName(itemName), out var group) ? group : null;

    /// <summary>The mission's position within its storyline, or -1 when the storyline or mission is unknown.</summary>
    public static int IndexOf(string storylineId, string missionId) =>
        Cache.Value.Index.TryGetValue((storylineId, missionId), out var i) ? i : -1;

    private static Loaded Load()
    {
        var assembly = typeof(MissionCatalog).Assembly;
        var resource = assembly.GetManifestResourceNames().Single(n => n.EndsWith("missions.json", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(resource)!;
        var data = JsonSerializer.Deserialize<Data>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

        var byItem = new Dictionary<string, RewardGroup>(StringComparer.OrdinalIgnoreCase);
        foreach (var group in data.Groups)
            foreach (var item in group.Items)
                byItem[item.Name] = group;

        var index = new Dictionary<(string, string), int>();
        foreach (var storyline in data.Storylines)
            for (var i = 0; i < storyline.Missions.Count; i++)
                index[(storyline.Id, storyline.Missions[i].Id)] = i;

        return new Loaded(data.Storylines, data.Groups, byItem, index);
    }
}
