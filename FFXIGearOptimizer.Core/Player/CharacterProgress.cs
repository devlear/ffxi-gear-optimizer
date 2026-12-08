using FFXIGearOptimizer.Core.Missions;

namespace FFXIGearOptimizer.Core.PlayerConfig;

/// <summary>Rules for a character's progress: jobs, mission progress, exclusive reward picks and the v1 → v2 migration.</summary>
public static class CharacterProgress
{
    /// <summary>The current <see cref="Character.SchemaVersion"/>.</summary>
    public const int CurrentSchemaVersion = 2;

    public const int MaxLevel = 99;
    public const int MaxJobPoints = 2100;
    public const int MasteredMasterLevel = 30;
    /// <summary>The highest master level (the cap <see cref="PlayerState.MasterLevel"/> also clamps to).</summary>
    public const int MaxMasterLevel = 50;
    public const int MaxOdysseyRank = 30;

    /// <summary>The 22 job ids, as <see cref="CharacterJob.JobId"/> holds them.</summary>
    public static readonly IReadOnlyList<string> AllJobs =
    [
        "WAR", "MNK", "WHM", "BLM", "RDM", "THF", "PLD", "DRK", "BST", "BRD", "RNG",
        "SAM", "NIN", "DRG", "SMN", "BLU", "COR", "PUP", "DNC", "SCH", "GEO", "RUN",
    ];

    /// <summary>Adds every job the character lacks, at level 0 / 0 JP / ML 0. Existing jobs are untouched.</summary>
    public static void EnsureAllJobs(Character c)
    {
        var have = new HashSet<string>(c.Jobs.Select(j => j.JobId), StringComparer.OrdinalIgnoreCase);
        foreach (var jobId in AllJobs)
            if (!have.Contains(jobId))
                c.Jobs.Add(new CharacterJob { JobId = jobId, Level = 0, JobPoints = 0, MasterLevel = 0 });
    }

    /// <summary>
    /// The sub job level with a character: the character's level in <paramref name="subJobId"/>, capped at half the main
    /// level (rounded down) plus the master-level bonus (+1 per 5 ML, as <see cref="PlayerState.MaxSubJobLevel"/> applies).
    /// 0 when there is no sub job ("none"), the job is unknown or the character has not leveled it.
    /// </summary>
    public static int SubJobLevel(Character c, string? subJobId, int mainLevel, int masterLevel)
    {
        ArgumentNullException.ThrowIfNull(c);
        if (string.IsNullOrEmpty(subJobId)) return 0;
        var job = c.Jobs.FirstOrDefault(j => string.Equals(j.JobId, subJobId, StringComparison.OrdinalIgnoreCase));
        if (job == null || job.Level <= 0) return 0;
        var cap = Math.Max(0, mainLevel) / 2 + Math.Max(0, masterLevel) / 5;
        return Math.Min(job.Level, cap);
    }

    /// <summary>
    /// On: level 99, 2100 JP and ML 30 (a higher ML is kept, since master level keeps rising past 30).
    /// Off: only clears the flag; the values stay so the boxes show them again.
    /// </summary>
    public static void SetMastered(CharacterJob j, bool on)
    {
        j.Mastered = on;
        if (!on) return;
        j.Level = MaxLevel;
        j.JobPoints = MaxJobPoints;
        j.MasterLevel = Math.Max(j.MasterLevel, MasteredMasterLevel);
    }

    /// <summary>
    /// Picks <paramref name="itemName"/> for the group (replacing any earlier pick) and raises every storyline in the
    /// item's <see cref="RewardItem.GrantedBy"/> to at least that mission. Throws <see cref="ArgumentException"/> when
    /// the group or item is unknown.
    /// </summary>
    public static void PickReward(Character c, string groupId, string itemName)
    {
        var item = FindItem(groupId, itemName)
                   ?? throw new ArgumentException($"'{itemName}' is not in reward group '{groupId}'.", nameof(itemName));
        c.RewardPicks[groupId] = item.Name;
        foreach (var grant in item.GrantedBy)
        {
            var needed = MissionCatalog.IndexOf(grant.StorylineId, grant.MissionId);
            if (ProgressIndex(c, grant.StorylineId) < needed)
                c.MissionProgress[grant.StorylineId] = grant.MissionId;
        }
    }

