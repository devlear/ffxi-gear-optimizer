using System.Text.Json;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Mechanics.Services;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Tests.Mechanics;

public class CandidateNarrowerTests
{
    private static readonly NarrowingInput[] HpHigher = [new("HP", InputDirection.Higher)];

    private static GearItem Item(string name, string type, int hp = 0) => new() { Name = name, Type = type, HP = hp };

    /// <summary>Raw stats read from a per-name table; items not in it fall back to their HP.</summary>
    private static Func<GearItem, IReadOnlyDictionary<string, double>> Stats(
        Dictionary<string, Dictionary<string, double>>? byName = null) =>
        item => byName != null && byName.TryGetValue(item.Name, out var stats)
            ? stats
            : new Dictionary<string, double> { ["HP"] = item.HP };

    private static List<string?> Names(IEnumerable<GearItem?> items) => items.Select(i => i?.Name).ToList();

    private static OptimizationRequest Request(
        List<OptimizationObjective> objectives, List<OptimizationConstraint>? constraints = null) =>
        new(objectives, constraints ?? [], [], "WHM", "THF", 99, 0, 0, []);

    [Fact]
    public void Narrow_DominatedRing_DroppedOnlyWithTwoNamedDominators()
    {
        var a = Item("A", "Ring", 50);
        var b = Item("B", "Ring", 40);
        var c = Item("C", "Ring", 30);

        Names(CandidateNarrower.Narrow("ring1", [a, b, c], HpHigher, Stats(), null)).Should().Equal("A", "B");
        Names(CandidateNarrower.Narrow("ring2", [a, c], HpHigher, Stats(), null)).Should().Equal("A", "C");
    }

    [Fact]
    public void Narrow_PairedSlotChain_KeepsTopTwo()
    {
        var rings = new List<GearItem> { Item("A", "Ring", 50), Item("B", "Ring", 40), Item("C", "Ring", 30), Item("D", "Ring", 20) };

        Names(CandidateNarrower.Narrow("ring1", rings, HpHigher, Stats(), null)).Should().Equal("A", "B");
    }

    [Fact]
    public void Narrow_NoWantedInputs_ReturnsCopy()
    {
        // Smite never takes part in dominance, so this run wants no input at all.
        var items = new List<GearItem> { Item("A", "Body", 50), Item("B", "Body", 30) };

        var kept = CandidateNarrower.Narrow("body", items, [new("Smite", InputDirection.Higher)], Stats(), null);

        kept.Should().NotBeSameAs(items);
        Names(kept).Should().Equal("A", "B");
    }

    [Fact]
    public void Narrow_PairedSlot_SameNameDominatorsCountOnce()
    {
        // Two augment variants of one ring share a Name, so they count as a single dominator.
        var a1 = new GearItem { Name = "A", Name2 = "A (path A)", Type = "Ring", HP = 50 };
        var a2 = new GearItem { Name = "A", Name2 = "A (path B)", Type = "Ring", HP = 45 };
        var c = Item("C", "Ring", 30);

        Names(CandidateNarrower.Narrow("ear1", [a1, a2, c], HpHigher, Stats(), null)).Should().Equal("A", "A", "C");
    }

    [Fact]
    public void Narrow_SingleSlot_OneDominatorEnough()
    {
        var a = Item("A", "Body", 50);
        var b = Item("B", "Body", 30);

        Names(CandidateNarrower.Narrow("body", [a, b], HpHigher, Stats(), null)).Should().Equal("A");
    }

    [Fact]
    public void Narrow_MinimizeFlipsDirection()
    {
        var a = Item("A", "Body", 50);
        var b = Item("B", "Body", 30);
        var inputs = CandidateNarrower.InputsFor(Request([new("HP", OptimizationTarget.Minimize)]));

        // HP is HP × (1 + HP%/100), so HP% is an input too.
        inputs.Should().Equal(new NarrowingInput("HP", InputDirection.Lower), new NarrowingInput("HP%", InputDirection.Lower));
        Names(CandidateNarrower.Narrow("body", [a, b], inputs!, Stats(), null)).Should().Equal("B");
    }

    [Fact]
    public void Narrow_SeedItemNeverDropped()
    {
        var a = Item("A", "Body", 50);
        var b = Item("B", "Body", 30);

        Names(CandidateNarrower.Narrow("body", [a, b], HpHigher, Stats(), Item("B", "Body", 30)))
            .Should().Equal("A", "B");
    }

