using FFXIGearOptimizer.Core.Repositories;

public class IdentifiableRepositoryDecorator<T> : IRepository<T> where T : class, IIdentifiable
{
    private readonly IRepository<T> _innerRepository;

    public IdentifiableRepositoryDecorator(IRepository<T> innerRepository)
    {
        _innerRepository = innerRepository;
    }

    public async Task<IEnumerable<T>> GetAllAsync()
    {
        var data = (await _innerRepository.GetAllAsync()).ToList();

        for (int i = 0; i < data.Count; i++)
        {
            data[i].Id = i + 1;
        }

        return data;
    }

    public async Task<T?> GetByIdAsync(int id)
    {
        var data = await GetAllAsync();
        return data.FirstOrDefault(i => i.Id == id);
    }
}