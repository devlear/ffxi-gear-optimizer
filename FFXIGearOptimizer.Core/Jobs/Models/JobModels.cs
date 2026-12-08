namespace FFXIGearOptimizer.Core.Jobs.Models;

/// <summary>
/// Represents a FFXI Job class
/// </summary>
public record JobDto(Job job)
{
    public int Id { get; init; } = job.Id;
    public string Name { get; init; } = job.Name;
    public string Abbreviation { get; init; } = job.Abbr;
}

/// <summary>
/// Represents a FFXI Job with detailed information
/// </summary>
public record Job : Identifiable
{
    public string Name { get; set; } = string.Empty;
    public string Abbr { get; set; } = string.Empty;
}

/// <summary>
/// Represents a specific instance of a job trait at a certain level
/// </summary>
public record JobTrait
{
    public string Name { get; init; } = string.Empty;
    public int Level { get; init; }
    public int Value { get; init; }
}

/// <summary>
/// Represents a base skill value for a job
/// </summary>
public record JobSkill
{
    public string Name { get; init; } = string.Empty;
    public int Value { get; init; }
}

/// <summary>
/// Represents a Job Point gift
/// </summary>
public record JobGift
{
    public int RequiredJP { get; init; }
    public string Description { get; init; } = string.Empty;
}
