namespace FFXIGearOptimizer.Core.PlayerConfig;

public class Character
{
    /// <summary>
    /// The saved-data shape version. New characters start at the current version
    /// (<see cref="CharacterProgress.CurrentSchemaVersion"/>); <see cref="Data.CharacterRepository"/> reads a saved
    /// character without one as version 1, which <see cref="CharacterState.LoadAsync"/> migrates.
    /// </summary>
    public int SchemaVersion { get; set; } = CharacterProgress.CurrentSchemaVersion;

    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string? GearSwapFolder { get; set; }
    public List<CharacterJob> Jobs { get; set; } = new();
    public List<GearPieceOwnership> GearOwnership { get; set; } = new();

    /// <summary>General merits by category ("HP", "STR", "Crit Rate", …) → level.</summary>
    public Dictionary<string, int> GeneralMerits { get; set; } = new();

    /// <summary>Storyline id → id of the last mission completed (see <c>MissionCatalog</c>). A missing storyline means none.</summary>
    public Dictionary<string, string> MissionProgress { get; set; } = new();

    /// <summary>Exclusive reward group id → the picked item's name. A missing group means not picked.</summary>
    public Dictionary<string, string> RewardPicks { get; set; } = new();

    /// <summary>Odyssey gear rank cap (15, 20, 25, 30); null means none.</summary>
    public int? OdysseyRank { get; set; }

    /// <summary>Nyame gear rank cap (15, 20, 25, 30); null means none.</summary>
    public int? NyameRank { get; set; }

    /// <summary>False until the user has opened the Missions tab (drives the "set your missions" note).</summary>
    public bool MissionsReviewed { get; set; }
}
