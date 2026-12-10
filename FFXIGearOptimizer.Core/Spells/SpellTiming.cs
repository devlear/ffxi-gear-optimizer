using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Spells.Models;

namespace FFXIGearOptimizer.Core.Spells;

/// <summary>
/// The casting time and recast of a spell with the player's gear, for the hill climb's "Cast Time" and "Recast" goals.
/// Gear stores casting-time and recast reductions as negative numbers ("Cure Spellcasting Time%": -10); Fast Cast is positive.
/// <list type="bullet">
/// <item>Casting time: Fast Cast plus the spell's own casting-time gear, capped at 80%. Under Light Arts or Dark Arts the
/// gear's "Arts" casting time counts for every spell, and its "Grimoire" casting time for white magic under Light Arts and
/// black magic under Dark Arts (ability stats, <see cref="GearAbilityStats"/>); both sit under the same 80% cap. Celerity
/// (white magic) and Alacrity (black magic) then halve what is left; they are the only effects that go past the cap.</item>
/// <item>Recast: half the Fast Cast, gear haste (cap 25%), magic haste (cap 43.75%) and the spell's own recast gear,
/// capped at 80% in total. Gear that cuts recast in seconds comes off the base first.</item>
/// </list>
/// </summary>
public static class SpellTiming
{
    /// <summary>The hill-climb goal for the selected spell's casting time in seconds (lower is better).</summary>
    public const string CastTimeGoal = "Cast Time";

    /// <summary>The hill-climb goal for the selected spell's recast in seconds (lower is better).</summary>
    public const string RecastGoal = "Recast";

    public const double CastTimeCap = 80;
    public const double RecastCap = 80;
    public const double GearHasteCap = 0.25;
    public const double MagicHasteCap = 448.0 / 1024.0;

    private const string FastCast = "Fast Cast";

    /// <summary>Gear "Arts: casting time -13%" as the player's stats carry it (<see cref="GearAbilityStats"/>).</summary>
    public static readonly string ArtsCastTimeKey = GearAbilityStats.Key(GearAbilityStats.Arts, "Spellcasting Time%");

    /// <summary>Gear "Grimoire: Spellcasting time -12%" as the player's stats carry it (<see cref="GearAbilityStats"/>).</summary>
    public static readonly string GrimoireCastTimeKey = GearAbilityStats.Key(GearAbilityStats.Grimoire, "Spellcasting Time%");

    /// <summary>Every gear key that can shorten some spell's casting time (narrowing compares items on all of them).</summary>
    public static readonly IReadOnlyList<string> AllCastTimeKeys =
    [
        "Spellcasting Time%", "Cure Spellcasting Time%", "Healing Magic Spellcasting Time%", "Enhancing Magic Spellcasting Time%",
        "Enfeebling Magic Spellcasting Time%", "Elemental Magic Spellcasting Time%", "Dark Magic Spellcasting Time%",
        "Blue Magic Spellcasting Time%", "Black Magic Spellcasting Time%", "Song Spellcasting Time%", "Utsusemi Spellcasting Time%",
        "Stoneskin Spellcasting Time%", "Summoning Magic Spellcasting Time (s)", ArtsCastTimeKey, GrimoireCastTimeKey,
    ];

    /// <summary>Every gear key that can shorten some spell's recast (narrowing compares items on all of them).</summary>
    public static readonly IReadOnlyList<string> AllRecastKeys =
    [
        "Elemental Magic Recast%", "Blue Magic Recast%", "Healing Magic Recast%", "Ninjutsu Recast%", "Song Recast (s)", "Ninjutsu Recast (s)",
    ];

    /// <summary>The percent casting-time keys that apply to <paramref name="spell"/> with <paramref name="buffs"/>.</summary>
    internal static IEnumerable<string> CastTimePercentKeys(Spell spell, BuffState? buffs = null)
    {
        bool light = buffs?.LightArts == true, dark = buffs?.DarkArts == true;
        if (light || dark) yield return ArtsCastTimeKey;
        if ((light && spell.Magic == "WhiteMagic") || (dark && spell.Magic == "BlackMagic")) yield return GrimoireCastTimeKey;

        yield return "Spellcasting Time%";
        switch (spell.Skill)
        {
            case "Healing Magic":
                yield return "Healing Magic Spellcasting Time%";
                if (spell.Name.StartsWith("Cur", StringComparison.Ordinal)) yield return "Cure Spellcasting Time%";
                break;
            case "Enhancing Magic":
                yield return "Enhancing Magic Spellcasting Time%";
                if (spell.Name == "Stoneskin") yield return "Stoneskin Spellcasting Time%";
                break;
            case "Enfeebling Magic": yield return "Enfeebling Magic Spellcasting Time%"; break;
            case "Elemental Magic": yield return "Elemental Magic Spellcasting Time%"; break;
            case "Dark Magic": yield return "Dark Magic Spellcasting Time%"; break;
            case "Blue Magic": yield return "Blue Magic Spellcasting Time%"; break;
            case "Singing": yield return "Song Spellcasting Time%"; break;
            case "Ninjutsu":
                if (spell.Name.StartsWith("Utsusemi", StringComparison.Ordinal)) yield return "Utsusemi Spellcasting Time%";
                break;
        }
        if (spell.Magic == "BlackMagic") yield return "Black Magic Spellcasting Time%";
    }

