using FFXIGearOptimizer.UI.Shared.Services;

namespace FFXIGearOptimizer.UI.Desktop.Services;

public class MauiFolderPicker : IGearSwapFolderPicker
{
    public bool SupportsFolderPicker =>
#if WINDOWS
        true;
#else
        false;
#endif

    public async Task<string?> PickFolderAsync()
    {
#if WINDOWS
        var picker = new Windows.Storage.Pickers.FolderPicker();
        picker.SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.ComputerFolder;
        picker.FileTypeFilter.Add("*");

        // Get the HWND of the current window to initialize the WinUI picker
        var mauiWindow = Application.Current?.Windows.FirstOrDefault();
        var nativeWindow = mauiWindow?.Handler?.PlatformView as Microsoft.UI.Xaml.Window;
        var hwnd = nativeWindow is not null
            ? WinRT.Interop.WindowNative.GetWindowHandle(nativeWindow)
            : IntPtr.Zero;

        WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

        var folder = await picker.PickSingleFolderAsync();
        return folder?.Path;
#else
        await Task.CompletedTask;
        return null;
#endif
    }
}
