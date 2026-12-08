using System.Text.Json;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Tests.Builder;

/// <summary>
/// Property test: the branch-and-bound search over PRUNED pools must match a brute force over the
/// UNPRUNED pools built by the same validity code (CandidatePools.Build with prune: false).
/// </summary>
public class GearBuilderBruteForceTests
{
    private const double Eps = 1e-9;

    private static readonly string[] StatIds =
        ["MND", "HP", "Cure Potency", "Cure Potency II", "Enmity", "Physical Reduction", "Fast Cast",
         "Absorb Magic Chance"]; // a Max stat: the set takes the largest item value, not the sum

    private static readonly (string Slot, string Type)[] OptionalSlots =
        [("neck", "Neck"), ("hands", "Hands"), ("legs", "Legs"), ("feet", "Feet"), ("waist", "Waist"), ("back", "Back")];

    public static IEnumerable<object[]> Seeds() => Enumerable.Range(0, 200).Select(s => new object[] { s });

    /// <param name="minValue">Lowest random stat value; negative in tie-heavy seeds so items trade one goal for another.</param>
    private static GearItem RandomItem(Random rng, string name, string type, string[] stats, bool mayBeUnquantified, int minValue)
    {
        var data = new Dictionary<string, JsonElement>();
        if (mayBeUnquantified && rng.NextDouble() < 0.15)
        {
            var stat = stats[rng.Next(stats.Length)];
            data["Unquantified"] = JsonSerializer.SerializeToElement(new[] { stat == "Physical Reduction" ? "PDT" : stat });
        }
        foreach (var stat in stats)
        {
            if (rng.NextDouble() < 0.35) continue;
            var key = stat == "Physical Reduction" ? "PDT" : stat;
            var value = stat switch
            {
                "Physical Reduction" => -rng.Next(0, 12),
                "Enmity" => rng.Next(-8, 6),
                _ => rng.Next(minValue, 16)
            };
            data[key] = JsonSerializer.SerializeToElement(value);
        }
        return new GearItem { Name = name, Type = type, Jobs = ["WHM"], AdditionalData = data };
    }

    /// <summary>
    /// Weapon candidates as they appear in weapons.json: most weapons have no "Type" (only a SkillType),
    /// a few say Type = "Weapon"; shields and grips carry their Type.
    /// </summary>
    private static readonly (string Name, string Type, string Skill)[] MainCandidates =
    [
        ("Typed Sword", "Weapon", "Sword"), ("Club A", "", "Club"), ("Club B", "", "Club"),
        ("Staff A", "", "Staff"), ("Great Axe A", "Weapon", "Great Axe"), ("Fists A", "", "Hand-to-Hand")
    ];

    private static readonly (string Name, string Type, string Skill)[] SubCandidates =
    [
        ("Shield A", "Shield", "Shield"), ("Grip A", "Grip", "None"), ("Club C", "", "Club"),
        ("Typed Dagger", "Weapon", "Dagger"), ("Staff B", "", "Staff"), ("Fists B", "", "Hand-to-Hand")
    ];

    /// <summary>Test-local main/sub rule, written independently of GearCompatibility.</summary>
    private static bool OracleWeaponPair(GearItem? main, GearItem? sub, bool dualWield)
    {
        static string Kind(GearItem i) => i.Type switch
        {
            "Grip" => "grip",
            "Shield" => "shield",
            _ => i.SkillType switch
            {
                "Staff" or "Great Axe" => "2h",
                "Hand-to-Hand" => "h2h",
                _ => "1h"
            }
        };
        var mainKind = main == null ? "none" : Kind(main);
        if (mainKind is "grip" or "shield") return false;
        if (sub == null) return true;
        return Kind(sub) switch
        {
            "grip" => mainKind == "2h",
            "shield" => mainKind is "none" or "1h",
            "1h" => mainKind == "1h" && dualWield,
            _ => false // 2H and H2H weapons never go in sub
        };
    }

