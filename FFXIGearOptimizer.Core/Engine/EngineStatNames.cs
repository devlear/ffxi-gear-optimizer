using FFXIGearOptimizer.Engine;

namespace FFXIGearOptimizer.Core.Engine;

/// <summary>Where the value of a hill-climb goal (or any saved stat name) comes from once the engine computes it.</summary>
public enum EngineStatSource
{
    /// <summary>The engine's stat sheet: <see cref="EngineStatTranslation.Stat"/>.</summary>
    Stat,
    /// <summary>
    /// The negated stat sheet value. The app's DT/PDT/MDT goals are the reduction (higher is better); the engine reports damage
    /// taken as the (negative, capped) percent.
    /// </summary>
    NegatedStat,
    /// <summary>The selected weapon skill's expected damage.</summary>
    WeaponSkillDamage,
    /// <summary>The selected spell's expected damage.</summary>
    SpellDamage,
    /// <summary>The selected spell's casting time (app code, <c>SpellTiming</c>).</summary>
    CastTime,
    /// <summary>The selected spell's recast (app code, <c>SpellTiming</c>).</summary>
    Recast,
    /// <summary>The melee round's seconds from 0 TP to the run's TP against the selected enemy (lower is better).</summary>
    TimeToTp,
    /// <summary>
    /// The sum of one raw item key over the gear set (<see cref="EngineStatTranslation.GearKey"/>): stats the engine's sheet
    /// ignores but the app optimises directly (Quick Cast, Enhancing Magic Duration).
    /// </summary>
    GearTotal,
    /// <summary>No engine equivalent: the goal is skipped with <see cref="EngineStatTranslation.Reason"/> shown, never read as 0.</summary>
    NotAvailable,
}

/// <summary>A stat or goal name translated for the engine.</summary>
public sealed record EngineStatTranslation(string Name, EngineStatSource Source, Stat? Stat = null, string? GearKey = null, string? Reason = null)
{
    private static readonly GearSlot[] Slots = Enum.GetValues<GearSlot>();

    public bool IsAvailable => Source != EngineStatSource.NotAvailable;

    /// <summary>The value from a stat sheet, for <see cref="EngineStatSource.Stat"/> and <see cref="EngineStatSource.NegatedStat"/>; false otherwise.</summary>
    public bool TryRead(PlayerStats stats, out double value)
    {
        ArgumentNullException.ThrowIfNull(stats);
        switch (Source)
        {
            case EngineStatSource.Stat: value = stats[Stat!.Value]; return true;
            case EngineStatSource.NegatedStat: value = -stats[Stat!.Value]; return true;
            default: value = 0; return false;
        }
    }

    /// <summary>The value from a gear set, for <see cref="EngineStatSource.GearTotal"/>; false otherwise.</summary>
    public bool TryRead(GearSet gear, out double value)
    {
        ArgumentNullException.ThrowIfNull(gear);
        value = 0;
        if (Source != EngineStatSource.GearTotal) return false;
        foreach (var slot in Slots)
            if (gear[slot] is { } item) value += item.GetStat(GearKey!);
        return true;
    }
}

/// <summary>
/// Translates every stat name the app saves or the hill climb reads (the goal list in <c>OptimizationCommandRow</c>, the short
/// names of <c>HillClimbEvaluatorCore.MapStatName</c>, the old player sheet's names such as "Attack1", magic skill goals) to
/// the engine. Saved names keep working without a migration. An unknown name gives <see cref="EngineStatSource.NotAvailable"/>.
/// </summary>
public static class EngineStatNames
{
    /// <summary>The hill climb's "WS Damage" goal.</summary>
    public const string WsDamage = "WS Damage";
    /// <summary>The hill climb's "Spell Damage" goal.</summary>
    public const string SpellDamage = "Spell Damage";
    /// <summary>The hill climb's "Cast Time" goal.</summary>
    public const string CastTime = "Cast Time";
    /// <summary>The hill climb's "Recast" goal.</summary>
    public const string Recast = "Recast";
    /// <summary>The hill climb's "Time to TP" goal.</summary>
    public const string TimeToTp = "Time to TP";

    private static EngineStatTranslation S(string name, Stat stat) => new(name, EngineStatSource.Stat, stat);
    private static EngineStatTranslation Neg(string name, Stat stat) => new(name, EngineStatSource.NegatedStat, stat);
    private static EngineStatTranslation Gear(string name, string key) => new(name, EngineStatSource.GearTotal, GearKey: key);

