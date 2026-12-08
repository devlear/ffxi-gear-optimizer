using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Builder;

/// <summary>One choice for a pool: the items it puts in the pool's slots and their summed contributions.</summary>
public sealed class Candidate
{
    public Candidate(IReadOnlyDictionary<string, GearItem?> items, double[] vector, bool hasUnquantified,
        IReadOnlyList<IReadOnlyDictionary<string, GearItem?>>? equivalents = null)
    {
        Items = items;
        Vector = vector;
        HasUnquantified = hasUnquantified;
        Equivalents = equivalents ?? [];
        foreach (var item in items.Values) RewardGroups |= GearCompatibility.RewardGroupMask(item);
    }

    /// <summary>
    /// The exclusive reward groups its items belong to (<see cref="GearCompatibility.RewardGroupMask"/>): a set holds at
    /// most one item of each group, across pools, so two choices whose masks share a bit never go together.
    /// </summary>
    public ulong RewardGroups { get; }

    /// <summary>
    /// Pieces this choice holds of each set in <see cref="GoalEvaluator.SetBonuses"/> (same order); null when the
    /// run has no set bonuses.
    /// </summary>
    internal int[]? SetCounts { get; init; }

    /// <summary>Slot -> item ("main","sub" for the weapon pool; "ear1","ear2" for pair pools).</summary>
    public IReadOnlyDictionary<string, GearItem?> Items { get; }

    /// <summary>
    /// Per <see cref="GoalEvaluator.ActiveGoals"/> index, the items' contributions combined by
    /// <see cref="GoalEvaluator.Combine"/> (summed; the largest for a Max stat), without BaseAdjustment.
    /// </summary>
    public double[] Vector { get; }

    /// <summary>True when any item has an unquantified value on an active stat.</summary>
    public bool HasUnquantified { get; }

    /// <summary>Other choices with the same vector and conflict profile, collapsed into this one.</summary>
    public IReadOnlyList<IReadOnlyDictionary<string, GearItem?>> Equivalents { get; }
}

public sealed class Pool
{
    public Pool(string name, IReadOnlyList<Candidate> candidates, int sizeBeforePruning)
    {
        Name = name;
        Candidates = candidates;
        SizeBeforePruning = sizeBeforePruning;
    }

    public string Name { get; }
    public IReadOnlyList<Candidate> Candidates { get; }
    public int SizeBeforePruning { get; }
}

/// <summary>
/// Builds the per-pool candidate lists the builder search walks, with safe dominance pruning.
/// <para>
/// Pruning uses a strict order "A beats B": A dominates B, and either the vectors differ or A comes
/// first in the list. This order is transitive and irreflexive, so a dropped item always keeps a
/// surviving eligible dominator (by induction on the items above it) and ties can never drop every copy.
/// </para>
/// </summary>
public static class CandidatePools
{
    private static readonly string[] SingleSlots = ["head", "neck", "body", "hands", "back", "waist", "legs", "feet"];
    /// <param name="prune">
    /// false builds every valid choice (no dominance pruning and no collapsing of equal choices), under the
    /// same validity rules. Used to verify the search against a brute force; the builder always prunes.
    /// </param>
    /// <param name="weather">The run's storm element (<see cref="GearWeather.ActiveElement"/>): items' weather stats of
    /// this element count as their own. null: no weather.</param>
    public static IReadOnlyList<Pool> Build(
        IReadOnlyDictionary<string, IReadOnlyList<GearItem>> itemsBySlot,
        IReadOnlyDictionary<string, GearItem?> lockedGear, bool hasDualWield, GoalEvaluator evaluator,
        bool prune = true, string? weather = null)
    {
        return Makers(itemsBySlot, lockedGear, hasDualWield, evaluator, prune, weather).Select(make => make()).ToList();
    }

