using FFXIGearOptimizer.Core.Builder;
using Microsoft.AspNetCore.Mvc;

namespace FFXIGearOptimizer.API.Endpoints;

public static class BuilderEndpoint
{
    public static void MapBuilderEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/builder").WithTags("Builder");

        group.MapPost("/run", async ([FromBody] BuilderRequest request, IGearBuilderService builder, HttpContext http) =>
        {
            try
            {
                var result = await builder.BuildAsync(WithApiBudget(request), ct: http.RequestAborted);
                return Results.Ok(result);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(ex.Message);
            }
        });

        group.MapGet("/stats", () => Results.Ok(BuilderStatCatalog.All));
    }

    /// <summary>
    /// Over HTTP a missing budget means the maximum (60 s), never unlimited: an unlimited run would let one
    /// caller hold every core until the search completes. A set budget is passed through (the engine clamps it).
    /// </summary>
    internal static BuilderRequest WithApiBudget(BuilderRequest request) =>
        request.TimeBudgetMs is null ? request with { TimeBudgetMs = BuilderRequest.MaxTimeBudgetMs } : request;
}
