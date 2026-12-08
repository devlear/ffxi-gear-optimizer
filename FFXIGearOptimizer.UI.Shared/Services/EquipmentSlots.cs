namespace FFXIGearOptimizer.UI.Shared.Services;

/// <summary>The sixteen equipment slots in the game's order (four rows of four), with their display labels.</summary>
public static class EquipmentSlots
{
    public static IReadOnlyList<(string Key, string Label)> All { get; } =
    [
        ("main", "Main"), ("sub", "Sub"), ("ranged", "Range"), ("ammo", "Ammo"),
        ("head", "Head"), ("neck", "Neck"), ("ear1", "Ear 1"), ("ear2", "Ear 2"),
        ("body", "Body"), ("hands", "Hands"), ("ring1", "Ring 1"), ("ring2", "Ring 2"),
        ("back", "Back"), ("waist", "Waist"), ("legs", "Legs"), ("feet", "Feet"),
    ];

    /// <summary>The label of a slot key ("ear1" -> "Ear 1"); the key itself when it is not a slot.</summary>
    public static string Label(string key)
    {
        foreach (var (k, label) in All)
            if (string.Equals(k, key, StringComparison.OrdinalIgnoreCase)) return label;
        return key;
    }

    /// <summary>The label the item card writes in brackets: one per kind of slot ("Ear 1" -> "Ear", "Range" -> "Range").</summary>
    public static string CardLabel(string key) => Label(key) switch
    {
        "Ear 1" or "Ear 2" => "Ear",
        "Ring 1" or "Ring 2" => "Ring",
        var label => label,
    };
}
