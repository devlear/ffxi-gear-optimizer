namespace FFXIGearOptimizer.Core.Gear;

public static class GearFilterWarnings
{
    public static string? EmptySlots(IReadOnlyDictionary<string, int> before, IReadOnlyDictionary<string, int> after)
    {
        var slots = after
            .Where(kv => kv.Value == 0 && before.GetValueOrDefault(kv.Key) > 0)
            .Select(kv => Label(kv.Key))
            .Distinct()
            .ToList();
        return slots.Count == 0 ? null : "No marked items for: " + string.Join(", ", slots);
    }

    private static string Label(string slot) => slot switch
    {
        "ear1" or "ear2" => "Ear",
        "ring1" or "ring2" => "Ring",
        _ => char.ToUpperInvariant(slot[0]) + slot[1..]
    };
}
