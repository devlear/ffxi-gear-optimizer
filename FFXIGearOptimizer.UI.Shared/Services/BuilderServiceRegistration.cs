using FFXIGearOptimizer.Core.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FFXIGearOptimizer.UI.Shared.Services;

public static class BuilderServiceRegistration
{
    /// <summary>
    /// Runs the gear builder in-process. Scoped (not singleton) so it never captures a
    /// host's scoped registration.
    /// Replaces any existing IGearBuilderService registration.
    /// </summary>
    public static IServiceCollection AddInProcessBuilder(this IServiceCollection services)
    {
        services.RemoveAll<IGearBuilderService>();
        services.AddScoped<IGearBuilderService, GearBuilderService>();
        return services;
    }
}