    /// <summary>
    /// <see cref="Build"/> for a single-threaded host (the browser): the same pools, built one at a time with
    /// <paramref name="yieldAsync"/> awaited before each, so the host can repaint in between. Throws
    /// <see cref="OperationCanceledException"/> when <paramref name="ct"/> is cancelled at a yield.
    /// </summary>
    public static async Task<IReadOnlyList<Pool>> BuildAsync(
        IReadOnlyDictionary<string, IReadOnlyList<GearItem>> itemsBySlot,
        IReadOnlyDictionary<string, GearItem?> lockedGear, bool hasDualWield, GoalEvaluator evaluator,
        Func<Task> yieldAsync, string? weather = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(yieldAsync);
        var pools = new List<Pool>();
        foreach (var make in Makers(itemsBySlot, lockedGear, hasDualWield, evaluator, prune: true, weather))
        {
            await yieldAsync();
            ct.ThrowIfCancellationRequested();
            pools.Add(make());
        }
        return pools;
    }

    /// <summary>One builder per pool, in pool order.</summary>
    private static List<Func<Pool>> Makers(
        IReadOnlyDictionary<string, IReadOnlyList<GearItem>> itemsBySlot,
        IReadOnlyDictionary<string, GearItem?> lockedGear, bool hasDualWield, GoalEvaluator evaluator,
        bool prune, string? weather)
    {
        ArgumentNullException.ThrowIfNull(itemsBySlot);
        ArgumentNullException.ThrowIfNull(lockedGear);
        ArgumentNullException.ThrowIfNull(evaluator);

        var ctx = new Context(itemsBySlot, lockedGear, evaluator, prune, weather);
        var makers = new List<Func<Pool>>
        {
            () => ctx.LinkedPool("weapons", "main", "sub", (m, s) =>
                GearCompatibility.IsWeaponPairValid(m, s, hasDualWield)
                && !(m != null && s != null && GearCompatibility.AreExclusive(m, s))),
            () => ctx.LinkedPool("ranged", "ranged", "ammo", GearCompatibility.IsRangedAmmoValid),
            () => ctx.SharedPool("ears", "ear1", "ear2"),
            () => ctx.SharedPool("rings", "ring1", "ring2")
        };
        foreach (var slot in SingleSlots)
            makers.Add(() => ctx.SinglePool(slot));
        return makers;
    }

    /// <summary>
    /// True when a is at least as good as b on every active stat, in each goal's direction. Safe for Max stats
    /// too: max(x, a) >= max(x, b) whenever a >= b, so a dominating choice still dominates inside any set.
    /// </summary>
    public static bool Dominates(double[] a, double[] b, GoalEvaluator evaluator)
    {
        var goals = evaluator.ActiveGoals;
        for (var i = 0; i < goals.Count; i++)
        {
            var lowerIsBetter = goals[i].Kind is StatGoalKind.Minimize or StatGoalKind.AtMost;
            if (lowerIsBetter ? a[i] > b[i] : a[i] < b[i]) return false;
        }
        return true;
    }

    /// <summary>Strict order used for pruning: a dominates b, and is strictly better somewhere or earlier on a tie.</summary>
    private static bool Beats(double[] a, int indexA, double[] b, int indexB, GoalEvaluator evaluator)
        => Dominates(a, b, evaluator) && (!a.AsSpan().SequenceEqual(b) || indexA < indexB);

    /// <param name="Blocks">The slots the choice's items block (<see cref="GearCompatibility.BlockedSlotMask"/>); 0 for most.</param>
    /// <param name="SetCounts">Pieces per tracked set (<see cref="GoalEvaluator.SetBonuses"/>); null without set bonuses.</param>
    /// <param name="Groups">The reward groups of the choice's items (<see cref="GearCompatibility.RewardGroupMask"/>); 0 for most.</param>
    private sealed record Raw(Dictionary<string, GearItem?> Items, double[] Vector, bool Unquantified, int Blocks, ulong Groups,
        int[]? SetCounts)
    {
        public int Empty { get; } = Items.Values.Count(i => i == null);

        /// <summary>
        /// The grouping and dominance key: the vector plus the set piece counts. A set piece's worth depends on the rest
        /// of the set, so two choices are only collapsed, or one dropped for the other, when they hold the same pieces
        /// of every set: a set piece is never dominated by a non-set choice (or a piece of another set).
        /// </summary>
        public double[] Key { get; } = SetCounts == null ? Vector : [.. Vector, .. SetCounts.Select(c => (double)c)];

        public bool SameSets(Raw other) =>
            SetCounts == null || other.SetCounts == null || SetCounts.AsSpan().SequenceEqual(other.SetCounts);
    }

