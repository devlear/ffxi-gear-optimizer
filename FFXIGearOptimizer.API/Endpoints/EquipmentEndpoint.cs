using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.API.Endpoints;

public static class EquipmentEndpoint
{
    public static void MapEquipmentEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/equipment")
            .WithTags("Equipment");

        // Require both jobAbbr and slot to reduce payload size
        group.MapGet("/{jobAbbr}/{slot}", GetEquipmentForJob)
            .WithName("GetEquipmentForJob")
            .WithDescription("Get equipment available for the provided job abbreviation and slot (slot is required). Use 'All' for jobAbbr or slot to return everything for that dimension.")
            .Produces<IEnumerable<GearItem>>(StatusCodes.Status200OK);

        group.MapGet("/", GetAllEquipment)
            .WithName("GetAllEquipment")
            .WithDescription("Get all equipment")
            .Produces<IEnumerable<GearItem>>(StatusCodes.Status200OK);
    }

    private static async Task<IResult> GetEquipmentForJob(string jobAbbr, string slot, IGearService gearService)
    {
        var items = await gearService.GetEquipmentBySlot(slot);

        // Filter by job abbreviation
        if (!string.IsNullOrWhiteSpace(jobAbbr) && !string.Equals(jobAbbr, "All", StringComparison.OrdinalIgnoreCase))
        {
            items = items
                .Where(i => i.Jobs == null || i.Jobs.Count == 0
                            || i.Jobs.Any(j => string.Equals(j, "All", StringComparison.OrdinalIgnoreCase)
                                               || string.Equals(j, jobAbbr, StringComparison.OrdinalIgnoreCase)))
                .ToList();
        }

        return Results.Ok(items);
    }

    private static async Task<IResult> GetAllEquipment(IGearService gearService)
    {
        var items = await gearService.GetAllEquipment();
        return Results.Ok(items);
    }
}
