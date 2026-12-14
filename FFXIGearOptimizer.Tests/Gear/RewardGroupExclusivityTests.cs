using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Jobs.Models;
using FFXIGearOptimizer.Core.Jobs.Services;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Mechanics.Services;
using FFXIGearOptimizer.Core.Missions;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.Core.Repositories;
using FFXIGearOptimizer.Core.Enemies.Models;
using Moq;
using static FFXIGearOptimizer.Tests.Builder.GearBuilderSearchTests;

using FFXIGearOptimizer.Tests.Mechanics;

namespace FFXIGearOptimizer.Tests.Gear;

/// <summary>
/// A set holds at most one item of each exclusive reward group (<see cref="MissionCatalog.Groups"/>), across slots:
/// Aesir Torque (neck) and Aesir Mantle (back) never go together. The hill climb and the builder both enforce it.
/// </summary>
public class RewardGroupExclusivityTests
{
    private static readonly string[] AllSlots =
        ["main", "sub", "ranged", "ammo", "head", "neck", "ear1", "ear2", "body", "hands", "ring1", "ring2", "back", "waist", "legs", "feet"];

    /// <summary>True when no two items of <paramref name="set"/> share a reward group (checked through the catalog directly).</summary>
    private static bool OneItemPerGroup(IReadOnlyDictionary<string, GearItem?> set) =>
        set.Values.OfType<GearItem>().Select(i => MissionCatalog.GroupOf(i.Name)?.Id).OfType<string>()
            .GroupBy(id => id).All(g => g.Count() == 1);

    // ---- the rule ------------------------------------------------------------------------------

    [Fact]
    public void AesirTorqueAndAesirMantle_AreExclusive()
    {
        var torque = new GearItem { Name = "Aesir Torque", Type = "Neck" };
        var mantle = new GearItem { Name = "Aesir Mantle", Type = "Back" };
        var pendant = new GearItem { Name = "Aesir Ear Pendant", Type = "Earring" };
        var colossus = new GearItem { Name = "Colossus's Torque", Type = "Neck" };

        GearCompatibility.AreExclusive(torque, mantle).Should().BeTrue();
        GearCompatibility.AreExclusive(mantle, torque).Should().BeTrue();
        GearCompatibility.AreExclusive(pendant, mantle).Should().BeTrue();
        GearCompatibility.AreExclusive(torque, colossus).Should().BeFalse("different groups");
        GearCompatibility.HasExclusivityGroup(torque).Should().BeTrue();
        GearCompatibility.HasExclusivityGroup(new GearItem { Name = "Fotia Gorget", Type = "Neck" }).Should().BeFalse();
    }

    [Fact]
    public void VrAndAdoulinRings_StillExclusive()
    {
        GearItem Ring(string name) => new() { Name = name, Type = "Ring" };

        // Voracious Beast rings, by their data names (the data spells "ring" in lower case).
        GearCompatibility.AreExclusive(Ring("Medada's Ring"), Ring("Gurebu-Ogurebu's Ring")).Should().BeTrue();
        GearCompatibility.AreExclusive(Ring("Lehko Habhoka's ring"), Ring("Ephramad's Ring")).Should().BeTrue();
        GearCompatibility.AreExclusive(Ring("Cornelia's Ring"), Ring("Ragelise's Ring")).Should().BeTrue();
        GearCompatibility.AreExclusive(Ring("Fickblix's Ring"), Ring("Medada's Ring")).Should().BeTrue();
        // An augmented copy is in its base item's group.
        GearCompatibility.AreExclusive(Ring("Medada's Ring (Augmented)"), Ring("Cornelia's Ring")).Should().BeTrue();

        // Adoulin rings, +1 and NQ alike.
        GearCompatibility.AreExclusive(Ring("Adoulin Ring +1"), Ring("Gorney Ring +1")).Should().BeTrue();
        GearCompatibility.AreExclusive(Ring("Vocane Ring +1"), Ring("Woltaris Ring")).Should().BeTrue();

        GearCompatibility.AreExclusive(Ring("Medada's Ring"), Ring("Vocane Ring +1")).Should().BeFalse("different groups");
        GearCompatibility.AreExclusive(Ring("Stikini Ring +1"), Ring("Chirich Ring +1")).Should().BeFalse();
        GearCompatibility.HasExclusivityGroup(Ring("Ephramad's Ring")).Should().BeTrue();
        GearCompatibility.HasExclusivityGroup(Ring("Gorney Ring")).Should().BeTrue();
    }

