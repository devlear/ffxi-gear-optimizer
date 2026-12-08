namespace FFXIGearOptimizer.Core.Builder;

/// <summary>How a stat combines across the items of a set.</summary>
public enum StatAggregation
{
    /// <summary>The items' contributions add up (almost every stat).</summary>
    Sum,

    /// <summary>
    /// Only one item's value applies (a proc chance: "only the latest is taken"). With equal or unknown equip
    /// order the set's value is the largest item value. Contributions of such stats are never negative.
    /// </summary>
    Max,
}

/// <summary>
/// One stat the builder can optimise.
/// Sign is -1 for Physical/Magic Reduction (value = -Σsources), else +1.
/// Denominator is 256 for SIRD only: the contribution is in 256ths, taken from the item's
/// "SIRD/256" key if present, else floor(SIRD × 256 / 100).
/// SourceWeights, when given, scales each source key (same order as SourceKeys); null means weight 1.
/// Aggregation says whether items add up or only the largest counts.
/// </summary>
public sealed record BuilderStatDefinition(string Id, string DisplayName, string Category,
    IReadOnlyList<string> SourceKeys, double Sign, double? DefaultCap, int? Denominator = null,
    IReadOnlyList<double>? SourceWeights = null, StatAggregation Aggregation = StatAggregation.Sum);

public static class BuilderStatCatalog
{
    public const string Healing = "Healing";
    public const string Defense = "Defense";
    public const string Casting = "Casting and upkeep";
    public const string Enhancing = "Enhancing";
    public const string Resists = "Resists";
    public const string ProcDefense = "Proc defense";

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
        => new(id, id, ProcDefense, new[] { id }, 1, null, Aggregation: StatAggregation.Max);

    private static BuilderStatDefinition Plain(string id, string category, double? cap = null, string? sourceKey = null)
        => new(id, id, category, new[] { sourceKey ?? id }, 1, cap);

    public static IReadOnlyList<BuilderStatDefinition> All { get; } = Build();

    private static readonly Dictionary<string, BuilderStatDefinition> ById =
        All.ToDictionary(s => s.Id, StringComparer.OrdinalIgnoreCase);

    public static BuilderStatDefinition Get(string id)
        => ById.TryGetValue(id, out var def) ? def : throw new KeyNotFoundException($"Unknown builder stat '{id}'.");

    private static List<BuilderStatDefinition> Build()
    {
        var list = new List<BuilderStatDefinition>
        {
            // Healing
            Plain("Cure Potency", Healing, 50),
            Plain("Cure Potency II", Healing, 30),
            Plain("Cure Potency Received", Healing),
            Plain("Healing Magic Skill", Healing),
            Plain("Cure MP Conversion", Healing),
            Plain("Divine Benison", Healing),
            Plain("MND", Healing),

            // Defense
            new("Physical Reduction", "Physical Reduction", Defense, new[] { "DT", "PDT" }, -1, 50),
            new("Magic Reduction", "Magic Reduction", Defense, new[] { "DT", "MDT" }, -1, 50),
            new("SIRD", "SIRD", Defense, new[] { "SIRD" }, 1, 256, 256),
            new("HP", "HP", Defense, new[] { "HP", "HP%" }, 1, null, SourceWeights: new[] { 1.0, HpPerHpPercent }),
            Plain("Evasion", Defense),
            Plain("Magic Evasion", Defense),
            Plain("Magic Defense Bonus", Defense, sourceKey: "Magic Defense"),
            Plain("Enmity", Defense),

            // Casting and upkeep
            Plain("Fast Cast", Casting, 80),
            Plain("Conserve MP", Casting),
            Plain("MP", Casting),
            Plain("Refresh", Casting),
            Plain("Regen", Casting),
            Plain("Regen Potency", Casting),
            Plain("Regen Duration", Casting),

            // Enhancing
            Plain("Enhancing Magic Duration", Enhancing),

            // Resists
            Plain("Resist All Status", Resists),
        };

        foreach (var element in Elements)
            list.Add(Plain($"{element} Resist", Resists));

        foreach (var ailment in Ailments)
            list.Add(new($"Resist {ailment}", $"Resist {ailment}", Resists,
                new[] { $"Resist {ailment}", "Resist All Status" }, 1, null));

        // Proc defense: chances (in %) to absorb or annul damage. Only one item's chance applies, so these take
        // the largest item value rather than a sum (StatAggregation.Max). They are separate from damage taken:
        // no proc stat feeds Physical or Magic Reduction or the 50% damage-taken cap.
        list.Add(Chance("Absorb Magic Chance"));
        list.Add(Chance("Annul Magic Chance"));
        list.Add(Chance("Annul Physical Chance"));
        foreach (var element in Elements)
            list.Add(new($"{element} Absorb Chance", $"{element} Absorb Chance", ProcDefense,
                new[] { $"Absorb {element} Chance" }, 1, null, Aggregation: StatAggregation.Max));

        return list;
    }
}
