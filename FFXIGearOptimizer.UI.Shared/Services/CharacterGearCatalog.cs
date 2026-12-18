using System.Text.Json;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Gear.Custom;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;

namespace FFXIGearOptimizer.UI.Shared.Services;

public sealed class CharacterGearCatalog : IDisposable
{
    private static readonly string[] BaseSlots =
        ["main", "sub", "ranged", "ammo", "head", "neck", "ear", "body", "hands", "ring", "back", "waist", "legs", "feet"];

    private readonly IGearService _gear;
    private readonly CharacterState _characters;
    private readonly Action<IReadOnlyList<(GearItem Item, string BaseItem)>>? _useCustomItems;
    private readonly Action? _engineItemsChanged;
    private string _key;
    private IReadOnlyList<CustomGearEntry>? _entries;
    private string? _entriesKey;

    public CharacterGearCatalog(IGearService gear, CharacterState characters, EngineHost? engine = null,
        OptimizerState? optimizer = null)
        : this(gear, characters, engine == null ? null : engine.UseCustomItems, optimizer == null ? null : optimizer.NotifyChanged)
    {
    }

    internal CharacterGearCatalog(IGearService gear, CharacterState characters,
        Action<IReadOnlyList<(GearItem Item, string BaseItem)>>? useCustomItems, Action? engineItemsChanged = null)
    {
        _gear = gear;
        _characters = characters;
        _useCustomItems = useCustomItems;
        _engineItemsChanged = engineItemsChanged;
        _key = KeyOf(characters.ActiveCharacter);
        _characters.OnChanged += Refresh;
    }

    public event Action? Changed;

    public string? LastEngineError { get; private set; }

    public Task<IReadOnlyList<GearItem>> AllAsync() => AllAsync(_characters.ActiveCharacter);

    public async Task<IReadOnlyList<GearItem>> AllAsync(Character? character) =>
        [.. await _gear.GetAllEquipment(), .. (await CustomEntriesAsync(character)).Select(e => e.Item)];

    public Task<IReadOnlyList<GearItem>> BySlotAsync(string slot) => BySlotAsync(slot, "All");

    public async Task<IReadOnlyList<GearItem>> BySlotAsync(string slot, string jobAbbr, PlayerState? playerState = null)
    {
        var shipped = (await _gear.GetEquipmentBySlot(slot, jobAbbr, playerState)).ToList();
        return WithCustomItems(shipped, await CustomEntriesAsync());
    }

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

    public Task<IReadOnlyList<CustomGearEntry>> CustomEntriesAsync() => CustomEntriesAsync(_characters.ActiveCharacter);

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
        _engineItemsChanged?.Invoke();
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
                    if (TryToGearItem(custom, baseItem) is { } item)
                        entries.Add(new CustomGearEntry(item, custom.BaseItem, slot));
                    break;
                }
        return entries;
    }

    private static GearItem? TryToGearItem(CustomItem custom, GearItem baseItem)
    {
        try { return CustomItems.ToGearItem(custom, baseItem); }
        catch (Exception) { return null; }
    }

    private static string BaseKey(GearItem item) => string.IsNullOrEmpty(item.Name2) ? item.Name : item.Name2;

    private static string KeyOf(Character? character) =>
        character == null ? "" : $"{character.Id}|{JsonSerializer.Serialize(character.CustomItems)}";

    public void Dispose() => _characters.OnChanged -= Refresh;
}
