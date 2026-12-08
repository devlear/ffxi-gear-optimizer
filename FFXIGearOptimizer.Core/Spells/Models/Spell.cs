using FFXIGearOptimizer.Core.Repositories;

namespace FFXIGearOptimizer.Core.Spells.Models;

public class Spell : IIdentifiable
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public SpellType Type { get; set; }
    public string Element { get; set; } = string.Empty;
    public string Tier { get; set; } = string.Empty;
    public int MpCost { get; set; }
    public string[] Jobs { get; set; } = Array.Empty<string>();

    /// <summary>The magic skill the spell uses ("Healing Magic", "Singing", "Ninjutsu", ...; Windower resources), or null (Quick Draw).</summary>
    public string? Skill { get; set; }

    /// <summary>The Windower spell type: WhiteMagic, BlackMagic, BardSong, Ninjutsu, BlueMagic or Geomancy (Celerity and Alacrity read it).</summary>
    public string? Magic { get; set; }

    /// <summary>The base casting time in seconds, or null when unknown.</summary>
    public double? CastTime { get; set; }

    /// <summary>The base recast in seconds, or null when unknown.</summary>
    public double? Recast { get; set; }
}