    // The stat source names the items narrowing must keep (item effects, set pieces): IHillClimbRunStats.AlwaysKeep.
    private static bool KeepAdhemar(GearItem i) => i.Name == "Adhemar Wrist. +1";

    [Fact]
    public void Narrow_AlwaysKeptItem_IsKept()
    {
        var better = Item("Better Gloves", "Hands", 50);
        var adhemar = Item("Adhemar Wrist. +1", "Hands", 10);

        Names(CandidateNarrower.Narrow("hands", [better, adhemar], HpHigher, Stats(), null, KeepAdhemar))
            .Should().Equal("Better Gloves", "Adhemar Wrist. +1");
        Names(CandidateNarrower.Narrow("hands", [better, adhemar], HpHigher, Stats(), null))
            .Should().Equal("Better Gloves");
    }

    [Fact]
    public void Narrow_AlwaysKeptItem_IsNotADominator()
    {
        var adhemar = Item("Adhemar Wrist. +1", "Hands", 50);
        var plain = Item("Plain Gloves", "Hands", 10);

        Names(CandidateNarrower.Narrow("hands", [adhemar, plain], HpHigher, Stats(), null, KeepAdhemar))
            .Should().Equal("Adhemar Wrist. +1", "Plain Gloves");
    }

    [Fact]
    public void Narrow_ExclusivityItemKept_AndNotADominator()
    {
        // VR rings: exclusivity-group items are always kept and never count as dominators.
        var vr1 = Item("Medada's Ring", "Ring", 10);
        var vr2 = Item("Gurebu-Ogurebu's Ring", "Ring", 100);
        var vr3 = Item("Cornelia's Ring", "Ring", 90);
        var plain = Item("Plain Ring", "Ring", 5);
        var plain2 = Item("Plain Ring 2", "Ring", 200);

        Names(CandidateNarrower.Narrow("ring1", [vr1, vr2, vr3, plain, plain2], HpHigher, Stats(), null))
            .Should().Equal("Medada's Ring", "Gurebu-Ogurebu's Ring", "Cornelia's Ring", "Plain Ring", "Plain Ring 2");
    }

    [Fact]
    public void Narrow_HeadBlockerKept_AndNotADominator()
    {
        var cloak = Item("Crepuscular Cloak", "Body", 500);
        var plain = Item("Plain Body", "Body", 10);

        Names(CandidateNarrower.Narrow("body", [cloak, plain], HpHigher, Stats(), null))
            .Should().Equal("Crepuscular Cloak", "Plain Body");
    }

    [Fact]
    public void Narrow_AllZeroItem_DroppedButNullKept()
    {
        var zero = Item("Zero", "Body");
        var a = Item("A", "Body", 50);

        Names(CandidateNarrower.Narrow("body", [null!, zero, a], HpHigher, Stats(), null)).Should().Equal(null, "A");
    }

    [Fact]
    public void Narrow_EqualVectors_KeepsAtLeastOne()
    {
        var a = Item("A", "Body", 50);
        var b = Item("B", "Body", 50);

        Names(CandidateNarrower.Narrow("body", [a, b], HpHigher, Stats(), null)).Should().Equal("A");
    }

    [Fact]
    public void Narrow_WeaponSlot_OnlyWithinSameType()
    {
        var sword = new GearItem { Name = "Sword A", Type = "Weapon", SkillType = "Sword", HP = 50 };
        var weakSword = new GearItem { Name = "Sword B", Type = "Weapon", SkillType = "Sword", HP = 10 };
        var dagger = new GearItem { Name = "Dagger", Type = "Weapon", SkillType = "Dagger", HP = 10 };
        var grip = new GearItem { Name = "Grip", Type = "Grip", HP = 1 };
        var shield = new GearItem { Name = "Shield", Type = "Shield", HP = 2 };

        Names(CandidateNarrower.Narrow("main", [sword, weakSword, dagger], HpHigher, Stats(), null))
            .Should().Equal("Sword A", "Dagger");
        Names(CandidateNarrower.Narrow("sub", [sword, dagger, grip, shield], HpHigher, Stats(), null))
            .Should().Equal("Sword A", "Dagger", "Grip", "Shield");
    }

    [Fact]
    public void Narrow_SmiteItemNeverDropped()
    {
        var a = Item("A", "Hands", 50);
        var smite = Item("Smiter", "Hands", 10);
        var stats = Stats(new()
        {
            ["A"] = new() { ["HP"] = 50 },
            ["Smiter"] = new() { ["HP"] = 10, ["Smite"] = 5 },
        });

        Names(CandidateNarrower.Narrow("hands", [a, smite], HpHigher, stats, null)).Should().Equal("A", "Smiter");
        // The Smite item is not a dominator either: it would beat a weaker item on the "*" stats.
        Names(CandidateNarrower.Narrow("hands", [smite, Item("Weak", "Hands", 1)], [new("*", InputDirection.Higher)], stats, null))
            .Should().Equal("Smiter", "Weak");
    }

