using FFXIGearOptimizer.Core.Enemies.Models;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Spells.Models;
using FFXIGearOptimizer.Core.Engine;
using System.Collections.Generic;

namespace FFXIGearOptimizer.Core.Mechanics.Models;

/// <param name="Build">The character's levels, job points and merits; null = the capped character.</param>
public record TpCalculationRequest(
    string MainJob,
    string SubJob,
    Dictionary<string, GearItem> Equipment,
    BuffState? Buffs = null,
    BuildInputs? Build = null
);

/// <summary>
/// TP per landed melee hit and the hits to 1000 TP (engine spec 06). 0 and 0 with <see cref="Status"/> not Ok and the
/// <see cref="Reason"/> when the engine could not compute it.
/// </summary>
public record TpCalculationResult(
    int TpPerHit,
    int HitsTo1000
)
{
    public CalculationStatus Status { get; init; } = CalculationStatus.Ok;
    public string? Reason { get; init; }
    public IReadOnlyList<EngineWarning> Warnings { get; init; } = [];
}

/// <summary>
/// The expected seconds of melee auto-attacks from 0 TP to a target TP against the selected enemy (engine spec 06). When
/// <see cref="Status"/> is not Ok <see cref="Seconds"/> has no meaning and <see cref="Reason"/> says why.
/// </summary>
public sealed record TimeToTpResult(double Seconds)
{
    public CalculationStatus Status { get; init; } = CalculationStatus.Ok;
    public string? Reason { get; init; }
    public IReadOnlyList<EngineWarning> Warnings { get; init; } = [];
}

/// <summary>
/// Why a calculation has (or has no) result. Every status but <see cref="Ok"/> comes with a reason to show instead of a 0:
/// the engine's own statuses (weapon skill and spell), or <see cref="InvalidInput"/> for app inputs the engine cannot take
/// (an unknown job, a bad enemy, TP outside 1000–3000).
/// </summary>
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

/// <summary>
/// A weapon skill's expected damage (engine specs 04 and 05) and its breakdown. When <see cref="Status"/> is not Ok the
/// damage is 0 and <see cref="Reason"/> says why (show it instead of 0). <see cref="Warnings"/> lists what the engine could
/// not take from the request (gear it does not know, buffs it does not compute, ...).
/// </summary>
public record WsCalculationResult(
    double Damage,
    Dictionary<string, object> Breakdown
)
{
    public CalculationStatus Status { get; init; } = CalculationStatus.Ok;
    public string? Reason { get; init; }
    public double TpReturn { get; init; }
    public IReadOnlyList<EngineWarning> Warnings { get; init; } = [];
}

/// <summary>One cast of <paramref name="Spell"/> on <paramref name="Enemy"/>, as a magic burst when <paramref name="MagicBurst"/>.</summary>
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

/// <summary>
/// One cast's expected damage on one target (engine spec 08). <see cref="Breakdown"/> holds the intermediate values
/// ("D", "MagicAccuracy", "MagicEvasion", "HitRate", ...). When <see cref="Status"/> is not Ok the damage is 0 and
/// <see cref="Reason"/> says why.
/// </summary>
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
