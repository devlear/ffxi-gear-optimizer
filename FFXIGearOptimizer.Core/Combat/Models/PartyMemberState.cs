namespace FFXIGearOptimizer.Core.Combat.Models;

public class PartyMemberState
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string MainJob { get; set; } = "None";
    public string SubJob { get; set; } = "None";
    public Dictionary<string, object> Selections { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public T GetValue<T>(string key, T defaultValue)
    {
        if (Selections.TryGetValue(key, out var val) && val is T tVal) return tVal;
        return defaultValue;
    }

    public void SetValue(string key, object value)
    {
        Selections[key] = value;
    }
}
