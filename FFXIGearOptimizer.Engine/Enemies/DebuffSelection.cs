namespace FFXIGearOptimizer.Engine.Enemies;

/// <summary>
/// What is on the enemy (spec 03, 7.3): one slot per non-stacking family. Immutable; build with object initializers.
/// Validated by <see cref="EnemyCalculator.Apply"/>.
/// </summary>
public sealed class DebuffSelection
{
    /// <summary>No debuffs.</summary>
    public static DebuffSelection None { get; } = new();

    // Defense
    public DiaTier Dia { get; init; }
    /// <summary>Corsair Light Shot on Dia (+28/1024, once). No effect without Dia.</summary>
    public bool LightShot { get; init; }
    /// <summary>Box Step level, 0–10.</summary>
    public int SluggishDazeLevel { get; init; }
    public DefenseDownEffect DefenseDown { get; init; }
    /// <summary>Percent 0–100; required iff <see cref="DefenseDown"/> is Custom.</summary>
    public decimal? DefenseDownCustomPercent { get; init; }
    /// <summary>0–5; only with Angon. Angon = 20% + this.</summary>
    public int AngonMeritBonus { get; init; }
    public GeomancyDebuff? Frailty { get; init; }

    // Evasion
    public EvasionDownEffect EvasionDown { get; init; }
    /// <summary>Optional override for Distract I–III and Feint, required for Custom, null otherwise.</summary>
    public int? EvasionDownPotency { get; init; }
    public GeomancyDebuff? Torpor { get; init; }
    /// <summary>Quickstep level, 0–10.</summary>
    public int LethargicDazeLevel { get; init; }

    // Magic evasion
    /// <summary>Stutter Step level, 0–10.</summary>
    public int WeakenedDazeLevel { get; init; }
    public FrazzleTier Frazzle { get; init; }
    /// <summary>Optional override; null when <see cref="Frazzle"/> is None.</summary>
    public int? FrazzlePotency { get; init; }
    public GeomancyDebuff? Languor { get; init; }

    // Magic defense
    public MagicDefenseDownEffect MagicDefenseDown { get; init; }
    /// <summary>Required (≥ 0) iff <see cref="MagicDefenseDown"/> is Custom.</summary>
    public int? MagicDefenseDownCustom { get; init; }
    public GeomancyDebuff? Malaise { get; init; }
}
