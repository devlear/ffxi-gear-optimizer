using FFXIGearOptimizer.Core.Jobs.Models;
using FFXIGearOptimizer.Core.Repositories;

namespace FFXIGearOptimizer.Core.Jobs.Services;

/// <summary>
/// Service for managing FFXI Jobs
/// </summary>
public interface IJobService
{
    /// <summary>
    /// Get all available jobs
    /// </summary>
    Task<IEnumerable<JobDto>> GetAllJobsAsync();
}

/// <summary>
/// Default implementation of IJobService
/// </summary>
public class JobService : IJobService
{
    private readonly IRepository<Job> _jobRepository;

    public JobService(IRepository<Job> jobRepository)
    {
        _jobRepository = jobRepository;
    }

    public async Task<IEnumerable<JobDto>> GetAllJobsAsync()
    {
        var jobs = await _jobRepository.GetAllAsync();
        return jobs.Select(j => new JobDto(j));
    }
}
