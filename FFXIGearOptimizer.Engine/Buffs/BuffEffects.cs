namespace FFXIGearOptimizer.Engine.Buffs;

/// <summary>A food percentage: <c>X += min(floor(B × Pct / 100), Cap)</c> (§5 step 5). A null cap is no cap.</summary>
public sealed record FoodPercent(BuffStat Stat, decimal Pct, int? Cap);

/// <summary>Hasso's share of the totals, so spec 01 can drop it when the main weapon is not two-handed.</summary>
public readonly record struct HassoContribution(int Str, int Accuracy, int JobAbilityHaste1024);

/// <summary>
/// Resolved buff effects (spec 02 §7) that <see cref="StatCalculator"/> applies. Haste is in 1024ths and is reported
/// raw per category (§4 item 10 erratum, spec 01 E7); the caps are applied by <see cref="StatCalculator"/>.
/// </summary>
public sealed record BuffEffects
{
    private static readonly IReadOnlyDictionary<BuffStat, decimal> NoFlat = new Dictionary<BuffStat, decimal>();
    private static readonly IReadOnlyDictionary<BuffStat, decimal> NoPercent = new Dictionary<BuffStat, decimal>();

    public static BuffEffects None { get; } = new();

    /// <summary>
    /// Flat additions (steps 1, 3 and 6), already summed. Includes Hasso's (see <see cref="Hasso"/>). Values are exact and may
    /// carry decimals where BG Wiki gives a fraction (erratum B7, e.g. Focus's critical hit rate at level 53 = 10.8).
    /// </summary>
    public IReadOnlyDictionary<BuffStat, decimal> Flat { get; init; } = NoFlat;

    /// <summary>Step 4 ΣPct per stat as an exact fraction (0.25 = 25%).</summary>
    public IReadOnlyDictionary<BuffStat, decimal> Percent { get; init; } = NoPercent;

    public IReadOnlyList<FoodPercent> FoodPercents { get; init; } = [];

    /// <summary>1, or 0.85 with Velocity Shot.</summary>
    public decimal MeleeAttackMultiplier { get; init; } = 1m;

    /// <summary>1, or 1.15 with Velocity Shot.</summary>
    public decimal RangedAttackMultiplier { get; init; } = 1m;

    /// <summary>Magic haste in 1024ths, raw (spec 01 caps it at 448).</summary>
    public int MagicHaste1024 { get; init; }

    /// <summary>Job-ability haste in 1024ths, raw (spec 01 caps it at 256). Includes Hasso's.</summary>
    public int JobAbilityHaste1024 { get; init; }

    /// <summary>Blitzer's Roll delay reduction in percent, capped at 15.</summary>
    public int MeleeDelayReductionPct { get; init; }

    /// <summary>Mighty Strikes.</summary>
    public bool AllMeleeHitsCritical { get; init; }

    /// <summary>Saber Dance: the Double Attack job trait is removed (gear Double Attack still counts).</summary>
    public bool SuppressDoubleAttackTrait { get; init; }

    /// <summary>True when Hasso is selected; spec 01 drops <see cref="Hasso"/> if the main weapon is not two-handed.</summary>
    public bool HassoRequiresTwoHanded { get; init; }

    /// <summary>Hasso's part of <see cref="Flat"/> (STR, AccuracyFlat) and <see cref="JobAbilityHaste1024"/>.</summary>
    public HassoContribution Hasso { get; init; }

    internal decimal FlatOf(BuffStat stat) => Flat.TryGetValue(stat, out var v) ? v : 0m;

    internal double FlatD(BuffStat stat) => Flat.TryGetValue(stat, out var v) ? (double)v : 0;

    internal decimal PercentOf(BuffStat stat) => Percent.TryGetValue(stat, out var v) ? v : 0m;
}

/// <summary>§5 steps 3–5 for one stat.</summary>
public static class BuffMath
{
    /// <summary>
    /// B = x0 + flat; X = floor(max(0, B × (1 + pct))); X = floor(X × multiplier); X += Σ min(floor(B × food.Pct / 100), food.Cap).
    /// </summary>
    public static int ApplyToStat(int x0, int flat, decimal pct, decimal multiplier, IEnumerable<FoodPercent> food)
    {
        ArgumentNullException.ThrowIfNull(food);
        int b = x0 + flat;
        int x = Scale(b, pct, multiplier);
        foreach (var f in food) x += FoodBonus(b, f);
        return x;
    }

    internal static int Scale(int b, decimal pct, decimal multiplier)
    {
        decimal factor = 1m + pct;
        if (factor < 0) factor = 0;
        int x = (int)Math.Floor(b * factor);
        if (multiplier != 1m) x = (int)Math.Floor(x * multiplier);
        return x;
    }

    internal static int FoodBonus(int b, FoodPercent f)
    {
        int add = (int)Math.Floor(b * f.Pct / 100m);
        return f.Cap is { } cap ? Math.Min(add, cap) : add;
    }
}
