using FFXIGearOptimizer.Core.Data.StaticData;
using FFXIGearOptimizer.Core.Jobs.Models;
using System.Text.Json;

namespace FFXIGearOptimizer.Core.Jobs.Services;

public interface ISkillService
{
    Task<IEnumerable<JobSkill>> GetJobSkillsAsync(string jobAbbr);
    Task<int> GetSkillValueAsync(string jobAbbr, string skillName);
    IEnumerable<JobSkill> GetJobSkills(string jobAbbr);
    int GetSkillValue(string jobAbbr, string skillName);
}

public class SkillService : ISkillService
{
    private const string DataFile = "data/job_skills.json";

    // Per instance: tests build services over different stores, so a shared cache would leak between them.
    private readonly Lazy<Dictionary<string, Dictionary<string, int>>> _skillsData;

    public SkillService(StaticDataStore store)
    {
        // PublicationOnly: a read before the store has loaded throws without caching the exception.
        _skillsData = new(() => Parse(store.GetText(DataFile)), LazyThreadSafetyMode.PublicationOnly);
    }

    private static Dictionary<string, Dictionary<string, int>> Parse(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, int>>>(json) ?? new();
        }
        catch (JsonException)
        {
            return new();
        }
    }

    public IEnumerable<JobSkill> GetJobSkills(string jobAbbr)
    {
        var normalizedJob = jobAbbr.ToLowerInvariant();
        if (_skillsData.Value.TryGetValue(normalizedJob, out var skills))
        {
            return skills.Select(s => new JobSkill { Name = s.Key, Value = s.Value });
        }

        return Enumerable.Empty<JobSkill>();
    }

    public int GetSkillValue(string jobAbbr, string skillName)
    {
        var normalizedJob = jobAbbr.ToLowerInvariant();
        if (_skillsData.Value.TryGetValue(normalizedJob, out var skills))
        {
            if (skills.TryGetValue(skillName, out var value))
            {
                return value;
            }
        }

        return 0;
    }

    public Task<IEnumerable<JobSkill>> GetJobSkillsAsync(string jobAbbr) => Task.FromResult(GetJobSkills(jobAbbr));

    public Task<int> GetSkillValueAsync(string jobAbbr, string skillName) => Task.FromResult(GetSkillValue(jobAbbr, skillName));
}
