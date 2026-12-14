using FFXIGearOptimizer.Engine;

namespace FFXIGearOptimizer.Core.Engine;

public enum EngineStatSource
{
    Stat,
    NegatedStat,
    WeaponSkillDamage,
    SpellDamage,
    CastTime,
    Recast,
    TimeToTp,
    GearTotal,
    NotAvailable,
}

public sealed record EngineStatTranslation(string Name, EngineStatSource Source, Stat? Stat = null, string? GearKey = null, string? Reason = null)
{
    private static readonly GearSlot[] Slots = Enum.GetValues<GearSlot>();

    public bool IsAvailable => Source != EngineStatSource.NotAvailable;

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

public static class EngineStatNames
{
    public const string WsDamage = "WS Damage";
    public const string SpellDamage = "Spell Damage";
    public const string CastTime = "Cast Time";
    public const string Recast = "Recast";
    public const string TimeToTp = "Time to TP";

    private static EngineStatTranslation S(string name, Stat stat) => new(name, EngineStatSource.Stat, stat);
    private static EngineStatTranslation Neg(string name, Stat stat) => new(name, EngineStatSource.NegatedStat, stat);
    private static EngineStatTranslation Gear(string name, string key) => new(name, EngineStatSource.GearTotal, GearKey: key);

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
