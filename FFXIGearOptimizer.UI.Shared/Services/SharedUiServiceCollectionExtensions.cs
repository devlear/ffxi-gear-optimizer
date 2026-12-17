using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Data;
using FFXIGearOptimizer.Core.Data.StaticData;
using FFXIGearOptimizer.Core.GearSets.Saved;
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
    public static IServiceCollection AddSharedUiServices(this IServiceCollection services)
    {
        services.AddMudServices();
        services.AddSingleton<GearStatFormatter>();

        services.AddScoped<OptimizerState>();
        services.AddScoped<DamageEstimates>();
        services.AddScoped<PlayerState>(sp => new PlayerState(
            sp.GetRequiredService<ISkillService>(),
            sp.GetRequiredService<EngineCalculator>(),
            sp.GetRequiredService<OptimizerState>(),
            sp.GetRequiredService<StaticDataStore>()));
        services.AddScoped<CharacterState>(sp => new CharacterState(
            sp.GetRequiredService<CharacterRepository>(),
            sp.GetRequiredService<PlayerState>()));
        services.AddScoped<CharacterGearCatalog>();
        services.AddScoped<CustomItemEditor>();

        services.AddSingleton<GearSetDefinitionRepository>();
        services.AddSingleton<SavedGearSetRepository>();
        services.AddScoped<IOptimizationService, OptimizationService>();
        services.TryAddSingleton<IHillClimbWorkerWarmup, NullHillClimbWorkerWarmup>();
        services.AddInProcessBuilder();
        return services;
    }

    public static IServiceCollection AddHillClimbWorkerPool(this IServiceCollection services)
    {
        services.AddSingleton<WorkerPoolHillClimbEvaluator>();
        services.Replace(ServiceDescriptor.Singleton<IHillClimbEvaluator>(sp => sp.GetRequiredService<WorkerPoolHillClimbEvaluator>()));
        services.Replace(ServiceDescriptor.Singleton<IHillClimbWorkerWarmup>(sp => sp.GetRequiredService<WorkerPoolHillClimbEvaluator>()));
        return services;
    }
}
