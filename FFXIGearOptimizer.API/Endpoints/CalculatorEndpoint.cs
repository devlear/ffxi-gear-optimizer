using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Models;

namespace FFXIGearOptimizer.API.Endpoints;

public static class CalculatorEndpoint
{
    public static void MapCalculatorEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/calculator")
            .WithTags("Calculator");

        group.MapPost("/tp", CalculateTp)
            .WithName("CalculateTp")
            .WithDescription("Calculate TP per hit based on player equipment")
            .Produces<TpCalculationResult>(StatusCodes.Status200OK);

        group.MapPost("/ws", CalculateWs)
            .WithName("CalculateWs")
            .WithDescription("Calculate Weapon Skill damage based on player equipment and enemy")
            .Produces<WsCalculationResult>(StatusCodes.Status200OK);
    }

    private static async Task<IResult> CalculateTp(TpCalculationRequest request, ICalculatorService calculatorService)
    {
        var result = await calculatorService.CalculateTpAsync(request);
        return Results.Ok(result);
    }

    private static async Task<IResult> CalculateWs(WsCalculationRequest request, ICalculatorService calculatorService)
    {
        var result = await calculatorService.CalculateWsAsync(request);
        return Results.Ok(result);
    }
}
