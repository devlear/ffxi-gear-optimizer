using System.Text.Json;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Gear.Custom;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;

namespace FFXIGearOptimizer.UI.Shared.Services;

/// <summary>
/// The character gear catalog: shipped gear plus the active character's custom items. It keeps the engine's item data in step
/// with those custom items, so a custom item equipped by hand evaluates like any other.
/// </summary>
public sealed class CharacterGearCatalog : IDisposable
{
    private static readonly string[] BaseSlots =
        ["main", "sub", "ranged", "ammo", "head", "neck", "ear", "body", "hands", "ring", "back", "waist", "legs", "feet"];

    private readonly IGearService _gear;
    private readonly CharacterState _characters;
    private readonly Action<IReadOnlyList<(GearItem Item, string BaseItem)>>? _useCustomItems;
    private string _key;
    private IReadOnlyList<CustomGearEntry>? _entries;
    private string? _entriesKey;

    public CharacterGearCatalog(IGearService gear, CharacterState characters, EngineHost? engine = null)
        : this(gear, characters, engine == null ? null : engine.UseCustomItems)
    {
    }

    internal CharacterGearCatalog(IGearService gear, CharacterState characters,
        Action<IReadOnlyList<(GearItem Item, string BaseItem)>>? useCustomItems)
    {
        _gear = gear;
        _characters = characters;
        _useCustomItems = useCustomItems;
        _key = KeyOf(characters.ActiveCharacter);
        _characters.OnChanged += Refresh;
    }

    /// <summary>Raised when the active character changes or its custom items do.</summary>
    public event Action? Changed;

    /// <summary>Why the engine could not take the active character's custom items on the last try; null once it has.</summary>
    public string? LastEngineError { get; private set; }

    public Task<IReadOnlyList<GearItem>> AllAsync() => AllAsync(_characters.ActiveCharacter);

    /// <summary>Shipped gear plus <paramref name="character"/>'s custom items (the Characters page shows any character).</summary>
    public async Task<IReadOnlyList<GearItem>> AllAsync(Character? character) =>
        [.. await _gear.GetAllEquipment(), .. (await CustomEntriesAsync(character)).Select(e => e.Item)];

    public Task<IReadOnlyList<GearItem>> BySlotAsync(string slot) => BySlotAsync(slot, "All");

    /// <summary>As <see cref="IGearService.GetEquipmentBySlot(string, string, PlayerState?)"/>, plus each custom item whose base item is listed.</summary>
    public async Task<IReadOnlyList<GearItem>> BySlotAsync(string slot, string jobAbbr, PlayerState? playerState = null)
    {
        var shipped = (await _gear.GetEquipmentBySlot(slot, jobAbbr, playerState)).ToList();
        return WithCustomItems(shipped, await CustomEntriesAsync());
    }

    /// <summary>The slot's shipped gear plus <paramref name="character"/>'s custom items whose base item is listed.</summary>
    public async Task<IReadOnlyList<GearItem>> BySlotForAsync(Character? character, string slot)
    {
        var shipped = (await _gear.GetEquipmentBySlot(slot)).ToList();
        return WithCustomItems(shipped, await CustomEntriesAsync(character));
    }

    private static IReadOnlyList<GearItem> WithCustomItems(List<GearItem> shipped, IReadOnlyList<CustomGearEntry> entries)
    {
        if (entries.Count == 0) return shipped;
        var listed = shipped.Select(BaseKey).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return [.. shipped, .. entries.Where(e => listed.Contains(e.BaseItem)).Select(e => e.Item)];
    }

    /// <summary>
    /// The active character's custom items with a known base item, each with its base item's slot key. Each call also hands them
    /// to the engine; a failure there is kept in <see cref="LastEngineError"/> (and retried next call), never thrown.
    /// </summary>
    public Task<IReadOnlyList<CustomGearEntry>> CustomEntriesAsync() => CustomEntriesAsync(_characters.ActiveCharacter);

    /// <summary>As <see cref="CustomEntriesAsync()"/>, for <paramref name="character"/>; only the active character's reach the engine.</summary>
    public async Task<IReadOnlyList<CustomGearEntry>> CustomEntriesAsync(Character? character)
    {
        if (!ReferenceEquals(character, _characters.ActiveCharacter)) return await BuildAsync(character);
        var key = KeyOf(character);
        var entries = _entries is { } cached && _entriesKey == key ? cached : await BuildAsync(character);
        if (key != KeyOf(_characters.ActiveCharacter)) return entries;
        _entries = entries;
        _entriesKey = key;
        PushToEngine(entries);
        return entries;
    }

    /// <summary>Checks the active character's custom items again and raises <see cref="Changed"/> if they changed.</summary>
    public void Refresh()
    {
        var key = KeyOf(_characters.ActiveCharacter);
        if (key == _key) return;
        _key = key;
        Changed?.Invoke();
        _ = SyncEngineAsync();
    }

    private void PushToEngine(IReadOnlyList<CustomGearEntry> entries)
    {
        try
        {
            _useCustomItems?.Invoke(CustomGearEntry.ForEngine(entries));
            LastEngineError = null;
        }
        catch (Exception ex)
        {
            LastEngineError = ex.Message;
        }
    }

    private async Task SyncEngineAsync()
    {
        try { await CustomEntriesAsync(); }
        catch (Exception ex) { LastEngineError = ex.Message; }
    }

    private async Task<IReadOnlyList<CustomGearEntry>> BuildAsync(Character? character)
    {
        if (character is not { CustomItems.Count: > 0 }) return [];
        var bySlot = new List<(string Slot, List<GearItem> Items)>();
        foreach (var slot in BaseSlots)
            bySlot.Add((slot, (await _gear.GetEquipmentBySlot(slot)).ToList()));

        var entries = new List<CustomGearEntry>();
        foreach (var custom in character.CustomItems)
            foreach (var (slot, items) in bySlot)
                if (CustomItems.FindBase(items, custom.BaseItem) is { } baseItem)
                {
                    entries.Add(new CustomGearEntry(CustomItems.ToGearItem(custom, baseItem), custom.BaseItem, slot));
                    break;
                }
        return entries;
    }

    private static string BaseKey(GearItem item) => string.IsNullOrEmpty(item.Name2) ? item.Name : item.Name2;

    private static string KeyOf(Character? character) =>
        character == null ? "" : $"{character.Id}|{JsonSerializer.Serialize(character.CustomItems)}";

    public void Dispose() => _characters.OnChanged -= Refresh;
}