    [Fact]
    public void Narrow_WscItemNeverDropped()
    {
        var a = new GearItem { Name = "Big Club", Type = "Weapon", SkillType = "Club", HP = 50 };
        var wsc = new GearItem
        {
            Name = "WSC Club",
            Type = "Weapon",
            SkillType = "Club",
            HP = 10,
            AdditionalData = new() { ["WSC"] = JsonSerializer.SerializeToElement(new object[] { "MND", 0.1 }) },
        };

        Names(CandidateNarrower.Narrow("main", [a, wsc], HpHigher, Stats(), null)).Should().Equal("Big Club", "WSC Club");
    }

    [Fact]
    public void Narrow_AllStatsSentinel_ExpandsToEveryNumericStatInTheSlot()
    {
        var stats = Stats(new()
        {
            ["A"] = new() { ["HP"] = 50, ["STR"] = 5 },
            ["B"] = new() { ["HP"] = 30, ["STR"] = 10 },
            ["C"] = new() { ["HP"] = 20, ["STR"] = 1 },
        });
        NarrowingInput[] all = [new("*", InputDirection.Higher)];

        Names(CandidateNarrower.Narrow("body", [Item("A", "Body"), Item("B", "Body"), Item("C", "Body")], all, stats, null))
            .Should().Equal("A", "B");
    }

    [Fact]
    public void Narrow_StarExpansion_DelayMustMatch()
    {
        var stats = Stats(new()
        {
            ["Fast"] = new() { ["DMG"] = 150, ["STR"] = 20, ["Delay"] = 300 },
            ["Slow"] = new() { ["DMG"] = 100, ["STR"] = 10, ["Delay"] = 200 },
            ["Weak"] = new() { ["DMG"] = 90, ["STR"] = 5, ["Delay"] = 300 },
        });
        GearItem Sword(string name) => new() { Name = name, Type = "Weapon", SkillType = "Sword" };
        NarrowingInput[] all = [new("*", InputDirection.Higher)];

        // "Fast" beats both on DMG and STR, but only "Weak" shares its Delay.
        Names(CandidateNarrower.Narrow("main", [Sword("Fast"), Sword("Slow"), Sword("Weak")], all, stats, null))
            .Should().Equal("Fast", "Slow");
    }

    [Fact]
    public void Narrow_InputWantedBothWays_MustBeEqual()
    {
        // HP wanted higher and lower: an item with more HP cannot beat one with less, or the reverse.
        NarrowingInput[] both = [new("HP", InputDirection.Higher), new("HP", InputDirection.Lower)];

        Names(CandidateNarrower.Narrow("body", [Item("A", "Body", 50), Item("B", "Body", 30)], both, Stats(), null))
            .Should().Equal("A", "B");
    }

    [Fact]
    public void InputsFor_EqualsConstraint_ReturnsNull()
    {
        var request = Request([new("HP", OptimizationTarget.Maximize)], [new("STR", ConstraintOperator.Equal, 10)]);

        CandidateNarrower.InputsFor(request).Should().BeNull();
    }

    [Fact]
    public void InputsFor_NoObjectivesOrConstraints_ReturnsNull()
    {
        // With no inputs every vector would tie, so the run narrows nothing.
        CandidateNarrower.InputsFor(Request([])).Should().BeNull();
    }

    [Fact]
    public void InputsFor_MapsRequestNamesToStatNames()
    {
        // "Attack" maps to the stat "Attack1", whose inputs include STR and Attack.
        var inputs = CandidateNarrower.InputsFor(Request([new("Attack", OptimizationTarget.Maximize)]));

        inputs.Should().Contain(new NarrowingInput("STR", InputDirection.Higher));
        inputs.Should().Contain(new NarrowingInput("Attack", InputDirection.Higher));
    }

