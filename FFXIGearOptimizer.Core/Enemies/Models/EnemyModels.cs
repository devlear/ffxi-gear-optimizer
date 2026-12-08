namespace FFXIGearOptimizer.Core.Enemies.Models;

/// <summary>
/// Represents a FFXI Enemy (data transfer object)
/// </summary>
public record EnemyDto
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public int Level { get; init; }
    public int Defense { get; init; }
    public int Evasion { get; init; }
    public int VIT { get; init; }
    public int AGI { get; init; }
    public int MND { get; init; }
    public int INT { get; init; }
    public int CHR { get; init; }
    public int MagicEvasion { get; init; }
    public int MagicDefense { get; init; }
    public int MagicDt { get; init; }
    public string Location { get; init; } = string.Empty;

    public EnemyDto() { }

    public EnemyDto(Enemy enemy)
    {
        Id = enemy.Id;
        Name = enemy.Name;
        Level = enemy.Level;
        Defense = enemy.Defense;
        Evasion = enemy.Evasion;
        VIT = enemy.VIT;
        AGI = enemy.AGI;
        MND = enemy.MND;
        INT = enemy.INT;
        CHR = enemy.CHR;
        MagicEvasion = enemy.MagicEvasion;
        MagicDefense = enemy.MagicDefense;
        MagicDt = enemy.MagicDt;
        Location = enemy.Location;
    }
}

/// <summary>
/// Represents a FFXI Enemy with detailed information
/// </summary>
public record Enemy : Identifiable
{
    public string Name { get; set; } = string.Empty;
    public int Level { get; set; }
    public int Defense { get; set; }
    public int Evasion { get; set; }
    public int VIT { get; set; }
    public int AGI { get; set; }
    public int MND { get; set; }
    public int INT { get; set; }
    public int CHR { get; set; }
    public int MagicEvasion { get; set; }
    public int MagicDefense { get; set; }
    public int MagicDt { get; set; }
    public string Location { get; set; } = string.Empty;
}
