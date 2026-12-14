using System.Text.Json;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Services;

/// <summary>
/// One raw gear stat the run cares about, and which way is better for it. <see cref="AllStats"/> as the
/// stat name stands for every numeric stat seen in a slot's items. A stat listed with both directions must be
/// equal for one item to beat another.
/// </summary>
internal sealed record NarrowingInput(string RawStat, InputDirection Want)
{
    public const string AllStats = "*";
}

/// <summary>A goal run's goal vector per item (<see cref="LowerIsBetter"/> gives each entry's direction), for <see cref="CandidateNarrower.Narrow"/>.</summary>
internal sealed record GoalDominance(IReadOnlyList<bool> LowerIsBetter, Func<GearItem, IReadOnlyList<double>> Vector);

/// <summary>
/// Drops hill-climb candidates that another item in the same slot beats on every input the run reads, so the
/// search never sees an item that cannot make a better set.
/// </summary>

internal static class CandidateNarrower
{
    /// <summary>Smite is a trait the engine takes from the job, not gear; an item that names it is kept and it never takes part in dominance.</summary>
    private const string Smite = "Smite";
    private const string Delay = "Delay";

    private static readonly HashSet<string> PairedSlots = new(StringComparer.OrdinalIgnoreCase) { "ear1", "ear2", "ring1", "ring2" };

    /// <summary>Weapon type changes Attack, Accuracy, Fencer and dual wield, so these slots compare same-type items only.</summary>
    private static readonly HashSet<string> TypedSlots = new(StringComparer.OrdinalIgnoreCase) { "main", "sub", "ranged", "ammo" };

    /// <summary>
    /// The run's inputs: Maximize and <c>&gt;=</c> use the table's direction, Minimize and <c>&lt;=</c> flip it. Each goal is
    /// translated as the fitness reads it (<see cref="EngineStatNames.Translate"/>, with the request's weapon skill).
    /// "WS Damage", "Spell Damage" and "Time to TP" add <see cref="NarrowingInput.AllStats"/> (Time to TP falls as stats rise,
    /// and compares Dual Wield, Martial Arts and Delay both ways): an item is dropped only when another is at least
    /// as good on every numeric key. That is safe because every raw key the engine's weapon skill and spell code reads (attributes,
    /// accuracy, attack, skills, multi-attacks, crits, WSD, TP Bonus, magic attack/damage/accuracy, burst and elemental bonuses,
    /// Ninjutsu and Quick Draw keys) only raises damage, and in the melee round every other raw key only raises accuracy, hit
    /// count, haste, Store TP or Regain, so it never lengthens the time to TP (Dual Wield, Martial Arts and Delay are compared both
    /// ways), Delay must be equal, and items whose effect is conditional (item effects,
    /// set pieces) are never dropped. An input wanted both ways is returned with both directions, so it must be equal and never
    /// decides a drop. A goal the fitness skips adds no input. Fitness adds <c>value * Weight</c>, so a zero-weight objective adds
    /// no input. Returns <c>null</c> when the run must narrow nothing: an <c>=</c> constraint, an objective with a negative (or
    /// NaN) weight, a goal the table does not cover (the overload with <c>unreadGoals</c> narrows on the other goals), or no
    /// inputs at all.
    /// </summary>
    public static IReadOnlyList<NarrowingInput>? InputsFor(OptimizationRequest request)
    {
        var inputs = InputsFor(request, out var unread);
        return unread.Count == 0 ? inputs : null;
    }

