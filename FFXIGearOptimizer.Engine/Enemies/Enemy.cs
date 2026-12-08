namespace FFXIGearOptimizer.Engine.Enemies;

/// <summary>An enemy's base stats before debuffs (spec 03, 2.1). Validated by <see cref="EnemyCalculator.Apply"/>.</summary>
/// <param name="MagicDefense">Magic Defense Bonus (MDB); 0 for an ordinary enemy, may be negative down to -50.</param>
public sealed record Enemy(
    string Name,
    int Level,
    int Defense,
    int Evasion,
    int Vit,
    int Agi,
    int Int,
    int Mnd,
    int Chr,
    int MagicEvasion,
    int MagicDefense,
    int MagicDamageTakenPercent);
