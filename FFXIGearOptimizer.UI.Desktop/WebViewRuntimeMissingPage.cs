namespace FFXIGearOptimizer.UI.Desktop;

/// <summary>
/// Shown instead of the app when Windows has no WebView2 runtime to draw it with (some Windows 10 machines). The app's
/// pages are web pages hosted in WebView2, so without the runtime it would otherwise crash at startup.
/// </summary>
public sealed class WebViewRuntimeMissingPage : ContentPage
{
    /// <summary>Microsoft's WebView2 Evergreen Bootstrapper: installs the runtime and keeps it updated.</summary>
    public const string DownloadUrl = "https://go.microsoft.com/fwlink/p/?LinkId=2124703";

    public WebViewRuntimeMissingPage()
    {
        Title = "FFXI Gear Optimizer";

        var download = new Button { Text = "Download WebView2 from Microsoft", HorizontalOptions = LayoutOptions.Start };
        download.Clicked += async (_, _) => await Launcher.Default.OpenAsync(DownloadUrl);

        Content = new VerticalStackLayout
        {
            Padding = new Thickness(32),
            Spacing = 16,
            MaximumWidthRequest = 640,
            Children =
            {
                new Label { Text = "Microsoft Edge WebView2 is needed", FontSize = 22, FontAttributes = FontAttributes.Bold },
                new Label
                {
                    Text = "FFXI Gear Optimizer draws its pages with Microsoft Edge WebView2, which isn't installed on this PC. "
                         + "Windows 11 includes it; some Windows 10 PCs don't.",
                },
                new Label
                {
                    Text = "Download and run Microsoft's installer (about 2 MB). It installs WebView2 and keeps it up to date. "
                         + "Then start FFXI Gear Optimizer again.",
                },
                download,
            },
        };
    }

    /// <summary>True when a WebView2 runtime is installed (or always, off Windows).</summary>
    public static bool IsRuntimeAvailable()
    {
#if WINDOWS
        try
        {
            return !string.IsNullOrEmpty(Microsoft.Web.WebView2.Core.CoreWebView2Environment.GetAvailableBrowserVersionString());
        }
        catch (Exception)
        {
            // WebView2RuntimeNotFoundException when nothing is installed; any other failure means it can't start either.
            return false;
        }
#else
        return true;
#endif
    }
}
