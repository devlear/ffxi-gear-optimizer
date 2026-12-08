using System.Text.Json;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Data;
using FFXIGearOptimizer.Core.Enemies.Services;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Services;
using FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;
using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.Data;
using FFXIGearOptimizer.UI.Shared.Services;
using FFXIGearOptimizer.UI.Shared.Services.GearSwap;
using FFXIGearOptimizer.UI.Shared.Services.Workers;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Moq;

namespace FFXIGearOptimizer.Tests;

/// <summary>
/// Guards the UI hosts' DI composition: core data services plus the shared UI registrations
/// must resolve every service the shared components inject, with scope validation on.
/// </summary>
public class UiServiceRegistrationTests
{
    [Fact]
    [Trait("Category", "Data")]
    public void SharedUi_WithCoreData_ResolvesEveryUiService()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder()
            .AddInMemoryCollection(ReadDataPaths())
            .Build());
        services.AddLogging();
        // PlayerState reads job data on construction, so the store must hold the real GameData.
        services.AddSingleton(TestStaticData.Real());
        services.AddCoreDataServices();
        services.AddSharedUiServices();
        services.AddSingleton<CharacterRepository>();
        services.AddScoped<IGearSwapSource, PickedFilesGearSwapSource>();
        // Provided by every Blazor host; MudBlazor's services need them.
        services.AddSingleton(Mock.Of<IJSRuntime>());
        services.AddScoped<NavigationManager, TestNavigationManager>();

        using var provider = services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        using var scope = provider.CreateScope();
        var sp = scope.ServiceProvider;

        sp.GetRequiredService<IEnemyService>().Should().NotBeNull();
        sp.GetRequiredService<IGearService>().Should().NotBeNull();
        sp.GetRequiredService<IOptimizationService>().Should().NotBeNull();
        sp.GetRequiredService<IGearBuilderService>().Should().NotBeNull();
        sp.GetRequiredService<PlayerState>().Should().NotBeNull();
        sp.GetRequiredService<CharacterState>().Should().NotBeNull();
        sp.GetRequiredService<IGearSwapSource>().Should().NotBeNull();
    }

    [Theory]
    [Trait("Category", "Data")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task WorkerPool_OnlyWhenRegistered_ReachesTheOptimizationService(bool withPool)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder()
            .AddInMemoryCollection(ReadDataPaths())
            .Build());
        services.AddLogging();
        services.AddSingleton(TestStaticData.Real());
        services.AddCoreDataServices();
        services.AddSharedUiServices();
        if (withPool) services.AddHillClimbWorkerPool();
        services.AddSingleton<CharacterRepository>();
        // As the WebAssembly host registers them.
        services.AddSingleton(Mock.Of<IJSRuntime>());
        services.AddSingleton<NavigationManager, TestNavigationManager>();

        // Async disposal, as the WebAssembly host does: the pool is IAsyncDisposable only.
        await using var provider = services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        await using var scope1 = provider.CreateAsyncScope();
        await using var scope2 = provider.CreateAsyncScope();

        var remote1 = RemoteOf(scope1.ServiceProvider.GetRequiredService<IOptimizationService>());
        var remote2 = RemoteOf(scope2.ServiceProvider.GetRequiredService<IOptimizationService>());
        var warmup = provider.GetRequiredService<IHillClimbWorkerWarmup>();
        if (withPool)
        {
            var pool = provider.GetRequiredService<WorkerPoolHillClimbEvaluator>();
            remote1.Should().BeSameAs(pool);
            remote2.Should().BeSameAs(pool, "the pool is one singleton for the session");
            warmup.Should().BeSameAs(pool);
        }
        else
        {
            remote1.Should().BeNull("hosts without a pool (the desktop) evaluate locally");
            warmup.Should().BeOfType<NullHillClimbWorkerWarmup>();
        }
    }

    private static IHillClimbEvaluator? RemoteOf(IOptimizationService service) =>
        (IHillClimbEvaluator?)typeof(OptimizationService)
            .GetField("_remote", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .GetValue(service);

    /// <summary>The <c>DataPaths</c> section of the WebAssembly site's appsettings.json, as configuration keys.</summary>
    private static Dictionary<string, string?> ReadDataPaths()
    {
        var path = Path.Combine(FindRepoRoot(), "FFXIGearOptimizer.UI.Wasm", "wwwroot", "appsettings.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        return doc.RootElement.GetProperty("DataPaths").EnumerateObject()
            .ToDictionary(p => $"DataPaths:{p.Name}", p => (string?)p.Value.GetString());
    }

    private static string FindRepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "FFXIGearOptimizer.sln"))) return dir.FullName;
        throw new InvalidOperationException("Repository root (FFXIGearOptimizer.sln) not found.");
    }

    private sealed class TestNavigationManager : NavigationManager
    {
        public TestNavigationManager() => Initialize("http://localhost/", "http://localhost/");
    }
}
