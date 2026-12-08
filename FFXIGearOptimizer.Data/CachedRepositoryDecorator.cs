using FFXIGearOptimizer.Core.Repositories;

public class CachedRepositoryDecorator<T> : IRepository<T> where T : class, IIdentifiable
{
    private readonly IRepository<T> _innerRepository;
    private List<T>? _cache;

    public CachedRepositoryDecorator(IRepository<T> innerRepository)
    {
        _innerRepository = innerRepository;
    }

    public async Task<IEnumerable<T>> GetAllAsync()
    {
        if (_cache != null)
            return _cache;

        _cache = (await _innerRepository.GetAllAsync()).ToList();
        return _cache;
    }

    public async Task<T?> GetByIdAsync(int id)
    {
        var data = await GetAllAsync();
        return data.FirstOrDefault(i => i.Id == id);
    }
}