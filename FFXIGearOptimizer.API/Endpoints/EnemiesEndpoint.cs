using FFXIGearOptimizer.Core.Enemies.Models;
using FFXIGearOptimizer.Core.Enemies.Services;

namespace FFXIGearOptimizer.API.Endpoints;

public static class EnemiesEndpoint
{
    public static void MapEnemiesEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/enemies")
            .WithTags("Enemies");

        group.MapGetAllEnemies();
    }

    private static void MapGetAllEnemies(this RouteGroupBuilder group)
    {
        group.MapGet("/", GetAllEnemies)
            .WithName("GetAllEnemies")
            .WithDescription("Get all available FFXI enemies")
            .Produces<IEnumerable<EnemyDto>>(StatusCodes.Status200OK);
    }

    private static async Task<IEnumerable<EnemyDto>> GetAllEnemies(IEnemyService enemyService)
    {
        return await enemyService.GetAllEnemiesAsync();
    }
}