    /// <summary>The seconds casting-time keys that apply to <paramref name="spell"/>.</summary>
    internal static IEnumerable<string> CastTimeSecondKeys(Spell spell)
    {
        if (spell.Skill == "Summoning Magic") yield return "Summoning Magic Spellcasting Time (s)";
    }

    /// <summary>The percent recast keys that apply to <paramref name="spell"/>.</summary>
    internal static IEnumerable<string> RecastPercentKeys(Spell spell)
    {
        switch (spell.Skill)
        {
            case "Elemental Magic": yield return "Elemental Magic Recast%"; break;
            case "Blue Magic": yield return "Blue Magic Recast%"; break;
            case "Healing Magic": yield return "Healing Magic Recast%"; break;
            case "Ninjutsu": yield return "Ninjutsu Recast%"; break;
        }
    }

    /// <summary>The seconds recast keys that apply to <paramref name="spell"/>.</summary>
    internal static IEnumerable<string> RecastSecondKeys(Spell spell)
    {
        switch (spell.Skill)
        {
            case "Singing": yield return "Song Recast (s)"; break;
            case "Ninjutsu": yield return "Ninjutsu Recast (s)"; break;
        }
    }

    // Reductions are stored negative; a positive entry would lengthen the cast.
    private static double Reduction(IReadOnlyDictionary<string, double> stats, IEnumerable<string> keys) =>
        keys.Sum(k => -stats.GetValueOrDefault(k, 0));

    /// <summary>
    /// The casting-time reduction in percent (Fast Cast plus the spell's own gear, and the Arts / Grimoire gear that
    /// <paramref name="buffs"/> turn on), capped at 80.
    /// </summary>
    public static double CastTimeReduction(IReadOnlyDictionary<string, double> stats, Spell spell, BuffState? buffs = null) =>
        Math.Clamp(stats.GetValueOrDefault(FastCast, 0) + Reduction(stats, CastTimePercentKeys(spell, buffs)), 0, CastTimeCap);

    /// <summary>The spell's casting time in seconds with this gear and these buffs, or 0 when the spell has no base casting time.</summary>
    public static double CastTime(IReadOnlyDictionary<string, double> stats, Spell spell, BuffState? buffs)
    {
        if (spell.CastTime is not { } baseTime) return 0;
        double seconds = Math.Max(0, baseTime - Reduction(stats, CastTimeSecondKeys(spell)));
        seconds *= 1 - CastTimeReduction(stats, spell, buffs) / 100;
        if ((buffs?.Celerity == true && spell.Magic == "WhiteMagic") || (buffs?.Alacrity == true && spell.Magic == "BlackMagic"))
            seconds *= 0.5;
        return seconds;
    }

    /// <summary>
    /// The recast reduction in percent: half the Fast Cast, gear haste (in percent, as gear and the engine's Stat.GearHaste carry it; cap 25%),
    /// magic haste (a fraction, cap 43.75%) and the spell's own recast gear, capped at 80.
    /// </summary>
    public static double RecastReduction(IReadOnlyDictionary<string, double> stats, Spell spell)
    {
        double gearHaste = Math.Min(stats.GetValueOrDefault("Gear Haste", 0) / 100, GearHasteCap) * 100;
        double magicHaste = Math.Min(stats.GetValueOrDefault("Magic Haste", 0), MagicHasteCap) * 100;
        double total = stats.GetValueOrDefault(FastCast, 0) / 2 + gearHaste + magicHaste + Reduction(stats, RecastPercentKeys(spell));
        return Math.Clamp(total, 0, RecastCap);
    }

    /// <summary>The spell's recast in seconds with this gear and these buffs, or 0 when the spell has no base recast.</summary>
    public static double Recast(IReadOnlyDictionary<string, double> stats, Spell spell)
    {
        if (spell.Recast is not { } baseRecast) return 0;
        double seconds = Math.Max(0, baseRecast - Reduction(stats, RecastSecondKeys(spell)));
        return seconds * (1 - RecastReduction(stats, spell) / 100);
    }
}
