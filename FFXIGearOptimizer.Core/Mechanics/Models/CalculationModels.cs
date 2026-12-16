using FFXIGearOptimizer.Core.Enemies.Models;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Spells.Models;
using FFXIGearOptimizer.Core.Engine;
using System.Collections.Generic;

namespace FFXIGearOptimizer.Core.Mechanics.Models;

public record TpCalculationRequest(
    string MainJob,
    string SubJob,
    Dictionary<string, GearItem> Equipment,
    BuffState? Buffs = null,
    BuildInputs? Build = null
);

public record TpCalculationResult(
    int TpPerHit,
    int HitsTo1000
)
{
    public CalculationStatus Status { get; init; } = CalculationStatus.Ok;
    public string? Reason { get; init; }
    public IReadOnlyList<EngineWarning> Warnings { get; init; } = [];
}

public sealed record TimeToTpResult(double Seconds)
{
    public CalculationStatus Status { get; init; } = CalculationStatus.Ok;
    public string? Reason { get; init; }
    public IReadOnlyList<EngineWarning> Warnings { get; init; } = [];
}

public enum CalculationStatus { Ok, NoDamage, NotPhysical, MissingData, Unsupported, WeaponMismatch, InvalidInput }

public record WsCalculationRequest(
    string MainJob,
    string SubJob,
    Dictionary<string, GearItem> Equipment,
    EnemyDto Enemy,
    string WsName,
    int Tp,
    BuffState? Buffs = null,
    DebuffState? Debuffs = null,
    BuildInputs? Build = null
);

public record WsCalculationResult(
    double Damage,
    Dictionary<string, object> Breakdown
)
{
    public CalculationStatus Status { get; init; } = CalculationStatus.Ok;
    public string? Reason { get; init; }
    public double TpReturn { get; init; }
    public bool AttackCapped { get; init; }
    public IReadOnlyList<EngineWarning> Warnings { get; init; } = [];
}

public record SpellCalculationRequest(
    string MainJob,
    string SubJob,
    Dictionary<string, GearItem> Equipment,
    EnemyDto Enemy,
    Spell Spell,
    bool MagicBurst,
    BuffState? Buffs = null,
    DebuffState? Debuffs = null,
    BuildInputs? Build = null
);

public record SpellCalculationResult(
    double Damage,
    double TpReturn,
    IReadOnlyDictionary<string, double> Breakdown
)
{
    public CalculationStatus Status { get; init; } = CalculationStatus.Ok;
    public string? Reason { get; init; }
    public IReadOnlyList<EngineWarning> Warnings { get; init; } = [];
}