    /// <summary>
    /// The groups whose picked item needs a mission of <paramref name="storylineId"/> beyond
    /// <paramref name="missionId"/>, i.e. the picks that setting this progress would invalidate.
    /// </summary>
    public static IReadOnlyList<string> PicksClearedBy(Character c, string storylineId, string missionId)
    {
        var newIndex = MissionCatalog.IndexOf(storylineId, missionId);
        var cleared = new List<string>();
        foreach (var (groupId, itemName) in c.RewardPicks)
        {
            var item = FindItem(groupId, itemName);
            if (item == null) continue;
            if (item.GrantedBy.Any(g => g.StorylineId == storylineId
                                        && MissionCatalog.IndexOf(g.StorylineId, g.MissionId) > newIndex))
                cleared.Add(groupId);
        }
        return cleared;
    }

    /// <summary>
    /// Sets the storyline's progress. With <paramref name="clearInvalidPicks"/> the picks from
    /// <see cref="PicksClearedBy"/> are removed (the UI asks first). Throws <see cref="ArgumentException"/> for an
    /// unknown storyline or mission.
    /// </summary>
    public static void SetProgress(Character c, string storylineId, string missionId, bool clearInvalidPicks)
    {
        if (MissionCatalog.IndexOf(storylineId, missionId) < 0)
            throw new ArgumentException($"'{missionId}' is not a mission of '{storylineId}'.", nameof(missionId));
        if (clearInvalidPicks)
            foreach (var groupId in PicksClearedBy(c, storylineId, missionId))
                c.RewardPicks.Remove(groupId);
        c.MissionProgress[storylineId] = missionId;
    }

    /// <summary>Every storyline to its last mission, Odyssey and Nyame to R30 and every job (all 22) mastered. Picks are unchanged.</summary>
    public static void MarkEverythingComplete(Character c)
    {
        CompleteAllStorylines(c);
        c.OdysseyRank = MaxOdysseyRank;
        c.NyameRank = MaxOdysseyRank;
        EnsureAllJobs(c);
        foreach (var job in c.Jobs)
            SetMastered(job, true);
    }

    /// <summary>
    /// Brings a character saved before the progress fields up to version 2: job levels, JP and ML stay as saved,
    /// general merits are copied from the global values, every storyline is complete, Odyssey and Nyame are R30,
    /// no reward is picked and <see cref="Character.MissionsReviewed"/> is false. Does nothing at version 2 or later.
    /// </summary>
    public static void MigrateToV2(Character c, IReadOnlyDictionary<string, int> globalMerits)
    {
        if (c.SchemaVersion >= 2) return;
        c.GeneralMerits = new Dictionary<string, int>(globalMerits);
        CompleteAllStorylines(c);
        c.OdysseyRank = MaxOdysseyRank;
        c.NyameRank = MaxOdysseyRank;
        c.RewardPicks.Clear();
        c.MissionsReviewed = false;
        c.SchemaVersion = 2;
    }

    private static void CompleteAllStorylines(Character c)
    {
        foreach (var storyline in MissionCatalog.Storylines)
            c.MissionProgress[storyline.Id] = storyline.Missions[^1].Id;
    }

    private static int ProgressIndex(Character c, string storylineId) =>
        c.MissionProgress.TryGetValue(storylineId, out var missionId) ? MissionCatalog.IndexOf(storylineId, missionId) : -1;

    private static RewardItem? FindItem(string groupId, string itemName) =>
        MissionCatalog.Groups.FirstOrDefault(g => g.Id == groupId)?
            .Items.FirstOrDefault(i => string.Equals(i.Name, itemName, StringComparison.OrdinalIgnoreCase));
}