    /// <summary>
    /// Names that do not spell an engine Stat member: the engine goals, the short names of
    /// <c>HillClimbEvaluatorCore.MapStatName</c> and goal labels, the old player sheet's per-hand names, the damage taken goals
    /// (read as the reduction, higher is better) and raw gear keys the engine's sheet ignores (spec 01 §2.4, summed from the
    /// items). Every other name is tried as a Stat member by its letters ("Store TP", "Hand-to-Hand Skill", "Weapon Skill Damage", ...).
    /// </summary>
    private static readonly Dictionary<string, EngineStatTranslation> Table = new[]
    {
        new EngineStatTranslation(WsDamage, EngineStatSource.WeaponSkillDamage),
        new EngineStatTranslation("Damage", EngineStatSource.WeaponSkillDamage),
        new EngineStatTranslation(SpellDamage, EngineStatSource.SpellDamage),
        new EngineStatTranslation(CastTime, EngineStatSource.CastTime),
        new EngineStatTranslation(Recast, EngineStatSource.Recast),
        new EngineStatTranslation(TimeToTp, EngineStatSource.TimeToTp),

        S("WSD", Stat.WeaponSkillDamage), S("STP", Stat.StoreTP),
        S("DA", Stat.DoubleAttack), S("TA", Stat.TripleAttack), S("QA", Stat.QuadAttack),
        S("Quad Attack", Stat.QuadAttack), S("Quadruple Attack", Stat.QuadAttack),
        S("Crit Damage", Stat.CritDamage), S("Critical Hit Rate", Stat.CritRate), S("Critical Hit Damage", Stat.CritDamage),
        S("Haste", Stat.GearHaste), S("JA Haste", Stat.JobAbilityHaste), S("DW", Stat.DualWield),
        S("RAcc", Stat.RangedAccuracy), S("RAtt", Stat.RangedAttack),
        S("MAcc", Stat.MagicAccuracy), S("MAB", Stat.MagicAttackBonus), S("Magic Attack", Stat.MagicAttackBonus),
        S("MDmg", Stat.MagicDamage), S("MEva", Stat.MagicEvasion),
        S("MDef", Stat.MagicDefenseBonus), S("MDB", Stat.MagicDefenseBonus), S("Magic Defense", Stat.MagicDefenseBonus),
        S("SIRD", Stat.SpellInterruptionRate), S("Spell Interruption Rate", Stat.SpellInterruptionRate),
        S("Follow-up Attack", Stat.FollowUpAttack), S("FUA", Stat.FollowUpAttack),
        S("Accuracy1", Stat.Accuracy), S("Accuracy2", Stat.AccuracyOffHand),
        S("Attack1", Stat.Attack), S("Attack2", Stat.AttackOffHand),
        Neg("DT", Stat.DamageTaken), Neg("PDT", Stat.PhysicalDamageTaken), Neg("MDT", Stat.MagicDamageTaken),
        Neg("BDT", Stat.BreathDamageTaken),
        Gear("Quick Cast", "Quick Cast%"), Gear("Quick Cast%", "Quick Cast%"),
        Gear("Enhancing Duration", "Enhancing Magic Duration"), Gear("Enhancing Magic Duration", "Enhancing Magic Duration"),
    }.ToDictionary(t => t.Name, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The engine source of <paramref name="name"/>. With <paramref name="weaponSkillName"/>, a goal named after the selected
    /// weapon skill means its damage (as the hill climb has always read it). A percent key ("HP%", "Attack%") never falls back to
    /// the flat stat its letters spell.
    /// </summary>
    public static EngineStatTranslation Translate(string? name, string? weaponSkillName = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            return new(name ?? "", EngineStatSource.NotAvailable, Reason: "A goal has no stat name; it is skipped.");
        string trimmed = name.Trim();
        if (Table.TryGetValue(trimmed, out var known)) return known with { Name = trimmed };
        if (weaponSkillName is not null && string.Equals(trimmed, weaponSkillName.Trim(), StringComparison.OrdinalIgnoreCase))
            return new(trimmed, EngineStatSource.WeaponSkillDamage);
        if (!trimmed.Contains('%') && EngineMapping.TryEnum(trimmed, out Stat stat)) return S(trimmed, stat);
        return new(trimmed, EngineStatSource.NotAvailable,
            Reason: $"'{trimmed}' has no equivalent in the engine; the goal is skipped.");
    }
}
