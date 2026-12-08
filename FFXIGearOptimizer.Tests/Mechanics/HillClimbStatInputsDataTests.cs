using AwesomeAssertions;
using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Repositories;
using FFXIGearOptimizer.Core.Spells.Models;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Mechanics.Services;
using FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Engine;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace FFXIGearOptimizer.Tests.Mechanics;

/// <summary>
/// Proves the <see cref="HillClimbStatInputs"/> table against the engine on every real gear item, through the hill climb's own
/// goal reader (the DI <see cref="IHillClimbStatSource"/>): within a slot, whenever narrowing could let item A drop item B (A at
/// least as good on every listed input, same type in the weapon and ammo slots, neither one kept regardless), A's goal value
/// is at least B's. A missing input or a wrong direction would let narrowing drop a better item.
/// </summary>
public class HillClimbStatInputsDataTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly string[] Slots =
    [
        "main", "sub", "ranged", "ammo", "head", "neck", "ear1", "ear2",
        "body", "hands", "ring1", "ring2", "back", "waist", "legs", "feet",
    ];

    private static readonly HashSet<string> TypedSlots = ["main", "sub", "ranged", "ammo"];

    // Each table stat by a goal name the hill climb translates to it (damage taken as its reduction goal).
    private static string GoalName(Stat stat) => stat switch
    {
        Stat.DamageTaken => "DT",
        Stat.PhysicalDamageTaken => "PDT",
        Stat.MagicDamageTaken => "MDT",
        Stat.BreathDamageTaken => "BDT",
        _ => stat.ToString(),
    };

    [Theory]
    [Trait("Category", "Data")]
    [InlineData("WHM", "THF")]
    [InlineData("WAR", "NIN")]
    public async Task EveryTableStat_NeverLetsNarrowingDropABetterItem(string mainJob, string subJob)
    {
        var gear = factory.Services.GetRequiredService<IGearService>();
        var source = factory.Services.GetRequiredService<IHillClimbStatSource>();
        var stats = HillClimbStatInputs.KnownStats.ToList();
        var request = new OptimizationRequest(
            [.. stats.Select(s => new OptimizationObjective(GoalName(s), OptimizationTarget.Maximize))], [], [],
            mainJob, subJob, 99, 0, 0, new Dictionary<string, GearItem?>());

        var candidates = new Dictionary<string, IReadOnlyList<GearItem?>>();
        foreach (var slot in Slots) candidates[slot] = [.. await gear.GetEquipmentBySlot(slot)];
        // No buffs, so a buff-dependent term cannot hide or fake a gear effect.
        var run = source.ForRun(new HillClimbRunContext(request, new BuffState(), new DebuffState(), mainJob, subJob,
            null, 1000, null, HasDualWield: false, candidates));
        run.GoalCount.Should().Be(stats.Count);
        Enumerable.Range(0, run.GoalCount).Where(run.IsSkipped).Should().BeEmpty("every table stat is a goal the engine reads");

        var failures = new List<string>();
        long compared = 0;
        foreach (var slot in Slots)
        {
            // Each item alone in its slot: its goal values and raw stats, unless narrowing keeps it whatever its stats.
            var rows = new List<(GearItem Item, IReadOnlyDictionary<string, double> Raw, double[] Values)>();
            foreach (var item in candidates[slot])
            {
                if (item is null) continue;
                var raw = run.NarrowingStats(item, slot);
                if (raw is null || raw.Count == 0) continue;   // unknown to the engine: reads as an empty slot
                if (run.AlwaysKeep(item, slot) || CandidateNarrower.IsProtected(item, raw, seedItem: null)) continue;
                var values = new double[run.GoalCount];
                run.Read(new Dictionary<string, GearItem?> { [slot] = item }, values);
                rows.Add((item, raw, values));
            }

            for (int g = 0; g < stats.Count; g++)
            {
                var inputs = HillClimbStatInputs.InputsFor(stats[g])!;
                foreach (var a in rows)
                    foreach (var b in rows)
                    {
                        if (ReferenceEquals(a.Item, b.Item)) continue;
                        if (TypedSlots.Contains(slot) && !(CandidateNarrower.SameType(a.Item, b.Item)
                            && run.SkillOf(a.Item, slot) == run.SkillOf(b.Item, slot))) continue;
                        if (!AtLeastAsGood(a.Raw, b.Raw, inputs)) continue;
                        compared++;
                        if (a.Values[g] < b.Values[g] - 1e-9)
                            failures.Add($"{slot}: {stats[g]} '{a.Item.Name}' {a.Values[g]} < '{b.Item.Name}' {b.Values[g]} " +
                                $"though it is as good on [{string.Join(", ", inputs.Select(i => i.RawStat))}]");
                    }
            }
        }

        compared.Should().BeGreaterThan(10_000, "the real gear files should be loaded");
        failures.Should().BeEmpty($"{failures.Count} failures:\n{string.Join("\n", failures.Take(60))}");
    }

    /// <summary>
    /// The same check for the goals outside the stat sheet: casting time and recast of the run's spell (Arts and Grimoire gear's
    /// nested ability stats included) and the gear totals.
    /// </summary>
    [Theory]
    [Trait("Category", "Data")]
    [InlineData("SCH", "RDM", "Stone V", false, true)]
    [InlineData("SCH", "WHM", "Cure IV", true, false)]
    [InlineData("WHM", "SCH", "Cure IV", false, false)]
    [InlineData("BRD", "WHM", "Mage's Ballad III", false, false)]
    public async Task TimingAndGearTotalGoals_NeverLetNarrowingDropABetterItem(string mainJob, string subJob, string spellName, bool lightArts, bool darkArts)
    {
        var gear = factory.Services.GetRequiredService<IGearService>();
        var source = factory.Services.GetRequiredService<IHillClimbStatSource>();
        var spell = (await factory.Services.GetRequiredService<IRepository<Spell>>().GetAllAsync()).First(s => s.Name == spellName);
        string[] goals = ["Cast Time", "Recast", "Enhancing Duration", "Quick Cast"];
        var request = new OptimizationRequest(
            [.. goals.Select(g => new OptimizationObjective(g, OptimizationTarget.Maximize))], [], [],
            mainJob, subJob, 99, 0, 0, new Dictionary<string, GearItem?>(), SelectedSpell: spellName);
        var candidates = new Dictionary<string, IReadOnlyList<GearItem?>>();
        foreach (var slot in Slots) candidates[slot] = [.. await gear.GetEquipmentBySlot(slot)];
        var run = source.ForRun(new HillClimbRunContext(request, new BuffState { LightArts = lightArts, DarkArts = darkArts }, new DebuffState(),
            mainJob, subJob, null, 1000, null, HasDualWield: false, candidates, spell));
        Enumerable.Range(0, run.GoalCount).Where(run.IsSkipped).Should().BeEmpty();
        var inputs = goals.Select(g =>
        {
            HillClimbStatInputs.InputsFor(EngineStatNames.Translate(g), out var list).Should().Be(HillClimbStatInputs.GoalInputs.Listed, g);
            return list!;
        }).ToList();

        var (compared, failures) = Compare(run, candidates, inputs, goals);

        compared.Should().BeGreaterThan(10_000, "the real gear files should be loaded");
        failures.Should().BeEmpty($"{failures.Count} failures:\n{string.Join("\n", failures.Take(60))}");
    }

    /// <summary>Within each slot: wherever A is at least as good as B on a goal's inputs, A's goal value is at least B's.</summary>
    private static (long Compared, List<string> Failures) Compare(IHillClimbRunStats run, Dictionary<string, IReadOnlyList<GearItem?>> candidates,
        IReadOnlyList<IReadOnlyList<(string RawStat, InputDirection WhenHigherIsWanted)>> inputs, IReadOnlyList<string> names)
    {
        var failures = new List<string>();
        long compared = 0;
        foreach (var slot in Slots)
        {
            var rows = new List<(GearItem Item, IReadOnlyDictionary<string, double> Raw, double[] Values)>();
            foreach (var item in candidates[slot])
            {
                if (item is null) continue;
                var raw = run.NarrowingStats(item, slot);
                if (raw is null || raw.Count == 0) continue;
                if (run.AlwaysKeep(item, slot) || CandidateNarrower.IsProtected(item, raw, seedItem: null)) continue;
                var values = new double[run.GoalCount];
                run.Read(new Dictionary<string, GearItem?> { [slot] = item }, values);
                rows.Add((item, raw, values));
            }
            for (int g = 0; g < inputs.Count; g++)
                foreach (var a in rows)
                    foreach (var b in rows)
                    {
                        if (ReferenceEquals(a.Item, b.Item)) continue;
                        if (TypedSlots.Contains(slot) && !(CandidateNarrower.SameType(a.Item, b.Item)
                            && run.SkillOf(a.Item, slot) == run.SkillOf(b.Item, slot))) continue;
                        if (!AtLeastAsGood(a.Raw, b.Raw, inputs[g])) continue;
                        compared++;
                        if (a.Values[g] < b.Values[g] - 1e-9)
                            failures.Add($"{slot}: {names[g]} '{a.Item.Name}' {a.Values[g]} < '{b.Item.Name}' {b.Values[g]}");
                    }
        }
        return (compared, failures);
    }

    private static bool AtLeastAsGood(IReadOnlyDictionary<string, double> a, IReadOnlyDictionary<string, double> b,
        IReadOnlyList<(string RawStat, InputDirection WhenHigherIsWanted)> inputs)
    {
        foreach (var (key, direction) in inputs)
        {
            double diff = a.GetValueOrDefault(key) - b.GetValueOrDefault(key);
            if (direction == InputDirection.Higher ? diff < 0 : diff > 0) return false;
        }
        return true;
    }
}
