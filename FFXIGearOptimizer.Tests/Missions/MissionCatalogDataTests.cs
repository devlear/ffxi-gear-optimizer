using AwesomeAssertions;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Missions;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.Gear.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace FFXIGearOptimizer.Tests.Missions;

/// <summary>The mission catalog's reward items against the real gear data.</summary>
public class MissionCatalogDataTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task EveryRewardItem_ExistsInTheGearData()
    {
        var gear = await factory.Services.GetRequiredService<IGearService>().GetAllEquipment();
        var names = gear.Select(i => SetBonusCatalog.BaseName(i.Name)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missing = MissionCatalog.Groups.SelectMany(g => g.Items).Select(i => i.Name).Where(n => !names.Contains(n)).ToList();
        missing.Should().BeEmpty();
    }

    [Fact]
    public async Task EveryOdysseyFamily_MatchesSomeGear()
    {
        var gear = await factory.Services.GetRequiredService<IGearService>().GetAllEquipment();
        var matched = gear.Select(i => OdysseyCatalog.TryGetRank(i, out var f, out _) ? f : null).Where(f => f != null).ToHashSet();
        OdysseyCatalog.Families.Where(f => !matched.Contains(f)).Should().BeEmpty();
    }
}
