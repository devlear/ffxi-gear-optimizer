namespace FFXIGearOptimizer.Engine.Enemies;

/// <summary>An enemy's stats after debuffs (spec 03, 7.4).</summary>
public sealed class EnemyStats
{
    internal EnemyStats(Enemy @base, int defense, int evasion, int magicEvasion, int magicDefense,
        decimal defenseDownTotal, int evasionDownTotal, int magicEvasionDownTotal, int magicDefenseDownTotal)
    {
        Base = @base;
        Defense = defense;
        Evasion = evasion;
        MagicEvasion = magicEvasion;
        MagicDefense = magicDefense;
        DefenseDownTotal = defenseDownTotal;
        EvasionDownTotal = evasionDownTotal;
        MagicEvasionDownTotal = magicEvasionDownTotal;
        MagicDefenseDownTotal = magicDefenseDownTotal;
    }

    public Enemy Base { get; }
    public string Name => Base.Name;
    public int Level => Base.Level;
    public int Defense { get; }
    public int Evasion { get; }
    public int Vit => Base.Vit;
    public int Agi => Base.Agi;
    public int Int => Base.Int;
    public int Mnd => Base.Mnd;
    public int Chr => Base.Chr;
    public int MagicEvasion { get; }
    /// <summary>Magic Defense Bonus after debuffs; never below -50.</summary>
    public int MagicDefense { get; }
    public int MagicDamageTakenPercent => Base.MagicDamageTakenPercent;

    /// <summary>Total defense down as a fraction, unclamped (e.g. 0.23046875).</summary>
    public decimal DefenseDownTotal { get; }
    /// <summary>Total evasion down in points, unclamped.</summary>
    public int EvasionDownTotal { get; }
    /// <summary>Total magic evasion down in points, unclamped.</summary>
    public int MagicEvasionDownTotal { get; }
    /// <summary>Total MDB down in points, unclamped.</summary>
    public int MagicDefenseDownTotal { get; }
}
