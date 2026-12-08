namespace FFXIGearOptimizer.UI.Desktop;

public partial class App : Application
{
    // First run opens at this size (device-independent units); after that the window reopens where it was closed.
    private const double DefaultWidth = 1100;
    private const double DefaultHeight = 800;
    private const double MinVisible = 100;
    private const string KeyX = "window.x", KeyY = "window.y", KeyWidth = "window.width", KeyHeight = "window.height";

    public App()
    {
        InitializeComponent();
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        // Without a WebView2 runtime the Blazor page can't start, so say what to install instead of crashing.
        Page page = WebViewRuntimeMissingPage.IsRuntimeAvailable() ? new MainPage() : new WebViewRuntimeMissingPage();
        var window = new Window(page)
        {
            Title = "FFXI Gear Optimizer",
            Width = Preferences.Default.Get(KeyWidth, DefaultWidth),
            Height = Preferences.Default.Get(KeyHeight, DefaultHeight),
        };

        // A saved position is used only while it still lands on the main display (a monitor may have been unplugged).
        var x = Preferences.Default.Get(KeyX, double.NaN);
        var y = Preferences.Default.Get(KeyY, double.NaN);
        if (!double.IsNaN(x) && !double.IsNaN(y) && IsOnScreen(x, y))
        {
            window.X = x;
            window.Y = y;
        }

        window.Destroying += (_, _) => Save(window);
        return window;
    }

    private static bool IsOnScreen(double x, double y)
    {
        var display = DeviceDisplay.Current.MainDisplayInfo;
        if (display.Density <= 0) return true;
        var width = display.Width / display.Density;
        var height = display.Height / display.Density;
        return x > -DefaultWidth + MinVisible && x < width - MinVisible && y >= 0 && y < height - MinVisible;
    }

    private static void Save(Window window)
    {
        // Windows parks a minimized window at -32000; keep the last real placement instead.
        if (window.Width <= 0 || window.Height <= 0 || window.X <= -30000 || window.Y <= -30000) return;
        Preferences.Default.Set(KeyX, window.X);
        Preferences.Default.Set(KeyY, window.Y);
        Preferences.Default.Set(KeyWidth, window.Width);
        Preferences.Default.Set(KeyHeight, window.Height);
    }
}
