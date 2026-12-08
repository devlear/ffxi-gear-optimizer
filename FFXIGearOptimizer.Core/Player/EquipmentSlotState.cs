using System.ComponentModel;
using System.Runtime.CompilerServices;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.PlayerConfig;

public class EquipmentSlotState : INotifyPropertyChanged {
    public string SlotName { get; init; } = "";
    private GearItem? _equippedItem;
    public GearItem? EquippedItem { 
        get => _equippedItem; 
        set { if (_equippedItem != value) { _equippedItem = value; OnPropertyChanged(); } } 
    }
    private bool _isLocked;
    public bool IsLocked { 
        get => _isLocked; 
        set { if (_isLocked != value) { _isLocked = value; OnPropertyChanged(); } } 
    }
    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null) => 
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
