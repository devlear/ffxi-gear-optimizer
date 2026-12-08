using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using System.Text.Json.Serialization;
using System.Text.Json;

namespace FFXIGearOptimizer.Core.Models;

public record GearItem : IIdentifiable
{
    public int Id { get; set; }
    public int IconId { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Name2 { get; init; } = string.Empty; // Alternate name or localized name
    public string Type { get; init; } = string.Empty; // "Head", "Body", "Ring", etc.
    public List<string> Jobs { get; init; } = new();  // ["WAR", "MNK", "All"]
    public List<string> Aliases { get; init; } = new(); // Short names used in GearSwap Lua files
    public bool Rare { get; init; } = false;

    /// <summary>The item goes only in the main hand (an augmented one-handed JSE weapon: its augments work only there).</summary>
    public bool MainHandOnly { get; init; }

    /// <summary>The item goes only in the off hand (the base-stat "(sub)" copy of a one-handed JSE weapon).</summary>
    public bool SubHandOnly { get; init; }

    // Base Stats
    public int HP { get; init; }
    public int MP { get; init; }
    public int STR { get; init; }
    public int DEX { get; init; }
    public int VIT { get; init; }
    public int AGI { get; init; }
    public int INT { get; init; }
    public int MND { get; init; }
    public int CHR { get; init; }

    // Combat Stats
    public int Attack { get; init; }
    public int Accuracy { get; init; }
    public int RangedAttack { get; init; }
    public int RangedAccuracy { get; init; }
    public int MagicAccuracy { get; init; }
    public int MagicAttack { get; init; }

    // Defensive Stats
    public int Defense { get; init; }
    public int Evasion { get; init; }
    public int MagicEvasion { get; init; }
    [JsonPropertyName("Magic Defense")]
    public int MagicDefense { get; init; }
    public int PDT { get; init; }
    public int MDT { get; init; }
    public int DT { get; init; }
    [JsonPropertyName("SIRD")]
    public int SIRD { get; init; }

    // Advanced Stats (Properties found in gear.py)
    [JsonPropertyName("Gear Haste")]
    public int Haste { get; init; }
    [JsonPropertyName("Dual Wield")]
    public int DualWield { get; init; }
    [JsonPropertyName("Store TP")]
    public int StoreTP { get; init; }
    [JsonPropertyName("DA")]
    public int DoubleAttack { get; init; }
    [JsonPropertyName("TA")]
    public int TripleAttack { get; init; }
    [JsonPropertyName("QA")]
    public int QuadrupleAttack { get; init; }
    [JsonPropertyName("Crit Rate")]
    public int CriticalHitRate { get; init; }
    [JsonPropertyName("Crit Damage")]
    public int CriticalHitDamage { get; init; }
    public int PDL { get; init; } // Physical Damage Limit
    [JsonPropertyName("Weapon Skill Damage")]
    public int WeaponSkillDamage { get; init; }

    // Additional Stats from JSON
    public int DMG { get; init; }
    public int Delay { get; init; }
    [JsonPropertyName("Skill Type")]
    public string SkillType { get; init; } = string.Empty;
    [JsonPropertyName("Skillchain Bonus")]
    public int SkillchainBonus { get; init; }
    [JsonPropertyName("Magic Damage")]
    public int MagicDamage { get; init; }
    [JsonPropertyName("Magic Burst Damage")]
    public int MagicBurstDamage { get; init; }
    [JsonPropertyName("Subtle Blow")]
    public int SubtleBlow { get; init; }
    [JsonPropertyName("TP Bonus")]
    public int TPBonus { get; init; }

    [JsonPropertyName("Enhancing Magic Skill")]
    public int EnhancingMagicSkill { get; init; }
    [JsonPropertyName("Elemental Magic Skill")]
    public int ElementalMagicSkill { get; init; }
    [JsonPropertyName("Dark Magic Skill")]
    public int DarkMagicSkill { get; init; }
    [JsonPropertyName("Divine Magic Skill")]
    public int DivineMagicSkill { get; init; }
    [JsonPropertyName("Enfeebling Magic Skill")]
    public int EnfeeblingMagicSkill { get; init; }
    [JsonPropertyName("Enhancing Magic Duration")]
    public int EnhancingMagicDuration { get; init; }

    /// <summary>
    /// Stats an elemental weather line adds ("Rainy weather: Accuracy+30"), by storm element ("Water") then gear
    /// key. Not base stats: they count only while the player's Storm or Storm II of that element is on
    /// (<see cref="FFXIGearOptimizer.Core.Gear.GearWeather"/>).
    /// </summary>
    [JsonPropertyName("WeatherStats")]
    public Dictionary<string, Dictionary<string, double>>? WeatherStats { get; init; }

    /// <summary>
    /// Stats that count only while a job ability is in use ("Grimoire: Magic Accuracy+31"), by ability ("Arts", "Grimoire",
    /// "Jump", "High Jump", "All Jumps", "Parry", "Climactic Flourish", ...) then gear key. Never base stats: they are
    /// exposed only under "Ability: key" names (<see cref="FFXIGearOptimizer.Core.Gear.GearAbilityStats"/>),
    /// which the Cast Time goal reads for Arts and Grimoire.
    /// </summary>
    [JsonPropertyName("AbilityStats")]
    public Dictionary<string, Dictionary<string, double>>? AbilityStats { get; init; }

    /// <summary>
    /// Stats that count only in one slot ("Right ear: "Double Attack"+7%"), by slot key ("ear1" left ear, "ear2" right ear,
    /// "main" main hand) then gear key. They count as the item's own only where it sits in that slot
    /// (<see cref="FFXIGearOptimizer.Core.Gear.GearSlotStats"/>).
    /// </summary>
    [JsonPropertyName("SlotStats")]
    public Dictionary<string, Dictionary<string, double>>? SlotStats { get; init; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? AdditionalData { get; set; }
}