    private static (Dictionary<string, IReadOnlyList<GearItem>> Items, GoalEvaluator Evaluator, bool DualWield) Generate(int seed)
    {
        var rng = new Random(seed);
        // Half the seeds are tie-heavy: objective goals share priority 1, are mostly capped Maximize goals,
        // and items carry negative values, so one item can trade a goal that is over its cap for another
        // goal of the same term (the case that broke the tie-cut gain bound).
        var tieHeavy = rng.Next(2) == 0;
        var minValue = tieHeavy ? -8 : -2;
        var goals = new List<StatGoal>();
        var goalCount = rng.Next(2, 5);
        for (var g = 0; g < goalCount; g++)
        {
            var stat = StatIds[rng.Next(StatIds.Length)];
            var kind = tieHeavy && rng.Next(5) < 3 ? StatGoalKind.Maximize : (StatGoalKind)rng.Next(4);
            double? value = kind switch
            {
                StatGoalKind.AtLeast => rng.Next(0, 40),
                StatGoalKind.AtMost => rng.Next(-10, 30),
                _ => null
            };
            double? cap = tieHeavy
                ? (rng.Next(10) < 7 ? rng.Next(3, 20) : null)
                : rng.Next(4) switch
                {
                    0 => double.PositiveInfinity,
                    1 => rng.Next(3, 30),
                    _ => null
                };
            goals.Add(new StatGoal(stat, kind, value, Priority: tieHeavy ? 1 : rng.Next(1, 4), Cap: cap,
                BaseAdjustment: rng.Next(3) == 0 ? rng.Next(0, 6) : 0));
        }
        var stats = goals.Select(g => g.StatId).Distinct().ToArray();
        GearItem R(string name, string type, bool mayBeUnquantified = false) =>
            RandomItem(rng, name, type, stats, mayBeUnquantified, minValue);

        var items = new Dictionary<string, IReadOnlyList<GearItem>>();
        // Rings: always present, one VR-group item, sometimes a second VR ring and a same-name copy.
        var rings = new List<GearItem> { R("Medada's Ring", "Ring") };
        if (rng.Next(2) == 0) rings.Add(R("Gurebu-Ogurebu's Ring", "Ring"));
        var ringCount = rng.Next(1, 5);
        for (var k = 0; k < ringCount; k++) rings.Add(R($"Ring {k}", "Ring"));
        if (rng.Next(2) == 0) rings.Add(R("Ring 0", "Ring"));
        items["ring1"] = rings;

        // Body with a cloak, and head (so the cloak constraint matters).
        // Unquantified flags only on single-slot items, so "unquantified candidates" == "unquantified items".
        var bodies = new List<GearItem> { R("Crepuscular Cloak", "Body", true) };
        var bodyCount = rng.Next(1, 5);
        for (var k = 0; k < bodyCount; k++) bodies.Add(R($"Body {k}", "Body", true));
        items["body"] = bodies;
        items["head"] = Enumerable.Range(0, rng.Next(2, 7)).Select(k => R($"Head {k}", "Head", true)).ToList();

        // 0..3 more slots (3–6 slots in total).
        foreach (var (slot, type) in OptionalSlots.OrderBy(_ => rng.Next()).Take(rng.Next(0, 4)))
            items[slot] = Enumerable.Range(0, rng.Next(2, 7)).Select(k => R($"{type} {k}", type, true)).ToList();

        // A third of the seeds add main/sub weapon pools, with Dual Wield on or off. A separate RNG keeps
        // the rest of each seed's data unchanged.
        var weaponRng = new Random(seed * 7919 + 17);
        var dualWield = weaponRng.Next(2) == 0;
        if (weaponRng.Next(3) == 0)
        {
            List<GearItem> Pick((string Name, string Type, string Skill)[] all) =>
                all.Where(_ => weaponRng.Next(3) != 0)
                    .Select(w => RandomItem(weaponRng, w.Name, w.Type, stats, false, minValue) with { SkillType = w.Skill })
                    .ToList();
            var mains = Pick(MainCandidates);
            var subs = Pick(SubCandidates);
            if (mains.Count > 0) items["main"] = mains;
            if (subs.Count > 0) items["sub"] = subs;
        }

        // Half the seeds add slot blockers: Onca Suit (blocks legs) as a body, and sometimes Esthete's Hose
        // (blocks feet) as legs, with legs and feet pools so the blocks matter. A separate RNG keeps the rest
        // of each seed's data unchanged.
        var blockRng = new Random(seed * 104729 + 3);
        if (blockRng.Next(2) == 0)
        {
            GearItem B(string name, string type) => RandomItem(blockRng, name, type, stats, true, minValue);
            bodies.Add(B("Onca Suit", "Body"));
            if (!items.ContainsKey("legs"))
                items["legs"] = Enumerable.Range(0, blockRng.Next(1, 4)).Select(k => B($"Legs {k}", "Legs")).ToList();
            if (blockRng.Next(2) == 0)
            {
                items["legs"] = [.. items["legs"], B("Esthete's Hose", "Legs")];
                if (!items.ContainsKey("feet"))
                    items["feet"] = Enumerable.Range(0, blockRng.Next(1, 4)).Select(k => B($"Feet {k}", "Feet")).ToList();
            }
        }

        return (items, new GoalEvaluator(goals), dualWield);
    }

