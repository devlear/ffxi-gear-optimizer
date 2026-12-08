using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Models;
using Microsoft.AspNetCore.Mvc;

namespace FFXIGearOptimizer.API.Endpoints;

public static class OptimizationEndpoint
{
    public static void MapOptimizationEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/optimization").WithTags("Optimization");

        group.MapPost("/run", async ([FromBody] OptimizationRequest request, IOptimizationService optimizationService) =>
        {
            var result = await optimizationService.OptimizeAsync(request);
            return Results.Ok(result);
        });
    }
}
