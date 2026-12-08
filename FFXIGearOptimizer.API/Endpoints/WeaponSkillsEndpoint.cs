using FFXIGearOptimizer.Core.WeaponSkills.Interfaces;

namespace FFXIGearOptimizer.API.Endpoints;

public static class WeaponSkillsEndpoint
{
    public static void MapWeaponSkillsEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/weaponskills").WithTags("WeaponSkills");

        group.MapGet("/", async (IWeaponSkillService wsService) =>
        {
            return Results.Ok(await wsService.GetWeaponSkillsAsync());
        });

        group.MapGet("/{name}", async (string name, IWeaponSkillService wsService) =>
        {
            var ws = await wsService.GetWeaponSkillAsync(name);
            return ws is not null ? Results.Ok(ws) : Results.NotFound();
        });
    }
}
