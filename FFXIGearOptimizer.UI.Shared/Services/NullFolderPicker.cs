namespace FFXIGearOptimizer.UI.Shared.Services;

public class NullFolderPicker : IGearSwapFolderPicker
{
    public bool SupportsFolderPicker => false;
    public Task<string?> PickFolderAsync() => Task.FromResult<string?>(null);
}
