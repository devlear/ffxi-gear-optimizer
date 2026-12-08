using FFXIGearOptimizer.Core.Jobs.Models;
using FFXIGearOptimizer.Core.Jobs.Services;

namespace FFXIGearOptimizer.API.Endpoints;

/// <summary>
/// Extension methods for Jobs endpoints
/// </summary>
public static class JobsEndpoints
{
    /// <summary>
    /// Map all Jobs-related endpoints
    /// </summary>
    public static void MapJobsEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/jobs")
            .WithTags("Jobs");

        group.MapGetAllJobs();
    }

    /// <summary>
    /// GET /api/jobs - Get all FFXI jobs
    /// </summary>
    private static void MapGetAllJobs(this RouteGroupBuilder group)
    {
        group.MapGet("/", GetAllJobs)
            .WithName("GetAllJobs")
            .WithDescription("Get all available FFXI jobs")
            .Produces<IEnumerable<JobDto>>(StatusCodes.Status200OK);
    }

    /// <summary>
    /// Handler: Get all FFXI jobs
    /// </summary>
    private static async Task<IEnumerable<JobDto>> GetAllJobs(IJobService jobService)
    {
        return await jobService.GetAllJobsAsync();
    }
}
