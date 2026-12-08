using FFXIGearOptimizer.Core.Spells.Models;

namespace FFXIGearOptimizer.Core.Spells;

/// <summary>Spell list helpers for the hill climb's spell damage goal.</summary>
public static class SpellCatalog
{
    /// <summary>The spells <paramref name="mainJob"/> or <paramref name="subJob"/> can cast (by <see cref="Spell.Jobs"/>), in list order.</summary>
    public static IEnumerable<Spell> CastableBy(IEnumerable<Spell> spells, string? mainJob, string? subJob) =>
        spells.Where(s => s.Jobs.Any(j =>
            (!string.IsNullOrEmpty(mainJob) && string.Equals(j, mainJob, StringComparison.OrdinalIgnoreCase))
            || (!string.IsNullOrEmpty(subJob) && string.Equals(j, subJob, StringComparison.OrdinalIgnoreCase))));
}
