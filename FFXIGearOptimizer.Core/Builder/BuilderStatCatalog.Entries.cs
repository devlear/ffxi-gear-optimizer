using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Spells;

namespace FFXIGearOptimizer.Core.Builder;

public static partial class BuilderStatCatalog
{
    private static IEnumerable<BuilderStatDefinition> AttributeEntries()
    {
        foreach (var stat in Plains(Attributes, "STR", "DEX", "VIT", "AGI", "INT", "MND", "CHR", "MP", "MP%"))
            yield return stat;

        yield return new("HP", "HP", Attributes, new[] { "HP", "HP%" }, 1, null,
            SourceWeights: new[] { 1.0, HpPerHpPercent });
    }

    private static IEnumerable<BuilderStatDefinition> MeleeEntries()
        => Plains(Melee,
            "Accuracy", "Attack", "DA", "TA", "QA", "OA2", "OA3", "OA4", "OA5", "OA6", "OA7", "OA8",
            "DA Damage%", "TA Damage%", "Double Damage%", "Crit Rate", "Crit Damage", "Crit TP Bonus",
            "Striking Crit Rate", "Store TP", "Conserve TP", "Subtle Blow", "Subtle Blow II",
            "Regain", "TP During Evasion", "FUA", "Counter", "Dual Wield", "Martial Arts",
            "Kick Attacks", "Kick Attacks DMG", "Zanshin", "Zanshin OA2")
        .Append(new("Gear Haste", "Gear Haste", Melee, new[] { "Gear Haste" }, 1, 25))
        .Append(DerivedEntry(SubtleBlowTotal, Melee, 1, [new("Subtle Blow", 1), new("Subtle Blow II", 1)],
            (stats, _) => Math.Min(stats.GetValueOrDefault("Subtle Blow"), SubtleBlowCap)
                + Math.Min(stats.GetValueOrDefault("Subtle Blow II"), SubtleBlowCap),
            lowerIsBetter: false, baseAdjustmentKey: "Subtle Blow", cap: SubtleBlowTotalCap))
        .Append(EngineGoalEntry(EngineStatNames.TimeToTp, Melee, lowerIsBetter: true));

    public const string SubtleBlowTotal = "Subtle Blow Total";
    public const double SubtleBlowCap = 50;
    public const double SubtleBlowTotalCap = 75;

    private static IEnumerable<BuilderStatDefinition> RangedEntries()
        => Plains(Ranged,
            "Ranged Accuracy", "Ranged Attack", "Ranged Crit Damage", "Snapshot", "Rapid Shot", "Recycle",
            "Barrage", "Barrage Ranged Accuracy", "Double Shot", "Double Shot Damage%", "Triple Shot",
            "Triple Shot Damage%", "True Shot", "Additional Ammo Accuracy", "Additional Ammo Damage%");

    private static IEnumerable<BuilderStatDefinition> WeaponSkillEntries()
        => Plains(WeaponSkills,
            "Weapon Skill Damage", "Weapon Skill Accuracy", "TP Bonus", "PDL", "Elemental WS Damage%", "Sekkanoki WSD%")
        .Append(Plain("Skillchain Bonus", WeaponSkills, 50))
        .Append(EngineGoalEntry(EngineStatNames.WsDamage, WeaponSkills));

    private static IEnumerable<BuilderStatDefinition> MagicOffenseEntries()
        => Plains(MagicOffense,
            "Magic Accuracy", "Magic Attack", "Magic Damage", "Magic Burst Damage", "Magic Burst Damage II",
            "Magic Burst Accuracy", "Magic Crit Rate II", "Magic Accuracy Skill", "Elemental Bonus",
            "Fire Elemental Bonus", "Earth Elemental Bonus", "Wind Elemental Bonus", "Thunder Elemental Bonus",
            "Light Elemental Bonus", "Dark Elemental Bonus", "Occult Acumen", "Drain Potency%",
            "Drain and Aspir Potency%", "EnSpell Damage", "EnSpell Damage%", "Ninjutsu Damage%",
            "Ninjutsu Magic Attack", "Klimaform Damage%")
        .Append(EngineGoalEntry(EngineStatNames.SpellDamage, MagicOffense));