    /// <summary>A set's full key (spec §5.2): shortfall, objective, then more empty slots, fewer unquantified, names.</summary>
    private sealed record Best(double Shortfall, double[] Objective, bool Feasible, int Empty, int Unquantified, string Names)
    {
        public bool BetterThan(Best o)
        {
            var c = CompareWithoutNames(o);
            return c != 0 ? c > 0 : string.CompareOrdinal(Names, o.Names) < 0;
        }

        /// <summary>Positive when better on (shortfall, objective, empty slots, unquantified); 0 on a tie.</summary>
        public int CompareWithoutNames(Best o)
        {
            if (Shortfall < o.Shortfall - Eps) return 1;
            if (Shortfall > o.Shortfall + Eps) return -1;
            var c = GoalEvaluator.Compare(Objective, o.Objective);
            if (c != 0) return c;
            if (Empty != o.Empty) return Empty > o.Empty ? 1 : -1;
            if (Unquantified != o.Unquantified) return Unquantified < o.Unquantified ? 1 : -1;
            return 0;
        }
    }

    private static string NamesKey(IEnumerable<GearItem?> items) =>
        string.Join('\u001f', items.OfType<GearItem>().Select(i => i.Name).Order(StringComparer.Ordinal));

    private static Best BruteForce(IReadOnlyList<Pool> pools, GoalEvaluator evaluator)
    {
        Best? best = null;
        // raws[p]: the base vector combined with the choices of pools 0..p-1 (Max stats take the largest value).
        var raws = new double[pools.Count + 1][];
        raws[0] = evaluator.BaseVector();
        for (var p = 1; p <= pools.Count; p++) raws[p] = new double[raws[0].Length];
        var chosen = new Candidate[pools.Count];

        // blocked: the slots the chosen items block; occupied: the blockable slots they fill.
        void Walk(int p, int blocked, int occupied, int empty, int unq)
        {
            if (p == pools.Count)
            {
                var raw = raws[p];
                // Names only matter on a full tie; build them lazily.
                var b = new Best(evaluator.Shortfall(raw), evaluator.Objective(raw), evaluator.IsFeasible(raw),
                    empty, unq, "");
                var cmp = best == null ? 1 : b.CompareWithoutNames(best);
                if (cmp < 0) return;
                b = b with { Names = NamesKey(chosen.SelectMany(c => c.Items.Values)) };
                if (cmp > 0 || b.BetterThan(best!)) best = b;
                return;
            }
            foreach (var c in pools[p].Candidates)
            {
                var cBlocks = c.Items.Values.Aggregate(0, (m, i) => m | GearCompatibility.BlockedSlotMask(i));
                var cFills = c.Items.Where(kv => kv.Value != null)
                    .Aggregate(0, (m, kv) => m | GearCompatibility.SlotMask(kv.Key));
                if ((cBlocks & occupied) != 0 || (cFills & blocked) != 0) continue;
                chosen[p] = c;
                evaluator.Combine(raws[p], c.Vector, raws[p + 1]);
                Walk(p + 1, blocked | cBlocks, occupied | cFills,
                    empty + c.Items.Values.Count(i => i == null), unq + (c.HasUnquantified ? 1 : 0));
            }
        }

        Walk(0, 0, 0, 0, 0);
        return best!;
    }

