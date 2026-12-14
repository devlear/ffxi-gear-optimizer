using System.Text.Json;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Services;

internal enum InputDirection { Higher, Lower }

internal sealed record NarrowingInput(string RawStat, InputDirection Want)
{
    public const string AllStats = "*";
}

internal sealed record GoalDominance(IReadOnlyList<bool> LowerIsBetter, Func<GearItem, IReadOnlyList<double>> Vector);

internal static class CandidateNarrower
{
    private const string Smite = "Smite";
    private const string Delay = "Delay";

    private static readonly HashSet<string> PairedSlots = new(StringComparer.OrdinalIgnoreCase) { "ear1", "ear2", "ring1", "ring2" };

    private static readonly HashSet<string> TypedSlots = new(StringComparer.OrdinalIgnoreCase) { "main", "sub", "ranged", "ammo" };

    private static readonly (string RawStat, InputDirection WhenHigherIsWanted)[] TimeToTpInputs =
    [
        (NarrowingInput.AllStats, InputDirection.Lower),
        ("Dual Wield", InputDirection.Higher), ("Dual Wield", InputDirection.Lower),
        ("Martial Arts", InputDirection.Higher), ("Martial Arts", InputDirection.Lower),
        (Delay, InputDirection.Higher), (Delay, InputDirection.Lower),
    ];

    public static IReadOnlyList<NarrowingInput>? InputsFor(OptimizationRequest request)
    {
        var inputs = new List<NarrowingInput>();
        foreach (var (stat, target) in request.Objectives)
        {
            var higherWanted = target == OptimizationTarget.Maximize;
            switch (EngineStatNames.Translate(stat, request.SelectedWeaponSkill).Source)
            {
                case EngineStatSource.NotAvailable:
                    continue;
                case EngineStatSource.WeaponSkillDamage or EngineStatSource.SpellDamage:
                    inputs.Add(new(NarrowingInput.AllStats, higherWanted ? InputDirection.Higher : InputDirection.Lower));
                    continue;
                case EngineStatSource.TimeToTp:
                    foreach (var (rawStat, whenHigher) in TimeToTpInputs)
                        inputs.Add(new(rawStat, higherWanted ? whenHigher : Flip(whenHigher)));
                    continue;
                default:
                    return null;
            }
        }

        var distinct = inputs.Distinct().ToList();
        return distinct.Count == 0 ? null : distinct;
    }

    public static List<GearItem> Narrow(string slot, List<GearItem> items, IReadOnlyList<NarrowingInput> inputs,
        Func<GearItem, IReadOnlyDictionary<string, double>> rawStats, GearItem? seedItem, Func<GearItem, bool>? alwaysKeep = null,
        Func<GearItem, string?>? skillOf = null, GoalDominance? goals = null)
    {
        var stats = items.Select(i => i == null ? null : rawStats(i)).ToArray();
        var wants = ExpandInputs(inputs, stats);
        if (wants.Count == 0) return [.. items];

        var keys = wants.Keys.ToArray();
        var vectors = items.Select((item, i) => item == null ? null
            : keys.Select(k => stats[i]!.GetValueOrDefault(k)).Concat(goals?.Vector(item) ?? []).ToArray()).ToArray();
        var directions = keys.Select(k => wants[k])
            .Concat(goals?.LowerIsBetter.Select(lower => lower ? Want.Lower : Want.Higher) ?? []).ToArray();

        var protectedItem = items.Select((item, i) =>
            item == null || IsProtected(item, stats[i]!, seedItem) || alwaysKeep?.Invoke(item) == true).ToArray();
        bool paired = PairedSlots.Contains(slot);
        bool typed = TypedSlots.Contains(slot);
        int needed = paired ? 2 : 1;

        var kept = new List<GearItem>();
        for (var x = 0; x < items.Count; x++)
        {
            if (protectedItem[x]) { kept.Add(items[x]); continue; }

            var names = new HashSet<string>(StringComparer.Ordinal);
            for (var a = 0; a < items.Count && names.Count < needed; a++)
            {
                if (a == x || protectedItem[a]) continue;
                if (typed && !(SameType(items[a], items[x]) && string.Equals(skillOf?.Invoke(items[a]), skillOf?.Invoke(items[x]),
                        StringComparison.OrdinalIgnoreCase))) continue;
                if (Beats(vectors[a]!, a, vectors[x]!, x, directions)) names.Add(items[a].Name);
            }

            if (names.Count < needed) kept.Add(items[x]);
        }
        return kept;
    }

    private static InputDirection Flip(InputDirection d) => d == InputDirection.Higher ? InputDirection.Lower : InputDirection.Higher;

    private enum Want { Higher, Lower, Equal }

    private static Dictionary<string, Want> ExpandInputs(IReadOnlyList<NarrowingInput> inputs, IReadOnlyDictionary<string, double>?[] stats)
    {
        var slotStats = stats.Where(s => s != null).SelectMany(s => s!.Keys).Where(k => k != Smite).Distinct().ToList();

        var wants = new Dictionary<string, Want>(StringComparer.Ordinal);
        void Add(string stat, InputDirection d)
        {
            var w = d == InputDirection.Higher ? Want.Higher : Want.Lower;
            wants[stat] = wants.TryGetValue(stat, out var old) && old != w ? Want.Equal : w;
        }

        foreach (var input in inputs)
        {
            if (input.RawStat == NarrowingInput.AllStats)
                foreach (var stat in slotStats)
                {
                    if (stat == Delay) wants[stat] = Want.Equal;
                    else Add(stat, input.Want);
                }
            else if (input.RawStat != Smite)
                Add(input.RawStat, input.Want);
        }
        return wants;
    }

    internal static bool IsProtected(GearItem item, IReadOnlyDictionary<string, double> stats, GearItem? seedItem) =>
        (seedItem != null && string.Equals(item.Name, seedItem.Name, StringComparison.Ordinal))
        || GearCompatibility.HasExclusivityGroup(item)
        || GearCompatibility.BlocksAnySlot(item)
        || GearSlotStats.Has(item)
        || stats.GetValueOrDefault(Smite) != 0
        || HasWsc(item);

    private static bool HasWsc(GearItem item) =>
        item.AdditionalData != null
        && item.AdditionalData.TryGetValue("WSC", out var wsc)
        && wsc.ValueKind == JsonValueKind.Array
        && wsc.GetArrayLength() > 0;

    internal static bool SameType(GearItem a, GearItem b) =>
        string.Equals(a.Type, b.Type, StringComparison.OrdinalIgnoreCase)
        && string.Equals(a.SkillType, b.SkillType, StringComparison.OrdinalIgnoreCase);

    private static bool Beats(double[] a, int aIndex, double[] x, int xIndex, Want[] directions)
    {
        var better = false;
        for (var i = 0; i < a.Length; i++)
        {
            var diff = a[i] - x[i];
            switch (directions[i])
            {
                case Want.Higher:
                    if (diff < 0) return false;
                    if (diff > 0) better = true;
                    break;
                case Want.Lower:
                    if (diff > 0) return false;
                    if (diff < 0) better = true;
                    break;
                case Want.Equal:
                    if (diff != 0) return false;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(directions), directions[i], "Unknown direction.");
            }
        }
        return better || aIndex < xIndex;
    }
}
