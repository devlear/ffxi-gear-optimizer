namespace FFXIGearOptimizer.Core.PlayerConfig;

public class CharacterJob
{
    public string JobId { get; set; } = "";   // e.g. "WAR", "BLM"
    public int Level { get; set; } = 99;
    public int JobPoints { get; set; } = 0;
    public int MasterLevel { get; set; } = 0;

    public bool Mastered { get; set; }

    public Dictionary<string, int> JobMerits { get; set; } = new();
}
