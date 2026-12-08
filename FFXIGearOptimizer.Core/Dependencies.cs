using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Data;
using FFXIGearOptimizer.Core.Data.StaticData;
using FFXIGearOptimizer.Core.Data.UserData;
using FFXIGearOptimizer.Core.Enemies.Models;
using FFXIGearOptimizer.Core.Enemies.Services;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Gear.Model;
using FFXIGearOptimizer.Core.Jobs.Models;
using FFXIGearOptimizer.Core.Repositories;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Services;
using FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.WeaponSkills.Interfaces;
using FFXIGearOptimizer.Core.WeaponSkills.Services;
using FFXIGearOptimizer.Core.Spells.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.Core.Services;
using FFXIGearOptimizer.Core.Jobs.Services;
using FFXIGearOptimizer.Core.Settings;
using FFXIGearOptimizer.Core.GearSwap.Services;

namespace FFXIGearOptimizer.Data;

public static class Dependencies
{
    public static void AddCoreServices(this IServiceCollection services)
    {
        services.AddCoreDataServices();
        services.AddSingleton<OptimizerState>();
        services.AddSingleton<PlayerState>();
        services.AddSingleton<ProfileService>();

        // Depends on OptimizerState/PlayerState, so it must not live in AddCoreDataServices
        // (UI hosts register those as scoped; a singleton here would capture them).
        services.AddSingleton<IOptimizationService, OptimizationService>();
    }

    /// <summary>
    /// Repositories and domain services, without OptimizerState/PlayerState/ProfileService
    /// (UI hosts register those themselves as scoped).
    /// </summary>
    public static void AddCoreDataServices(this IServiceCollection services)
    {
        services.AddStaticDataStore();
        // Non-persistent fallback; the API and desktop hosts register a FileUserDataStore.
        services.AddDefaultUserDataStore();
        services.AddJsonRepository<Job>("DataPaths:Jobs");
        services.AddJsonRepository<Enemy>("DataPaths:Enemies");

        services.AddJsonRepository<Weapon>("DataPaths:Weapons");
        services.AddJsonRepository<Shield>("DataPaths:Shields");
        services.AddJsonRepository<Grip>("DataPaths:Grip");
        services.AddJsonRepository<Ammo>("DataPaths:Ammo");
        services.AddJsonRepository<Ranged>("DataPaths:Ranged");

        services.AddJsonRepository<GearRecords>("DataPaths:Head");
        services.AddJsonRepository<Neck>("DataPaths:Neck");
        services.AddJsonRepository<Earring>("DataPaths:Earrings");

        services.AddJsonRepository<Body>("DataPaths:Body");
        services.AddJsonRepository<Hands>("DataPaths:Hands");
        services.AddJsonRepository<Ring>("DataPaths:Rings");

        services.AddJsonRepository<Back>("DataPaths:Back");
        services.AddJsonRepository<Waist>("DataPaths:Waist");
        services.AddJsonRepository<Legs>("DataPaths:Legs");
        services.AddJsonRepository<Feet>("DataPaths:Feet");
        services.AddJsonRepository<Spell>("DataPaths:Spells");

        services.AddSingleton<IGearService, GearService>();
        services.AddSingleton<IJobService, JobService>();
        services.AddSingleton<IEnemyService, EnemyService>();
        services.AddSingleton<ITraitService, TraitService>();
        services.AddSingleton<ISkillService, SkillService>();
        services.AddSingleton<IGiftService, GiftService>();
        services.AddSingleton<ISetBonusService, SetBonusService>();
        services.AddSingleton<IMasteryBonusService, MasteryBonusService>();
        services.AddSingleton<IDebuffService, DebuffService>();
        services.AddSingleton<ICalculatorService, CalculatorService>();
        // The engine (FFXIGearOptimizer.Engine): one GameData from the static data store, and the app → engine translation.
        services.AddSingleton<EngineHost>();
        services.AddSingleton<EngineMapping>();
        services.AddSingleton<EngineCalculator>();
        // The weapon skills (lists, details, which weapons can use them) come from the engine's weaponskills.json.
        services.AddSingleton<WeaponSkillAccess>();
        services.AddSingleton<IWeaponSkillService, WeaponSkillService>();
        // The hill-climb's fitness code, shared by the local search and (in the browser) its workers.
        services.AddSingleton<IHillClimbStatSource, EngineHillClimbStats>();
        services.AddSingleton<HillClimbEvaluatorCore>();
        services.AddSingleton<IGearBuilderService, GearBuilderService>();
        services.AddSingleton<AppSettingsService>();
        services.AddSingleton<GearSwapParser>();
        services.AddSingleton<GearSwapImportService>();

    }

    public static void AddJsonRepository<T>(this IServiceCollection services, string configPath) where T : class, IIdentifiable
    {
        services.AddSingleton<IRepository<T>>(sp =>
        {
            var config = sp.GetRequiredService<IConfiguration>();
            var loggerFactory = sp.GetRequiredService<ILoggerFactory>();

            var configuredValue = config[configPath]
                ?? throw new ArgumentException($"Configuration path '{configPath}' not found.");

            // DataPaths keeps bare file names (older configs stored absolute paths; only the
            // file name matters). The file is served from the static data store as data/<name>.
            var fileName = Path.GetFileName(configuredValue);

            IRepository<T> repo = new JsonRepository<T>(sp.GetRequiredService<StaticDataStore>(), fileName);
            repo = new IdentifiableRepositoryDecorator<T>(repo);
            repo = new CachedRepositoryDecorator<T>(repo);
            return new ErrorReportingRepositoryDecorator<T>(repo, loggerFactory.CreateLogger<ErrorReportingRepositoryDecorator<T>>());
        });
    }
}
