using AwesomeAssertions;
using FFXIGearOptimizer.Core.Enemies.Models;
using FFXIGearOptimizer.Core.Gear.Model;
using FFXIGearOptimizer.Core.Jobs.Models;
using FFXIGearOptimizer.Core.Repositories;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace FFXIGearOptimizer.Tests.Api;

/// <summary>
/// FFXIGearOptimizer.API/appsettings.json's DataPaths previously hardcoded one
/// developer's absolute machine path (C:\Users\...). On any
/// other checkout, every JsonRepository&lt;T&gt; threw DirectoryNotFoundException,
/// which ErrorReportingRepositoryDecorator silently swallowed into an empty list -
/// so the optimizer had zero gear/job/enemy candidates in every slot and hill
/// climbing could never find an improvement. These tests load data through the
/// real WebApplicationFactory (real appsettings.json, no path override) and
/// assert it actually resolves on this machine.
/// </summary>
public class DataFileResolutionTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public DataFileResolutionTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task JobRepository_LoadsData_FromConfiguredPath()
    {
        var repo = _factory.Services.GetRequiredService<IRepository<Job>>();

        var jobs = await repo.GetAllAsync();

        jobs.Should().NotBeEmpty();
    }

    [Fact]
    public async Task WeaponRepository_LoadsData_FromConfiguredPath()
    {
        var repo = _factory.Services.GetRequiredService<IRepository<Weapon>>();

        var weapons = await repo.GetAllAsync();

        weapons.Should().NotBeEmpty();
    }

    [Fact]
    public async Task EnemyRepository_LoadsData_FromConfiguredPath()
    {
        var repo = _factory.Services.GetRequiredService<IRepository<Enemy>>();

        var enemies = await repo.GetAllAsync();

        enemies.Should().NotBeEmpty();
    }
}