    private static Best KeyOf(BuilderResult result, GoalEvaluator evaluator)
    {
        var raw = result.Totals.Select(t => t.Raw).ToArray();
        var stats = evaluator.ActiveGoals.Select(g => BuilderStatCatalog.Get(g.StatId)).ToArray();
        return new Best(evaluator.Shortfall(raw), evaluator.Objective(raw), result.RequirementsMet,
            result.BestSet.Values.Count(i => i == null),
            result.BestSet.Values.Count(i => i != null && stats.Any(s => GearStatReader.HasUnquantified(i, s))),
            NamesKey(result.BestSet.Values));
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Search_MatchesBruteForce(int seed)
    {
        var (items, evaluator, dualWield) = Generate(seed);
        var locked = new Dictionary<string, GearItem?>();

        var unpruned = CandidatePools.Build(items, locked, dualWield, evaluator, prune: false);
        var pruned = CandidatePools.Build(items, locked, dualWield, evaluator);

        // The unpruned weapon pool is exactly the oracle-valid (main, sub) pairs, so the brute force
        // below enumerates every legal weapon pair and nothing else.
        List<GearItem?> mains = [null, .. items.GetValueOrDefault("main") ?? []];
        List<GearItem?> subs = [null, .. items.GetValueOrDefault("sub") ?? []];
        var oraclePairs = mains.SelectMany(m => subs.Select(s => (m, s)))
            .Where(p => OracleWeaponPair(p.m, p.s, dualWield))
            .Select(p => $"{p.m?.Name ?? "-"}|{p.s?.Name ?? "-"}");
        unpruned.Single(p => p.Name == "weapons").Candidates
            .Select(c => $"{c.Items["main"]?.Name ?? "-"}|{c.Items["sub"]?.Name ?? "-"}")
            .Should().BeEquivalentTo(oraclePairs, "weapon pairs must follow the main/sub rules (seed {0}, DW {1})", seed, dualWield);

        var expected = BruteForce(unpruned, evaluator);
        var result = GearBuilderService.Search(pruned, evaluator, TimeSpan.FromSeconds(30), CancellationToken.None);

        result.ProvenOptimal.Should().BeTrue();
        var raw = result.Totals.Select(t => t.Raw).ToArray();
        result.RequirementsMet.Should().Be(expected.Feasible, "feasibility must match brute force (seed {0})", seed);
        GoalEvaluator.Compare(evaluator.Objective(raw), expected.Objective).Should()
            .Be(0, "objective must match brute force (seed {0}): got [{1}], expected [{2}]", seed,
                string.Join(", ", evaluator.Objective(raw)), string.Join(", ", expected.Objective));
        if (!expected.Feasible)
            evaluator.Shortfall(raw).Should().BeApproximately(expected.Shortfall, 1e-9);

        // Tie-break (spec §5.2): more empty slots, then fewer unquantified items, must also match.
        // Item names are compared on the unpruned search below: dominance pruning may legitimately drop
        // a lower-named item that only ties after capping (e.g. MND 12 vs 10 under cap 10).
        var actual = KeyOf(result, evaluator);
        actual.Empty.Should().Be(expected.Empty, "empty slots must match brute force (seed {0})", seed);
        actual.Unquantified.Should().Be(expected.Unquantified, "unquantified count must match brute force (seed {0})", seed);

        // On the unpruned pools the search must return the brute-force set on the FULL order, names included.
        var unprunedResult = GearBuilderService.Search(unpruned, evaluator, TimeSpan.FromSeconds(30), CancellationToken.None);
        unprunedResult.ProvenOptimal.Should().BeTrue();
        var full = KeyOf(unprunedResult, evaluator);
        (full.BetterThan(expected) || expected.BetterThan(full)).Should().BeFalse(
            "the unpruned search must match brute force on the full order (seed {0}): got {1}, expected {2}", seed,
            $"E={full.Empty} U={full.Unquantified} [{full.Names}]", $"E={expected.Empty} U={expected.Unquantified} [{expected.Names}]");
        full.Names.Should().Be(expected.Names, "seed {0}", seed);

        // The returned set is valid: no item in a slot an item blocks (no head under a cloak, no legs with Onca
        // Suit), and the totals match the returned items.
        GearCompatibility.Conflicts(result.BestSet).Should().BeFalse("the returned set must not equip a blocked slot (seed {0})", seed);
        GearCompatibility.Conflicts(unprunedResult.BestSet).Should().BeFalse("seed {0}", seed);
        OracleWeaponPair(result.BestSet.GetValueOrDefault("main"), result.BestSet.GetValueOrDefault("sub"), dualWield)
            .Should().BeTrue("the returned weapon pair must be legal (seed {0})", seed);
        var recomputed = evaluator.BaseVector();
        var stats = evaluator.ActiveGoals.Select(g => BuilderStatCatalog.Get(g.StatId)).ToArray();
        foreach (var item in result.BestSet.Values)
            evaluator.Combine(recomputed, stats.Select(s => GearStatReader.Contribution(item, s)).ToArray(), recomputed);
        recomputed.Should().Equal(raw);
    }

    [Fact]
    public void Search_TiesOnCappedObjective_PrefersFewestItemsThenNames()
    {
        // Reviewer repro: MND capped at 10, four single items of MND 10. Any one item reaches the cap;
        // the tie-break wants the most empty slots (one item), then the ordinal-first name ("Aaa").
        var mnd10 = new Dictionary<string, JsonElement> { ["MND"] = JsonSerializer.SerializeToElement(10) };
        GearItem Of(string name, string type) => new() { Name = name, Type = type, Jobs = ["WHM"], AdditionalData = mnd10 };
        var items = new Dictionary<string, IReadOnlyList<GearItem>>
        {
            ["head"] = [Of("Zed", "Head")],
            ["neck"] = [Of("Yak", "Neck")],
            ["legs"] = [Of("Aaa", "Legs")],
            ["feet"] = [Of("Bee", "Feet")],
        };
        var evaluator = new GoalEvaluator([new StatGoal("MND", StatGoalKind.Maximize, Cap: 10)]);
        var pools = CandidatePools.Build(items, new Dictionary<string, GearItem?>(), false, evaluator);

        var result = GearBuilderService.Search(pools, evaluator, TimeSpan.FromSeconds(10), CancellationToken.None);

        result.ProvenOptimal.Should().BeTrue();
        result.BestSet.Where(kv => kv.Value != null).Select(kv => $"{kv.Key}={kv.Value!.Name}")
            .Should().Equal("legs=Aaa");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Search_TieCut_CountsGainOfGoalBelowCapWhenAnotherIsOverCap(bool prune)
    {
        // Re-review counterexample: MND (cap 10) and HP (cap 5) share priority 1. Aaa (MND -5, HP +5)
        // adds +5 to the term when MND is already over its cap, although its raw signed sum is 0.
        // Best: Hat + Aaa (10 + 5 = 15, two items); a 3-item set also reaches 15.
        GearItem Of(string name, string type, int mnd = 0, int hp = 0)
        {
            var data = new Dictionary<string, JsonElement>();
            if (mnd != 0) data["MND"] = JsonSerializer.SerializeToElement(mnd);
            if (hp != 0) data["HP"] = JsonSerializer.SerializeToElement(hp);
            return new GearItem { Name = name, Type = type, Jobs = ["WHM"], AdditionalData = data };
        }
        var items = new Dictionary<string, IReadOnlyList<GearItem>>
        {
            ["head"] = [Of("Hat", "Head", mnd: 15)],
            ["body"] = [Of("Body", "Body", mnd: 12)],
            ["feet"] = [Of("Feet M", "Feet", mnd: 9), Of("Feet A", "Feet", hp: 3)],
            ["legs"] = [Of("Aaa", "Legs", mnd: -5, hp: 5)],
            ["hands"] = [Of("Hands", "Hands", hp: 2)],
        };
        var evaluator = new GoalEvaluator(
        [
            new StatGoal("MND", StatGoalKind.Maximize, Priority: 1, Cap: 10),
            new StatGoal("HP", StatGoalKind.Maximize, Priority: 1, Cap: 5)
        ]);
        var pools = CandidatePools.Build(items, new Dictionary<string, GearItem?>(), false, evaluator, prune);

        var result = GearBuilderService.Search(pools, evaluator, TimeSpan.FromSeconds(10), CancellationToken.None);

        result.ProvenOptimal.Should().BeTrue();
        evaluator.Objective(result.Totals.Select(t => t.Raw).ToArray()).Should().Equal(15);
        result.BestSet.Where(kv => kv.Value != null).Select(kv => $"{kv.Key}={kv.Value!.Name}")
            .Should().BeEquivalentTo(["head=Hat", "legs=Aaa"]);
    }

    [Fact]
    public void Search_TiesOnCappedObjective_KeepsWeaponWithoutSub()
    {
        // (Club, Shield) strictly dominates (Club, empty) on raw MND, but both cap at 10:
        // the pruning must not drop (Club, empty), which wins on empty slots.
        var mnd = (int v) => new Dictionary<string, JsonElement> { ["MND"] = JsonSerializer.SerializeToElement(v) };
        var items = new Dictionary<string, IReadOnlyList<GearItem>>
        {
            ["main"] = [new GearItem { Name = "Club", Type = "Weapon", SkillType = "Club", Jobs = ["WHM"], AdditionalData = mnd(10) }],
            ["sub"] = [new GearItem { Name = "Shield", Type = "Shield", Jobs = ["WHM"], AdditionalData = mnd(5) }],
        };
        var evaluator = new GoalEvaluator([new StatGoal("MND", StatGoalKind.Maximize, Cap: 10)]);
        var pools = CandidatePools.Build(items, new Dictionary<string, GearItem?>(), false, evaluator);

        var result = GearBuilderService.Search(pools, evaluator, TimeSpan.FromSeconds(10), CancellationToken.None);

        result.BestSet["main"]?.Name.Should().Be("Club");
        result.BestSet["sub"].Should().BeNull();
    }

    [Fact]
    public void Search_TiesOnObjective_PrefersFewerUnquantified()
    {
        var a = new GearItem
        {
            Name = "Aaa", Type = "Head", Jobs = ["WHM"],
            AdditionalData = new Dictionary<string, JsonElement>
            {
                ["MND"] = JsonSerializer.SerializeToElement(10),
                ["Unquantified"] = JsonSerializer.SerializeToElement(new[] { "MND" })
            }
        };
        var b = new GearItem
        {
            Name = "Bbb", Type = "Legs", Jobs = ["WHM"],
            AdditionalData = new Dictionary<string, JsonElement> { ["MND"] = JsonSerializer.SerializeToElement(10) }
        };
        var items = new Dictionary<string, IReadOnlyList<GearItem>> { ["head"] = [a], ["legs"] = [b] };
        var evaluator = new GoalEvaluator([new StatGoal("MND", StatGoalKind.Maximize, Cap: 10)]);
        var pools = CandidatePools.Build(items, new Dictionary<string, GearItem?>(), false, evaluator);

        var result = GearBuilderService.Search(pools, evaluator, TimeSpan.FromSeconds(10), CancellationToken.None);

        result.BestSet.Where(kv => kv.Value != null).Select(kv => kv.Value!.Name).Should().Equal("Bbb");
    }

    [Fact]
    public void Search_SameNameRareDominators_PicksAlphaPlusX()
    {
        var mnd = (int v) => new Dictionary<string, JsonElement> { ["MND"] = JsonSerializer.SerializeToElement(v) };
        var items = new Dictionary<string, IReadOnlyList<GearItem>>
        {
            ["ring1"] =
            [
                new GearItem { Name = "Alpha", Type = "Ring", Jobs = ["WHM"], AdditionalData = mnd(10) },
                new GearItem { Name = "Alpha", Type = "Ring", Jobs = ["WHM"], AdditionalData = mnd(10) },
                new GearItem { Name = "X", Type = "Ring", Jobs = ["WHM"], AdditionalData = mnd(5) },
            ]
        };
        var evaluator = new GoalEvaluator([new StatGoal("MND", StatGoalKind.Maximize)]);
        var pools = CandidatePools.Build(items, new Dictionary<string, GearItem?>(), false, evaluator);

        var result = GearBuilderService.Search(pools, evaluator, TimeSpan.FromSeconds(10), CancellationToken.None);

        result.Totals.Single().Raw.Should().Be(15);
        new[] { result.BestSet["ring1"]?.Name, result.BestSet["ring2"]?.Name }.Should().BeEquivalentTo(["Alpha", "X"]);
    }
}
