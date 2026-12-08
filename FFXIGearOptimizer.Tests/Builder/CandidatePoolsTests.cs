using System.Text.Json;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Tests.Builder;

public class CandidatePoolsTests
{
    private static readonly GoalEvaluator MndHp = new(new[]
    {
        new StatGoal("MND", StatGoalKind.Maximize),
        new StatGoal("HP", StatGoalKind.Maximize)
    });

    private static GearItem Item(string name, string type, int mnd = 0, int hp = 0, string skill = "",
        params string[] unquantified)
    {
        Dictionary<string, JsonElement>? data = unquantified.Length == 0
            ? null
            : new Dictionary<string, JsonElement> { ["Unquantified"] = JsonSerializer.SerializeToElement(unquantified) };
        return new GearItem { Name = name, Type = type, MND = mnd, HP = hp, SkillType = skill, AdditionalData = data };
    }

    private static IReadOnlyList<Pool> Build(Dictionary<string, List<GearItem>> items,
        Dictionary<string, GearItem?>? locked = null, bool dualWield = false, GoalEvaluator? evaluator = null)
    {
        var bySlot = items.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<GearItem>)kv.Value);
        return CandidatePools.Build(bySlot, locked ?? new Dictionary<string, GearItem?>(), dualWield, evaluator ?? MndHp);
    }

    private static Pool PoolOf(IReadOnlyList<Pool> pools, string name) => pools.Single(p => p.Name == name);

    private static List<GearItem> ItemsIn(Pool pool) =>
        pool.Candidates.SelectMany(c => c.Items.Values).OfType<GearItem>().Distinct().ToList();

    private static List<IReadOnlyDictionary<string, GearItem?>> AllChoices(Pool pool) =>
        pool.Candidates.SelectMany(c => new[] { c.Items }.Concat(c.Equivalents)).ToList();

    [Fact]
    public void Build_PoolsAreNamedAndOrdered()
    {
        var pools = Build(new Dictionary<string, List<GearItem>>());
        pools.Select(p => p.Name).Should().Equal(
            "weapons", "ranged", "ears", "rings", "head", "neck", "body", "hands", "back", "waist", "legs", "feet");
        pools.Should().OnlyContain(p => p.Candidates.Count == 1 && p.Candidates[0].Items.Values.All(v => v == null));
    }

    [Fact]
    public void Dominates_RespectsGoalDirection()
    {
        var max = new GoalEvaluator(new[] { new StatGoal("MND", StatGoalKind.Maximize) });
        CandidatePools.Dominates(new[] { 5.0 }, new[] { 3.0 }, max).Should().BeTrue();
        CandidatePools.Dominates(new[] { 3.0 }, new[] { 5.0 }, max).Should().BeFalse();

        var atLeast = new GoalEvaluator(new[] { new StatGoal("HP", StatGoalKind.AtLeast, 100) });
        CandidatePools.Dominates(new[] { 50.0 }, new[] { 20.0 }, atLeast).Should().BeTrue();
        CandidatePools.Dominates(new[] { 20.0 }, new[] { 50.0 }, atLeast).Should().BeFalse();

        var min = new GoalEvaluator(new[] { new StatGoal("Enmity", StatGoalKind.Minimize) });
        CandidatePools.Dominates(new[] { -5.0 }, new[] { -3.0 }, min).Should().BeTrue();
        CandidatePools.Dominates(new[] { -3.0 }, new[] { -5.0 }, min).Should().BeFalse();

        var atMost = new GoalEvaluator(new[] { new StatGoal("Enmity", StatGoalKind.AtMost, -10) });
        CandidatePools.Dominates(new[] { -5.0 }, new[] { -3.0 }, atMost).Should().BeTrue();
        CandidatePools.Dominates(new[] { -3.0 }, new[] { -5.0 }, atMost).Should().BeFalse();

        // Mixed directions: every index must be at least as good; equal vectors dominate each other.
        var mixed = new GoalEvaluator(new[]
        {
            new StatGoal("MND", StatGoalKind.Maximize),
            new StatGoal("Enmity", StatGoalKind.Minimize)
        });
        CandidatePools.Dominates(new[] { 10.0, -5.0 }, new[] { 5.0, -3.0 }, mixed).Should().BeTrue();
        CandidatePools.Dominates(new[] { 10.0, -1.0 }, new[] { 5.0, -3.0 }, mixed).Should().BeFalse();
        CandidatePools.Dominates(new[] { 5.0, -3.0 }, new[] { 5.0, -3.0 }, mixed).Should().BeTrue();
    }

    [Fact]
    public void Prune_SingleSlot_DropsDominated_KeepsIncomparable()
    {
        var a = Item("A", "Head", mnd: 10, hp: 10);
        var b = Item("B", "Head", mnd: 5, hp: 5);
        var c = Item("C", "Head", mnd: 1, hp: 50);

        var head = PoolOf(Build(new() { ["head"] = new() { a, b, c } }), "head");

        head.SizeBeforePruning.Should().Be(4);
        head.Candidates.Select(x => x.Items["head"]).Should().BeEquivalentTo(new GearItem?[] { null, a, c });
        head.Candidates.Single(x => x.Items["head"] == a).Vector.Should().Equal(10.0, 10.0);
    }

    [Fact]
    public void Prune_PairSlot_KeepsItemUntilTwoDominators()
    {
        var a = Item("A Ring", "Ring", mnd: 10, hp: 10);
        var b = Item("B Ring", "Ring", mnd: 8, hp: 8);
        var x = Item("X Ring", "Ring", mnd: 5, hp: 5);

        var oneDominator = PoolOf(Build(new() { ["ring1"] = new() { a, x }, ["ring2"] = new() { a, x } }), "rings");
        ItemsIn(oneDominator).Should().Contain(x);
        oneDominator.Candidates.Should().Contain(c => c.Items["ring1"] == a && c.Items["ring2"] == x);

        var twoDominators = PoolOf(Build(new() { ["ring1"] = new() { a, b, x }, ["ring2"] = new() { a, b, x } }), "rings");
        twoDominators.SizeBeforePruning.Should().Be(7); // empty + 3 singles + 3 pairs
        ItemsIn(twoDominators).Should().NotContain(x);
        twoDominators.Candidates.Should().Contain(c => c.Items["ring1"] == a && c.Items["ring2"] == b);
    }

    [Fact]
    public void SizeBeforePruning_SharedPool_LeavesOutPairsThatCannotBeWornTogether()
    {
        // Two copies of a rare ring (same base name) and two VR rings clash; every other pair can be worn.
        var items = new List<GearItem>
        {
            Item("Stikini Ring +1", "Ring", mnd: 8), Item("Stikini Ring +1 (Augmented)", "Ring", mnd: 9),
            Item("Medada's Ring", "Ring", mnd: 10), Item("Gurebu-Ogurebu's Ring", "Ring", mnd: 4),
            Item("A Ring", "Ring", mnd: 1), Item("B Ring", "Ring", hp: 5),
        };
        var expected = 1 + items.Count;
        for (var i = 0; i < items.Count; i++)
            for (var j = i + 1; j < items.Count; j++)
                if (!GearCompatibility.AreExclusive(items[i], items[j]) && !GearCompatibility.AreExclusive(items[j], items[i]))
                    expected++;

        var rings = PoolOf(Build(new() { ["ring1"] = items, ["ring2"] = items }), "rings");

        expected.Should().Be(1 + 6 + 15 - 2);
        rings.SizeBeforePruning.Should().Be(expected);
    }

    [Fact]
    public void Prune_TiedItems_KeepTwoForTheBestPair()
    {
        // Three identical rings dominate each other; pruning must still leave a wearable pair.
        var p = Item("P Ring", "Ring", mnd: 5, hp: 5);
        var q = Item("Q Ring", "Ring", mnd: 5, hp: 5);
        var r = Item("R Ring", "Ring", mnd: 5, hp: 5);

        var rings = PoolOf(Build(new() { ["ring1"] = new() { p, q, r }, ["ring2"] = new() { p, q, r } }), "rings");

        rings.Candidates.Should().Contain(c => c.Vector.SequenceEqual(new[] { 10.0, 10.0 }));
    }

    [Fact]
    public void Prune_DoesNotCountMutuallyExclusiveDominators()
    {
        var medada = Item("Medada's Ring", "Ring", mnd: 10, hp: 10);
        var gurebu = Item("Gurebu-Ogurebu's Ring", "Ring", mnd: 9, hp: 9);
        var x = Item("X Ring", "Ring", mnd: 5, hp: 5);
        GearCompatibility.AreExclusive(medada, gurebu).Should().BeTrue();

        var rings = PoolOf(Build(new() { ["ring1"] = new() { medada, gurebu, x }, ["ring2"] = new() { medada, gurebu, x } }), "rings");

        // Medada's + Gurebu's can't be worn together, so the best pair is Medada's + X.
        ItemsIn(rings).Should().Contain(x);
        rings.Candidates.Should().Contain(c => c.Items["ring1"] == medada && c.Items["ring2"] == x);
        rings.Candidates.Should().NotContain(c =>
            c.Items.Values.Contains(medada) && c.Items.Values.Contains(gurebu));
    }

    [Fact]
    public void Prune_CloakNeverDominatesNormalBody()
    {
        var cloak = Item("Crepuscular Cloak", "Body", mnd: 20, hp: 20);
        var normal = Item("Normal Body", "Body", mnd: 5, hp: 5);
        GearCompatibility.BlocksHead(cloak).Should().BeTrue();

        var body = PoolOf(Build(new() { ["body"] = new() { cloak, normal } }), "body");

        body.Candidates.Select(c => c.Items["body"]).Should().Contain(normal).And.Contain(cloak);
    }

    [Fact]
    public void Prune_NeverDropsUnquantified()
    {
        var headA = Item("A", "Head", mnd: 10, hp: 10);
        var headU = Item("U", "Head", mnd: 1, hp: 1, unquantified: "MND");
        var head = PoolOf(Build(new() { ["head"] = new() { headA, headU } }), "head");
        head.Candidates.Select(c => c.Items["head"]).Should().Contain(headU);
        head.Candidates.Single(c => c.Items["head"] == headU).HasUnquantified.Should().BeTrue();

        var a = Item("A Ring", "Ring", mnd: 10, hp: 10);
        var b = Item("B Ring", "Ring", mnd: 8, hp: 8);
        var u = Item("U Ring", "Ring", mnd: 1, hp: 1, unquantified: "MND");
        var rings = PoolOf(Build(new() { ["ring1"] = new() { a, b, u }, ["ring2"] = new() { a, b, u } }), "rings");
        ItemsIn(rings).Should().Contain(u);

        // An unquantified item doesn't count as a dominator either.
        var bigU = Item("Big U Ring", "Ring", mnd: 20, hp: 20, unquantified: "HP");
        var x = Item("X Ring", "Ring", mnd: 5, hp: 5);
        var rings2 = PoolOf(Build(new() { ["ring1"] = new() { a, bigU, x }, ["ring2"] = new() { a, bigU, x } }), "rings");
        ItemsIn(rings2).Should().Contain(x);
    }

    [Fact]
    public void Equivalents_CollapseIdenticalVectors()
    {
        var a = Item("A", "Head", mnd: 5, hp: 5);
        var a2 = Item("A2", "Head", mnd: 5, hp: 5);
        var zero = Item("Zero", "Head");

        var head = PoolOf(Build(new() { ["head"] = new() { a, a2, zero } }), "head");

        head.Candidates.Should().HaveCount(2);
        var empty = head.Candidates.Single(c => c.Items["head"] == null);
        empty.Equivalents.Select(e => e["head"]).Should().Equal(zero);
        var rep = head.Candidates.Single(c => c.Items["head"] == a);
        rep.Equivalents.Select(e => e["head"]).Should().Equal(a2);
    }

    [Fact]
    public void WeaponPool_OnlyValidPairs()
    {
        var staff = Item("Staff", "Weapon", skill: "Staff");
        var clubA = Item("Club A", "Weapon", skill: "Club");
        var clubB = Item("Club B", "Weapon", skill: "Club");
        var shield = Item("Shield", "Shield");
        var grip = Item("Grip", "Grip");
        var items = new Dictionary<string, List<GearItem>>
        {
            ["main"] = new() { staff, clubA, clubB },
            ["sub"] = new() { clubB, shield, grip }
        };

        bool Has(IEnumerable<IReadOnlyDictionary<string, GearItem?>> choices, GearItem? m, GearItem? s) =>
            choices.Any(c => c["main"] == m && c["sub"] == s);

        var noDw = AllChoices(PoolOf(Build(items, dualWield: false), "weapons"));
        noDw.Should().OnlyContain(c => GearCompatibility.IsWeaponPairValid(c["main"], c["sub"], false));
        Has(noDw, staff, grip).Should().BeTrue();
        Has(noDw, staff, null).Should().BeTrue();
        Has(noDw, clubA, shield).Should().BeTrue();
        Has(noDw, null, null).Should().BeTrue();
        Has(noDw, staff, shield).Should().BeFalse();
        Has(noDw, clubA, clubB).Should().BeFalse();
        Has(noDw, clubA, grip).Should().BeFalse();

        var dw = AllChoices(PoolOf(Build(items, dualWield: true), "weapons"));
        dw.Should().OnlyContain(c => GearCompatibility.IsWeaponPairValid(c["main"], c["sub"], true));
        Has(dw, clubA, clubB).Should().BeTrue();
        Has(dw, staff, shield).Should().BeFalse();
        Has(dw, staff, clubB).Should().BeFalse();
    }

    [Fact]
    public void LockedSlot_PinsItem()
    {
        var a = Item("A", "Head", mnd: 10, hp: 10);
        var b = Item("B", "Head", mnd: 1, hp: 1);
        var r1 = Item("R1 Ring", "Ring", mnd: 10);
        var r2 = Item("R2 Ring", "Ring", hp: 10);
        var r3 = Item("R3 Ring", "Ring", mnd: 3, hp: 3);

        var pools = Build(
            new() { ["head"] = new() { a, b }, ["ring1"] = new() { r1, r2, r3 }, ["ring2"] = new() { r1, r2, r3 } },
            new Dictionary<string, GearItem?> { ["head"] = b, ["ring2"] = r3 });

        var head = PoolOf(pools, "head");
        head.Candidates.Should().ContainSingle();
        head.Candidates[0].Items["head"].Should().BeSameAs(b);

        var rings = PoolOf(pools, "rings");
        rings.Candidates.Should().OnlyContain(c => c.Items["ring2"] == r3);
        rings.Candidates.Should().Contain(c => c.Items["ring1"] == r1).And.Contain(c => c.Items["ring1"] == r2);
        rings.Candidates.Should().NotContain(c => c.Items["ring1"] == r3);
    }
}
