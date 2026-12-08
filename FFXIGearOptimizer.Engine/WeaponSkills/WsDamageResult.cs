using FFXIGearOptimizer.Engine.Buffs;

namespace FFXIGearOptimizer.Engine.WeaponSkills;

/// <summary>Non-fatal notes on a magical or hybrid WS result (spec 05 §3.1).</summary>
public enum WsWarning
{
    /// <summary>dSTAT applied without a cap (the page shows "?" or "N/A").</summary>
    DStatCapUnknown,
    /// <summary>A hybrid WS has a dSTAT in the data; it is not applied (§3.18).</summary>
    HybridDStatIgnored,
    /// <summary>Gear has <c>Elemental WS Damage%</c>, which no rule applies.</summary>
    ElementalWsDamageIgnored,
}

/// <summary>
/// The expected damage of one magical or hybrid WS (spec 05 §6.3). <see cref="ExpectedDamage"/> is 0 and
/// <see cref="Breakdown"/> null unless <see cref="Status"/> is <see cref="WsStatus.Ok"/>.
/// </summary>
/// <param name="Reason">Why the status is not Ok ("kind", "ftp", "element", "WeaponLevel", …); null when Ok.</param>
/// <param name="PhysicalPart">Hybrid: the given physical expected damage; magical: 0.</param>
/// <param name="MagicalPart">Magical: = ExpectedDamage; hybrid: FirstHitRate × E[magical chain].</param>
public sealed record WsDamageResult(WsStatus Status, string? Reason, decimal ExpectedDamage,
    decimal PhysicalPart, decimal MagicalPart, IReadOnlyList<WsWarning> Warnings, MagicalWsBreakdown? Breakdown)
{
    /// <summary>
    /// Erratum G7: expected TP returned. Magical: one landed first hit (spec 04 §4.12 rule from <see cref="WsCaster.TpDelay"/>
    /// and <see cref="WsCaster.StoreTp"/>) × the magic hit rate. Hybrid: the physical part's
    /// <see cref="HybridPhysicalPart.ExpectedTpReturn"/> only. 0 unless Ok.
    /// </summary>
    public decimal ExpectedTpReturn { get; init; }
}

/// <summary>
/// The intermediate values of a magical WS (spec 05 §6.3). For a hybrid WS, <see cref="EffectiveTp"/>, <see cref="Ftp"/>,
/// <see cref="BaseValue"/>, <see cref="Wsc"/>, <see cref="DStat"/> and <see cref="MagicDamage"/> are 0.
/// </summary>
/// <param name="Ftp">fTP′: the interpolated fTP plus gear fTP.</param>
/// <param name="MagicEvasion">Enemy magic evasion after the resistance-rank multiplier.</param>
/// <param name="HitRate">Magic hit rate as a fraction (0.05…0.95).</param>
public sealed record MagicalWsBreakdown(int EffectiveTp, decimal Ftp, int BaseValue, int Wsc, int DStat,
    int MagicDamage, int D0, int MagicAccuracy, int MagicEvasion, decimal HitRate, IReadOnlyList<WsScenario> Scenarios);

/// <summary>One combination of element, day/weather procs, resist state and Magic Critical Hit II (spec 05 §4).</summary>
/// <param name="DayWeatherPercent">The capped DW% (40 at the cap, −25 for a double-weather penalty).</param>
/// <param name="ResistFactor">Resist × RRR (e.g. 0.25 for a 1/2 state at rank 50).</param>
/// <param name="Damage">The floored damage of this scenario (hybrid: before the first-hit rate).</param>
public sealed record WsScenario(Element Element, int DayWeatherPercent, decimal ResistFactor, bool MagicCritII,
    decimal Probability, int Damage);