    /// <summary>
    /// As <see cref="InputsFor(OptimizationRequest)"/>, and <paramref name="unreadGoals"/>: the goal indexes (objectives, then
    /// constraints, as <see cref="HillClimb.IHillClimbRunStats"/> numbers them) the table does not cover. Their raw inputs are
    /// unknown, so the caller must keep every item that changes one of them; the other goals still narrow.
    /// </summary>
    public static IReadOnlyList<NarrowingInput>? InputsFor(OptimizationRequest request, out IReadOnlyList<int> unreadGoals)
    {
        unreadGoals = [];
        if (request.Constraints.Any(c => c.Operator == ConstraintOperator.Equal)) return null;
        if (request.Objectives.Any(o => !(o.Weight >= 0))) return null;

        var uses = request.Objectives.Select((o, i) => (Index: i, o.Stat, Higher: o.Target == OptimizationTarget.Maximize, Used: o.Weight != 0))
            .Concat(request.Constraints.Select((c, i) => (Index: request.Objectives.Count + i, c.Stat,
                Higher: c.Operator == ConstraintOperator.GreaterThanOrEqual, Used: true)));

        var inputs = new List<NarrowingInput>();
        var unread = new List<int>();
        foreach (var (index, stat, higherWanted, used) in uses)
        {
            if (!used) continue;
            var goal = EngineStatNames.Translate(stat, request.SelectedWeaponSkill);
            switch (HillClimbStatInputs.InputsFor(goal, out var table))
            {
                case HillClimbStatInputs.GoalInputs.Unknown:
                    unread.Add(index);
                    continue;
                case HillClimbStatInputs.GoalInputs.None:
                    continue;
                case HillClimbStatInputs.GoalInputs.AllStats when table is null:
                    inputs.Add(new(NarrowingInput.AllStats, higherWanted ? InputDirection.Higher : InputDirection.Lower));
                    continue;
            }
            foreach (var (rawStat, whenHigher) in table!)
                inputs.Add(new(rawStat, higherWanted ? whenHigher : Flip(whenHigher)));
        }

        unreadGoals = unread;
        var distinct = inputs.Distinct().ToList();
        return distinct.Count == 0 ? null : distinct;
    }

    /// <summary>
    /// Returns the kept items of one slot, in the given order, as a new list. An item is dropped when enough counted dominators
    /// beat it: one in most slots, two with different <c>Name</c>s in ear1/ear2/ring1/ring2. Never dropped: null,
    /// the seed's item, exclusivity-group items, head blockers, slot-stat items, Smite items, WSC items and the items
    /// <paramref name="alwaysKeep"/> names (conditional item effects, and pieces of a gear set with a bonus: the bonus depends on
    /// the other slots, so no per-item comparison sees it); none of these counts as a dominator.
    /// With <paramref name="goals"/> (a goal run's per-item goal vector and the direction of each entry), a dominator must also be
    /// at least as good on every goal entry: one item has to beat another on the inputs and the goals at once.
    /// </summary>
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

    /// <summary>
    /// Raw stat -> wanted direction for this slot, with "*" expanded to the slot's numeric stats. Delay's effect on WS damage and
    /// TP is not proven monotone, so "*" requires it to be equal.
    /// </summary>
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

    /// <summary>
    /// Items never dropped and never counted as dominators: the seed's item, exclusivity-group items, head blockers, Smite items,
    /// WSC items, and items with slot stats ("Right ear: ..."), which are not in the base stats compared here and differ by ear.
    /// </summary>
    internal static bool IsProtected(GearItem item, IReadOnlyDictionary<string, double> stats, GearItem? seedItem) =>
        (seedItem != null && string.Equals(item.Name, seedItem.Name, StringComparison.Ordinal))
        || GearCompatibility.HasExclusivityGroup(item)
        || GearCompatibility.BlocksAnySlot(item)
        || GearSlotStats.Has(item)
        || stats.GetValueOrDefault(Smite) != 0
        || HasWsc(item);

    /// <summary>The WSC list is not numeric (it arrives in AdditionalData as a JSON array), so dominance cannot see it.</summary>
    private static bool HasWsc(GearItem item) =>
        item.AdditionalData != null
        && item.AdditionalData.TryGetValue("WSC", out var wsc)
        && wsc.ValueKind == JsonValueKind.Array
        && wsc.GetArrayLength() > 0;

    internal static bool SameType(GearItem a, GearItem b) =>
        string.Equals(a.Type, b.Type, StringComparison.OrdinalIgnoreCase)
        && string.Equals(a.SkillType, b.SkillType, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// True when <paramref name="a"/> is at least as good as <paramref name="x"/> on every input and better on
    /// one, or equal on all with an earlier index (the builder's tie rule, so one of a tied group survives).
    /// </summary>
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