    [Fact]
    public void InputsFor_ConflictingDirections_RequiresEquality()
    {
        // HP wanted higher (objective) and lower (<= constraint). The input no longer has one wanted direction:
        // it is kept both ways, so dominance requires equal HP and no item is dropped because of HP.
        var request = Request(
            [new("HP", OptimizationTarget.Maximize), new("STR", OptimizationTarget.Maximize)],
            [new("HP", ConstraintOperator.LessThanOrEqual, 1000)]);

        var inputs = CandidateNarrower.InputsFor(request);

        inputs.Should().BeEquivalentTo(
        [
            new NarrowingInput("HP", InputDirection.Higher),
            new NarrowingInput("HP", InputDirection.Lower),
            new NarrowingInput("HP%", InputDirection.Higher),
            new NarrowingInput("HP%", InputDirection.Lower),
            new NarrowingInput("STR", InputDirection.Higher),
        ]);
    }

    [Fact]
    public void InputsFor_NegativeWeight_ReturnsNull()
    {
        // Fitness is value * Weight: a Maximize objective with a negative weight really wants the stat lower.
        var request = Request([new("HP", OptimizationTarget.Maximize, -1), new("STR", OptimizationTarget.Maximize)]);

        CandidateNarrower.InputsFor(request).Should().BeNull();
    }

    [Fact]
    public void InputsFor_ZeroWeight_IgnoresObjective()
    {
        // A zero-weight objective does not change fitness, so it adds no input.
        var request = Request([new("HP", OptimizationTarget.Maximize, 0), new("STR", OptimizationTarget.Maximize)]);

        CandidateNarrower.InputsFor(request).Should().Equal(new NarrowingInput("STR", InputDirection.Higher));
        CandidateNarrower.InputsFor(Request([new("HP", OptimizationTarget.Maximize, 0)])).Should().BeNull();
    }

    [Fact]
    public void InputsFor_DtMaximize_WantsLowerRawDt()
    {
        CandidateNarrower.InputsFor(Request([new("DT", OptimizationTarget.Maximize)]))
            .Should().Equal(new NarrowingInput("DT", InputDirection.Lower));
    }

    [Fact]
    public void InputsFor_StatOutsideTheTable_IsReportedByGoalIndex_AndTheOtherGoalsStillNarrow()
    {
        var request = Request([new("HP", OptimizationTarget.Maximize), new("JA Haste", OptimizationTarget.Maximize)],
            [new("STR", ConstraintOperator.GreaterThanOrEqual, 10), new("JA Haste", ConstraintOperator.GreaterThanOrEqual, 5)]);

        var inputs = CandidateNarrower.InputsFor(request, out var unread);

        unread.Should().Equal(1, 3);
        inputs.Should().BeEquivalentTo([new NarrowingInput("HP", InputDirection.Higher), new NarrowingInput("HP%", InputDirection.Higher),
            new NarrowingInput("STR", InputDirection.Higher)]);
        CandidateNarrower.InputsFor(Request([new("JA Haste", OptimizationTarget.Maximize)]), out _).Should().BeNull("no goal gives an input");
    }

    [Theory]
    [InlineData("DA"), InlineData("TA"), InlineData("QA"), InlineData("Crit Damage"), InlineData("MAcc"), InlineData("MAB")]
    [InlineData("MDmg"), InlineData("MEva"), InlineData("MDB"), InlineData("RAcc"), InlineData("RAtt"), InlineData("DW")]
    [InlineData("FUA"), InlineData("Accuracy2"), InlineData("Attack2"), InlineData("BDT")]
    public void InputsFor_TheGoalsTheOldNarrowingRead_AreInTheTable(string goal)
    {
        CandidateNarrower.InputsFor(Request([new(goal, OptimizationTarget.Maximize)]), out var unread).Should().NotBeNullOrEmpty();
        unread.Should().BeEmpty();
    }

    [Fact]
    public void InputsFor_UnknownStat_IsSkippedByTheFitness_SoAddsNoInput()
    {
        CandidateNarrower.InputsFor(Request([new("Some Unknown Stat", OptimizationTarget.Minimize)])).Should().BeNull();
        CandidateNarrower.InputsFor(Request([new("Some Unknown Stat", OptimizationTarget.Maximize), new("HP", OptimizationTarget.Maximize)]))
            .Should().BeEquivalentTo([new NarrowingInput("HP", InputDirection.Higher), new NarrowingInput("HP%", InputDirection.Higher)]);
    }

    [Fact]
    public void InputsFor_WsDamage_UsesAllNumericStats()
    {
        var inputs = CandidateNarrower.InputsFor(Request([new("WS Damage", OptimizationTarget.Maximize), new("HP", OptimizationTarget.Maximize)]));

        inputs.Should().BeEquivalentTo([new NarrowingInput("*", InputDirection.Higher), new NarrowingInput("HP", InputDirection.Higher),
            new NarrowingInput("HP%", InputDirection.Higher)]);
    }
}
