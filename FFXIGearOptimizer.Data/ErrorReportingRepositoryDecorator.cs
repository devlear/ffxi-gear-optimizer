using FFXIGearOptimizer.Core.Repositories;
using Microsoft.Extensions.Logging;

public class ErrorReportingRepositoryDecorator<T> : IRepository<T> where T : class
{
    private readonly IRepository<T> _innerRepository;
    private readonly ILogger<ErrorReportingRepositoryDecorator<T>> _logger;

    public ErrorReportingRepositoryDecorator(
        IRepository<T> innerRepository,
        ILogger<ErrorReportingRepositoryDecorator<T>> logger)
    {
        _innerRepository = innerRepository;
        _logger = logger;
    }

    public async Task<IEnumerable<T>> GetAllAsync()
    {
        try
        {
            return await _innerRepository.GetAllAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Critical error loading data for {Type}", typeof(T).Name);
            return new List<T>();
        }
    }

    public async Task<T?> GetByIdAsync(int id)
    {
        try
        {
            return await _innerRepository.GetByIdAsync(id);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving {Type} with ID {Id}", typeof(T).Name, id);
            return null;
        }
    }
}