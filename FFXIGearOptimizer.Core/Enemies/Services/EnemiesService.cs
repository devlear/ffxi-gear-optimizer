using FFXIGearOptimizer.Core.Enemies.Models;
using FFXIGearOptimizer.Core.Repositories;

namespace FFXIGearOptimizer.Core.Enemies.Services;

public interface IEnemyService
{
    Task<IEnumerable<EnemyDto>> GetAllEnemiesAsync();
}

public class EnemyService : IEnemyService
{
    private IRepository<Enemy> _enemyRepository;
    public EnemyService(IRepository<Enemy> enemyRepository)
    {
        _enemyRepository = enemyRepository;
    }

    public async Task<IEnumerable<EnemyDto>> GetAllEnemiesAsync()
    {
        var enemies = await _enemyRepository.GetAllAsync();
        return enemies.Select(e => new EnemyDto(e));
    }
}
