namespace FFXIGearOptimizer.UI.Shared.Services;

using FFXIGearOptimizer.Core.PlayerConfig;

/// <summary>One general merit the Command Center's Merits dialog edits.</summary>
/// <param name="Key">The <see cref="Character.GeneralMerits"/> key (a <see cref="MeritCatalog"/> key).</param>
/// <param name="Label">The dialog's label.</param>
/// <param name="GlobalMax">The upper bound of the global <see cref="PlayerState"/> value (no character).</param>
public sealed record GeneralMeritField(string Key, string Label, int GlobalMax);

/// <summary>
/// What the Command Center's Merits dialog edits. With an active character it edits the character's
/// <see cref="Character.GeneralMerits"/> (levels, clamped to the <see cref="MeritCatalog"/> max) and mirrors the value
/// into the matching <see cref="PlayerState"/> merit so the session stays consistent; without one it edits the global
/// <see cref="PlayerState"/> values.
/// </summary>
public static class GeneralMeritEdit
{
    public static IReadOnlyList<GeneralMeritField> Fields { get; } =
    [
        new("HP", "HP", 45),
        new("MP", "MP", 45),
        new("Crit Rate", "Crit", 5),
        new("STR", "STR", 15),
        new("DEX", "DEX", 15),
        new("VIT", "VIT", 15),
        new("AGI", "AGI", 15),
        new("INT", "INT", 15),
        new("MND", "MND", 15),
    ];

    /// <summary>The field's maximum: the catalog's max level with a character, else the global bound.</summary>
    public static int Max(GeneralMeritField field, Character? character) =>
        character != null && Catalog(field.Key) is { } def ? def.MaxLevel : field.GlobalMax;

    /// <summary>The value the dialog shows: the character's level, else the global <see cref="PlayerState"/> value.</summary>
    public static int Get(GeneralMeritField field, PlayerState state, Character? character)
    {
        if (character != null && Catalog(field.Key) is { } def)
            return CharacterProgressView.MeritLevel(character.GeneralMerits, def);
        return GetGlobal(state, field.Key);
    }

    /// <summary>
    /// Sets the merit, clamped to 0..<see cref="Max"/>: on the character (when given) and on <paramref name="state"/>.
    /// Returns true when the character changed and needs saving.
    /// </summary>
    public static bool Set(GeneralMeritField field, PlayerState state, Character? character, int value)
    {
        value = Math.Clamp(value, 0, Max(field, character));
        var characterChanged = false;
        if (character != null && Catalog(field.Key) is { } def)
        {
            var before = CharacterProgressView.MeritLevel(character.GeneralMerits, def);
            CharacterProgressView.SetMeritLevel(character.GeneralMerits, def, value);
            characterChanged = before != value;
        }
        SetGlobal(state, field.Key, value);
        return characterChanged;
    }

    private static MeritDef? Catalog(string key) =>
        MeritCatalog.General.SelectMany(c => c.Merits).FirstOrDefault(m => m.Key == key);

    private static int GetGlobal(PlayerState s, string key) => key switch
    {
        "HP" => s.MeritHP, "MP" => s.MeritMP, "Crit Rate" => s.MeritCritRate,
        "STR" => s.MeritSTR, "DEX" => s.MeritDEX, "VIT" => s.MeritVIT,
        "AGI" => s.MeritAGI, "INT" => s.MeritINT, "MND" => s.MeritMND, "CHR" => s.MeritCHR,
        _ => 0,
    };

    private static void SetGlobal(PlayerState s, string key, int v)
    {
        switch (key)
        {
            case "HP": s.MeritHP = v; break;
            case "MP": s.MeritMP = v; break;
            case "Crit Rate": s.MeritCritRate = v; break;
            case "STR": s.MeritSTR = v; break;
            case "DEX": s.MeritDEX = v; break;
            case "VIT": s.MeritVIT = v; break;
            case "AGI": s.MeritAGI = v; break;
            case "INT": s.MeritINT = v; break;
            case "MND": s.MeritMND = v; break;
            case "CHR": s.MeritCHR = v; break;
        }
    }
}
