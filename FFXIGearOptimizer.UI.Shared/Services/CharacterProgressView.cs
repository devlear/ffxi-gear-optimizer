namespace FFXIGearOptimizer.UI.Shared.Services;

using FFXIGearOptimizer.Core.Missions;
using FFXIGearOptimizer.Core.PlayerConfig;

/// <summary>View logic for the Characters page's Character, Missions and Odyssey tabs.</summary>
public static class CharacterProgressView
{
    /// <summary>The value the progress select uses for "Not started" and a group picker for "— none —".</summary>
    public const string None = "";

    public const string NoPickLabel = "— none —";
    public const string NotStartedLabel = "Not started";

    /// <summary>The Odyssey and Nyame rank choices: None (null), R15, R20, R25, R30.</summary>
    public static readonly IReadOnlyList<(int? Rank, string Label)> RankOptions =
        [(null, "None"), (15, "R15"), (20, "R20"), (25, "R25"), (30, "R30")];

    private static readonly Dictionary<string, string> JobNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["WAR"] = "Warrior", ["MNK"] = "Monk", ["WHM"] = "White Mage", ["BLM"] = "Black Mage",
        ["RDM"] = "Red Mage", ["THF"] = "Thief", ["PLD"] = "Paladin", ["DRK"] = "Dark Knight",
        ["BST"] = "Beastmaster", ["BRD"] = "Bard", ["RNG"] = "Ranger", ["SAM"] = "Samurai",
        ["NIN"] = "Ninja", ["DRG"] = "Dragoon", ["SMN"] = "Summoner", ["BLU"] = "Blue Mage",
        ["COR"] = "Corsair", ["PUP"] = "Puppetmaster", ["DNC"] = "Dancer", ["SCH"] = "Scholar",
        ["GEO"] = "Geomancer", ["RUN"] = "Rune Fencer",
    };

    /// <summary>The job's full name ("Rune Fencer"); the id itself when unknown.</summary>
    public static string JobName(string jobId) => JobNames.TryGetValue(jobId, out var name) ? name : jobId;

    /// <summary>
    /// The character's 22 jobs in the in-game order (WAR MNK / WHM BLM / …), so a two-column grid filled row by row
    /// matches the in-game job menu. Call <see cref="CharacterProgress.EnsureAllJobs"/> first.
    /// </summary>
    public static IReadOnlyList<CharacterJob> JobsInOrder(Character c) =>
        CharacterProgress.AllJobs
            .Select(id => c.Jobs.FirstOrDefault(j => string.Equals(j.JobId, id, StringComparison.OrdinalIgnoreCase)))
            .OfType<CharacterJob>()
            .ToList();

    /// <summary>"N of 22 jobs at 99 · M mastered". A mastered job counts as at 99.</summary>
    public static string JobsHeader(Character c)
    {
        var known = JobsInOrder(c);
        var atMax = known.Count(j => j.Mastered || j.Level >= CharacterProgress.MaxLevel);
        var mastered = known.Count(j => j.Mastered);
        return $"{atMax} of {CharacterProgress.AllJobs.Count} jobs at {CharacterProgress.MaxLevel} · {mastered} mastered";
    }

    /// <summary>The stored merit level, clamped to 0..<see cref="MeritDef.MaxLevel"/> (older saves used other scales).</summary>
    public static int MeritLevel(IReadOnlyDictionary<string, int> stored, MeritDef merit) =>
        stored.TryGetValue(merit.Key, out var level) ? Math.Clamp(level, 0, merit.MaxLevel) : 0;

    /// <summary>Stores a merit level, clamped to 0..<see cref="MeritDef.MaxLevel"/>; 0 removes the entry.</summary>
    public static void SetMeritLevel(Dictionary<string, int> stored, MeritDef merit, int level)
    {
        level = Math.Clamp(level, 0, merit.MaxLevel);
        if (level == 0) stored.Remove(merit.Key);
        else stored[merit.Key] = level;
    }

    /// <summary>
    /// The reward groups listed under a storyline: every group with an item granted by one of its missions, in catalog
    /// order. A group granted by two storylines (Apocalypse Nigh: RoZ and CoP) is listed under both.
    /// </summary>
    public static IReadOnlyList<RewardGroup> GroupsFor(string storylineId) =>
        MissionCatalog.Groups
            .Where(g => g.Items.Any(i => i.GrantedBy.Any(m => m.StorylineId == storylineId)))
            .ToList();

    /// <summary>The quest groups: every item has an empty <see cref="RewardItem.GrantedBy"/>.</summary>
    public static IReadOnlyList<RewardGroup> QuestGroups =>
        MissionCatalog.Groups.Where(g => g.Items.All(i => i.GrantedBy.Count == 0)).ToList();

    /// <summary>A mission as the progress select shows it: "8-4 Dawn"; the name alone when it already starts with the number ("Epilogue Quests").</summary>
    public static string MissionLabel(Mission m) =>
        m.Name.StartsWith(m.Number, StringComparison.OrdinalIgnoreCase) ? m.Name : $"{m.Number} {m.Name}";

    /// <summary>The select value for the storyline's progress: the mission id, or <see cref="None"/> when not started.</summary>
    public static string ProgressValue(Character c, string storylineId) =>
        c.MissionProgress.TryGetValue(storylineId, out var missionId) && MissionCatalog.IndexOf(storylineId, missionId) >= 0
            ? missionId
            : None;

    /// <summary>
    /// The groups whose pick setting this progress would clear. <see cref="None"/> (not started) clears every pick
    /// that needs a mission of the storyline.
    /// </summary>
    public static IReadOnlyList<string> PicksClearedBy(Character c, string storylineId, string missionId) =>
        // An unknown mission id has index -1, so every pick needing a mission of this storyline is cleared.
        CharacterProgress.PicksClearedBy(c, storylineId, missionId);

    /// <summary>
    /// Sets the storyline's progress and clears the picks it invalidates (the UI has asked first).
    /// <see cref="None"/> removes the storyline's progress.
    /// </summary>
    public static void SetProgress(Character c, string storylineId, string missionId)
    {
        if (missionId != None)
        {
            CharacterProgress.SetProgress(c, storylineId, missionId, clearInvalidPicks: true);
            return;
        }
        foreach (var groupId in PicksClearedBy(c, storylineId, None))
            c.RewardPicks.Remove(groupId);
        c.MissionProgress.Remove(storylineId);
    }

    /// <summary>Picks the item (raising progress), or clears the group's pick for <see cref="None"/>.</summary>
    public static void SetPick(Character c, string groupId, string itemName)
    {
        if (itemName == None) c.RewardPicks.Remove(groupId);
        else CharacterProgress.PickReward(c, groupId, itemName);
    }

    /// <summary>The select value for the group: the picked item's name, or <see cref="None"/>.</summary>
    public static string PickValue(Character c, string groupId) =>
        c.RewardPicks.TryGetValue(groupId, out var name) ? name : None;

    /// <summary>The groups' labels joined for the confirm text: "A", "A and B", "A, B and C".</summary>
    public static string GroupLabels(IEnumerable<string> groupIds)
    {
        var labels = groupIds
            .Select(id => MissionCatalog.Groups.FirstOrDefault(g => g.Id == id)?.Label ?? id)
            .ToList();
        return labels.Count <= 1
            ? string.Concat(labels)
            : string.Join(", ", labels.Take(labels.Count - 1)) + " and " + labels[^1];
    }
}
