using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Data;
using FFXIGearOptimizer.Core.Data.StaticData;
using FFXIGearOptimizer.Core.Jobs.Services;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Services;
using FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;
using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.UI.Shared.Services.Workers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MudBlazor.Services;

namespace FFXIGearOptimizer.UI.Shared.Services;

public static class SharedUiServiceCollectionExtensions
{
    /// <summary>
    /// Services every UI host needs for the shared components, on top of <c>AddCoreDataServices()</c>.
    /// Per-user state (OptimizerState, PlayerState, ...) is scoped. Host-specific services are left to the host:
    /// <c>IStaticDataSource</c>, <c>IUserDataStore</c>, the <c>CharacterRepository</c> lifetime,
    /// <c>IFormFactor</c>, <c>IGearSwapFolderPicker</c> and <c>IGearSwapSource</c>.
    /// </summary>
    public static IServiceCollection AddSharedUiServices(this IServiceCollection services)
    {
        services.AddMudServices();
        services.AddSingleton<GearStatFormatter>();

        services.AddScoped<OptimizerState>();
        services.AddScoped<PlayerState>(sp => new PlayerState(
            sp.GetRequiredService<ISkillService>(),
            sp.GetRequiredService<EngineCalculator>(),
            sp.GetRequiredService<OptimizerState>(),
            sp.GetRequiredService<StaticDataStore>()));
        services.AddScoped<CharacterState>(sp => new CharacterState(
            sp.GetRequiredService<CharacterRepository>(),
            sp.GetRequiredService<PlayerState>()));

        services.AddSingleton<GearSetDefinitionRepository>();
        // Scoped: it depends on the scoped OptimizerState/PlayerState.
        services.AddScoped<IOptimizationService, OptimizationService>();
        // No worker pool unless the host adds one (AddHillClimbWorkerPool): the hill-climb runs locally.
        services.TryAddSingleton<IHillClimbWorkerWarmup, NullHillClimbWorkerWarmup>();
        services.AddInProcessBuilder();
        return services;
    }

    /// <summary>
    /// The browser's hill-climb worker pool (WebAssembly site only; call after <see cref="AddSharedUiServices"/>): one
    /// <see cref="WorkerPoolHillClimbEvaluator"/> for the session, serving as the <see cref="IHillClimbEvaluator"/> that
    /// <see cref="OptimizationService"/> receives and as the warm-up the hill-climb page starts. Needs singleton
    /// <c>IJSRuntime</c> and <c>NavigationManager</c>, as the WebAssembly host registers them.
    /// </summary>
    public static IServiceCollection AddHillClimbWorkerPool(this IServiceCollection services)
    {
        services.AddSingleton<WorkerPoolHillClimbEvaluator>();
        services.Replace(ServiceDescriptor.Singleton<IHillClimbEvaluator>(sp => sp.GetRequiredService<WorkerPoolHillClimbEvaluator>()));
        services.Replace(ServiceDescriptor.Singleton<IHillClimbWorkerWarmup>(sp => sp.GetRequiredService<WorkerPoolHillClimbEvaluator>()));
        return services;
    }
}