    [Fact]
    public void JseEarringAndBalder_StillExclusive()
    {
        GearCompatibility.AreExclusive(new GearItem { Name = "Ebers Earring +1", Type = "Earring" },
            new GearItem { Name = "Balder Earring +1", Type = "Earring" }).Should().BeTrue();
    }

    // ---- hill climb ----------------------------------------------------------------------------

    private static OptimizationService HillClimbService(Dictionary<string, List<GearItem>> bySlot)
    {
        var gear = new Mock<IGearService>();
        gear.Setup(m => m.GetEquipmentBySlot(It.IsAny<string>()))
            .ReturnsAsync((string slot) => bySlot.TryGetValue(slot, out var list) ? list : new List<GearItem>());
        var traits = new Mock<ITraitService>();
        traits.Setup(m => m.GetActiveTraitsAsync(It.IsAny<string>(), It.IsAny<int>()))
            .ReturnsAsync(Enumerable.Empty<JobTrait>());
        // STR is the sum of the set's items (the goal reader is the search's seam; the engine is not under test here).
        var stats = new TestStatSource((_, goal, set) => goal == "STR" ? set.Values.Where(v => v != null).Sum(v => v!.STR) : null);
        return new OptimizationService(gear.Object, traits.Object,
            new OptimizerState(), new PlayerState(TestStaticData.JobData()), stats, new Mock<IRepository<Enemy>>().Object) { AllowStatOnlyGoals = true };
    }

    private static OptimizationRequest StrRequest(Dictionary<string, GearItem?> seed, params string[] locked) =>
        new([], [], [.. locked], "WAR", "NONE", 99, 0, 0, seed, Goals: [new("STR", StatGoalKind.Maximize)]);

    private static GearItem Neck(string name, int str) => new() { Name = name, Jobs = ["All"], Type = "Neck", STR = str };
    private static GearItem Back(string name, int str) => new() { Name = name, Jobs = ["All"], Type = "Back", STR = str };

    [Fact]
    public async Task HillClimb_NoCharacter_NeverReturnsTwoItemsOfOneGroup()
    {
        // Aesir Torque and Aesir Mantle are each the best of their slot; together they would score 50.
        var service = HillClimbService(new()
        {
            ["neck"] = [Neck("Plain Torque", 5), Neck("Aesir Torque", 30)],
            ["back"] = [Back("Plain Mantle", 10), Back("Aesir Mantle", 20)]
        });

        var result = await service.OptimizeGoalsAsync(StrRequest([]));

        OneItemPerGroup(result.BestSet).Should().BeTrue();
        result.BestSet["neck"]!.Name.Should().Be("Aesir Torque");
        result.BestSet["back"]!.Name.Should().Be("Plain Mantle");
        result.Totals.Single().Raw.Should().Be(40);
    }

    [Fact]
    public async Task HillClimb_SeedWithTwoGroupItems_ReturnsValidSet()
    {
        var torque = Neck("Aesir Torque", 30);
        var mantle = Back("Aesir Mantle", 20);
        var service = HillClimbService(new()
        {
            ["neck"] = [Neck("Plain Torque", 5), torque],
            ["back"] = [Back("Plain Mantle", 10), mantle]
        });

        // Neither slot locked: the seed's conflict is resolved and the search finds the best valid set.
        var free = await service.OptimizeGoalsAsync(StrRequest(new() { ["neck"] = torque, ["back"] = mantle }));
        OneItemPerGroup(free.BestSet).Should().BeTrue();
        free.Totals.Single().Raw.Should().Be(40);

        // The back is locked: it keeps Aesir Mantle, so the neck can't hold Aesir Torque.
        var locked = await service.OptimizeGoalsAsync(StrRequest(new() { ["neck"] = torque, ["back"] = mantle }, "back"));
        OneItemPerGroup(locked.BestSet).Should().BeTrue();
        locked.BestSet["back"]!.Name.Should().Be("Aesir Mantle");
        locked.BestSet["neck"]!.Name.Should().Be("Plain Torque");
        locked.Totals.Single().Raw.Should().Be(25);
    }

