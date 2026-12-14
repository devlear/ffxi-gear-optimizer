using System.Reflection;
using System.Text.Json;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Enemies.Models;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Mechanics.Services;
using FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;
using FFXIGearOptimizer.Core.Missions;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.Repositories;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace FFXIGearOptimizer.Tests.Mechanics;

/// <summary>
/// The hill-climb's worker wire format: a run's context and its batches survive the JSON round trip without losing a field
/// the fitness reads, and the worker host gives exactly the fitness <see cref="HillClimbEvaluatorCore"/> gives on the originals.
/// </summary>
public class HillClimbWireTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly string[] AllSlots =
    [
        "main", "sub", "ranged", "ammo", "head", "neck", "ear1", "ear2",
        "body", "hands", "ring1", "ring2", "back", "waist", "legs", "feet",
    ];

    private static Dictionary<string, GearItem?> EmptySet() => AllSlots.ToDictionary(s => s, _ => (GearItem?)null);

    [Fact]
    public void ScoreVectors_RoundTripThroughResult()
    {
        var runId = Guid.NewGuid();
        var json = HillClimbWire.SerializeResult(runId, [[1.5, 2], null]);
        var (resultRunId, scores) = HillClimbWire.DeserializeResult(json);
        resultRunId.Should().Be(runId);
        scores.Should().HaveCount(2);
        scores[0].Should().Equal(1.5, 2);
        scores[1].Should().BeNull();
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task WireFormat_RoundTrip_PreservesAdditionalData_AndFitness()
    {
        var sp = factory.Services;
        var gear = sp.GetRequiredService<IGearService>();
        var core = new HillClimbEvaluatorCore(sp.GetRequiredService<IHillClimbStatSource>());
        var toad = (await sp.GetRequiredService<IRepository<Enemy>>().GetAllAsync()).First(e => e.Name == "Apex Knight Lugcrawler");

        var mains = await gear.GetEquipmentBySlot("main");
        var wscSword = mains.First(i => i.Name == "Flametongue");
        wscSword.AdditionalData.Should().ContainKey("WSC");
        var naegling = mains.First(i => i.Name == "Naegling");
        var swords = mains.Where(i => i.SkillType == "Sword").Take(6).ToList();
        var ammo = await gear.GetEquipmentBySlot("ammo");
        var augmented = ammo.Where(i => i.Name2.Contains(" R15") || i.Name2.Contains(" R25")).ToList();
        augmented.Should().NotBeEmpty();
        var heads = (await gear.GetEquipmentBySlot("head")).Take(8).ToList();

        var request = GoalRunScorer.PrepareRequest(new OptimizationRequest(
            [], [], ["ranged"], "RDM", "NIN", 99, 0, 0, new Dictionary<string, GearItem?> { ["main"] = wscSword },
            SelectedWeaponSkill: "Savage Blade", SelectedTpLevel: 1500, SelectedEnemyId: toad.Id.ToString(), ExcludedItemNames: ["Excluded Thing"],
            Goals:
            [
                new("Accuracy", StatGoalKind.AtLeast, 1100),
                new("WS Damage", StatGoalKind.Maximize),
                new("STR", StatGoalKind.Maximize, Priority: 2),
                new("Weapon Skill Damage", StatGoalKind.Maximize, Priority: 3),
            ]));
        var ctx = new HillClimbRunContext(request, FilledBuffs(), FilledDebuffs(), "RDM", "NIN", "Savage Blade", 1500, new EnemyDto(toad),
            HasDualWield: true,
            new Dictionary<string, IReadOnlyList<GearItem?>>
            {
                ["main"] = [null, wscSword, naegling],
                ["sub"] = [null, .. swords],
                ["ammo"] = [null, .. augmented],
                ["head"] = [null, .. heads],
            });

        var bestSet = EmptySet();
        bestSet["main"] = wscSword;
        bestSet["sub"] = naegling;
        bestSet["ammo"] = augmented[0];
        bestSet["head"] = heads[0];

        var runId = Guid.NewGuid();
        var host = new HillClimbWorkerHost(core);
        host.Start(HillClimbWire.SerializeStart(runId, ctx));
        var index = HillClimbItemIndex.For(ctx);

        foreach (var (slot, items) in new (string, IReadOnlyList<GearItem?>)[]
                 {
                     ("main", ctx.Candidates["main"]), ("ammo", ctx.Candidates["ammo"]), ("head", ctx.Candidates["head"]),
                 })
        {
            var batchJson = HillClimbWire.SerializeCandidates(runId, index, bestSet, slot, items);
            ItemRefs(batchJson).Should().Equal(items.Select((item, i) => item == null ? "null" : $"{i}"), $"slot {slot} sends indices");
            var resultJson = await host.EvaluateCandidatesAsync(batchJson);
            var (resultRunId, fitness) = HillClimbWire.DeserializeResult(resultJson);

            var expected = new List<double[]?>();
            foreach (var item in items) expected.Add(await core.EvaluateCandidateAsync(ctx, bestSet, slot, item));

            resultRunId.Should().Be(runId);
            GoalRunAsserts.Scores(fitness).Should().Equal(GoalRunAsserts.Scores(expected), $"slot {slot}");
            GoalRunAsserts.Scores(fitness.Where(f => f != null)).Distinct().Should().HaveCountGreaterThan(1, $"slot {slot} compares real, differing scores");
        }

        // The extension data itself survives (the WSC list and the augmented item's extra keys).
        var roundTripped = JsonSerializer.Deserialize<GearItem>(JsonSerializer.Serialize(wscSword, HillClimbWire.Options), HillClimbWire.Options)!;
        JsonElement.DeepEquals(roundTripped.AdditionalData!["WSC"], wscSword.AdditionalData!["WSC"]).Should().BeTrue();
        Json(roundTripped).Should().Be(Json(wscSword));
        var augmentedRoundTrip = JsonSerializer.Deserialize<GearItem>(JsonSerializer.Serialize(augmented[0], HillClimbWire.Options), HillClimbWire.Options)!;
        Json(augmentedRoundTrip).Should().Be(Json(augmented[0]));
    }

    [Fact]
    public void WireFormat_RoundTrip_Availability()
    {
        var availability = new GearAvailability(new Dictionary<string, string> { ["dawn"] = "Rajas Ring", ["adoulin-neck"] = "Adoulin's Refuge +1" },
            OdysseyRank: 25, NyameRank: null, SuggestRewards: false);
        var request = new OptimizationRequest([], [], [], "WHM", "SCH", 99, 0, 0,
            new Dictionary<string, GearItem?>(), Availability: availability, Goals: [new("HP", StatGoalKind.Maximize)]);
        var ctx = new HillClimbRunContext(request, new BuffState(), new DebuffState(), "WHM", "SCH", null, 1000, null, false,
            new Dictionary<string, IReadOnlyList<GearItem?>>());

        var host = new HillClimbWorkerHost(new HillClimbEvaluatorCore(new TestStatSource()));
        host.Start(HillClimbWire.SerializeStart(Guid.NewGuid(), ctx));

        var received = host.Context!.Request.Availability!;
        received.RewardPicks.Should().BeEquivalentTo(availability.RewardPicks);
        received.OdysseyRank.Should().Be(25);
        received.NyameRank.Should().BeNull();
        received.SuggestRewards.Should().BeFalse();
        received.Allows(new GearItem { Name = "Sattva Ring" }).Should().BeFalse();
        received.Allows(new GearItem { Name = "Gleti's Crown R30" }).Should().BeFalse();
        received.Allows(new GearItem { Name = "Rajas Ring" }).Should().BeTrue();

        host.Start(HillClimbWire.SerializeStart(Guid.NewGuid(), ctx with { Request = request with { Availability = GearAvailability.NoCharacter } }));
        host.Context!.Request.Availability.Should().BeEquivalentTo(GearAvailability.NoCharacter);

        host.Start(HillClimbWire.SerializeStart(Guid.NewGuid(), ctx with { Request = request with { Availability = null } }));
        host.Context!.Request.Availability.Should().BeNull();
    }

    [Fact]
    public void WireFormat_RoundTrip_Context()
    {
        var item = Filled(new GearItem());
        item.AdditionalData = new()
        {
            ["WSC"] = JsonSerializer.SerializeToElement(new object[] { "STR", 10 }),
            ["Magic Accuracy Skill"] = JsonSerializer.SerializeToElement(-7.5),
            ["Sword Skill"] = JsonSerializer.SerializeToElement(269),
        };
        var request = GoalRunScorer.PrepareRequest(new OptimizationRequest(
            [], [], ["main", "sub"], "WAR", "SAM", 99, 20, 2100, new Dictionary<string, GearItem?> { ["main"] = item, ["sub"] = null },
            SelectedWeaponSkill: "Upheaval", SelectedTpLevel: 2250, SelectedEnemyId: "42", ExcludedItemNames: ["A", "B"],
            Goals:
            [
                new("WS Damage", StatGoalKind.Maximize),
                new("HP", StatGoalKind.Maximize, Priority: 2),
                new("DT", StatGoalKind.Minimize, Priority: 3, Cap: 40),
                new("DT", StatGoalKind.AtLeast, 30),
                new("STR", StatGoalKind.AtMost, 400, BaseAdjustment: 12),
                new("HP", StatGoalKind.AtLeast, 2000, Cap: double.PositiveInfinity),
            ]));
        var ctx = new HillClimbRunContext(request, FilledBuffs(), FilledDebuffs(), "WAR", "SAM", "Upheaval", 2250,
            Filled(new EnemyDto()), HasDualWield: true,
            new Dictionary<string, IReadOnlyList<GearItem?>> { ["head"] = [null, item], ["ring1"] = [item] });

        var runId = Guid.NewGuid();
        var host = new HillClimbWorkerHost(new HillClimbEvaluatorCore(new TestStatSource()));
        host.Start(HillClimbWire.SerializeStart(runId, ctx));

        host.RunId.Should().Be(runId);
        var received = host.Context!;
        Json(received).Should().Be(Json(ctx));
        Json(received.Buffs).Should().Be(Json(ctx.Buffs));
        Json(received.Debuffs).Should().Be(Json(ctx.Debuffs));
        Json(received.Enemy).Should().Be(Json(ctx.Enemy));
        Json(received.Request).Should().Be(Json(ctx.Request));
        Json(received.Candidates["head"][1]).Should().Be(Json(item));
        received.Candidates["head"][0].Should().BeNull();
        received.Request.Goals.Should().Equal(request.Goals!);
        received.Request.Objectives.Should().Equal(request.Objectives).And.ContainSingle().Which.Stat.Should().Be("WS Damage");
        received.Request.Constraints.Should().BeEmpty();
        received.Request.LockedSlots.Should().Equal(request.LockedSlots);
        received.Request.ExcludedItemNames.Should().Equal(request.ExcludedItemNames!);
        received.Request.CurrentGear.Should().ContainKey("sub").WhoseValue.Should().BeNull();
        (received with { Request = ctx.Request, Buffs = ctx.Buffs, Debuffs = ctx.Debuffs, Enemy = ctx.Enemy, Candidates = ctx.Candidates })
            .Should().Be(ctx);
    }

    [Fact]
    public async Task WorkerHost_WrongRunId_ReturnsError()
    {
        var host = new HillClimbWorkerHost(new HillClimbEvaluatorCore(new TestStatSource()));
        var bestSet = EmptySet();
        var item = new GearItem { Name = "Hat", Type = "Equipment", HP = 10 };

        // Before any run starts.
        var early = await host.EvaluateCandidatesAsync(HillClimbWire.SerializeCandidates(Guid.NewGuid(), HillClimbItemIndex.Empty, bestSet, "head", [item]));
        FluentActions.Invoking(() => HillClimbWire.DeserializeResult(early)).Should().Throw<InvalidOperationException>();

        var ctx = new HillClimbRunContext(GoalRunScorer.PrepareRequest(OptimizationExclusionTests.NarrowingRequest(OptimizationExclusionTests.HpGoals)),
            new BuffState(), new DebuffState(), "WAR", "NONE", null, 1000, null, false, new Dictionary<string, IReadOnlyList<GearItem?>>());
        host.Start(HillClimbWire.SerializeStart(Guid.NewGuid(), ctx));

        var otherRun = Guid.NewGuid();
        var candidates = await host.EvaluateCandidatesAsync(HillClimbWire.SerializeCandidates(otherRun, HillClimbItemIndex.Empty, bestSet, "head", [item]));
        var pairs = await host.EvaluatePairsAsync(HillClimbWire.SerializePairs(otherRun, HillClimbItemIndex.Empty, bestSet, "ring1", "ring2", [(item, null)]));

        foreach (var json in new[] { candidates, pairs })
        {
            using var doc = JsonDocument.Parse(json);
            doc.RootElement.GetProperty("runId").GetGuid().Should().Be(otherRun);
            doc.RootElement.GetProperty("error").GetString().Should().NotBeNullOrEmpty();
            FluentActions.Invoking(() => HillClimbWire.DeserializeResult(json)).Should().Throw<InvalidOperationException>();
        }
    }

    [Fact]
    public async Task WorkerHost_Pairs_MatchCore()
    {
        var gear = OptimizationExclusionTests.MixedStatGear();
        foreach (var (slot, items) in OptimizationExclusionTests.VrRingGear())
            gear[slot] = [.. gear.GetValueOrDefault(slot, []), .. items];
        var request = GoalRunScorer.PrepareRequest(OptimizationExclusionTests.NarrowingRequest(
            [new("DT", StatGoalKind.AtLeast, 20), new("DT", StatGoalKind.Maximize), new("HP", StatGoalKind.Maximize, Priority: 2),
                new("STR", StatGoalKind.Maximize, Priority: 3), OptimizationExclusionTests.EngineTieBreak(4)]));
        var ctx = new HillClimbRunContext(request, new BuffState(), new DebuffState(), "WAR", "NONE", null, 1000, null, false,
            gear.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<GearItem?>)[null, .. kv.Value]));
        var core = new HillClimbEvaluatorCore(OptimizationExclusionTests.StrAsWsDamage());

        var bestSet = EmptySet();
        foreach (var slot in new[] { "head", "body", "ear1", "ear2", "ring1", "ring2" }) bestSet[slot] = gear[slot][1];

        var runId = Guid.NewGuid();
        var host = new HillClimbWorkerHost(core);
        host.Start(HillClimbWire.SerializeStart(runId, ctx));
        var index = HillClimbItemIndex.For(ctx);

        foreach (var (slot1, slot2) in new[] { ("ring1", "ring2"), ("ear1", "ear2"), ("body", "head") })
        {
            var pairs = new List<(GearItem? A, GearItem? B)>();
            foreach (var a in ctx.Candidates[slot1])
                foreach (var b in ctx.Candidates[slot2])
                    pairs.Add((a, b));

            var batchJson = HillClimbWire.SerializePairs(runId, index, bestSet, slot1, slot2, pairs);
            batchJson.Should().NotContain("\"Name\"", "in-list pair members and set items travel as indices");
            var decoded = HillClimbWire.Decode(HillClimbWire.DeserializePairs(batchJson), host.Context!.Candidates);
            decoded.Items.Select(p => (Json(p.A), Json(p.B))).Should().Equal(pairs.Select(p => (RoundTripJson(p.A), RoundTripJson(p.B))));
            decoded.BestSet.Select(kv => (kv.Key, Json(kv.Value))).Should().Equal(bestSet.Select(kv => (kv.Key, RoundTripJson(kv.Value))));

            var (resultRunId, fitness) = HillClimbWire.DeserializeResult(await host.EvaluatePairsAsync(batchJson));

            var expected = new List<double[]?>();
            foreach (var (a, b) in pairs) expected.Add(await core.EvaluatePairAsync(ctx, bestSet, slot1, slot2, a, b));

            resultRunId.Should().Be(runId);
            GoalRunAsserts.Scores(fitness).Should().Equal(GoalRunAsserts.Scores(expected), $"pair {slot1}/{slot2}");
            if (slot1 == "ring1") expected.Should().Contain((double[]?)null, "the VR ring pair is skipped");
        }
    }

    [Theory]
    [MemberData(nameof(HillClimbBatchTests.Cases), MemberType = typeof(HillClimbBatchTests))]
    public async Task WireFormat_InListCandidates_EncodeAsIndices_AndMatchCore(string caseName)
    {
        var fixture = HillClimbBatchTests.CaseFixture(caseName);
        var ctx = FixtureContext(fixture);
        var core = fixture.Core();
        var bestSet = EmptySet();
        foreach (var (slot, list) in ctx.Candidates) bestSet[slot] = list[list.Count / 2];

        var runId = Guid.NewGuid();
        var host = new HillClimbWorkerHost(core);
        host.Start(HillClimbWire.SerializeStart(runId, ctx));
        var index = HillClimbItemIndex.For(ctx);

        foreach (var (slot, items) in ctx.Candidates)
        {
            var batchJson = HillClimbWire.SerializeCandidates(runId, index, bestSet, slot, items);

            batchJson.Should().NotContain("\"Name\"", $"slot {slot}: in-list items and set items travel as indices");
            ItemRefs(batchJson).Should().Equal(items.Select((item, i) => item == null ? "null" : $"{i}"), $"slot {slot}");
            var workerLists = host.Context!.Candidates;
            var decoded = HillClimbWire.Decode(HillClimbWire.DeserializeCandidates(batchJson), workerLists);
            for (int i = 0; i < items.Count; i++)
                decoded.Items[i].Should().BeSameAs(workerLists[slot][i], $"slot {slot} index {i} resolves to the worker's own list entry");
            decoded.Items.Select(Json).Should().Equal(items.Select(RoundTripJson), $"slot {slot} decodes to the same items' data");
            decoded.BestSet.Select(kv => (kv.Key, Json(kv.Value))).Should().Equal(bestSet.Select(kv => (kv.Key, RoundTripJson(kv.Value))));

            var (resultRunId, fitness) = HillClimbWire.DeserializeResult(await host.EvaluateCandidatesAsync(batchJson));
            var expected = new List<double[]?>();
            foreach (var item in items) expected.Add(await core.EvaluateCandidateAsync(ctx, bestSet, slot, item));
            resultRunId.Should().Be(runId);
            GoalRunAsserts.Scores(fitness).Should().Equal(GoalRunAsserts.Scores(expected), $"slot {slot}");
        }
    }

    [Fact]
    public async Task WireFormat_ItemNotInList_FallsBackToJson_AndMatchesCore()
    {
        var fixture = HillClimbBatchTests.CaseFixture("DtMaxWithFloor");
        var ctx = FixtureContext(fixture);
        var core = fixture.Core();
        var outsiderHead = new GearItem
        {
            Name = "Outsider Hat", Jobs = ["All"], Type = "Equipment", HP = 300,
            AdditionalData = new() { ["DT"] = JsonSerializer.SerializeToElement(-9) },
        };
        var outsiderBody = new GearItem { Name = "Outsider Coat", Jobs = ["All"], Type = "Equipment", HP = 150 };
        // A copy of an in-list item is a different instance: it is not found by reference, so it travels as JSON too.
        var copiedRing = JsonSerializer.Deserialize<GearItem>(Json(ctx.Candidates["ring1"][1]), HillClimbWire.Options)!;
        var bestSet = EmptySet();
        bestSet["body"] = outsiderBody;
        bestSet["ring2"] = copiedRing;
        bestSet["head"] = ctx.Candidates["head"][1];
        List<GearItem?> heads = [.. ctx.Candidates["head"], outsiderHead];

        var runId = Guid.NewGuid();
        var host = new HillClimbWorkerHost(core);
        host.Start(HillClimbWire.SerializeStart(runId, ctx));
        var index = HillClimbItemIndex.For(ctx);

        var candidatesJson = HillClimbWire.SerializeCandidates(runId, index, bestSet, "head", heads);
        candidatesJson.Should().Contain("Outsider Hat").And.Contain("Outsider Coat").And.Contain(copiedRing.Name);
        ItemRefs(candidatesJson)[..^1].Should().Equal(ctx.Candidates["head"].Select((item, i) => item == null ? "null" : $"{i}"));
        ItemRefs(candidatesJson)[^1].Should().StartWith("{");
        var (_, fitness) = HillClimbWire.DeserializeResult(await host.EvaluateCandidatesAsync(candidatesJson));
        var expected = new List<double[]?>();
        foreach (var item in heads) expected.Add(await core.EvaluateCandidateAsync(ctx, bestSet, "head", item));
        GoalRunAsserts.Scores(fitness).Should().Equal(GoalRunAsserts.Scores(expected));
        var outsider = fitness[^1]!;
        expected.Should().OnlyContain(s => !HillClimbScore.IsBetter(s!, outsider), "the outsider hat is the best head");

        // A pair member from outside its slot's list, and an empty pair.
        List<(GearItem? A, GearItem? B)> pairs = [(outsiderBody, null), (ctx.Candidates["body"][1], outsiderHead), (null, null)];
        var pairsJson = HillClimbWire.SerializePairs(runId, index, bestSet, "body", "head", pairs);
        var (_, pairFitness) = HillClimbWire.DeserializeResult(await host.EvaluatePairsAsync(pairsJson));
        var expectedPairs = new List<double[]?>();
        foreach (var (a, b) in pairs) expectedPairs.Add(await core.EvaluatePairAsync(ctx, bestSet, "body", "head", a, b));
        GoalRunAsserts.Scores(pairFitness).Should().Equal(GoalRunAsserts.Scores(expectedPairs));
        using var doc = JsonDocument.Parse(pairsJson);
        var wirePairs = doc.RootElement.GetProperty("pairs");
        wirePairs[0][0].ValueKind.Should().Be(JsonValueKind.Object);
        wirePairs[1][0].ValueKind.Should().Be(JsonValueKind.Number);
        wirePairs[1][1].ValueKind.Should().Be(JsonValueKind.Object);
        wirePairs[2][0].ValueKind.Should().Be(JsonValueKind.Null, "an empty slot round-trips as null");
        wirePairs[2][1].ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task WorkerHost_IndexOutOfRange_OrBeforeStart_ReturnsError()
    {
        var fixture = HillClimbBatchTests.CaseFixture("HpMax");
        var ctx = FixtureContext(fixture);
        var host = new HillClimbWorkerHost(fixture.Core());
        var runId = Guid.NewGuid();
        var headCount = ctx.Candidates["head"].Count;

        // Before any run starts, an index cannot resolve.
        var early = await host.EvaluateCandidatesAsync($$"""{"runId":"{{runId}}","bestSet":{},"slot":"head","items":[0]}""");
        ErrorOf(early, runId).Should().Contain("No run has started");
        var earlyPairs = await host.EvaluatePairsAsync($$"""{"runId":"{{runId}}","bestSet":{},"slot1":"ring1","slot2":"ring2","pairs":[[0,0]]}""");
        ErrorOf(earlyPairs, runId).Should().Contain("No run has started");

        host.Start(HillClimbWire.SerializeStart(runId, ctx));
        string[] bad =
        [
            $$"""{"runId":"{{runId}}","bestSet":{},"slot":"head","items":[0,{{headCount}}]}""",
            $$"""{"runId":"{{runId}}","bestSet":{},"slot":"head","items":[-1]}""",
            $$"""{"runId":"{{runId}}","bestSet":{"body":999},"slot":"head","items":[0]}""",
            $$"""{"runId":"{{runId}}","bestSet":{},"slot":"main","items":[0]}""",
            $$"""{"runId":"{{runId}}","bestSet":{},"slot":"head","items":[1.5]}""",
        ];
        foreach (var json in bad)
            ErrorOf(await host.EvaluateCandidatesAsync(json), runId).Should().NotBeNullOrEmpty(json);

        var badPair = await host.EvaluatePairsAsync(
            $$"""{"runId":"{{runId}}","bestSet":{},"slot1":"ring1","slot2":"ring2","pairs":[[0,0],[0,999]]}""");
        ErrorOf(badPair, runId).Should().Contain("out of range");

        // A reference for another run is rejected before it is resolved.
        var other = Guid.NewGuid();
        ErrorOf(await host.EvaluateCandidatesAsync($$"""{"runId":"{{other}}","bestSet":{},"slot":"head","items":[0]}"""), other)
            .Should().Contain("current run");

        // The run still evaluates in-range indices.
        var emptySet = "{" + string.Join(",", AllSlots.Select(slot => $"\"{slot}\":null")) + "}";
        var (_, fitness) = HillClimbWire.DeserializeResult(await host.EvaluateCandidatesAsync(
            $$"""{"runId":"{{runId}}","bestSet":{{emptySet}},"slot":"head","items":[0,{{headCount - 1}}]}"""));
        fitness.Should().HaveCount(2);
    }

    [Fact]
    public async Task SerializeStartAsync_PausesBetweenItems_AndMatchesSerializeStart()
    {
        var ctx = FixtureContext(HillClimbBatchTests.CaseFixture("StrAttackMix"));
        var runId = Guid.NewGuid();
        int pauses = 0;

        var sliced = await HillClimbWire.SerializeStartAsync(runId, ctx, () => { pauses++; return Task.CompletedTask; }, TimeSpan.Zero);

        sliced.Should().Be(HillClimbWire.SerializeStart(runId, ctx));
        pauses.Should().Be(ctx.Candidates.Values.Sum(list => list.Count), "a zero slice pauses before every item");
    }

    // ---- Helpers ----

    /// <summary>A context over a batch fixture's gear, every slot's list with the empty choice first.</summary>
    private static HillClimbRunContext FixtureContext(HillClimbBatchTests.Fixture fixture) =>
        new(GoalRunScorer.PrepareRequest(fixture.Request), new BuffState(), new DebuffState(), "WAR", "NONE", fixture.Request.SelectedWeaponSkill,
            fixture.Request.SelectedTpLevel,
            fixture.Request.SelectedEnemyId == null ? null : new EnemyDto(new Enemy { Name = "Test Enemy", Level = 135, Defense = 1200 }),
            false, fixture.Gear.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<GearItem?>)[null, .. kv.Value]));

    /// <summary>A candidates message's item references, each as raw JSON.</summary>
    private static string[] ItemRefs(string candidatesJson)
    {
        using var doc = JsonDocument.Parse(candidatesJson);
        return doc.RootElement.GetProperty("items").EnumerateArray().Select(e => e.GetRawText()).ToArray();
    }

    /// <summary>An error result's message, after checking it names <paramref name="runId"/>.</summary>
    private static string ErrorOf(string resultJson, Guid runId)
    {
        using var doc = JsonDocument.Parse(resultJson);
        doc.RootElement.GetProperty("runId").GetGuid().Should().Be(runId);
        FluentActions.Invoking(() => HillClimbWire.DeserializeResult(resultJson)).Should().Throw<InvalidOperationException>();
        return doc.RootElement.GetProperty("error").GetString()!;
    }

    private static string Json<T>(T value) => JsonSerializer.Serialize(value, HillClimbWire.Options);

    /// <summary>
    /// An item's JSON after one trip through the wire, as the worker's start message gives it. (The batch fixtures keep DT in
    /// AdditionalData, which a round trip moves to the DT property; the fitness is the same either way.)
    /// </summary>
    private static string RoundTripJson(GearItem? item) =>
        Json(item == null ? null : JsonSerializer.Deserialize<GearItem>(Json(item), HillClimbWire.Options));

    /// <summary>Every bool true and every int and string a distinct non-default value, so a field the wire drops shows up.</summary>
    private static T Filled<T>(T target) where T : class
    {
        int n = 1;
        foreach (var p in typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanWrite && p.GetIndexParameters().Length == 0))
        {
            n++;
            if (p.PropertyType == typeof(bool)) p.SetValue(target, true);
            else if (p.PropertyType == typeof(int)) p.SetValue(target, n * 7);
            else if (p.PropertyType == typeof(string)) p.SetValue(target, $"{p.Name} {n}");
            else if (p.PropertyType == typeof(List<string>)) p.SetValue(target, new List<string> { $"{p.Name} a", $"{p.Name} b" });
        }
        return target;
    }

    private static BuffState FilledBuffs()
    {
        var buffs = Filled(new BuffState());
        // Names the mapper recognises, so the fitness path reads them too.
        buffs.Song1 = "Honor March";
        buffs.Song2 = "None";
        buffs.Song3 = "None";
        buffs.Song4 = "None";
        buffs.Song5 = "None";
        buffs.Roll1 = "None";
        buffs.Roll2 = "None";
        buffs.Geo = "Fury";
        buffs.Indi = "None";
        buffs.Entrust = "None";
        buffs.FoodType = "None";
        buffs.MightyStrikes = false;
        return buffs;
    }

    private static DebuffState FilledDebuffs() => new()
    {
        DiaLevel = "Dia III",
        DefenseDownEffect = "Angon",
        EvasionDownEffect = "None",
        BoxStepLevel = 3,
        LightShot = true,
    };
}