    private static BuilderStatDefinition EngineGoalEntry(string id, string category, bool lowerIsBetter = false)
        => new(id, id, category, [], 1, null, EngineGoal: true, EngineGoalLowerIsBetter: lowerIsBetter);

    private static IEnumerable<BuilderStatDefinition> CastingEntries()
        => Plains(Casting,
            "Conserve MP",
            "Blue Magic Spellcasting Time%", "Cure Spellcasting Time%", "Dark Magic Spellcasting Time%",
            "Elemental Magic Spellcasting Time%", "Enfeebling Magic Spellcasting Time%",
            "Enhancing Magic Spellcasting Time%", "Healing Magic Spellcasting Time%", "Song Spellcasting Time%",
            "Stoneskin Spellcasting Time%", "Utsusemi Spellcasting Time%", "Blue Magic Recast%",
            "Elemental Magic Recast%", "Healing Magic Recast%", "Ninjutsu Recast%", "Ninjutsu Recast (s)",
            "Song Recast (s)")
        .Append(Plain("Fast Cast", Casting, 80))
        .Append(Plain("Quick Cast%", Casting, 10))
        .Append(new("SIRD", "SIRD", Casting, new[] { "SIRD" }, 1, 256, 256))
        .Append(DerivedEntry(SpellTiming.CastTimeGoal, Casting, 1, CastTimeComponents(),
            (stats, context) => SpellTiming.CastTime(stats, context.Spell!, context.Buffs), lowerIsBetter: true, needsSpell: true))
        .Append(DerivedEntry(SpellTiming.RecastGoal, Casting, 1, RecastComponents(),
            (stats, context) => SpellTiming.Recast(stats, context.Spell!), lowerIsBetter: true, needsSpell: true));

    private static DerivedComponent[] CastTimeComponents() =>
    [
        new("Fast Cast", 1),
        .. SpellTiming.AllCastTimeKeys.Select(k => new DerivedComponent(k, -1)),
    ];

    private static DerivedComponent[] RecastComponents() =>
    [
        new("Fast Cast", 1),
        new("Gear Haste", 1),
        .. SpellTiming.AllRecastKeys.Select(k => new DerivedComponent(k, -1)),
    ];

    private static BuilderStatDefinition DerivedEntry(string id, string category, double sign, DerivedComponent[] components,
        Func<IReadOnlyDictionary<string, double>, DerivedContext, double> value, bool lowerIsBetter, bool needsSpell = false,
        string? baseAdjustmentKey = null, double? cap = null)
        => new(id, id, category, components.SelectMany(c => c.Keys).Distinct().ToArray(), sign, cap,
            Derived: new DerivedStat(components, value, lowerIsBetter)
            {
                NeedsSpell = needsSpell, BaseAdjustmentKey = baseAdjustmentKey
            });

    private static double ReductionOf(IReadOnlyDictionary<string, double> stats, string key) => -stats.GetValueOrDefault(key, 0);

    // Damage taken: min(DT + <kind>, 50) + <kind> II, as reductions (gear stores them negative); II stacks past the cap.
    // DT + <kind> is one component: the formula only reads their sum, and one entry keeps the optimistic bound and
    // dominance as tight as a single stat (two entries would bound each at its own best item).
    private static BuilderStatDefinition DamageReduction(string id, string kind, string kindII)
    {
        var sum = $"DT+{kind}";
        return DerivedEntry(id, Defense, -1, [new(sum, -1, ["DT", kind]), new(kindII, -1)],
            (stats, _) => Math.Min(ReductionOf(stats, sum), DamageTakenCap) + ReductionOf(stats, kindII),
            lowerIsBetter: false, baseAdjustmentKey: sum);
    }

    public const double DamageTakenCap = 50;

    private static IEnumerable<BuilderStatDefinition> HealingEntries()
        => Plains(Healing,
            "Cure Potency Received", "Cure MP Conversion", "Divine Benison", "Enhancing Magic Duration",
            "Enhancing Magic Received Duration", "Phalanx Received", "Regen Potency Received", "Waltz Potency", "Refresh", "Regen", "Regen Potency",
            "Regen Duration", "All Songs")
        .Append(Plain("Cure Potency", Healing, 50))
        .Append(Plain("Cure Potency II", Healing, 30));

