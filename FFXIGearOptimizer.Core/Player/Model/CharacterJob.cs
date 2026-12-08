namespace FFXIGearOptimizer.Core.PlayerConfig;

public class CharacterJob
{
    public string JobId { get; set; } = "";   // e.g. "WAR", "BLM"
    public int Level { get; set; } = 99;      // 1–99 (0 = not leveled)
    public int JobPoints { get; set; } = 0;   // 0–2100
    public int MasterLevel { get; set; } = 0; // 0–50 (CharacterProgress.MaxMasterLevel)

    /// <summary>Mastered: 99 / 2100 JP / at least ML 30 (see <see cref="CharacterProgress.SetMastered"/>).</summary>
    public bool Mastered { get; set; }

    /// <summary>Job-specific merits by name → level. Stored only; calculations don't use them yet.</summary>
    public Dictionary<string, int> JobMerits { get; set; } = new();
}