    [Fact]
    public async Task HillClimb_SeedWithTwoGroupItems_LockedNeckWins()
    {
        var torque = Neck("Aesir Torque", 1);
        var mantle = Back("Aesir Mantle", 50);
        var service = HillClimbService(new()
        {
            ["neck"] = [Neck("Plain Torque", 5), torque],
            ["back"] = [Back("Plain Mantle", 10), mantle]
        });

        var result = await service.OptimizeGoalsAsync(StrRequest(new() { ["neck"] = torque, ["back"] = mantle }, "neck"));

        OneItemPerGroup(result.BestSet).Should().BeTrue();
        result.BestSet["neck"]!.Name.Should().Be("Aesir Torque");
        result.BestSet["back"]!.Name.Should().Be("Plain Mantle");
    }

    // ---- builder -------------------------------------------------------------------------------

    private static IReadOnlyList<Pool> Pools(Dictionary<string, List<GearItem>> items, GoalEvaluator evaluator,
        bool prune = true, Dictionary<string, GearItem?>? locked = null) =>
        CandidatePools.Build(items.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<GearItem>)kv.Value),
            locked ?? new Dictionary<string, GearItem?>(), false, evaluator, prune);

    [Fact]
    public void Builder_NoCharacter_NeverReturnsTwoItemsOfOneGroup()
    {
        var evaluator = new GoalEvaluator([new StatGoal("MND", StatGoalKind.Maximize)]);
        var items = new Dictionary<string, List<GearItem>>
        {
            ["neck"] = [Item("Plain Torque", "Neck", mnd: 5), Item("Aesir Torque", "Neck", mnd: 30)],
            ["back"] = [Item("Plain Mantle", "Back", mnd: 10), Item("Aesir Mantle", "Back", mnd: 20)],
            ["ear1"] = [Item("Plain Earring", "Earring", mnd: 2), Item("Aesir Ear Pendant", "Earring", mnd: 25),
                        Item("Other Earring", "Earring", mnd: 1)]
        };

        var result = GearBuilderService.Search(Pools(items, evaluator), evaluator, TimeSpan.FromSeconds(30), CancellationToken.None);

        result.ProvenOptimal.Should().BeTrue();
        OneItemPerGroup(result.BestSet).Should().BeTrue();
        // Best valid: Aesir Torque (30) + Plain Mantle (10) + Plain Earring + Other Earring (3) = 43.
        result.Totals.Single(t => t.StatId == "MND").Raw.Should().Be(43);
        result.BestSet["neck"]!.Name.Should().Be("Aesir Torque");

        // With the back locked to Aesir Mantle, no other Aesir item may join it.
        var locked = new Dictionary<string, GearItem?> { ["back"] = items["back"][1] };
        var lockedResult = GearBuilderService.Search(Pools(items, evaluator, locked: locked), evaluator,
            TimeSpan.FromSeconds(30), CancellationToken.None);
        OneItemPerGroup(lockedResult.BestSet).Should().BeTrue();
        lockedResult.BestSet["back"]!.Name.Should().Be("Aesir Mantle");
        lockedResult.BestSet["neck"]!.Name.Should().Be("Plain Torque");
    }

    // M5: two locked items of one reward group can't both be worn; the builder says so instead of a silent odd result.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Builder_TwoLockedItemsOfOneGroup_WarnsAndIsNotMet(bool cooperative)
    {
        var torque = Item("Aesir Torque", "Neck", mnd: 30);
        var mantle = Item("Aesir Mantle", "Back", mnd: 20);
        var items = new Dictionary<string, List<GearItem>>
        {
            ["neck"] = [Item("Plain Torque", "Neck", mnd: 5), torque],
            ["back"] = [Item("Plain Mantle", "Back", mnd: 10), mantle],
            ["head"] = [Item("Plain Hat", "Head", mnd: 3)]
        };
        var locked = new Dictionary<string, GearItem?> { ["neck"] = torque, ["back"] = mantle };

        var result = await Service(items, cooperative).BuildAsync(
            Request([new StatGoal("MND", StatGoalKind.Maximize)], locked), ct: TestContext.Current.CancellationToken);

        result.Warnings.Should().Contain("Aesir Torque and Aesir Mantle are the same reward group; only one can be worn");
        result.RequirementsMet.Should().BeFalse();
        result.BestSet["neck"]!.Name.Should().Be("Aesir Torque");
        result.BestSet["back"]!.Name.Should().Be("Aesir Mantle");
    }

    [Fact]
    public void LockedConflictWarnings_OneGroupItemPerGroup_IsEmpty()
    {
        var locked = new Dictionary<string, GearItem?>
        {
            ["neck"] = Item("Aesir Torque", "Neck"),
            ["back"] = Item("Plain Mantle", "Back"),
            ["head"] = null
        };
        GearBuilderService.LockedConflictWarnings(locked).Should().BeEmpty();
        GearBuilderService.LockedConflictWarnings(null).Should().BeEmpty();
    }

    [Fact]
    public async Task Builder_LockedItemsThatGoTogether_HaveNoConflictWarning()
    {
        var torque = Item("Aesir Torque", "Neck", mnd: 30);
        var items = new Dictionary<string, List<GearItem>>
        {
            ["neck"] = [torque],
            ["back"] = [Item("Plain Mantle", "Back", mnd: 10), Item("Aesir Mantle", "Back", mnd: 20)]
        };

        var result = await Service(items).BuildAsync(
            Request([new StatGoal("MND", StatGoalKind.Maximize)], new() { ["neck"] = torque }),
            ct: TestContext.Current.CancellationToken);

        result.Warnings.Should().BeEmpty();
        result.BestSet["back"]!.Name.Should().Be("Plain Mantle");
    }

    /// <summary>Random items over slots with reward-group items in several of them (Aesir, Nesanica, Colossus).</summary>
    private static (Dictionary<string, List<GearItem>> Items, GoalEvaluator Evaluator) Generate(int seed)
    {
        var rng = new Random(seed);
        var evaluator = new GoalEvaluator(
        [
            new StatGoal("MND", StatGoalKind.Maximize, Priority: 1, Cap: rng.Next(2) == 0 ? rng.Next(20, 80) : null),
            new StatGoal("HP", StatGoalKind.Maximize, Priority: 2)
        ]);
        GearItem I(string name, string type) => Item(name, type, mnd: rng.Next(0, 20),
            extra: new Dictionary<string, double> { ["HP"] = rng.Next(0, 4) * 10 });

        List<GearItem> Slot(string type, int plain, params string[] groupItems) =>
            [.. Enumerable.Range(0, plain).Select(k => I($"{type} {k}", type)),
             .. groupItems.Where(_ => rng.Next(4) != 0).Select(n => I(n, type))];

        var items = new Dictionary<string, List<GearItem>>
        {
            ["neck"] = Slot("Neck", rng.Next(1, 4), "Aesir Torque", "Nesanica Torque", "Colossus's Torque"),
            ["back"] = Slot("Back", rng.Next(1, 4), "Aesir Mantle", "Colossus's Mantle"),
            ["waist"] = Slot("Waist", rng.Next(1, 3), "Nesanica Belt"),
            ["ear1"] = Slot("Earring", rng.Next(1, 4), "Aesir Ear Pendant", "Colossus's Earring"),
            ["ring1"] = Slot("Ring", rng.Next(1, 4), "Nesanica Ring", "Medada's Ring", "Ephramad's Ring")
        };
        return (items, evaluator);
    }

    /// <summary>The best (objective, then most empty slots) over every valid combination of the unpruned pools, groups checked by the catalog.</summary>
    private static (double[] Objective, int Empty) BruteForce(IReadOnlyList<Pool> pools, GoalEvaluator evaluator)
    {
        double[]? best = null;
        var bestEmpty = -1;
        var chosen = new Candidate[pools.Count];
        void Walk(int p)
        {
            if (p == pools.Count)
            {
                var set = chosen.SelectMany(c => c.Items).ToDictionary(kv => kv.Key, kv => kv.Value);
                if (!OneItemPerGroup(set)) return;
                var raw = evaluator.BaseVector();
                foreach (var c in chosen) evaluator.Combine(raw, c.Vector, raw);
                var objective = evaluator.Objective(raw);
                var empty = set.Values.Count(i => i == null);
                var cmp = best == null ? 1 : GoalEvaluator.Compare(objective, best);
                if (cmp > 0 || (cmp == 0 && empty > bestEmpty))
                {
                    best = objective;
                    bestEmpty = empty;
                }
                return;
            }
            foreach (var c in pools[p].Candidates)
            {
                chosen[p] = c;
                Walk(p + 1);
            }
        }
        Walk(0);
        return (best!, bestEmpty);
    }

    public static IEnumerable<object[]> Seeds() => Enumerable.Range(0, 60).Select(s => new object[] { s });

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Builder_NarrowedEqualsUnnarrowed(int seed)
    {
        var (items, evaluator) = Generate(seed);
        var pruned = Pools(items, evaluator);
        var unpruned = Pools(items, evaluator, prune: false);

        var narrowed = GearBuilderService.Search(pruned, evaluator, TimeSpan.FromSeconds(30), CancellationToken.None);
        var full = GearBuilderService.Search(unpruned, evaluator, TimeSpan.FromSeconds(30), CancellationToken.None);
        var expected = BruteForce(unpruned, evaluator);

        foreach (var result in new[] { narrowed, full })
        {
            result.ProvenOptimal.Should().BeTrue();
            OneItemPerGroup(result.BestSet).Should().BeTrue("seed {0}", seed);
            var raw = result.Totals.Select(t => t.Raw).ToArray();
            GoalEvaluator.Compare(evaluator.Objective(raw), expected.Objective).Should().Be(0, "seed {0}", seed);
            result.BestSet.Values.Count(i => i == null).Should().Be(expected.Empty + (AllSlots.Length - CountSlots(unpruned)), "seed {0}", seed);
        }
    }

    private static int CountSlots(IReadOnlyList<Pool> pools) => pools.Sum(p => p.Candidates[0].Items.Count);

    [Fact]
    public async Task Builder_CooperativePausedSearch_KeepsTheGroupMask()
    {
        // Many tied sets over many tasks, with group items the best of their slots; a zero slice pauses every
        // 1024 nodes and resumes the rest of the subtree as new tasks, which must carry the used groups.
        var items = new Dictionary<string, List<GearItem>>();
        string[] slots = ["head", "neck", "body", "hands", "back", "waist", "legs", "feet", "ear1", "ring1"];
        string[] types = ["Head", "Neck", "Body", "Hands", "Back", "Waist", "Legs", "Feet", "Earring", "Ring"];
        var groupNames = new Dictionary<string, string[]>
        {
            ["neck"] = ["Aesir Torque", "Nesanica Torque"], ["back"] = ["Aesir Mantle"], ["waist"] = ["Nesanica Belt"],
            ["ear1"] = ["Aesir Ear Pendant"], ["ring1"] = ["Nesanica Ring"]
        };
        for (var s = 0; s < slots.Length; s++)
        {
            var list = Enumerable.Range(0, 8)
                .Select(k => Item($"{types[s]} {k}", types[s], mnd: (k * 7 + s) % 9, pdt: -((k * 5 + s) % 4),
                    extra: new Dictionary<string, double> { ["HP"] = 10 * ((k * 3 + s) % 5) }))
                .ToList();
            foreach (var name in groupNames.GetValueOrDefault(slots[s]) ?? [])
                list.Add(Item(name, types[s], mnd: 12, pdt: -3, extra: new Dictionary<string, double> { ["HP"] = 50 }));
            items[slots[s]] = list;
        }
        var evaluator = new GoalEvaluator(
        [
            new StatGoal("Physical Reduction", StatGoalKind.AtLeast, 20),
            new StatGoal("MND", StatGoalKind.Maximize, Priority: 1, Cap: 90),
            new StatGoal("HP", StatGoalKind.Maximize, Priority: 2, Cap: 400)
        ]);
        var pools = Pools(items, evaluator);

        var parallel = GearBuilderService.Search(pools, evaluator, TimeSpan.FromSeconds(30), CancellationToken.None);
        var yields = 0;
        var cooperative = await GearBuilderService.SearchCooperativeAsync(pools, evaluator, TimeSpan.FromSeconds(30),
            CancellationToken.None, new SearchLimits(TaskDepth: 1, YieldSlice: TimeSpan.Zero), yieldAsync: () =>
            {
                yields++;
                return Task.CompletedTask;
            });

        parallel.ProvenOptimal.Should().BeTrue();
        cooperative.ProvenOptimal.Should().BeTrue();
        OneItemPerGroup(parallel.BestSet).Should().BeTrue();
        OneItemPerGroup(cooperative.BestSet).Should().BeTrue();
        string Key(BuilderResult r) => string.Join(",", AllSlots.Select(s => r.BestSet.GetValueOrDefault(s)?.Name ?? "-"));
        Key(cooperative).Should().Be(Key(parallel));
        cooperative.Stats.NodesVisited.Should().BeGreaterThan(1024, "the search must pause at least once");
    }
}
