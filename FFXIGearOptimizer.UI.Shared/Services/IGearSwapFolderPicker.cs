namespace FFXIGearOptimizer.UI.Shared.Services;

public interface IGearSwapFolderPicker
{
    bool SupportsFolderPicker { get; }
    Task<string?> PickFolderAsync();
}
