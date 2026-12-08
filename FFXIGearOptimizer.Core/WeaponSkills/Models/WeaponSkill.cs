namespace FFXIGearOptimizer.Core.WeaponSkills.Models;

/// <summary>
/// A weapon skill as the app shows it: a summary of the engine's entry (weaponskills.json, from BG Wiki). The damage itself
/// always comes from the engine.
/// </summary>
public class WeaponSkill
{
    public string Name { get; set; } = string.Empty;
    /// <summary>The weapon type that performs it ("Sword", "Marksmanship").</summary>
    public string WeaponType { get; set; } = string.Empty;
    /// <summary>fTP at 1000, 2000 and 3000 TP; null where BG Wiki has no value.</summary>
    public double?[] BaseFtp { get; set; } = [];
    public bool? FtpReplication { get; set; }
    /// <summary>Attribute ("STR") → fraction; empty when the data has none.</summary>
    public Dictionary<string, double> WscModifiers { get; set; } = new();
    public int? NumHits { get; set; }
    public bool IsMagical { get; set; }
    public bool IsHybrid { get; set; }
    public string Element { get; set; } = "None";
    public string[] Skillchain { get; set; } = [];
    /// <summary>The weapons that unlock it (relic, mythic, empyrean, prime ...); empty when any weapon of its type can use it.</summary>
    public string[] AccessWeapons { get; set; } = [];
}
