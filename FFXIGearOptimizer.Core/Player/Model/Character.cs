namespace FFXIGearOptimizer.Core.PlayerConfig;

public class Character
{
    public int SchemaVersion { get; set; } = CharacterProgress.CurrentSchemaVersion;

    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string? GearSwapFolder { get; set; }
    public List<CharacterJob> Jobs { get; set; } = new();
    public List<GearPieceOwnership> GearOwnership { get; set; } = new();
    public List<string> IgnoredItems { get; set; } = new();
    public List<Gear.Custom.CustomItem> CustomItems { get; set; } = new();

    public Dictionary<string, int> GeneralMerits { get; set; } = new();

    public Dictionary<string, string> MissionProgress { get; set; } = new();

    public Dictionary<string, string> RewardPicks { get; set; } = new();

    public int? OdysseyRank { get; set; }

    public int? NyameRank { get; set; }

    public bool MissionsReviewed { get; set; }
}
