using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FFXIGearOptimizer.Core.Data.StaticData;

public static class StaticDataServiceCollectionExtensions
{
    /// <summary>Registers the singleton <see cref="StaticDataStore"/> (idempotent).</summary>
    public static IServiceCollection AddStaticDataStore(this IServiceCollection services)
    {
        services.TryAddSingleton<StaticDataStore>();
        return services;
    }

    /// <summary>Reads static data from <c>GameData</c> beside the application binaries.</summary>
    public static IServiceCollection AddFileStaticDataSource(this IServiceCollection services)
    {
        services.TryAddSingleton<FileStaticDataSource>(_ =>
            new FileStaticDataSource(Path.Combine(AppContext.BaseDirectory, "GameData")));
        services.TryAddSingleton<IStaticDataSource>(sp => sp.GetRequiredService<FileStaticDataSource>());
        return services;
    }

    /// <summary>Loads the store from the registered <see cref="IStaticDataSource"/>. Call before serving requests.</summary>
    public static Task LoadStaticDataAsync(this IServiceProvider sp, CancellationToken ct = default) =>
        sp.GetRequiredService<StaticDataStore>()
          .EnsureLoadedAsync(sp.GetRequiredService<IStaticDataSource>(), ct);
}
