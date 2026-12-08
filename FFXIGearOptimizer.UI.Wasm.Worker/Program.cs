using FFXIGearOptimizer.Core.Data.StaticData;
using FFXIGearOptimizer.Data;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FFXIGearOptimizer.UI.Wasm.Worker;

public static class Program
{
    /// <summary>
    /// Not run: searchWorker.js boots the runtime with <c>dotnet.create()</c>, which loads the app without calling Main,
    /// then calls <see cref="WorkerExports.Init"/> with the site's base URL.
    /// </summary>
    public static void Main()
    {
    }

    /// <summary>
    /// Builds the worker's container the way the website does (FFXIGearOptimizer.UI.Wasm/Program.cs), without the UI parts:
    /// static data over HTTP from the site's <c>GameData/</c>, the core data services, and the in-memory saved-data default.
    /// The repositories' DataPaths come from the site's own <c>appsettings.json</c>, so both apps read one file.
    /// </summary>
    /// <param name="siteBaseUrl">The site root (the page's base URL), not the worker/ folder.</param>
    internal static async Task<ServiceProvider> BuildServicesAsync(string siteBaseUrl)
    {
        var http = new HttpClient { BaseAddress = new Uri(siteBaseUrl, UriKind.Absolute) };

        // Read in full first: the JSON provider reads its stream synchronously, which browser HTTP streams don't allow.
        var settings = await http.GetByteArrayAsync("appsettings.json");
        var configuration = new ConfigurationBuilder().AddJsonStream(new MemoryStream(settings)).Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging();
        services.AddSingleton(http);
        services.AddStaticDataStore();
        services.AddSingleton<IStaticDataSource, HttpStaticDataSource>();
        // Registers the in-memory IUserDataStore default; the worker saves nothing.
        services.AddCoreDataServices();
        return services.BuildServiceProvider();
    }
}
