using AwesomeAssertions;
using FFXIGearOptimizer.Core.Data.UserData;
using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.Core.Services;
using FFXIGearOptimizer.Core.Settings;
using FFXIGearOptimizer.Core.Data;
using FFXIGearOptimizer.Data;
using FFXIGearOptimizer.UI.Shared.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Moq;

namespace FFXIGearOptimizer.Tests.Data.UserData;

public class UserDataConsumerTests
{
    [Fact]
    public async Task ProfileService_SavesUnderProfilesKey_AndLoadsBack()
    {
        var store = new InMemoryUserDataStore();
        var service = new ProfileService(store);
        var state = new PlayerState(TestStaticData.JobData()) { MainJob = "sam", MeritSTR = 7 };

        await service.SaveProfileAsync("Main", state);

        (await store.ListKeysAsync("profiles/")).Should().BeEquivalentTo(["profiles/Main"]);
        (await service.GetAvailableProfilesAsync()).Should().BeEquivalentTo(["Main"]);

        var target = new PlayerState(TestStaticData.JobData());
        await service.LoadProfileAsync("Main", target);
        target.MainJob.Should().Be("sam");
        target.MeritSTR.Should().Be(7);
    }

    [Fact]
    public async Task ProfileService_LoadMissing_LeavesStateUnchanged()
    {
        var service = new ProfileService(new InMemoryUserDataStore());
        var target = new PlayerState(TestStaticData.JobData()) { MeritSTR = 3 };

        await service.LoadProfileAsync("nope", target);

        target.MeritSTR.Should().Be(3);
    }

    [Fact]
    public async Task AppSettingsService_UsesSettingsKey_AndKeepsFormat()
    {
        var store = new InMemoryUserDataStore();
        await store.SetAsync("settings", "{\"GearSwapFolder\":\"C:/gs\"}");
        var service = new AppSettingsService(store);

        (await service.GetGearSwapFolderAsync()).Should().Be("C:/gs");

        await service.SetGearSwapFolderAsync("D:/other");
        (await store.GetAsync("settings")).Should().Contain("\"GearSwapFolder\": \"D:/other\"");
        (await new AppSettingsService(store).GetGearSwapFolderAsync()).Should().Be("D:/other");
    }

    [Fact]
    public async Task AppSettingsService_CorruptDocument_ReturnsNull()
    {
        var store = new InMemoryUserDataStore();
        await store.SetAsync("settings", "not json");

        (await new AppSettingsService(store).GetGearSwapFolderAsync()).Should().BeNull();
    }

    [Fact]
    public void AddCoreDataServices_DefaultsToInMemory_AndFileStoreReplacesIt()
    {
        var services = new ServiceCollection();
        services.AddCoreDataServices();
        services.Single(d => d.ServiceType == typeof(IUserDataStore)).ImplementationType
            .Should().Be(typeof(InMemoryUserDataStore));

        var root = Path.Combine(Path.GetTempPath(), $"ffxigo-reg-{Guid.NewGuid():N}");
        services.AddFileUserDataStore(root);

        services.Where(d => d.ServiceType == typeof(IUserDataStore)).Should().ContainSingle();
        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<IUserDataStore>().Should().BeOfType<FileUserDataStore>()
            .Which.Root.Should().Be(Path.GetFullPath(root));
    }

    [Fact]
    public async Task WebStyleComposition_GivesEachCircuitItsOwnStoreAndRepository()
    {
        // As the browser host (UI.Wasm) registers them: the browser store and the repository are per circuit (scoped).
        var services = new ServiceCollection();
        services.AddScoped(_ => Mock.Of<IJSRuntime>());
        services.AddScoped<IUserDataStore, BrowserUserDataStore>();
        services.AddScoped<CharacterRepository>();
        // The browser store is IAsyncDisposable only (it disposes a JS module), as Blazor circuits dispose scopes.
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

        await using var a = provider.CreateAsyncScope();
        await using var b = provider.CreateAsyncScope();
        a.ServiceProvider.GetRequiredService<CharacterRepository>()
            .Should().NotBeSameAs(b.ServiceProvider.GetRequiredService<CharacterRepository>());
        a.ServiceProvider.GetRequiredService<IUserDataStore>().Should().BeOfType<BrowserUserDataStore>();
    }
}
