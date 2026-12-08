// FFXIGearOptimizer.Core/Data/GearSetDefinitionRepository.cs
using FFXIGearOptimizer.Core.Data.StaticData;
using FFXIGearOptimizer.Core.GearSets;
using System.Text.Json;

namespace FFXIGearOptimizer.Core.Data;

public class GearSetDefinitionRepository
{
    private readonly StaticDataStore _store;
    private List<GearSetDefinition>? _cache;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private static readonly JsonSerializerOptions _options = new() { PropertyNameCaseInsensitive = true };

    public GearSetDefinitionRepository(StaticDataStore store)
    {
        _store = store;
    }

    public async Task<List<GearSetDefinition>> GetAllAsync()
    {
        if (_cache != null) return _cache;
        await _lock.WaitAsync();
        try
        {
            if (_cache != null) return _cache;  // double-check after acquiring lock
            var json = _store.GetText("static/gear-sets.json");
            _cache = JsonSerializer.Deserialize<List<GearSetDefinition>>(json, _options) ?? new List<GearSetDefinition>();
            return _cache;
        }
        finally
        {
            _lock.Release();
        }
    }
}
