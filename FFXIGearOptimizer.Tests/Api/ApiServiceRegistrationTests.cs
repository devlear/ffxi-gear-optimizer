using AwesomeAssertions;
using FFXIGearOptimizer.Core.Enemies.Services;
using FFXIGearOptimizer.Core.Gear.Model;
using FFXIGearOptimizer.Core.Jobs.Services;
using FFXIGearOptimizer.Core.Repositories;
using FFXIGearOptimizer.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace FFXIGearOptimizer.Tests.Api;

/// <summary>
/// Guards the API's DI composition: AddCoreServices() must be the single
/// source of truth. Re-registering repositories in Program.cs bypasses the
/// caching/error-reporting decorators; re-registering services flips lifetimes.
/// These tests resolve services directly from the factory's container —
/// no HTTP client is needed because only composition is under test.
/// </summary>
public class ApiServiceRegistrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public ApiServiceRegistrationTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public void WeaponRepository_ResolvesWithDecoratorsApplied()
    {
        var repo = _factory.Services.GetRequiredService<IRepository<Weapon>>();

        repo.Should().BeOfType<ErrorReportingRepositoryDecorator<Weapon>>();
    }

    [Fact]
    public void JobService_IsSingletonAcrossScopes()
    {
        using var scope1 = _factory.Services.CreateScope();
        using var scope2 = _factory.Services.CreateScope();

        var first = scope1.ServiceProvider.GetRequiredService<IJobService>();
        var second = scope2.ServiceProvider.GetRequiredService<IJobService>();

        first.Should().BeSameAs(second);
    }

    [Fact]
    public void EnemyService_IsRegisteredByCoreServices()
    {
        // IEnemyService was once registered only in the API host; if it ever
        // drops out of AddCoreServices() again, endpoint parameter inference
        // would break at startup.
        var service = _factory.Services.GetRequiredService<IEnemyService>();

        service.Should().NotBeNull();
    }
}
