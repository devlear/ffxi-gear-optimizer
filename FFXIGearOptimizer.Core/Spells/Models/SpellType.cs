using System.Text.Json.Serialization;

namespace FFXIGearOptimizer.Core.Spells.Models;

// The converter attribute is required: JsonRepository<T> uses default System.Text.Json options,
// which serialise enums as numbers, and spells.json stores the names.
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SpellType
{
    ElementalMagic,
    Ninjutsu,
    QuickDraw,

    /// <summary>A spell the damage engine does not cast (healing, enhancing, songs, ...); only its casting time and recast are used.</summary>
    Other
}
