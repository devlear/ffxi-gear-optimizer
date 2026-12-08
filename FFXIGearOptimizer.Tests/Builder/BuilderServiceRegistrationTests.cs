using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Jobs.Services;
using FFXIGearOptimizer.Core.Mechanics.Services;
using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.Core.Services;
using FFXIGearOptimizer.Data;
using FFXIGearOptimizer.UI.Shared.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;

namespace FFXIGearOptimizer.Tests.Builder;

public class BuilderServiceRegistrationTests
{
    private static readonly Dictionary<string, string?> DataPaths = new()
    {
        ["DataPaths:Jobs"] = "jobs.json",
        ["DataPaths:Enemies"] = "enemies.json",
        ["DataPaths:Weapons"] = "weapons.json",
        ["DataPaths:Shields"] = "shields.json",
        ["DataPaths:Grip"] = "grip.json",
        ["DataPaths:Ammo"] = "ammo.json",
        ["DataPaths:Ranged"] = "ranged.json",
        ["DataPaths:Head"] = "head.json",
        ["DataPaths:Neck"] = "neck.json",
        ["DataPaths:Earrings"] = "earrings.json",
        ["DataPaths:Body"] = "body.json",
        ["DataPaths:Hands"] = "hands.json",
        ["DataPaths:Rings"] = "rings.json",
        ["DataPaths:Back"] = "back.json",
        ["DataPaths:Waist"] = "waist.json",
        ["DataPaths:Legs"] = "legs.json",
        ["DataPaths:Feet"] = "feet.json",
        ["DataPaths:Spells"] = "spells.json",
    };

    [Fact]
    public void AddInProcessBuilder_IsScoped_AndValidatesWithScopedGearService()
    {
        var services = new ServiceCollection();
        services.AddScoped(_ => Mock.Of<IGearService>());
        services.AddSingleton(Mock.Of<ITraitService>());
        services.AddInProcessBuilder();

        using var provider = services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

        IGearBuilderService a, b;
        using (var scope = provider.CreateScope())
            a = scope.ServiceProvider.GetRequiredService<IGearBuilderService>();
        using (var scope = provider.CreateScope())
            b = scope.ServiceProvider.GetRequiredService<IGearBuilderService>();

        a.Should().NotBeNull();
        a.Should().NotBeSameAs(b);
    }

    [Fact]
    public void AddInProcessBuilder_ReplacesSingletonRegistration()
    {
        var services = new ServiceCollection();
        services.AddCoreDataServices();
        services.AddInProcessBuilder();

        var descriptors = services.Where(d => d.ServiceType == typeof(IGearBuilderService)).ToList();
        descriptors.Should().ContainSingle();
        descriptors[0].Lifetime.Should().Be(ServiceLifetime.Scoped);
    }

    [Fact]
    public void MauiStyleComposition_ResolvesLocalGearService()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(DataPaths).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        services.AddLogging();
        // Scoped UI state, as MauiProgram registers it
        services.AddScoped<OptimizerState>();
        services.AddScoped<PlayerState>(sp => new PlayerState(
            sp.GetRequiredService<ISkillService>(),
            sp.GetRequiredService<FFXIGearOptimizer.Core.Engine.EngineCalculator>(),
            sp.GetRequiredService<OptimizerState>(),
            sp.GetRequiredService<FFXIGearOptimizer.Core.Data.StaticData.StaticDataStore>()));
        services.AddCoreDataServices();
        services.AddInProcessBuilder();

        // Fails if a singleton in AddCoreDataServices captures scoped state
        using var provider = services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        using var scope = provider.CreateScope();

        scope.ServiceProvider.GetRequiredService<IGearService>().Should().BeOfType<GearService>();
        scope.ServiceProvider.GetRequiredService<IGearBuilderService>().Should().NotBeNull();
    }

    [Fact]
    public void AddCoreDataServices_DoesNotRegisterUiState()
    {
        var services = new ServiceCollection();
        services.AddCoreDataServices();

        services.Any(d => d.ServiceType == typeof(PlayerState)).Should().BeFalse();
        services.Any(d => d.ServiceType == typeof(OptimizerState)).Should().BeFalse();
        services.Any(d => d.ServiceType == typeof(ProfileService)).Should().BeFalse();
    }
}