    private sealed class Context(
        IReadOnlyDictionary<string, IReadOnlyList<GearItem>> itemsBySlot,
        IReadOnlyDictionary<string, GearItem?> lockedGear,
        GoalEvaluator evaluator,
        bool pruneEnabled,
        string? weather)
    {
        private readonly BuilderStatDefinition[] _stats =
            evaluator.ActiveGoals.Select(g => BuilderStatCatalog.Get(g.StatId)).ToArray();

        private List<GearItem> ItemsFor(params string[] slots)
        {
            var seen = new HashSet<GearItem>(ReferenceEqualityComparer.Instance);
            var result = new List<GearItem>();
            foreach (var slot in slots)
                if (itemsBySlot.TryGetValue(slot, out var list))
                    foreach (var item in list)
                        if (item != null && seen.Add(item))
                            result.Add(item);
            return result;
        }

        private bool IsLocked(string slot, out GearItem? item) => lockedGear.TryGetValue(slot, out item);

        /// <summary>The item's contributions in <paramref name="slot"/> (its slot stats for that slot count; null: base only).</summary>
        private double[] VectorOf(GearItem? item, string? slot = null)
        {
            var v = new double[_stats.Length];
            for (var i = 0; i < v.Length; i++) v[i] = GearStatReader.Contribution(item, _stats[i], weather, slot);
            return v;
        }

        private bool UnquantifiedOf(GearItem? item) => _stats.Any(s => GearStatReader.HasUnquantified(item, s));

        private readonly BuilderSetBonuses? _sets = evaluator.SetBonuses;

        /// <summary>The set piece an item is (its base name, as SetBonusCatalog counts it); null for a non-set item.</summary>
        private string? SetPieceOf(GearItem item) =>
            _sets != null && _sets.CountsOf([item]).Any(c => c > 0) ? SetBonusCatalog.BaseName(item.Name) : null;

        private Raw MakeRaw(params (string Slot, GearItem? Item)[] entries)
        {
            var items = new Dictionary<string, GearItem?>();
            var vector = new double[_stats.Length];
            bool unq = false;
            var blocks = 0;
            ulong groups = 0;
            foreach (var (slot, item) in entries)
            {
                items[slot] = item;
                if (item == null) continue;
                evaluator.Combine(vector, VectorOf(item, slot), vector); // sum, or the larger value for a Max stat
                unq |= UnquantifiedOf(item);
                blocks |= GearCompatibility.BlockedSlotMask(item);
                groups |= GearCompatibility.RewardGroupMask(item);
            }
            return new Raw(items, vector, unq, blocks, groups, _sets?.CountsOf(items.Values));
        }

        public Pool SinglePool(string slot)
        {
            if (IsLocked(slot, out var locked))
                return Pinned(slot, MakeRaw((slot, locked)));

            var raws = new List<Raw> { MakeRaw((slot, null)) };
            raws.AddRange(ItemsFor(slot).Select(i => MakeRaw((slot, i))));
            return Finalize(slot, raws, raws.Count, protectFirst: true, prune: true);
        }

        /// <summary>Weapon (main+sub) or ranged (ranged+ammo) pairs; pruned like a single-slot pool.</summary>
        public Pool LinkedPool(string name, string slotA, string slotB, Func<GearItem?, GearItem?, bool> valid)
        {
            var aLocked = IsLocked(slotA, out var lockedA);
            var bLocked = IsLocked(slotB, out var lockedB);
            if (aLocked && bLocked)
                return Pinned(name, MakeRaw((slotA, lockedA), (slotB, lockedB)));

            List<GearItem?> firstItems = aLocked ? [lockedA] : [null, .. ItemsFor(slotA)];
            List<GearItem?> secondItems = bLocked ? [lockedB] : [null, .. ItemsFor(slotB)];

            var raws = new List<Raw>();
            foreach (var a in firstItems)
                foreach (var b in secondItems)
                    if (valid(a, b))
                        raws.Add(MakeRaw((slotA, a), (slotB, b)));

            // With neither slot locked, raws[0] is the (empty, empty) choice and is kept.
            return Finalize(name, raws, raws.Count, protectFirst: !aLocked && !bLocked, prune: true);
        }

        private static bool CanPair(GearItem? a, GearItem? b) =>
            a == null || b == null
            || (!ReferenceEquals(a, b) && !GearCompatibility.AreExclusive(a, b) && !GearCompatibility.AreExclusive(b, a));

        /// <summary>
        /// Ear1/ear2 or ring1/ring2 from one shared item list. Single items are pruned with k = 2
        /// (two counted dominators), then unordered pairs are formed.
        /// </summary>
        public Pool SharedPool(string name, string slotA, string slotB)
        {
            var aLocked = IsLocked(slotA, out var lockedA);
            var bLocked = IsLocked(slotB, out var lockedB);
            if (aLocked && bLocked)
                return Pinned(name, MakeRaw((slotA, lockedA), (slotB, lockedB)));

            var all = ItemsFor(slotA, slotB);
            if (aLocked || bLocked)
            {
                var (lockedSlot, freeSlot, pinned) = aLocked ? (slotA, slotB, lockedA) : (slotB, slotA, lockedB);
                var others = all.Where(i => !ReferenceEquals(i, pinned)).ToList();
                var kept = PruneSingles(others, freeSlot);

                var raws = new List<Raw> { MakeRaw((slotA, aLocked ? pinned : null), (slotB, bLocked ? pinned : null)) };
                foreach (var item in kept)
                    if (CanPair(pinned, item))
                        raws.Add(MakeRaw((lockedSlot, pinned), (freeSlot, item)));

                var before = 1 + others.Count(i => CanPair(pinned, i));
                return Finalize(name, raws, before, protectFirst: false, prune: false);
            }

            var survivors = PruneSingles(all, slotA, slotB);
            var pairs = new List<Raw> { MakeRaw((slotA, null), (slotB, null)) };
            foreach (var item in survivors)
                AddOriented(pairs, slotA, slotB, item, null);
            for (var i = 0; i < survivors.Count; i++)
                for (var j = i + 1; j < survivors.Count; j++)
                    if (CanPair(survivors[i], survivors[j]))
                        AddOriented(pairs, slotA, slotB, survivors[i], survivors[j]);

            var sizeBefore = 1 + all.Count + CountPairs(all);
            return Finalize(name, pairs, sizeBefore, protectFirst: true, prune: false);
        }

        /// <summary>
        /// The number of unordered pairs of <paramref name="items"/> (distinct references) that <see cref="CanPair"/>.
        /// Two items can only clash when they share a base name or both belong to an exclusivity group
        /// (<see cref="GearCompatibility.AreExclusive"/>), so only those items are compared with each other:
        /// comparing every pair of a few hundred rings or earrings was most of the time spent building the pools.
        /// </summary>
        private static int CountPairs(List<GearItem> items)
        {
            var baseNames = items.Select(i => SetBonusCatalog.BaseName(i.Name)).ToArray();
            var shared = baseNames.GroupBy(n => n, StringComparer.Ordinal).Where(g => g.Count() > 1)
                .Select(g => g.Key).ToHashSet(StringComparer.Ordinal);
            var mayClash = items.Where((item, i) => shared.Contains(baseNames[i]) || GearCompatibility.HasExclusivityGroup(item)).ToList();

            var clashes = 0;
            for (var i = 0; i < mayClash.Count; i++)
                for (var j = i + 1; j < mayClash.Count; j++)
                    if (!CanPair(mayClash[i], mayClash[j])) clashes++;
            return items.Count * (items.Count - 1) / 2 - clashes;
        }

        /// <summary>
        /// Adds the choice (<paramref name="a"/> in <paramref name="slotA"/>, <paramref name="b"/> in <paramref name="slotB"/>).
        /// When either item has slot stats ("Right ear: ..."), the swapped choice is worth something else: it is added too,
        /// unless one of the two dominates the other (same items, so the same conflicts and set pieces), when only that one is.
        /// </summary>
        private void AddOriented(List<Raw> raws, string slotA, string slotB, GearItem a, GearItem? b)
        {
            var forward = MakeRaw((slotA, a), (slotB, b));
            if (!GearSlotStats.Has(a) && !GearSlotStats.Has(b))
            {
                raws.Add(forward);
                return;
            }

            var swapped = b == null ? MakeRaw((slotA, null), (slotB, a)) : MakeRaw((slotA, b), (slotB, a));
            if (!pruneEnabled || forward.Unquantified)
            {
                raws.Add(forward);
                raws.Add(swapped);
            }
            else if (Dominates(forward.Vector, swapped.Vector, evaluator)) raws.Add(forward);
            else if (Dominates(swapped.Vector, forward.Vector, evaluator)) raws.Add(swapped);
            else
            {
                raws.Add(forward);
                raws.Add(swapped);
            }
        }

        /// <summary>
        /// Drops an item when two counted dominators with different names beat it. A dominator counts
        /// only if it has no exclusivity group, blocks no slot and has no unquantified active stat; such
        /// an item can only clash with a same-named item, so one of the two always fits beside any partner.
        /// Items with unquantified active stats are never dropped.
        /// An item with slot stats ("Right ear: ...") is worth something else in each of <paramref name="slots"/>: it is
        /// compared at its best over those slots when it may be dropped, and at its worst when it dominates, so a dominator
        /// beats it in whichever slot it would take.
        /// </summary>
        private List<GearItem> PruneSingles(List<GearItem> items, params string[] slots)
        {
            if (!pruneEnabled) return items;

            var best = items.Select(i => SlotBound(i, slots, best: true)).ToArray();
            var worst = items.Select(i => SlotBound(i, slots, best: false)).ToArray();
            var unq = items.Select(UnquantifiedOf).ToArray();
            // A set piece is only dominated by a variant of the same piece ("... (Path A)"): with any other item its
            // partner could lose (or gain) a set piece. A non-set item only by non-set items.
            var piece = items.Select(SetPieceOf).ToArray();
            var countsAsDominator = items.Select((item, i) =>
                !unq[i] && !GearCompatibility.HasExclusivityGroup(item) && !GearCompatibility.BlocksAnySlot(item)).ToArray();

            var kept = new List<GearItem>();
            for (var x = 0; x < items.Count; x++)
            {
                if (unq[x]) { kept.Add(items[x]); continue; }

                var names = new HashSet<string>(StringComparer.Ordinal);
                for (var a = 0; a < items.Count && names.Count < 2; a++)
                    if (a != x && countsAsDominator[a] && piece[a] == piece[x] && Beats(worst[a], a, best[x], x, evaluator))
                        names.Add(items[a].Name);

                if (names.Count < 2) kept.Add(items[x]);
            }
            return kept;
        }

        /// <summary>
        /// The item's contributions at its best (or worst) over <paramref name="slots"/>, per goal in the goal's direction;
        /// the plain vector for an item without slot stats.
        /// </summary>
        private double[] SlotBound(GearItem item, string[] slots, bool best)
        {
            if (!GearSlotStats.Has(item) || slots.Length == 0) return VectorOf(item);

            var goals = evaluator.ActiveGoals;
            var bound = VectorOf(item, slots[0]);
            foreach (var slot in slots.Skip(1))
            {
                var other = VectorOf(item, slot);
                for (var i = 0; i < bound.Length; i++)
                {
                    var lowerIsBetter = goals[i].Kind is StatGoalKind.Minimize or StatGoalKind.AtMost;
                    var otherBetter = lowerIsBetter ? other[i] < bound[i] : other[i] > bound[i];
                    if (otherBetter == best) bound[i] = other[i];
                }
            }
            return bound;
        }

        private static Pool Pinned(string name, Raw raw) =>
            new(name, [new Candidate(raw.Items, raw.Vector, raw.Unquantified) { SetCounts = raw.SetCounts }], 1);

        /// <summary>
        /// Collapses choices with identical vectors and conflict profile (the slots they block and their reward groups)
        /// into one representative (the one with the most empty slots, then the first), then, if <paramref name="prune"/>,
        /// drops a representative when a fully quantified representative that blocks no slot, holds no reward group the
        /// dominated choice does not, and has at least as many empty slots, beats it. Such a dominator fills no slot the
        /// dominated choice leaves empty, blocks nothing and uses no other group, so it fits in every set the dominated
        /// choice fits in (a choice that blocks a slot, such as a cloak or Onca Suit, never dominates). Unquantified choices are never collapsed or
        /// dropped. With <paramref name="protectFirst"/>, raws[0] (the empty choice) is never dropped.
        /// </summary>
        private Pool Finalize(string name, List<Raw> raws, int sizeBefore, bool protectFirst, bool prune)
        {
            // The tie-break prefers more empty slots, so the representative of a group is the choice with
            // the most empty slots (stable: raws[0], the all-empty choice, stays first).
            raws = raws.OrderByDescending(r => r.Empty).ToList();

            var reps = new List<Raw>();
            var equivalents = new List<List<IReadOnlyDictionary<string, GearItem?>>>();
            var groupOf = new Dictionary<(int Blocks, ulong Groups, double[] Vector), int>(new KeyComparer());

            foreach (var raw in raws)
            {
                if (pruneEnabled && !raw.Unquantified && groupOf.TryGetValue((raw.Blocks, raw.Groups, raw.Key), out var g))
                {
                    equivalents[g].Add(raw.Items);
                    continue;
                }
                if (!raw.Unquantified) groupOf[(raw.Blocks, raw.Groups, raw.Key)] = reps.Count;
                reps.Add(raw);
                equivalents.Add([]);
            }

            var candidates = new List<Candidate>();
            for (var x = 0; x < reps.Count; x++)
            {
                var drop = prune && pruneEnabled && !(protectFirst && x == 0) && !reps[x].Unquantified
                    && Enumerable.Range(0, reps.Count).Any(a =>
                        a != x && !reps[a].Unquantified && reps[a].Blocks == 0 && reps[a].SameSets(reps[x])
                        // A dominator of another reward group could clash with another pool's choice where x does not.
                        && (reps[a].Groups & ~reps[x].Groups) == 0
                        // A dominator with fewer empty slots could lose the tie-break when the objective
                        // ties after capping, e.g. (main, sub) vs (main, empty): it doesn't count.
                        && reps[a].Empty >= reps[x].Empty
                        && Beats(reps[a].Vector, a, reps[x].Vector, x, evaluator));
                if (!drop)
                    candidates.Add(new Candidate(reps[x].Items, reps[x].Vector, reps[x].Unquantified, equivalents[x])
                        { SetCounts = reps[x].SetCounts });
            }
            return new Pool(name, candidates, sizeBefore);
        }
    }

    private sealed class KeyComparer : IEqualityComparer<(int Blocks, ulong Groups, double[] Vector)>
    {
        public bool Equals((int Blocks, ulong Groups, double[] Vector) x, (int Blocks, ulong Groups, double[] Vector) y)
        {
            if (x.Blocks != y.Blocks || x.Groups != y.Groups || x.Vector.Length != y.Vector.Length) return false;
            for (var i = 0; i < x.Vector.Length; i++)
                if (x.Vector[i] != y.Vector[i]) return false;
            return true;
        }

        public int GetHashCode((int Blocks, ulong Groups, double[] Vector) obj)
        {
            var hash = new HashCode();
            hash.Add(obj.Blocks);
            hash.Add(obj.Groups);
            foreach (var v in obj.Vector) hash.Add(v == 0 ? 0.0 : v); // -0 and +0 hash alike
            return hash.ToHashCode();
        }
    }
}
