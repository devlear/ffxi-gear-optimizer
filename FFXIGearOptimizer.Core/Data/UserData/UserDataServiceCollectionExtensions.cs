using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FFXIGearOptimizer.Core.Data.UserData;

public static class UserDataServiceCollectionExtensions
{
    /// <summary>Desktop root: <c>%AppData%\FFXIGearOptimizer</c>.</summary>
    public static string DesktopRoot =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FFXIGearOptimizer");

    /// <summary>API root: <c>&lt;base directory&gt;/userdata</c>.</summary>
    public static string ApiRoot => Path.Combine(AppContext.BaseDirectory, "userdata");

    /// <summary>
    /// Where saved data lived before <see cref="IUserDataStore"/>: <c>characters.json</c> and <c>profiles/</c> next
    /// to the binaries, and <c>%AppData%\FFXIGearOptimizer\user-settings.json</c> (the old AppSettingsService path).
    /// </summary>
    public static IReadOnlyList<LegacyLocation> DefaultLegacyLocations() =>
    [
        new("characters", Path.Combine(AppContext.BaseDirectory, "characters.json")),
        new("settings", Path.Combine(DesktopRoot, "user-settings.json")),
        new("profiles/", Path.Combine(AppContext.BaseDirectory, "profiles")),
    ];

    /// <summary>
    /// Registers a non-persistent default unless a store is already registered. Hosts that persist data
    /// register their own store (before or after; the host's registration wins).
    /// </summary>
    public static IServiceCollection AddDefaultUserDataStore(this IServiceCollection services)
    {
        services.TryAddSingleton<IUserDataStore, InMemoryUserDataStore>();
        return services;
    }

    /// <summary>File-backed saved data (desktop, API), importing the legacy files once on first use.</summary>
    public static IServiceCollection AddFileUserDataStore(this IServiceCollection services, string root)
    {
        services.RemoveAll<IUserDataStore>();
        services.AddSingleton<IUserDataStore>(_ => new FileUserDataStore(root, DefaultLegacyLocations()));
        return services;
    }
}
