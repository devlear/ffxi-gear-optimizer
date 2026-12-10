using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Engine;

public static class BuilderStatBase
{
    public static IReadOnlySet<string> GearOnly { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "Accuracy", "Attack", "Ranged Accuracy", "Ranged Attack", "Magic Accuracy", "Evasion", "Defense", "HP", "MP", "SIRD",
        "Gear Haste", "Cure Potency", "Magic Burst Damage",
        "Hand-to-Hand Skill", "Dagger Skill", "Sword Skill", "Great Sword Skill", "Axe Skill", "Great Axe Skill", "Scythe Skill",
        "Polearm Skill", "Katana Skill", "Great Katana Skill", "Club Skill", "Staff Skill", "Archery Skill", "Marksmanship Skill",
        "Throwing Skill",
    };

    private static readonly KeyValuePair<string, GearItem?>[] EmptyGear = [];

    public static BuilderStatBaseResult Compute(EngineCalculator calculator, EnginePlayerSetup setup)
    {
        ArgumentNullException.ThrowIfNull(calculator);
        ArgumentNullException.ThrowIfNull(setup);
        var result = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        var player = calculator.ComputePlayer(setup, EmptyGear);
        if (player.Stats is not { } stats)
            return new(result, [.. player.Warnings, new EngineWarning("Character stats",
                $"{player.Error ?? "the engine could not compute them"} Goal values count gear only.")]);

        foreach (var def in BuilderStatCatalog.All)
        {
            if (def.Derived != null || def.Aggregation == StatAggregation.Max || GearOnly.Contains(def.Id)) continue;
            var translation = EngineStatNames.Translate(def.Id);
            if (translation.Source != EngineStatSource.Stat) continue;
            result[def.Id] = def.Sign * stats[translation.Stat!.Value] + 0.0;
        }

        foreach (var (key, value) in EngineCalculator.TimingStats(player, EmptyGear))
            if (!GearOnly.Contains(key)) result.TryAdd(key, value);
        return new(result, player.Warnings);
    }
}

public sealed record BuilderStatBaseResult(IReadOnlyDictionary<string, double> Base, IReadOnlyList<EngineWarning> Warnings);