    private static IEnumerable<BuilderStatDefinition> DefenseEntries()
    {
        yield return DamageReduction("Physical Reduction", "PDT", "PDT2");
        yield return DamageReduction("Magic Reduction", "MDT", "MDT2");

        foreach (var stat in Plains(Defense, "Evasion", "Magic Evasion", "Defense", "Enmity", "Utsusemi Enmity",
                     "Parrying Rate", "Shield Block Rate"))
            yield return stat;

        yield return Plain("Magic Defense Bonus", Defense, sourceKey: "Magic Defense");

        foreach (var key in new[] { "DT", "PDT", "MDT", "BDT", "PDT2", "MDT2" })
            yield return Reduction(key);

        yield return Chance("Absorb Magic Chance");
        yield return Chance("Annul Magic Chance");
        yield return Chance("Annul Physical Chance");
        foreach (var element in Elements)
            yield return new($"{element} Absorb Chance", $"{element} Absorb Chance", Defense,
                new[] { $"Absorb {element} Chance" }, 1, null, Aggregation: StatAggregation.Max);
    }

    private static IEnumerable<BuilderStatDefinition> ResistanceEntries()
    {
        yield return Plain("Resist All Status", Resistances);
        yield return Plain("Occ. Resist Status Ailments", Resistances);

        foreach (var element in Elements)
            yield return Plain($"{element} Resist", Resistances);

        foreach (var ailment in Ailments)
            yield return new($"Resist {ailment}", $"Resist {ailment}", Resistances,
                new[] { $"Resist {ailment}", "Resist All Status" }, 1, null);
    }

    private static IEnumerable<BuilderStatDefinition> SkillEntries()
        => Plains(Skills,
            "Archery Skill", "Axe Skill", "Club Skill", "Dagger Skill", "Great Axe Skill", "Great Katana Skill",
            "Great Sword Skill", "Hand-to-Hand Skill", "Katana Skill", "Marksmanship Skill", "Polearm Skill",
            "Scythe Skill", "Staff Skill", "Sword Skill", "Throwing Skill", "Shield Skill", "Parrying Skill",
            "String Instrument Skill", "Wind Instrument Skill", "Blue Magic Skill", "Dark Magic Skill",
            "Divine Magic Skill", "Elemental Magic Skill", "Enfeebling Magic Skill", "Enhancing Magic Skill",
            "Healing Magic Skill", "Ninjutsu Skill", "Summoning Magic Skill");

    private static IEnumerable<BuilderStatDefinition> PetEntries()
        => PetStats(
            "STR", "DEX", "VIT", "AGI", "INT", "MND", "CHR", "HP", "MP", "Accuracy", "Attack", "Evasion",
            "Ranged Accuracy", "Ranged Attack", "Magic Accuracy", "Magic Attack", "Magic Damage",
            "Magic Burst Damage", "Crit Rate", "Damage%", "DA", "Double Attack%", "Double Damage%", "Enmity",
            "Gear Haste", "Haste%", "Regen", "Special Attack Damage%", "Store TP",
            "Subtle Blow", "TP Bonus")
        .Concat(new[] { "DT", "PDT", "MDT" }.Select(PetReduction))
        .Concat(Plains(Pet,
            "Automaton Cure Potency", "Automaton Fast Cast", "Automaton Magic Skill", "Automaton Melee Skill",
            "Automaton Ranged Skill", "Automaton Skill", "Avatar Perpetuation Cost", "Blood Boon",
            "Blood Pact Ability Delay", "Blood Pact Damage", "Blood Pact Status Doubling%"));

    private static IEnumerable<BuilderStatDefinition> JobSpecificEntries()
        => Plains(JobSpecific,
            "Afflatus Misery Stored%", "Burst Affinity Recast%", "Chain Affinity Recast%", "Chakra",
            "Climactic Crit Damage", "Daken", "Ebullience Bonus", "Fencer", "Flourish Recast%", "Futae Bonus",
            "Hasso+ JA Haste", "Innin DA%", "Jump Double Attack%", "Mana Wall%", "Phantom Roll",
            "Phantom Roll Duration", "Phantom Roll XI Recovery%", "Quick Draw Damage", "Quick Draw Damage%",
            "Quick Draw Magic Accuracy", "Sekkanoki Recast%", "Sneak Attack Bonus", "Song Double Attack%", "Step Duration",
            "Trick Attack Bonus", "Treasure Hunter", "Vivacious Pulse Potency%");
}
