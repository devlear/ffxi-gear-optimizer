using System.Text.Json.Serialization;
using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Spells.Models;

namespace FFXIGearOptimizer.Core.Builder;

public enum StatAggregation
{
    Sum,
    Max,
}

/// <summary>
/// SIRD's Denominator is 256: its contribution is in 256ths, taken from the item's "SIRD/256" key if present,
/// else floor(SIRD × 256 / 100).
/// </summary>
public sealed record BuilderStatDefinition(string Id, string DisplayName, string Category,
    IReadOnlyList<string> SourceKeys, double Sign, double? DefaultCap, int? Denominator = null,
    IReadOnlyList<double>? SourceWeights = null, StatAggregation Aggregation = StatAggregation.Sum,
    [property: JsonIgnore] DerivedStat? Derived = null, bool EngineGoal = false,
    bool EngineGoalLowerIsBetter = false);

/// <summary>
/// A goal computed from several gear keys. Value must be monotone in every component: more of
/// Direction × key never moves it away from the goal's good direction (the search's bounds rely on it).
/// </summary>
public sealed record DerivedStat(IReadOnlyList<DerivedComponent> Components,
    Func<IReadOnlyDictionary<string, double>, DerivedContext, double> Value, bool LowerIsBetter)
{
    public bool NeedsSpell { get; init; }

    /// <summary>The component a goal's BaseAdjustment adds to (Direction × BaseAdjustment, inside its caps); null: added to Value.</summary>
    public string? BaseAdjustmentKey { get; init; }
}

/// <summary>The component's entry is Direction × Σ Keys (SumOf, or just Key); Value reads that sum under Key.</summary>
public sealed record DerivedComponent(string Key, int Direction, IReadOnlyList<string>? SumOf = null)
{
    public IReadOnlyList<string> Keys => SumOf ?? [Key];
}

public sealed record DerivedContext(Spell? Spell, BuffState? Buffs);

public static partial class BuilderStatCatalog
{
    public const string Attributes = "Attributes";
    public const string Melee = "Melee";
    public const string Ranged = "Ranged";
    public const string WeaponSkills = "Weapon skills";
    public const string MagicOffense = "Magic offense";
    public const string Casting = "Casting";
    public const string Healing = "Healing and support";
    public const string Defense = "Defense";
    public const string Resistances = "Resistances";
    public const string Skills = "Skills";
    public const string Pet = "Pet";
    public const string JobSpecific = "Job-specific";

    public static IReadOnlySet<string> ExcludedKeys { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "DMG", "Delay", "Level", "Item Level", "IconId", "MainHandOnly", "SubHandOnly", "Rank", "ftp",
    };

    /// <summary>
    /// HP goal approximation for "HP +N%" gear (key "HP%"). The engine multiplies the player's total HP by
    /// (1 + HP%/100), which the builder cannot do because it scores each item on its own and adds them up. It
    /// counts each HP% point as this many flat HP instead (HP +10% = +200 HP), roughly 1% of a level-99
    /// character's max HP with gear. The bigger the real HP total, the more this undervalues HP%.
    /// </summary>
    public const double HpPerHpPercent = 20;

    private static readonly string[] Elements = { "Fire", "Ice", "Wind", "Earth", "Lightning", "Water", "Light", "Dark" };

    private static readonly string[] Ailments =
    {
        "Silence", "Paralyze", "Sleep", "Petrify", "Stun", "Charm", "Amnesia", "Slow",
        "Bind", "Gravity", "Poison", "Blind", "Virus", "Curse", "Death"
    };

    private static BuilderStatDefinition Chance(string id)
        => new(id, id, Defense, new[] { id }, 1, null, Aggregation: StatAggregation.Max);

    private static BuilderStatDefinition Plain(string id, string category, double? cap = null, string? sourceKey = null)
        => new(id, id, category, new[] { sourceKey ?? id }, 1, cap);

    private static IEnumerable<BuilderStatDefinition> Plains(string category, params string[] ids)
        => ids.Select(id => Plain(id, category, PlainCap(id)));

    // Spec 01 §4.11: Subtle Blow (gear + trait + merits) 50, Subtle Blow II 50, min(SB, 50) + min(SB II, 50) 75; Magic Burst Damage 40 on the gear term only; Double Attack 100%.
    private static double? PlainCap(string id) => id switch
    {
        "Subtle Blow" or "Subtle Blow II" => SubtleBlowCap,
        "Magic Burst Damage" => 40,
        "DA" => 100,
        _ => null,
    };

    private static BuilderStatDefinition PetStat(string name)
        => new($"Pet {name}", $"Pet {name}", Pet, new[] { $"Pet {name}", $"Pet:{name}" }, 1, null);

    private static BuilderStatDefinition PetReduction(string name)
        => new($"Pet {name}", $"Pet {name} (reduction)", Pet, new[] { $"Pet {name}", $"Pet:{name}" }, -1, null);

    private static IEnumerable<BuilderStatDefinition> PetStats(params string[] names) => names.Select(PetStat);

    private static BuilderStatDefinition Reduction(string key)
        => new(key, $"{key} (reduction)", Defense, new[] { key }, -1, null);

    public static IReadOnlyList<BuilderStatDefinition> All { get; } = Build();

    private static readonly Dictionary<string, BuilderStatDefinition> ById =
        All.ToDictionary(s => s.Id, StringComparer.OrdinalIgnoreCase);

    public static BuilderStatDefinition Get(string id)
        => ById.TryGetValue(id, out var def) ? def : throw new KeyNotFoundException($"Unknown builder stat '{id}'.");

    private static List<BuilderStatDefinition> Build()
        =>
        [
            .. AttributeEntries(),
            .. MeleeEntries(),
            .. RangedEntries(),
            .. WeaponSkillEntries(),
            .. MagicOffenseEntries(),
            .. CastingEntries(),
            .. HealingEntries(),
            .. DefenseEntries(),
            .. ResistanceEntries(),
            .. SkillEntries(),
            .. PetEntries(),
            .. JobSpecificEntries(),
        ];
}
