using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Mechanics.Services;
using FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.Core.Repositories;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Enemies.Models;
using Moq;
using AwesomeAssertions;
using Xunit;
using FFXIGearOptimizer.Tests.Mechanics;
using FFXIGearOptimizer.Core.Jobs.Models;
using FFXIGearOptimizer.Core.Jobs.Services;

namespace FFXIGearOptimizer.Tests;

public class OptimizationServiceTests
{
    [Fact]
    public async Task CalculateFitness_RespectsConstraints_ByApplyingPenalty()
    {
        // Arrange
        var gearServiceMock = new Mock<IGearService>();
        var optimizerState = new OptimizerState();
        var playerState = new PlayerState(TestStaticData.JobData());
        var enemyRepoMock = new Mock<IRepository<Enemy>>();

        var traitServiceMock = new Mock<ITraitService>();
        traitServiceMock.Setup(m => m.GetActiveTraitsAsync(It.IsAny<string>(), It.IsAny<int>()))
            .ReturnsAsync(Enumerable.Empty<JobTrait>());

        var service = new OptimizationService(
            gearServiceMock.Object,
            traitServiceMock.Object,
            optimizerState,
            playerState,
            new TestStatSource((_, goal, _) => goal == "DT" ? 10 : null), // low DT reduction
            enemyRepoMock.Object
        );

        // Request DT >= 50
        var request = new OptimizationRequest(
            new List<OptimizationObjective>(),
            new List<OptimizationConstraint> { new OptimizationConstraint("DT", ConstraintOperator.GreaterThanOrEqual, 50) },
            new List<string>(),
            "war",
            "none",
            99,
            0,
            0,
            new Dictionary<string, GearItem?>()
        );

        // We need to use reflection to call private CalculateFitnessAsync for a direct test of the penalty logic
        var method = typeof(OptimizationService).GetMethod("CalculateFitnessAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        if (method == null) throw new Exception("CalculateFitnessAsync method not found");

        // Act
        var fitnessTask = (Task<double>)method!.Invoke(service, new object?[] { request, new Dictionary<string, GearItem?>(), "WAR", "NONE", null, 1000, null, NoBuffs() })!;
        var fitness = await fitnessTask;

        // Assert
        fitness.Should().BeLessThan(-500000); // Should have the 1,000,000 penalty
    }

    [Fact]
    public async Task CalculateFitness_ReturnsPositiveValue_WhenObjectivesMet()
    {
        // Arrange
        var gearServiceMock = new Mock<IGearService>();
        var optimizerState = new OptimizerState();
        var playerState = new PlayerState(TestStaticData.JobData());
        var enemyRepoMock = new Mock<IRepository<Enemy>>();

        var traitServiceMock = new Mock<ITraitService>();
        traitServiceMock.Setup(m => m.GetActiveTraitsAsync(It.IsAny<string>(), It.IsAny<int>()))
            .ReturnsAsync(Enumerable.Empty<JobTrait>());

        var service = new OptimizationService(
            gearServiceMock.Object,
            traitServiceMock.Object,
            optimizerState,
            playerState,
            new TestStatSource((_, goal, _) => goal == "STR" ? 100 : null),
            enemyRepoMock.Object
        );

        // Objective: Maximize STR
        var request = new OptimizationRequest(
            new List<OptimizationObjective> { new OptimizationObjective("STR", OptimizationTarget.Maximize, 1.0) },
            new List<OptimizationConstraint>(),
            new List<string>(),
            "WAR",
            "NONE",
            99,
            0,
            0,
            new Dictionary<string, GearItem?>()
        );

        var method = typeof(OptimizationService).GetMethod("CalculateFitnessAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        if (method == null) throw new Exception("CalculateFitnessAsync method not found");

        // Act
        var fitnessTask = (Task<double>)method!.Invoke(service, new object?[] { request, new Dictionary<string, GearItem?>(), "WAR", "NONE", null, 1000, null, NoBuffs() })!;
        var fitness = await fitnessTask;

        // Assert
        fitness.Should().Be(100);
    }

    [Theory]
    [InlineData("Apate Ring", "Apate Ring", true)]
    [InlineData("Apate Ring", "Ginsen", false)]
    [InlineData("Beithir Ring", "Beithir Ring", true)]
    public void IsDuplicate_IdentifiesRareDuplicates_ByName(string name1, string name2, bool expectedDuplicate)
    {
        // Arrange
        var item1 = new GearItem { Name = name1, Type = "Ring" };
        var item2 = new GearItem { Name = name2, Type = "Ring" };

        // Act
        var result = GearCompatibility.AreExclusive(item1, item2);

        // Assert
        result.Should().Be(expectedDuplicate);
    }

    [Theory]
    [InlineData("Ring", true)]
    [InlineData("Earring", true)]
    [InlineData("Head", false)]
    public void IsRare_IdentifiesRingsAndEarrings_AsRare(string type, bool expectedRare)
    {
        // Arrange
        var item = new GearItem { Name = "Test Item", Type = type };

        // Act
        var result = GearCompatibility.IsRare(item);

        // Assert
        result.Should().Be(expectedRare);
    }

    [Theory]
    [InlineData("Hattori Earring +1", "Balder Earring +1", true)]
    [InlineData("Balder Earring +1", "Erilaz Earring +2", true)]
    [InlineData("Hattori Earring +1", "Hattori Earring +2", false)]
    [InlineData("Hattori Earring +1", "Moonshade Earring", false)]
    public void IsDuplicate_ForbidsJseEarringWithBalderEarring(string name1, string name2, bool expectedDuplicate)
    {
        var item1 = new GearItem { Name = name1, Type = "Earring" };
        var item2 = new GearItem { Name = name2, Type = "Earring" };

        var result = GearCompatibility.AreExclusive(item1, item2);

        result.Should().Be(expectedDuplicate);
    }

    [Fact]
    public void FilterWeaponSkillCandidates_RestrictsToRequiredWeapon_ForExclusiveWeaponSkill()
    {
        var service = CreateService();
        var requiredWeapon = new GearItem { Name = "Kikoku", SkillType = "Katana" };
        var incompatibleWeapon = new GearItem { Name = "Excalibur", SkillType = "Sword" };
        var candidates = new Dictionary<string, List<GearItem>>
        {
            ["main"] = new List<GearItem> { requiredWeapon, incompatibleWeapon }
        };

        var method = typeof(OptimizationService).GetMethod("FilterWeaponSkillCandidates", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        method!.Invoke(service, new object?[] { candidates, "Blade: Metsu" });

        candidates["main"].Should().ContainSingle().Which.Name.Should().Be("Kikoku");
    }

    [Fact]
    public void FilterWeaponSkillCandidates_RestrictsToCompatibleSkillType_ForGenericWeaponSkill()
    {
        var service = CreateService();
        var compatibleWeapon = new GearItem { Name = "Excalibur", SkillType = "Sword" };
        var incompatibleWeapon = new GearItem { Name = "Ukonvasara", SkillType = "Great Axe" };
        var candidates = new Dictionary<string, List<GearItem>>
        {
            ["main"] = new List<GearItem> { compatibleWeapon, incompatibleWeapon }
        };

        var method = typeof(OptimizationService).GetMethod("FilterWeaponSkillCandidates", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        method!.Invoke(service, new object?[] { candidates, "Savage Blade" });

        candidates["main"].Should().ContainSingle().Which.Name.Should().Be("Excalibur");
    }

    [Fact]
    public void FilterWeaponSkillCandidates_TargetsRangedSlot_ForArcheryWeaponSkill()
    {
        var service = CreateService();
        var compatibleBow = new GearItem { Name = "Yoichinoyumi", SkillType = "Archery" };
        var incompatibleGun = new GearItem { Name = "Armageddon", SkillType = "Marksmanship" };
        var candidates = new Dictionary<string, List<GearItem>>
        {
            ["ranged"] = new List<GearItem> { compatibleBow, incompatibleGun }
        };

        var method = typeof(OptimizationService).GetMethod("FilterWeaponSkillCandidates", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        method!.Invoke(service, new object?[] { candidates, "Sidewinder" });

        candidates["ranged"].Should().ContainSingle().Which.Name.Should().Be("Yoichinoyumi");
    }

    [Fact]
    public void IsHeadgearBlocked_TrueWhenBlockingBodyAndHeadBothEquipped()
    {
        var service = CreateService();
        var testSet = FullSeed(
            ("body", new GearItem { Name = "Cohort Cloak +1", Type = "Body" }),
            ("head", new GearItem { Name = "Optical Hat +1", Type = "Head" })
        );

        var method = typeof(OptimizationService).GetMethod("IsSwapPairValid", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        var result = (bool)method!.Invoke(service, new object[] { "body", "head", testSet })!;

        result.Should().BeFalse();
    }

    [Fact]
    public void IsHeadgearBlocked_FalseWhenHeadSlotEmpty()
    {
        var service = CreateService();
        var testSet = FullSeed(("body", new GearItem { Name = "Twilight Cloak", Type = "Body" }));

        var method = typeof(OptimizationService).GetMethod("IsSwapPairValid", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        var result = (bool)method!.Invoke(service, new object[] { "body", "head", testSet })!;

        result.Should().BeTrue();
    }

    [Fact]
    public void IsHeadgearBlocked_FalseForNonBlockingBody()
    {
        var service = CreateService();
        var testSet = FullSeed(
            ("body", new GearItem { Name = "Adhemar Jacket +1", Type = "Body" }),
            ("head", new GearItem { Name = "Optical Hat +1", Type = "Head" })
        );

        var method = typeof(OptimizationService).GetMethod("IsSwapPairValid", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        var result = (bool)method!.Invoke(service, new object[] { "body", "head", testSet })!;

        result.Should().BeTrue();
    }

    private static OptimizationService.BuffSnapshot NoBuffs() =>
        new(new FFXIGearOptimizer.Core.Combat.Models.BuffState(), new FFXIGearOptimizer.Core.Combat.Models.DebuffState());

    private OptimizationService CreateService()
    {
        var gearServiceMock = new Mock<IGearService>();
        var traitServiceMock = new Mock<ITraitService>();
        var optimizerState = new OptimizerState();
        var playerState = new PlayerState(TestStaticData.JobData());
        var enemyRepoMock = new Mock<IRepository<Enemy>>();

        return new OptimizationService(
            gearServiceMock.Object,
            traitServiceMock.Object,
            optimizerState,
            playerState,
            new TestStatSource(),
            enemyRepoMock.Object,
            weaponSkills: TestWeaponSkills.Access
        );
    }

    private static Dictionary<string, GearItem?> FullSeed(params (string Slot, GearItem? Item)[] overrides)
    {
        var seed = new Dictionary<string, GearItem?>
        {
            ["main"] = null, ["sub"] = null, ["ranged"] = null, ["ammo"] = null,
            ["ear1"] = null, ["ear2"] = null, ["ring1"] = null, ["ring2"] = null,
            ["body"] = null, ["head"] = null
        };
        foreach (var (slot, item) in overrides) seed[slot] = item;
        return seed;
    }

    [Fact]
    public void SanitizeSeed_NullsSub_WhenIncompatibleWithMain()
    {
        var service = CreateService();
        var seed = FullSeed(
            ("main", new GearItem { Name = "Great Sword", SkillType = "Great Sword" }),
            ("sub", new GearItem { Name = "Aegis", Type = "Shield" })
        );

        var method = typeof(OptimizationService).GetMethod("SanitizeSeed", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        method!.Invoke(service, new object?[] { seed, false, null, Array.Empty<string>() });

        seed["sub"].Should().BeNull();
        seed["main"]!.Name.Should().Be("Great Sword");
    }

    [Fact]
    public void SanitizeSeed_NullsAmmo_WhenIncompatibleWithRanged()
    {
        var service = CreateService();
        var seed = FullSeed(
            ("ranged", new GearItem { Name = "Some Bow", Type = "Bow" }),
            ("ammo", new GearItem { Name = "Some Bullet", Type = "Bullet" })
        );

        var method = typeof(OptimizationService).GetMethod("SanitizeSeed", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        method!.Invoke(service, new object?[] { seed, false, null, Array.Empty<string>() });

        seed["ammo"].Should().BeNull();
        seed["ranged"]!.Name.Should().Be("Some Bow");
    }

    [Fact]
    public void SanitizeSeed_NullsEar2_WhenDuplicateOfEar1()
    {
        var service = CreateService();
        var seed = FullSeed(
            ("ear1", new GearItem { Name = "Hattori Earring +1", Type = "Earring" }),
            ("ear2", new GearItem { Name = "Balder Earring +1", Type = "Earring" })
        );

        var method = typeof(OptimizationService).GetMethod("SanitizeSeed", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        method!.Invoke(service, new object?[] { seed, false, null, Array.Empty<string>() });

        seed["ear2"].Should().BeNull();
        seed["ear1"]!.Name.Should().Be("Hattori Earring +1");
    }

    [Fact]
    public void SanitizeSeed_NullsHead_WhenBlockedByBody()
    {
        var service = CreateService();
        var seed = FullSeed(
            ("body", new GearItem { Name = "Cohort Cloak +1", Type = "Body" }),
            ("head", new GearItem { Name = "Optical Hat +1", Type = "Head" })
        );

        var method = typeof(OptimizationService).GetMethod("SanitizeSeed", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        method!.Invoke(service, new object?[] { seed, false, null, Array.Empty<string>() });

        seed["head"].Should().BeNull();
        seed["body"]!.Name.Should().Be("Cohort Cloak +1");
    }

    [Fact]
    public void SanitizeSeed_NullsLegs_WhenBlockedByOncaSuit_AndBodyWhenLegsLocked()
    {
        var service = CreateService();
        var method = typeof(OptimizationService).GetMethod("SanitizeSeed", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        GearItem Onca() => new() { Name = "Onca Suit", Type = "Body" };
        GearItem Pants() => new() { Name = "Ebers Pantaloons +3", Type = "Legs" };

        var seed = FullSeed(("body", Onca()), ("legs", Pants()), ("head", new GearItem { Name = "Optical Hat +1", Type = "Head" }));
        method!.Invoke(service, new object?[] { seed, false, null, Array.Empty<string>() });
        seed["legs"].Should().BeNull();
        seed["body"]!.Name.Should().Be("Onca Suit");
        seed["head"]!.Name.Should().Be("Optical Hat +1");

        var lockedLegs = FullSeed(("body", Onca()), ("legs", Pants()));
        method.Invoke(service, new object?[] { lockedLegs, false, null, new[] { "legs" } });
        lockedLegs["body"].Should().BeNull();
        lockedLegs["legs"]!.Name.Should().Be("Ebers Pantaloons +3");
    }

    [Fact]
    public void SwapPairsFor_AddsBlockerPairs_OnlyWhenACandidateBlocksASlot()
    {
        var plain = OptimizationExclusionTests.MixedStatGear();
        OptimizationService.SwapPairsFor(plain).Should().Equal(("ear1", "ear2"), ("ring1", "ring2"), ("body", "head"));

        var withBlockers = OptimizationExclusionTests.MixedStatGear();
        withBlockers["body"].Add(new GearItem { Name = "Onca Suit", Type = "Body" });
        withBlockers["body"].Add(new GearItem { Name = "Lugra Cloak", Type = "Body" });
        withBlockers["legs"].Add(new GearItem { Name = "Esthete's Hose", Type = "Legs" });
        OptimizationService.SwapPairsFor(withBlockers).Should().Equal(
            ("ear1", "ear2"), ("ring1", "ring2"), ("body", "head"), ("body", "legs"), ("legs", "feet"));

        // A locked (absent) blocked slot gets no pair.
        withBlockers.Remove("feet");
        OptimizationService.SwapPairsFor(withBlockers).Should().Equal(("ear1", "ear2"), ("ring1", "ring2"), ("body", "head"), ("body", "legs"));
    }

    [Fact]
    public void SanitizeSeed_NullsMain_WhenIncompatibleWithSelectedWeaponSkill()
    {
        var service = CreateService();
        // "Blade: Metsu" is restricted to Kikoku (its weaponskills.json notes: "Weapon skill access").
        var seed = FullSeed(
            ("main", new GearItem { Name = "Excalibur", SkillType = "Sword" })
        );

        var method = typeof(OptimizationService).GetMethod("SanitizeSeed", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        method!.Invoke(service, new object?[] { seed, false, "Blade: Metsu", Array.Empty<string>() });

        seed["main"].Should().BeNull();
    }

    [Fact]
    public void SanitizeSeed_LeavesValidSeedUnchanged()
    {
        var service = CreateService();
        var seed = FullSeed(
            ("main", new GearItem { Name = "Kikoku", SkillType = "Katana" }),
            ("body", new GearItem { Name = "Adhemar Jacket +1", Type = "Body" }),
            ("head", new GearItem { Name = "Optical Hat +1", Type = "Head" })
        );

        var method = typeof(OptimizationService).GetMethod("SanitizeSeed", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        method!.Invoke(service, new object?[] { seed, false, "Blade: Metsu", Array.Empty<string>() });

        seed["main"]!.Name.Should().Be("Kikoku");
        seed["body"]!.Name.Should().Be("Adhemar Jacket +1");
        seed["head"]!.Name.Should().Be("Optical Hat +1");
    }

    [Fact]
    public void SanitizeSeed_LeavesMainUnchanged_WhenLockedAndIncompatibleWithWeaponSkill()
    {
        var service = CreateService();
        var seed = FullSeed(
            ("main", new GearItem { Name = "Excalibur", SkillType = "Sword" })
        );

        var method = typeof(OptimizationService).GetMethod("SanitizeSeed", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        method!.Invoke(service, new object?[] { seed, false, "Blade: Metsu", new List<string> { "main" } });

        seed["main"]!.Name.Should().Be("Excalibur");
    }

    [Fact]
    public void SanitizeSeed_NullsUnlockedFallback_WhenPreferredSlotIsLocked()
    {
        var service = CreateService();
        var seed = FullSeed(
            ("ring1", new GearItem { Name = "Ring A", Type = "Ring" }),
            ("ring2", new GearItem { Name = "Ring A", Type = "Ring" })
        );

        var method = typeof(OptimizationService).GetMethod("SanitizeSeed", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        // ring2 (the normally-preferred slot to null for a same-name rare duplicate) is
        // locked, so ring1 should be nulled instead.
        method!.Invoke(service, new object?[] { seed, false, null, new List<string> { "ring2" } });

        seed["ring2"]!.Name.Should().Be("Ring A");
        seed["ring1"].Should().BeNull();
    }

    [Fact]
    public void SanitizeSeed_LeavesBothUnchanged_WhenBothSlotsInPairAreLocked()
    {
        var service = CreateService();
        var seed = FullSeed(
            ("body", new GearItem { Name = "Cohort Cloak +1", Type = "Body" }),
            ("head", new GearItem { Name = "Optical Hat +1", Type = "Head" })
        );

        var method = typeof(OptimizationService).GetMethod("SanitizeSeed", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        method!.Invoke(service, new object?[] { seed, false, null, new List<string> { "body", "head" } });

        seed["body"]!.Name.Should().Be("Cohort Cloak +1");
        seed["head"]!.Name.Should().Be("Optical Hat +1");
    }

    [Fact]
    public async Task TryTwoSlotSwapAsync_FindsJointImprovement_WhenNeitherSlotAloneCan()
    {
        // ring1 already holds a VR ring (Medada's) that individually improved fitness
        // earlier; ring2's best option (Gurebu's, also VR) is permanently rejected by
        // IsDuplicate's VR-exclusivity check as long as ring1 holds ANY VR ring — but
        // jointly moving ring1 off its VR ring and ring2 onto the better one is a net gain.
        var fillerRing1 = new GearItem { Name = "Filler Ring", Type = "Ring", STR = 0 };
        var medadasRing = new GearItem { Name = "Medada's Ring", Type = "Ring", STR = 20 };
        var fillerRing2 = new GearItem { Name = "Filler Ring 2", Type = "Ring", STR = 0 };
        var gurebusRing = new GearItem { Name = "Gurebu-Ogurebu's Ring", Type = "Ring", STR = 30 };

        var bestSet = new Dictionary<string, GearItem?>
        {
            ["main"] = null, ["sub"] = null, ["ranged"] = null, ["ammo"] = null,
            ["ear1"] = null, ["ear2"] = null, ["ring1"] = medadasRing, ["ring2"] = fillerRing2,
            ["body"] = null, ["head"] = null
        };
        var candidates = new Dictionary<string, List<GearItem>>
        {
            ["ring1"] = new List<GearItem> { fillerRing1, medadasRing },
            ["ring2"] = new List<GearItem> { fillerRing2, gurebusRing }
        };

        var request = new OptimizationRequest(
            new List<OptimizationObjective> { new("STR", OptimizationTarget.Maximize) },
            new List<OptimizationConstraint>(),
            new List<string>(),
            "WAR", "NONE", 99, 0, 0,
            new Dictionary<string, GearItem?>()
        );


        var privateService = new OptimizationService(
            new Mock<IGearService>().Object, new Mock<ITraitService>().Object,
            new OptimizerState(), new PlayerState(TestStaticData.JobData()), new TestStatSource(), new Mock<IRepository<Enemy>>().Object);

        var method = typeof(OptimizationService).GetMethod("TryTwoSlotSwapAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var task = (Task<(bool Improved, double[] Score)>)method!.Invoke(privateService, new object?[]
        {
            request, bestSet, candidates, "WAR", "NONE", null, 1000, null, new[] { 20.0 }, CancellationToken.None
        })!;
        var (improved, fitness) = await task;

        improved.Should().BeTrue();
        fitness[0].Should().Be(30);
        bestSet["ring1"]!.Name.Should().Be("Filler Ring");
        bestSet["ring2"]!.Name.Should().Be("Gurebu-Ogurebu's Ring");
    }

    [Fact]
    public async Task TryTwoSlotSwapAsync_ReturnsNotImproved_WhenNoJointSwapHelps()
    {
        var currentRing1 = new GearItem { Name = "Best Ring 1", Type = "Ring", STR = 50 };
        var currentRing2 = new GearItem { Name = "Best Ring 2", Type = "Ring", STR = 50 };
        // Distinct names are important here: the joint candidate pair below must be
        // rejected by the fitness comparison this test targets, not incidentally by the
        // same-name rare-duplicate guard (which would reject two identically-named rings
        // regardless of fitness and defeat the point of this test).
        var worseRing1 = new GearItem { Name = "Worse Ring 1", Type = "Ring", STR = 0 };
        var worseRing2 = new GearItem { Name = "Worse Ring 2", Type = "Ring", STR = 0 };

        var bestSet = new Dictionary<string, GearItem?>
        {
            ["main"] = null, ["sub"] = null, ["ranged"] = null, ["ammo"] = null,
            ["ear1"] = null, ["ear2"] = null, ["ring1"] = currentRing1, ["ring2"] = currentRing2,
            ["body"] = null, ["head"] = null
        };
        var candidates = new Dictionary<string, List<GearItem>>
        {
            ["ring1"] = new List<GearItem> { currentRing1, worseRing1 },
            ["ring2"] = new List<GearItem> { currentRing2, worseRing2 }
        };

        var request = new OptimizationRequest(
            new List<OptimizationObjective> { new("STR", OptimizationTarget.Maximize) },
            new List<OptimizationConstraint>(),
            new List<string>(),
            "WAR", "NONE", 99, 0, 0,
            new Dictionary<string, GearItem?>()
        );


        var privateService = new OptimizationService(
            new Mock<IGearService>().Object, new Mock<ITraitService>().Object,
            new OptimizerState(), new PlayerState(TestStaticData.JobData()), new TestStatSource(), new Mock<IRepository<Enemy>>().Object);

        var method = typeof(OptimizationService).GetMethod("TryTwoSlotSwapAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var task = (Task<(bool Improved, double[] Score)>)method!.Invoke(privateService, new object?[]
        {
            request, bestSet, candidates, "WAR", "NONE", null, 1000, null, new[] { 100.0 }, CancellationToken.None
        })!;
        var (improved, fitness) = await task;

        improved.Should().BeFalse();
        fitness[0].Should().Be(100.0);
        bestSet["ring1"]!.Name.Should().Be("Best Ring 1");
        bestSet["ring2"]!.Name.Should().Be("Best Ring 2");
    }

    [Fact]
    public async Task TryTwoSlotSwapAsync_TreatsSameNameDifferentInstance_AsUnchanged()
    {
        // A candidate that is a distinct GearItem instance but shares the seed's Name
        // represents the same real item (e.g. one deserialized from the request, one
        // loaded fresh from the gear service) — it must NOT be treated as a genuine
        // change to that slot. If it were (reference equality bug), pairing it with a
        // genuinely different ring2 candidate would look like a valid joint swap and
        // get evaluated/accepted; with the fix, that pair is skipped entirely.
        var currentRing1 = new GearItem { Name = "Best Ring 1", Type = "Ring", STR = 50 };
        var sameNameDifferentInstance = new GearItem { Name = "Best Ring 1", Type = "Ring", STR = 999 };
        var currentRing2 = new GearItem { Name = "Best Ring 2", Type = "Ring", STR = 50 };
        var differentRing2 = new GearItem { Name = "Different Ring 2", Type = "Ring", STR = 999 };

        var bestSet = new Dictionary<string, GearItem?>
        {
            ["main"] = null, ["sub"] = null, ["ranged"] = null, ["ammo"] = null,
            ["ear1"] = null, ["ear2"] = null, ["ring1"] = currentRing1, ["ring2"] = currentRing2,
            ["body"] = null, ["head"] = null
        };
        var candidates = new Dictionary<string, List<GearItem>>
        {
            ["ring1"] = new List<GearItem> { currentRing1, sameNameDifferentInstance },
            ["ring2"] = new List<GearItem> { currentRing2, differentRing2 }
        };

        var request = new OptimizationRequest(
            new List<OptimizationObjective> { new("STR", OptimizationTarget.Maximize) },
            new List<OptimizationConstraint>(),
            new List<string>(),
            "WAR", "NONE", 99, 0, 0,
            new Dictionary<string, GearItem?>()
        );


        var privateService = new OptimizationService(
            new Mock<IGearService>().Object, new Mock<ITraitService>().Object,
            new OptimizerState(), new PlayerState(TestStaticData.JobData()), new TestStatSource(), new Mock<IRepository<Enemy>>().Object);

        var method = typeof(OptimizationService).GetMethod("TryTwoSlotSwapAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var task = (Task<(bool Improved, double[] Score)>)method!.Invoke(privateService, new object?[]
        {
            request, bestSet, candidates, "WAR", "NONE", null, 1000, null, new[] { 100.0 }, CancellationToken.None
        })!;
        var (improved, fitness) = await task;

        // No pair evaluated because slot1's only "different" candidate is same-name as
        // the original and slot2's only genuinely different candidate is paired with it.
        improved.Should().BeFalse();
        fitness[0].Should().Be(100.0);
        bestSet["ring1"]!.Name.Should().Be("Best Ring 1");
        bestSet["ring2"]!.Name.Should().Be("Best Ring 2");
    }

    [Fact]
    public void IsSwapPairValid_RejectsBothVRRings_ForRingPair()
    {
        var service = CreateService();
        var testSet = FullSeed(
            ("ring1", new GearItem { Name = "Medada's Ring", Type = "Ring" }),
            ("ring2", new GearItem { Name = "Gurebu-Ogurebu's Ring", Type = "Ring" })
        );

        var method = typeof(OptimizationService).GetMethod("IsSwapPairValid", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var result = (bool)method!.Invoke(service, new object[] { "ring1", "ring2", testSet })!;

        result.Should().BeFalse();
    }

    [Fact]
    public void IsSwapPairValid_RejectsJseAndBalderTogether_ForEarPair()
    {
        var service = CreateService();
        var testSet = FullSeed(
            ("ear1", new GearItem { Name = "Hattori Earring +1", Type = "Earring" }),
            ("ear2", new GearItem { Name = "Balder Earring +1", Type = "Earring" })
        );

        var method = typeof(OptimizationService).GetMethod("IsSwapPairValid", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var result = (bool)method!.Invoke(service, new object[] { "ear1", "ear2", testSet })!;

        result.Should().BeFalse();
    }

    [Fact]
    public void IsSwapPairValid_RejectsHeadgear_WhenBlockedByBody()
    {
        var service = CreateService();
        var testSet = FullSeed(
            ("body", new GearItem { Name = "Cohort Cloak +1", Type = "Body" }),
            ("head", new GearItem { Name = "Optical Hat +1", Type = "Head" })
        );

        var method = typeof(OptimizationService).GetMethod("IsSwapPairValid", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var result = (bool)method!.Invoke(service, new object[] { "body", "head", testSet })!;

        result.Should().BeFalse();
    }

    [Fact]
    public void IsSwapPairValid_AcceptsValidCombination_ForRingPair()
    {
        var service = CreateService();
        var testSet = FullSeed(
            ("ring1", new GearItem { Name = "Filler Ring", Type = "Ring" }),
            ("ring2", new GearItem { Name = "Gurebu-Ogurebu's Ring", Type = "Ring" })
        );

        var method = typeof(OptimizationService).GetMethod("IsSwapPairValid", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var result = (bool)method!.Invoke(service, new object[] { "ring1", "ring2", testSet })!;

        result.Should().BeTrue();
    }

    [Fact]
    public async Task TryTwoSlotSwapAsync_SkipsGuardBlockedPair_EvenIfHigherFitness()
    {
        // Both VR rings together would be the highest-fitness pair (100), but IsDuplicate's
        // VR-exclusivity guard must reject it — the method should settle for the next-best
        // VALID pair (60) instead, never silently accepting the guard-blocked one.
        var fillerRing1 = new GearItem { Name = "Filler Ring 1", Type = "Ring", STR = 0 };
        var vrRingA = new GearItem { Name = "Medada's Ring", Type = "Ring", STR = 50 };
        var fillerRing2 = new GearItem { Name = "Filler Ring 2", Type = "Ring", STR = 0 };
        var vrRingB = new GearItem { Name = "Gurebu-Ogurebu's Ring", Type = "Ring", STR = 50 };
        var validRing2 = new GearItem { Name = "Valid Ring 2", Type = "Ring", STR = 10 };

        var bestSet = new Dictionary<string, GearItem?>
        {
            ["main"] = null, ["sub"] = null, ["ranged"] = null, ["ammo"] = null,
            ["ear1"] = null, ["ear2"] = null, ["ring1"] = fillerRing1, ["ring2"] = fillerRing2,
            ["body"] = null, ["head"] = null
        };
        var candidates = new Dictionary<string, List<GearItem>>
        {
            ["ring1"] = new List<GearItem> { fillerRing1, vrRingA },
            ["ring2"] = new List<GearItem> { fillerRing2, vrRingB, validRing2 }
        };

        var request = new OptimizationRequest(
            new List<OptimizationObjective> { new("STR", OptimizationTarget.Maximize) },
            new List<OptimizationConstraint>(),
            new List<string>(),
            "WAR", "NONE", 99, 0, 0,
            new Dictionary<string, GearItem?>()
        );


        var privateService = new OptimizationService(
            new Mock<IGearService>().Object, new Mock<ITraitService>().Object,
            new OptimizerState(), new PlayerState(TestStaticData.JobData()), new TestStatSource(), new Mock<IRepository<Enemy>>().Object);

        var method = typeof(OptimizationService).GetMethod("TryTwoSlotSwapAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var task = (Task<(bool Improved, double[] Score)>)method!.Invoke(privateService, new object?[]
        {
            request, bestSet, candidates, "WAR", "NONE", null, 1000, null, new[] { 0.0 }, CancellationToken.None
        })!;
        var (improved, fitness) = await task;

        improved.Should().BeTrue();
        fitness[0].Should().Be(60);
        bestSet["ring1"]!.Name.Should().Be("Medada's Ring");
        bestSet["ring2"]!.Name.Should().Be("Valid Ring 2");
    }
}

public class OptimizationExclusionTests
{
    [Fact]
    public async Task OptimizeAsync_ExcludesNamedItems_FromCandidates()
    {
        // Arrange
        var gearServiceMock = new Mock<IGearService>();
        var optimizerState = new OptimizerState();
        var playerState = new PlayerState(TestStaticData.JobData());
        var enemyRepoMock = new Mock<IRepository<Enemy>>();
        var traitServiceMock = new Mock<ITraitService>();

        traitServiceMock.Setup(m => m.GetActiveTraitsAsync(It.IsAny<string>(), It.IsAny<int>()))
            .ReturnsAsync(Enumerable.Empty<JobTrait>());

        var excludedItem = new GearItem
        {
            Name = "Nyame Helm",
            Jobs = new List<string> { "All" },
            STR = 50
        };
        var allowedItem = new GearItem
        {
            Name = "Adhemar Bonnet +1",
            Jobs = new List<string> { "All" },
            STR = 30
        };

        gearServiceMock.Setup(m => m.GetEquipmentBySlot("head"))
            .ReturnsAsync(new List<GearItem> { excludedItem, allowedItem });
        gearServiceMock.Setup(m => m.GetEquipmentBySlot(It.Is<string>(s => s != "head")))
            .ReturnsAsync(new List<GearItem>());

        // The stats must reflect the equipment they're given — a mock that always returns
        // the same Player object makes every candidate's fitness identical, so the
        // hill-climb never selects anything and "item X is never picked" assertions
        // pass vacuously regardless of whether the exclusion filter actually works.

        var service = new OptimizationService(
            gearServiceMock.Object, traitServiceMock.Object,
            optimizerState, playerState, new TestStatSource(), enemyRepoMock.Object, weaponSkills: TestWeaponSkills.Access);

        var request = new OptimizationRequest(
            new List<OptimizationObjective> { new("STR", OptimizationTarget.Maximize) },
            new List<OptimizationConstraint>(),
            new List<string>(),
            "WAR", "NONE", 99, 0, 0,
            new Dictionary<string, GearItem?>(),
            ExcludedItemNames: new List<string> { "Nyame Helm" }
        );

        // Act
        var result = await service.OptimizeAsync(request);

        // Assert: the excluded item should never appear in the result. With the
        // equipment-sensitive mock, Nyame Helm's higher STR (50 vs 30) would win the
        // hill-climb and get selected if the exclusion filter didn't remove it first —
        // so this genuinely fails without the filter, not just when nothing is selected.
        result.BestSet["head"].Should().NotBeNull();
        result.BestSet["head"]!.Name.Should().Be("Adhemar Bonnet +1");
        result.BestSet.Values.Should().NotContain(i => i != null && i.Name == "Nyame Helm");
    }

    [Fact]
    public async Task OptimizeAsync_NullExcludedItemNames_DoesNotFilter()
    {
        // Same setup but ExcludedItemNames = null — no filtering applied
        var gearServiceMock = new Mock<IGearService>();
        var traitServiceMock = new Mock<ITraitService>();
        var enemyRepoMock = new Mock<IRepository<Enemy>>();
        var optimizerState = new OptimizerState();
        var playerState = new PlayerState(TestStaticData.JobData());

        traitServiceMock.Setup(m => m.GetActiveTraitsAsync(It.IsAny<string>(), It.IsAny<int>()))
            .ReturnsAsync(Enumerable.Empty<JobTrait>());

        var bestItem = new GearItem
        {
            Name = "Nyame Helm",
            Jobs = new List<string> { "All" },
            STR = 50
        };

        gearServiceMock.Setup(m => m.GetEquipmentBySlot("head"))
            .ReturnsAsync(new List<GearItem> { bestItem });
        gearServiceMock.Setup(m => m.GetEquipmentBySlot(It.Is<string>(s => s != "head")))
            .ReturnsAsync(new List<GearItem>());

        // The stats must reflect the equipment they're given — a mock that always returns
        // the same Player object makes every candidate's fitness identical, so the
        // hill-climb never selects anything and this test would pass by coincidence of
        // nothing being selected rather than by proving the null exclusion list lets
        // real selection through.

        var service = new OptimizationService(
            gearServiceMock.Object, traitServiceMock.Object,
            optimizerState, playerState, new TestStatSource(), enemyRepoMock.Object, weaponSkills: TestWeaponSkills.Access);

        var request = new OptimizationRequest(
            new List<OptimizationObjective> { new("STR", OptimizationTarget.Maximize) },
            new List<OptimizationConstraint>(),
            new List<string>(),
            "WAR", "NONE", 99, 0, 0,
            new Dictionary<string, GearItem?>()
            // ExcludedItemNames omitted (null)
        );

        var result = await service.OptimizeAsync(request);

        // With no exclusion list, the only candidate (STR 50 vs an empty-slot baseline
        // of 0) should genuinely get selected — proving the null-list codepath doesn't
        // filter anything, not just that OptimizeAsync didn't throw.
        result.Should().NotBeNull();
        result.Status.Should().NotBeNullOrEmpty();
        result.BestSet["head"].Should().NotBeNull();
        result.BestSet["head"]!.Name.Should().Be("Nyame Helm");
    }

    [Fact]
    public async Task OptimizeAsync_NeverEquipsBothJseEarringAndBalderEarring()
    {
        var gearServiceMock = new Mock<IGearService>();
        var optimizerState = new OptimizerState();
        var playerState = new PlayerState(TestStaticData.JobData());
        var enemyRepoMock = new Mock<IRepository<Enemy>>();
        var traitServiceMock = new Mock<ITraitService>();

        traitServiceMock.Setup(m => m.GetActiveTraitsAsync(It.IsAny<string>(), It.IsAny<int>()))
            .ReturnsAsync(Enumerable.Empty<JobTrait>());

        var jseEarring = new GearItem { Name = "Hattori Earring +1", Jobs = new List<string> { "All" }, Type = "Earring", STR = 999 };
        var balderEarring = new GearItem { Name = "Balder Earring +1", Jobs = new List<string> { "All" }, Type = "Earring", STR = 999 };

        gearServiceMock.Setup(m => m.GetEquipmentBySlot("ear1"))
            .ReturnsAsync(new List<GearItem> { jseEarring, balderEarring });
        gearServiceMock.Setup(m => m.GetEquipmentBySlot("ear2"))
            .ReturnsAsync(new List<GearItem> { jseEarring, balderEarring });
        gearServiceMock.Setup(m => m.GetEquipmentBySlot(It.Is<string>(s => s != "ear1" && s != "ear2")))
            .ReturnsAsync(new List<GearItem>());

        // The stats must reflect the equipment they're given — a mock that always returns
        // the same Player object makes every candidate's fitness identical, so the
        // hill-climb never selects anything and "item X is never picked" assertions
        // pass vacuously regardless of whether the guard under test actually works.

        var service = new OptimizationService(
            gearServiceMock.Object, traitServiceMock.Object,
            optimizerState, playerState, new TestStatSource(), enemyRepoMock.Object, weaponSkills: TestWeaponSkills.Access);

        var request = new OptimizationRequest(
            new List<OptimizationObjective> { new("STR", OptimizationTarget.Maximize) },
            new List<OptimizationConstraint>(),
            new List<string>(),
            "WAR", "NONE", 99, 0, 0,
            new Dictionary<string, GearItem?>()
        );

        var result = await service.OptimizeAsync(request);

        var ear1 = result.BestSet.GetValueOrDefault("ear1");
        var ear2 = result.BestSet.GetValueOrDefault("ear2");
        bool bothJseAndBalderEquipped =
            (ear1?.Name == "Hattori Earring +1" && ear2?.Name == "Balder Earring +1") ||
            (ear1?.Name == "Balder Earring +1" && ear2?.Name == "Hattori Earring +1");

        bothJseAndBalderEquipped.Should().BeFalse();
    }

    [Fact]
    public async Task OptimizeAsync_RestrictsMainSlot_ToRequiredWeapon_ForExclusiveWeaponSkill()
    {
        var gearServiceMock = new Mock<IGearService>();
        var optimizerState = new OptimizerState();
        var playerState = new PlayerState(TestStaticData.JobData());
        var enemyRepoMock = new Mock<IRepository<Enemy>>();
        var traitServiceMock = new Mock<ITraitService>();

        traitServiceMock.Setup(m => m.GetActiveTraitsAsync(It.IsAny<string>(), It.IsAny<int>()))
            .ReturnsAsync(Enumerable.Empty<JobTrait>());

        // "Blade: Metsu" is restricted to Kikoku (its weaponskills.json notes: "Weapon skill access").
        // STR = 1 ensures it beats the empty baseline (STR = 0) so the optimizer selects it.
        var requiredWeapon = new GearItem { Name = "Kikoku", Jobs = new List<string> { "All" }, SkillType = "Katana", STR = 1 };
        var incompatibleWeapon = new GearItem { Name = "Excalibur", Jobs = new List<string> { "All" }, SkillType = "Sword", STR = 999 };

        gearServiceMock.Setup(m => m.GetEquipmentBySlot("main"))
            .ReturnsAsync(new List<GearItem> { requiredWeapon, incompatibleWeapon });
        gearServiceMock.Setup(m => m.GetEquipmentBySlot(It.Is<string>(s => s != "main")))
            .ReturnsAsync(new List<GearItem>());


        var service = new OptimizationService(
            gearServiceMock.Object, traitServiceMock.Object,
            optimizerState, playerState, new TestStatSource(), enemyRepoMock.Object, weaponSkills: TestWeaponSkills.Access);

        var request = new OptimizationRequest(
            new List<OptimizationObjective> { new("STR", OptimizationTarget.Maximize) },
            new List<OptimizationConstraint>(),
            new List<string>(),
            "WAR", "NONE", 99, 0, 0,
            new Dictionary<string, GearItem?>(),
            SelectedWeaponSkill: "Blade: Metsu"
        );

        // Excalibur has far higher STR and would win a naive fitness comparison,
        // but it cannot perform Blade: Metsu, so it must never be selected.
        var result = await service.OptimizeAsync(request);

        result.BestSet["main"].Should().NotBeNull();
        result.BestSet["main"]!.Name.Should().Be("Kikoku");
    }

    [Fact]
    public async Task OptimizeAsync_RestrictsMainSlot_ToCompatibleSkillType_ForGenericWeaponSkill()
    {
        var gearServiceMock = new Mock<IGearService>();
        var optimizerState = new OptimizerState();
        var playerState = new PlayerState(TestStaticData.JobData());
        var enemyRepoMock = new Mock<IRepository<Enemy>>();
        var traitServiceMock = new Mock<ITraitService>();

        traitServiceMock.Setup(m => m.GetActiveTraitsAsync(It.IsAny<string>(), It.IsAny<int>()))
            .ReturnsAsync(Enumerable.Empty<JobTrait>());

        // "Savage Blade" requires a Sword-type weapon (its weaponskills.json weaponType).
        // STR = 1 ensures it beats the empty baseline (STR = 0) so the optimizer selects it.
        var compatibleWeapon = new GearItem { Name = "Excalibur", Jobs = new List<string> { "All" }, SkillType = "Sword", STR = 1 };
        var incompatibleWeapon = new GearItem { Name = "Ukonvasara", Jobs = new List<string> { "All" }, SkillType = "Great Axe", STR = 999 };

        gearServiceMock.Setup(m => m.GetEquipmentBySlot("main"))
            .ReturnsAsync(new List<GearItem> { compatibleWeapon, incompatibleWeapon });
        gearServiceMock.Setup(m => m.GetEquipmentBySlot(It.Is<string>(s => s != "main")))
            .ReturnsAsync(new List<GearItem>());


        var service = new OptimizationService(
            gearServiceMock.Object, traitServiceMock.Object,
            optimizerState, playerState, new TestStatSource(), enemyRepoMock.Object, weaponSkills: TestWeaponSkills.Access);

        var request = new OptimizationRequest(
            new List<OptimizationObjective> { new("STR", OptimizationTarget.Maximize) },
            new List<OptimizationConstraint>(),
            new List<string>(),
            "WAR", "NONE", 99, 0, 0,
            new Dictionary<string, GearItem?>(),
            SelectedWeaponSkill: "Savage Blade"
        );

        var result = await service.OptimizeAsync(request);

        result.BestSet["main"].Should().NotBeNull();
        result.BestSet["main"]!.Name.Should().Be("Excalibur");
    }

    [Fact]
    public async Task OptimizeAsync_RestrictsRangedSlot_ForArcheryWeaponSkill()
    {
        var gearServiceMock = new Mock<IGearService>();
        var optimizerState = new OptimizerState();
        var playerState = new PlayerState(TestStaticData.JobData());
        var enemyRepoMock = new Mock<IRepository<Enemy>>();
        var traitServiceMock = new Mock<ITraitService>();

        traitServiceMock.Setup(m => m.GetActiveTraitsAsync(It.IsAny<string>(), It.IsAny<int>()))
            .ReturnsAsync(Enumerable.Empty<JobTrait>());

        // "Sidewinder" requires an Archery-type (bow) weapon, not Marksmanship (gun).
        // STR = 1 ensures it beats the empty baseline (STR = 0) so the optimizer selects it.
        var compatibleBow = new GearItem { Name = "Yoichinoyumi", Jobs = new List<string> { "All" }, SkillType = "Archery", STR = 1 };
        var incompatibleGun = new GearItem { Name = "Armageddon", Jobs = new List<string> { "All" }, SkillType = "Marksmanship", STR = 999 };

        gearServiceMock.Setup(m => m.GetEquipmentBySlot("ranged"))
            .ReturnsAsync(new List<GearItem> { compatibleBow, incompatibleGun });
        gearServiceMock.Setup(m => m.GetEquipmentBySlot(It.Is<string>(s => s != "ranged")))
            .ReturnsAsync(new List<GearItem>());


        var service = new OptimizationService(
            gearServiceMock.Object, traitServiceMock.Object,
            optimizerState, playerState, new TestStatSource(), enemyRepoMock.Object, weaponSkills: TestWeaponSkills.Access);

        var request = new OptimizationRequest(
            new List<OptimizationObjective> { new("STR", OptimizationTarget.Maximize) },
            new List<OptimizationConstraint>(),
            new List<string>(),
            "WAR", "NONE", 99, 0, 0,
            new Dictionary<string, GearItem?>(),
            SelectedWeaponSkill: "Sidewinder"
        );

        var result = await service.OptimizeAsync(request);

        result.BestSet["ranged"].Should().NotBeNull();
        result.BestSet["ranged"]!.Name.Should().Be("Yoichinoyumi");
    }

    [Fact]
    public async Task OptimizeAsync_NeverEquipsHeadgear_WithCohortCloak()
    {
        var gearServiceMock = new Mock<IGearService>();
        var optimizerState = new OptimizerState();
        var playerState = new PlayerState(TestStaticData.JobData());
        var enemyRepoMock = new Mock<IRepository<Enemy>>();
        var traitServiceMock = new Mock<ITraitService>();

        traitServiceMock.Setup(m => m.GetActiveTraitsAsync(It.IsAny<string>(), It.IsAny<int>()))
            .ReturnsAsync(Enumerable.Empty<JobTrait>());

        var cohortCloak = new GearItem { Name = "Cohort Cloak +1", Jobs = new List<string> { "All" }, Type = "Body", STR = 999 };
        var headItem = new GearItem { Name = "Optical Hat +1", Jobs = new List<string> { "All" }, Type = "Head", STR = 999 };

        gearServiceMock.Setup(m => m.GetEquipmentBySlot("body"))
            .ReturnsAsync(new List<GearItem> { cohortCloak });
        gearServiceMock.Setup(m => m.GetEquipmentBySlot("head"))
            .ReturnsAsync(new List<GearItem> { headItem });
        gearServiceMock.Setup(m => m.GetEquipmentBySlot(It.Is<string>(s => s != "body" && s != "head")))
            .ReturnsAsync(new List<GearItem>());

        // The stats must reflect the equipment they're given — a mock that always returns
        // the same Player object makes every candidate's fitness identical, so the
        // hill-climb never selects anything and "item X is never picked" assertions
        // pass vacuously regardless of whether the guard under test actually works.

        var service = new OptimizationService(
            gearServiceMock.Object, traitServiceMock.Object,
            optimizerState, playerState, new TestStatSource(), enemyRepoMock.Object, weaponSkills: TestWeaponSkills.Access);

        var request = new OptimizationRequest(
            new List<OptimizationObjective> { new("STR", OptimizationTarget.Maximize) },
            new List<OptimizationConstraint>(),
            new List<string>(),
            "WAR", "NONE", 99, 0, 0,
            new Dictionary<string, GearItem?>()
        );

        var result = await service.OptimizeAsync(request);

        bool bothEquipped = result.BestSet.GetValueOrDefault("body")?.Name == "Cohort Cloak +1"
            && result.BestSet.GetValueOrDefault("head") != null;

        bothEquipped.Should().BeFalse();
    }

    [Fact]
    public async Task OptimizeAsync_SanitizesInvalidSeed_WhenNoCandidateCanReplaceIt()
    {
        var gearServiceMock = new Mock<IGearService>();
        var optimizerState = new OptimizerState();
        var playerState = new PlayerState(TestStaticData.JobData());
        var enemyRepoMock = new Mock<IRepository<Enemy>>();
        var traitServiceMock = new Mock<ITraitService>();

        traitServiceMock.Setup(m => m.GetActiveTraitsAsync(It.IsAny<string>(), It.IsAny<int>()))
            .ReturnsAsync(Enumerable.Empty<JobTrait>());

        // No candidates anywhere — the search cannot improve on or replace the seed itself,
        // so the only way the invalid combination is removed is by seed sanitization.
        gearServiceMock.Setup(m => m.GetEquipmentBySlot(It.IsAny<string>()))
            .ReturnsAsync(new List<GearItem>());


        var service = new OptimizationService(
            gearServiceMock.Object, traitServiceMock.Object,
            optimizerState, playerState, new TestStatSource(), enemyRepoMock.Object, weaponSkills: TestWeaponSkills.Access);

        var seededGear = new Dictionary<string, GearItem?>
        {
            ["body"] = new GearItem { Name = "Cohort Cloak +1", Jobs = new List<string> { "All" }, Type = "Body", STR = 10 },
            ["head"] = new GearItem { Name = "Optical Hat +1", Jobs = new List<string> { "All" }, Type = "Head", STR = 10 }
        };

        var request = new OptimizationRequest(
            new List<OptimizationObjective> { new("STR", OptimizationTarget.Maximize) },
            new List<OptimizationConstraint>(),
            new List<string>(),
            "WAR", "NONE", 99, 0, 0,
            seededGear
        );

        var result = await service.OptimizeAsync(request);

        // The seed itself violated the headgear guard — with no candidates available to
        // replace either slot, the only way this gets fixed is by sanitizing the seed.
        result.BestSet["body"].Should().NotBeNull();
        result.BestSet["body"]!.Name.Should().Be("Cohort Cloak +1");
        result.BestSet["head"].Should().BeNull();
        result.FitnessScore.Should().Be(10);
    }

    [Fact]
    public async Task OptimizeAsync_PreservesLockedMain_WhenIncompatibleWithSelectedWeaponSkill()
    {
        var gearServiceMock = new Mock<IGearService>();
        var optimizerState = new OptimizerState();
        var playerState = new PlayerState(TestStaticData.JobData());
        var enemyRepoMock = new Mock<IRepository<Enemy>>();
        var traitServiceMock = new Mock<ITraitService>();

        traitServiceMock.Setup(m => m.GetActiveTraitsAsync(It.IsAny<string>(), It.IsAny<int>()))
            .ReturnsAsync(Enumerable.Empty<JobTrait>());

        gearServiceMock.Setup(m => m.GetEquipmentBySlot(It.IsAny<string>()))
            .ReturnsAsync(new List<GearItem>());


        var service = new OptimizationService(
            gearServiceMock.Object, traitServiceMock.Object,
            optimizerState, playerState, new TestStatSource(), enemyRepoMock.Object, weaponSkills: TestWeaponSkills.Access);

        // "Blade: Metsu" requires Kikoku; the seeded main (Excalibur) can't perform it, but
        // the user has explicitly locked the main slot — that choice must survive sanitization.
        var seededGear = new Dictionary<string, GearItem?>
        {
            ["main"] = new GearItem { Name = "Excalibur", Jobs = new List<string> { "All" }, SkillType = "Sword", STR = 10 }
        };

        var request = new OptimizationRequest(
            new List<OptimizationObjective> { new("STR", OptimizationTarget.Maximize) },
            new List<OptimizationConstraint>(),
            new List<string> { "main" },
            "WAR", "NONE", 99, 0, 0,
            seededGear,
            SelectedWeaponSkill: "Blade: Metsu"
        );

        var result = await service.OptimizeAsync(request);

        result.BestSet["main"].Should().NotBeNull();
        result.BestSet["main"]!.Name.Should().Be("Excalibur");
    }

    [Fact]
    public async Task OptimizeAsync_EscapesLocalOptimum_ViaTwoSlotRingSwap()
    {
        var gearServiceMock = new Mock<IGearService>();
        var optimizerState = new OptimizerState();
        var playerState = new PlayerState(TestStaticData.JobData());
        var enemyRepoMock = new Mock<IRepository<Enemy>>();
        var traitServiceMock = new Mock<ITraitService>();

        traitServiceMock.Setup(m => m.GetActiveTraitsAsync(It.IsAny<string>(), It.IsAny<int>()))
            .ReturnsAsync(Enumerable.Empty<JobTrait>());

        var fillerRing1 = new GearItem { Name = "Filler Ring", Jobs = new List<string> { "All" }, Type = "Ring", STR = 0 };
        var medadasRing = new GearItem { Name = "Medada's Ring", Jobs = new List<string> { "All" }, Type = "Ring", STR = 20 };
        var fillerRing2 = new GearItem { Name = "Filler Ring 2", Jobs = new List<string> { "All" }, Type = "Ring", STR = 0 };
        var gurebusRing = new GearItem { Name = "Gurebu-Ogurebu's Ring", Jobs = new List<string> { "All" }, Type = "Ring", STR = 30 };

        gearServiceMock.Setup(m => m.GetEquipmentBySlot("ring1"))
            .ReturnsAsync(new List<GearItem> { fillerRing1, medadasRing });
        gearServiceMock.Setup(m => m.GetEquipmentBySlot("ring2"))
            .ReturnsAsync(new List<GearItem> { fillerRing2, gurebusRing });
        gearServiceMock.Setup(m => m.GetEquipmentBySlot(It.Is<string>(s => s != "ring1" && s != "ring2")))
            .ReturnsAsync(new List<GearItem>());


        var service = new OptimizationService(
            gearServiceMock.Object, traitServiceMock.Object,
            optimizerState, playerState, new TestStatSource(), enemyRepoMock.Object, weaponSkills: TestWeaponSkills.Access);

        // Seed empty so ring1 legitimately discovers Medada's Ring on its own first
        // (fitness-justified in isolation), which is what creates the local optimum.
        var request = new OptimizationRequest(
            new List<OptimizationObjective> { new("STR", OptimizationTarget.Maximize) },
            new List<OptimizationConstraint>(),
            new List<string>(),
            "WAR", "NONE", 99, 0, 0,
            new Dictionary<string, GearItem?>()
        );

        var result = await service.OptimizeAsync(request);

        // Global optimum (30) requires ring1 to give up its individually-justified VR
        // ring so ring2 can take the better one — single-slot search alone converges at
        // 20 (ring1 = Medada's, ring2 stuck on a filler); only the two-slot swap reaches 30.
        result.BestSet["ring1"]!.Name.Should().Be("Filler Ring");
        result.BestSet["ring2"]!.Name.Should().Be("Gurebu-Ogurebu's Ring");
        result.FitnessScore.Should().Be(30);
    }

    // ---- Cooperative (single-threaded browser) mode ----

    /// <summary>Items per slot for the cooperative-mode fixture: distinct STR values, so there are no fitness ties.</summary>
    private static Dictionary<string, List<GearItem>> CooperativeFixtureGear()
    {
        var slots = new[] { "ammo", "head", "neck", "ear1", "ear2", "body", "hands", "ring1", "ring2", "back", "waist", "legs", "feet" };
        var gear = new Dictionary<string, List<GearItem>>();
        int str = 1;
        foreach (var slot in slots)
        {
            gear[slot] = Enumerable.Range(0, 4)
                .Select(i => new GearItem { Name = $"{slot} item {i}", Jobs = new List<string> { "All" }, Type = "Equipment", STR = str++ })
                .ToList();
        }
        return gear;
    }

    /// <summary>
    /// An OptimizationService over <see cref="CooperativeFixtureGear"/> whose fitness is the set's total STR,
    /// with a counter of fitness evaluations (one stat read per evaluation).
    /// </summary>
    private static (OptimizationService Service, Func<int> Evaluations) CreateCooperativeFixture(
        bool forceCooperative, Func<Task>? yieldAsync = null, int? batchSize = null)
    {
        var gear = CooperativeFixtureGear();
        var gearServiceMock = new Mock<IGearService>();
        gearServiceMock.Setup(m => m.GetEquipmentBySlot(It.IsAny<string>()))
            .ReturnsAsync((string slot) => gear.TryGetValue(slot, out var items) ? items.ToList() : new List<GearItem>());
        var traitServiceMock = new Mock<ITraitService>();
        traitServiceMock.Setup(m => m.GetActiveTraitsAsync(It.IsAny<string>(), It.IsAny<int>()))
            .ReturnsAsync(Enumerable.Empty<JobTrait>());

        var stats = new TestStatSource();

        var service = new OptimizationService(
            gearServiceMock.Object, traitServiceMock.Object,
            new OptimizerState(), new PlayerState(TestStaticData.JobData()), stats,
            new Mock<IRepository<Enemy>>().Object)
        {
            ForceCooperative = forceCooperative,
            YieldAsync = yieldAsync ?? (() => Task.CompletedTask),
            CooperativeBatchSize = batchSize ?? OptimizationService.DefaultCooperativeBatchSize,
        };
        return (service, () => stats.Reads);
    }

    private static OptimizationRequest CooperativeFixtureRequest() => new(
        new List<OptimizationObjective> { new("STR", OptimizationTarget.Maximize) },
        new List<OptimizationConstraint>(),
        new List<string> { "main", "sub", "ranged" },
        "WAR", "NONE", 99, 0, 0,
        new Dictionary<string, GearItem?>());

    [Fact]
    public async Task OptimizeAsync_ForceCooperative_MatchesParallel()
    {
        var ct = TestContext.Current.CancellationToken;
        var (parallel, _) = CreateCooperativeFixture(forceCooperative: false);
        var (cooperative, _) = CreateCooperativeFixture(forceCooperative: true);

        var parallelResult = await parallel.OptimizeAsync(CooperativeFixtureRequest(), ct);
        var cooperativeResult = await cooperative.OptimizeAsync(CooperativeFixtureRequest(), ct);

        cooperativeResult.FitnessScore.Should().Be(parallelResult.FitnessScore);
        cooperativeResult.BestSet.ToDictionary(kv => kv.Key, kv => kv.Value?.Name)
            .Should().BeEquivalentTo(parallelResult.BestSet.ToDictionary(kv => kv.Key, kv => kv.Value?.Name));
        cooperativeResult.Status.Should().Be(parallelResult.Status);
    }

    [Fact]
    public async Task OptimizeAsync_ForceCooperative_YieldsAtLeastOncePerSlot()
    {
        // 13 unlocked slots (main/sub/ranged locked). The yield records how many fitness evaluations
        // ran since the previous yield, so the test also checks no stretch exceeds one batch.
        const int batchSize = 3;
        int yields = 0, evaluationsAtLastYield = 0, longestStretch = 0;
        Func<int> evaluations = null!;
        var (service, counter) = CreateCooperativeFixture(forceCooperative: true, yieldAsync: () =>
        {
            yields++;
            longestStretch = Math.Max(longestStretch, evaluations() - evaluationsAtLastYield);
            evaluationsAtLastYield = evaluations();
            return Task.CompletedTask;
        }, batchSize: batchSize);
        evaluations = counter;

        await service.OptimizeAsync(CooperativeFixtureRequest(), TestContext.Current.CancellationToken);
        longestStretch = Math.Max(longestStretch, evaluations() - evaluationsAtLastYield);

        yields.Should().BeGreaterThanOrEqualTo(13);
        longestStretch.Should().BeLessThanOrEqualTo(batchSize);
    }

    [Fact]
    public async Task OptimizeAsync_ForceCooperative_CancelStopsAtNextYield()
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        int yields = 0, yieldsAtCancel = -1, evaluationsAtCancel = -1;
        Func<int> evaluations = null!;
        var (service, counter) = CreateCooperativeFixture(forceCooperative: true, yieldAsync: () =>
        {
            ++yields;
            // The page's Cancel click lands while the search is yielded, after it has started evaluating (the seed is scored
            // once the gear lists are loaded).
            if (evaluationsAtCancel < 0 && evaluations() > 0)
            {
                yieldsAtCancel = yields;
                evaluationsAtCancel = evaluations();
                cts.Cancel();
            }
            return Task.CompletedTask;
        });
        evaluations = counter;

        var run = () => service.OptimizeAsync(CooperativeFixtureRequest(), cts.Token);

        await run.Should().ThrowAsync<OperationCanceledException>();
        evaluationsAtCancel.Should().BeGreaterThan(0);
        evaluations().Should().Be(evaluationsAtCancel);
        yields.Should().Be(yieldsAtCancel);
    }

    [Fact]
    public async Task OptimizeAsync_Parallel_PreCancelledToken_ReturnsSeedPromptly()
    {
        // The parallel (desktop) path checks the token before each slot and pair: a token cancelled
        // before the run starts ends it after the seed's own evaluation, returning the seed unchanged.
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var (service, evaluations) = CreateCooperativeFixture(forceCooperative: false);

        var result = await service.OptimizeAsync(CooperativeFixtureRequest(), cts.Token)
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        evaluations().Should().Be(1);
        result.BestSet.Values.Should().AllSatisfy(item => item.Should().BeNull());
    }

    [Fact]
    public async Task OptimizeAsync_ForceCooperative_UsesBuffSnapshot_WhenStateChangesMidRun()
    {
        // Toggling a buff while a run is in progress must not change (or break) the run: it evaluates
        // every candidate against the buffs as they were when it started.
        var gear = CooperativeFixtureGear();
        var gearServiceMock = new Mock<IGearService>();
        gearServiceMock.Setup(m => m.GetEquipmentBySlot(It.IsAny<string>()))
            .ReturnsAsync((string slot) => gear.TryGetValue(slot, out var items) ? items.ToList() : new List<GearItem>());
        var traitServiceMock = new Mock<ITraitService>();
        traitServiceMock.Setup(m => m.GetActiveTraitsAsync(It.IsAny<string>(), It.IsAny<int>()))
            .ReturnsAsync(Enumerable.Empty<JobTrait>());

        var optimizerState = new OptimizerState();
        var seenBuffs = new List<FFXIGearOptimizer.Core.Combat.Models.BuffState?>();

        int yields = 0;
        var service = new OptimizationService(
            gearServiceMock.Object, traitServiceMock.Object,
            optimizerState, new PlayerState(TestStaticData.JobData()),
            new TestStatSource((ctx, _, _) => { lock (seenBuffs) seenBuffs.Add(ctx.Buffs); return null; }),
            new Mock<IRepository<Enemy>>().Object)
        {
            ForceCooperative = true,
            YieldAsync = () =>
            {
                // The user turns Berserk on mid-run.
                if (++yields == 3) optimizerState.Buffs.Berserk = true;
                return Task.CompletedTask;
            },
        };

        await service.OptimizeAsync(CooperativeFixtureRequest(), TestContext.Current.CancellationToken);

        yields.Should().BeGreaterThan(3);
        seenBuffs.Should().NotBeEmpty();
        seenBuffs.Should().AllSatisfy(b =>
        {
            b.Should().NotBeSameAs(optimizerState.Buffs);
            b!.Berserk.Should().BeFalse();
        });
    }

    // ---- DT hill-climb stat (its engine reading is tested in EngineHillClimbStatsTests) ----

    private static OptimizationService CreateRingFixture(params GearItem[] rings)
    {
        var gearServiceMock = new Mock<IGearService>();
        gearServiceMock.Setup(m => m.GetEquipmentBySlot(It.Is<string>(s => s == "ring1" || s == "ring2")))
            .ReturnsAsync(rings.ToList());
        gearServiceMock.Setup(m => m.GetEquipmentBySlot(It.Is<string>(s => s != "ring1" && s != "ring2")))
            .ReturnsAsync(new List<GearItem>());
        var traitServiceMock = new Mock<ITraitService>();
        traitServiceMock.Setup(m => m.GetActiveTraitsAsync(It.IsAny<string>(), It.IsAny<int>()))
            .ReturnsAsync(Enumerable.Empty<JobTrait>());
        return new OptimizationService(
            gearServiceMock.Object, traitServiceMock.Object,
            new OptimizerState(), new PlayerState(TestStaticData.JobData()), new TestStatSource(),
            new Mock<IRepository<Enemy>>().Object);
    }

    [Fact]
    public async Task Optimize_MaximizeDt_PicksDefendingRing()
    {
        var defending = new GearItem { Name = "Defending Ring", Jobs = new List<string> { "All" }, Type = "Ring", DT = -10 };
        var plain = new GearItem { Name = "Plain Ring", Jobs = new List<string> { "All" }, Type = "Ring", HP = 50 };
        var service = CreateRingFixture(defending, plain);

        var request = new OptimizationRequest(
            new List<OptimizationObjective> { new("DT", OptimizationTarget.Maximize, 1) },
            new List<OptimizationConstraint>(),
            new List<string>(),
            "WAR", "NONE", 99, 0, 0,
            new Dictionary<string, GearItem?>());

        var result = await service.OptimizeAsync(request, TestContext.Current.CancellationToken);

        new[] { result.BestSet["ring1"]?.Name, result.BestSet["ring2"]?.Name }.Should().Contain("Defending Ring");
    }

    [Fact]
    public async Task Optimize_DtFloor_SatisfiedByReduction()
    {
        var defending = new GearItem { Name = "Defending Ring", Jobs = new List<string> { "All" }, Type = "Ring", DT = -10 };
        var hpRing = new GearItem { Name = "HP Ring", Jobs = new List<string> { "All" }, Type = "Ring", HP = 100 };
        var service = CreateRingFixture(defending, hpRing);

        var request = new OptimizationRequest(
            new List<OptimizationObjective> { new("HP", OptimizationTarget.Maximize, 1) },
            new List<OptimizationConstraint> { new("DT", ConstraintOperator.GreaterThanOrEqual, 10) },
            new List<string>(),
            "WAR", "NONE", 99, 0, 0,
            new Dictionary<string, GearItem?>());

        var result = await service.OptimizeAsync(request, TestContext.Current.CancellationToken);

        new[] { result.BestSet["ring1"]?.Name, result.BestSet["ring2"]?.Name }.Should().Contain("Defending Ring");
        result.FitnessScore.Should().BeGreaterThan(-1000000);
    }

    [Fact]
    public async Task Fitness_UnmetFloor_PenaltyShrinksAsShortfallShrinks()
    {
        // Every slot locked, so each run's fitness is its seed's fitness.
        var dt10 = new GearItem { Name = "DT10 Ring", Jobs = new List<string> { "All" }, Type = "Ring", DT = -10 };
        var dt20 = new GearItem { Name = "DT20 Ring", Jobs = new List<string> { "All" }, Type = "Ring", DT = -20 };
        async Task<double> FitnessWith(GearItem ring)
        {
            var request = new OptimizationRequest(
                new List<OptimizationObjective> { new("HP", OptimizationTarget.Maximize, 1) },
                new List<OptimizationConstraint> { new("DT", ConstraintOperator.GreaterThanOrEqual, 30) },
                new List<string> { "main", "sub", "ranged", "ammo", "head", "neck", "ear1", "ear2", "body", "hands", "ring1", "ring2", "back", "waist", "legs", "feet" },
                "WAR", "NONE", 99, 0, 0,
                new Dictionary<string, GearItem?> { ["ring1"] = ring });
            var result = await CreateRingFixture(dt10, dt20).OptimizeAsync(request, TestContext.Current.CancellationToken);
            return result.FitnessScore;
        }

        double fitness10 = await FitnessWith(dt10);
        double fitness20 = await FitnessWith(dt20);

        // The rings carry no HP and the mocked mapper's HP is the gear's HP, so the objective part is 0: each set
        // pays the base penalty (1,000,000) plus 10,000 per unit short of 30 (20 and 10 units).
        fitness10.Should().Be(-1_200_000);
        fitness20.Should().Be(-1_100_000);
    }

    // ---- Candidate narrowing ----

    private static List<string> AllJobs => new() { "All" };

    /// <summary>
    /// Six items per armor slot with seeded stats in coarse steps, so some items are dominated and some are not.
    /// DT goes in AdditionalData, which the item mapping copies over the GearItem.DT property. ear2/ring2 share ear1/ring1's items.
    /// </summary>
    internal static Dictionary<string, List<GearItem>> MixedStatGear()
    {
        var random = new Random(4321);
        var gear = new Dictionary<string, List<GearItem>>();
        foreach (var slot in new[] { "head", "neck", "ear1", "body", "hands", "ring1", "back", "waist", "legs", "feet" })
        {
            var type = slot == "ring1" ? "Ring" : slot == "ear1" ? "Earring" : "Equipment";
            gear[slot] = Enumerable.Range(0, 6).Select(i => new GearItem
            {
                Name = $"{slot} item {i}",
                Jobs = AllJobs,
                Type = type,
                HP = random.Next(0, 4) * 20,
                STR = random.Next(0, 3) * 5,
                DEX = random.Next(0, 3) * 4,
                Attack = random.Next(0, 3) * 8,
                Accuracy = random.Next(0, 3) * 8,
                MagicEvasion = random.Next(0, 3) * 20,
                AdditionalData = new() { ["DT"] = System.Text.Json.JsonSerializer.SerializeToElement(-random.Next(0, 3) * 3) },
            }).ToList();
        }
        gear["ear2"] = gear["ear1"];
        gear["ring2"] = gear["ring1"];
        return gear;
    }

    /// <summary>The rings of <see cref="OptimizeAsync_EscapesLocalOptimum_ViaTwoSlotRingSwap"/>, VR rings included.</summary>
    internal static Dictionary<string, List<GearItem>> VrRingGear() => new()
    {
        ["ring1"] =
        [
            new GearItem { Name = "Filler Ring", Jobs = AllJobs, Type = "Ring", STR = 0 },
            new GearItem { Name = "Medada's Ring", Jobs = AllJobs, Type = "Ring", STR = 20 },
        ],
        ["ring2"] =
        [
            new GearItem { Name = "Filler Ring 2", Jobs = AllJobs, Type = "Ring", STR = 0 },
            new GearItem { Name = "Gurebu-Ogurebu's Ring", Jobs = AllJobs, Type = "Ring", STR = 30 },
        ],
    };

    /// <summary>
    /// An OptimizationService over <paramref name="gear"/> whose goals are <see cref="TestStatSource.Linear"/>: the model narrowing
    /// assumes, so these tests check the narrowing mechanics (dominance, pairs, ties, the seed). Its safety against the engine is
    /// checked by HillClimbStatInputsDataTests and the real-data narrowed-equals-unnarrowed tests.
    /// </summary>
    private static OptimizationService CreateNarrowingFixture(
        Dictionary<string, List<GearItem>> gear, bool disableNarrowing, bool cooperative,
        Func<Task>? yieldAsync = null, TestStatSource? stats = null)
    {
        var gearServiceMock = new Mock<IGearService>();
        gearServiceMock.Setup(m => m.GetEquipmentBySlot(It.IsAny<string>()))
            .ReturnsAsync((string slot) => gear.TryGetValue(slot, out var items) ? items.ToList() : new List<GearItem>());
        var traitServiceMock = new Mock<ITraitService>();
        traitServiceMock.Setup(m => m.GetActiveTraitsAsync(It.IsAny<string>(), It.IsAny<int>()))
            .ReturnsAsync(Enumerable.Empty<JobTrait>());

        return new OptimizationService(
            gearServiceMock.Object, traitServiceMock.Object,
            new OptimizerState(), new PlayerState(TestStaticData.JobData()), stats ?? new TestStatSource(),
            new Mock<IRepository<Enemy>>().Object)
        {
            DisableNarrowing = disableNarrowing,
            ForceCooperative = cooperative,
            YieldAsync = yieldAsync ?? (() => Task.CompletedTask),
        };
    }

    internal static OptimizationRequest NarrowingRequest(
        List<OptimizationObjective> objectives, List<OptimizationConstraint>? constraints = null) => new(
        objectives, constraints ?? [], ["main", "sub", "ranged"], "WAR", "NONE", 99, 0, 0, new Dictionary<string, GearItem?>());

    private static (Dictionary<string, List<GearItem>> Gear, OptimizationRequest Request) NarrowingCase(string name) => name switch
    {
        "HpMax" => (MixedStatGear(), NarrowingRequest([new("HP", OptimizationTarget.Maximize)])),
        "DtMaxWithFloor" => (MixedStatGear(), NarrowingRequest(
            [new("HP", OptimizationTarget.Maximize, 5), new("DT", OptimizationTarget.Maximize, 10)],
            [new("DT", ConstraintOperator.GreaterThanOrEqual, 20)])),
        "StrAttackMix" => (MixedStatGear(), NarrowingRequest(
            [new("STR", OptimizationTarget.Maximize, 10), new("Attack", OptimizationTarget.Maximize, 5), new("Accuracy", OptimizationTarget.Maximize, 5)])),
        "HpMinimizeWithStrFloor" => (MixedStatGear(), NarrowingRequest(
            [new("HP", OptimizationTarget.Minimize)], [new("STR", ConstraintOperator.GreaterThanOrEqual, 20)])),
        "VrRingStr" => (VrRingGear(), NarrowingRequest([new("STR", OptimizationTarget.Maximize)])),
        "CooperativeFixtureStr" => (CooperativeFixtureGear(), CooperativeFixtureRequest()),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    public static TheoryData<string, bool> NarrowingCases()
    {
        var data = new TheoryData<string, bool>();
        foreach (var name in new[] { "HpMax", "DtMaxWithFloor", "StrAttackMix", "HpMinimizeWithStrFloor", "VrRingStr", "CooperativeFixtureStr" })
            foreach (var cooperative in new[] { false, true })
                data.Add(name, cooperative);
        return data;
    }

    private static async Task<(OptimizationResult Unnarrowed, OptimizationResult Narrowed, OptimizationService NarrowedService)> RunUnnarrowedAndNarrowed(
        Dictionary<string, List<GearItem>> gear, OptimizationRequest request, bool cooperative)
    {
        var ct = TestContext.Current.CancellationToken;
        var unnarrowed = await CreateNarrowingFixture(gear, disableNarrowing: true, cooperative).OptimizeAsync(request, ct);
        var narrowedService = CreateNarrowingFixture(gear, disableNarrowing: false, cooperative);
        var narrowed = await narrowedService.OptimizeAsync(request, ct);
        return (unnarrowed, narrowed, narrowedService);
    }

    [Theory]
    [MemberData(nameof(NarrowingCases))]
    public async Task Optimize_Narrowed_FitnessAtLeastUnnarrowed(string caseName, bool cooperative)
    {
        var (gear, request) = NarrowingCase(caseName);

        var (unnarrowed, narrowed, _) = await RunUnnarrowedAndNarrowed(gear, request, cooperative);

        narrowed.FitnessScore.Should().BeGreaterThanOrEqualTo(unnarrowed.FitnessScore - 1e-9);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Optimize_StatOutsideTheTable_KeepsItsItems_AndStillNarrowsTheRest(bool cooperative)
    {
        // "JA Haste" is an engine stat the stat-input table does not list. Its inputs are unproven, so every item that changes it
        // on its own is kept; HP still narrows the others. Here only "Haste Hat" carries JA Haste (5).
        var hats = new List<GearItem>
        {
            new() { Name = "Big Hat", Jobs = AllJobs, Type = "Head", HP = 100 },
            new() { Name = "Haste Hat", Jobs = AllJobs, Type = "Head", HP = 10 },
            new() { Name = "Small Hat", Jobs = AllJobs, Type = "Head", HP = 5 },
        };
        var stats = new TestStatSource((_, goal, set) => goal == "JA Haste" ? set.Values.Count(i => i?.Name == "Haste Hat") * 5 : null);
        var gear = new Dictionary<string, List<GearItem>> { ["head"] = hats };
        var request = NarrowingRequest([new("HP", OptimizationTarget.Maximize)], [new("JA Haste", ConstraintOperator.GreaterThanOrEqual, 5)]);
        var ct = TestContext.Current.CancellationToken;

        var unnarrowed = await CreateNarrowingFixture(gear, disableNarrowing: true, cooperative, stats: stats).OptimizeAsync(request, ct);
        var service = CreateNarrowingFixture(gear, disableNarrowing: false, cooperative, stats: stats);
        var narrowed = await service.OptimizeAsync(request, ct);

        service.LastDiagnostics!.Narrowed.Should().BeTrue();
        service.LastDiagnostics.CandidatesAfter["head"].Should().Be(3, "Big Hat, Haste Hat and the empty choice; Small Hat is beaten");
        narrowed.BestSet["head"]!.Name.Should().Be("Haste Hat");
        narrowed.FitnessScore.Should().Be(unnarrowed.FitnessScore);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Optimize_BuildsTheRunsStatsOnce(bool cooperative)
    {
        var stats = new TestStatSource();
        var service = CreateNarrowingFixture(MixedStatGear(), disableNarrowing: false, cooperative, stats: stats);

        await service.OptimizeAsync(NarrowingRequest([new("HP", OptimizationTarget.Maximize)]), TestContext.Current.CancellationToken);

        stats.Runs.Should().Be(1, "the seed, narrowing and every parallel batch share one run");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Optimize_UnreachableConstraint_MatchesUnnarrowed(bool cooperative)
    {
        // No set reaches 100000 HP: every set pays the penalty, and narrowing must not change the best of them.
        var request = NarrowingRequest(
            [new("STR", OptimizationTarget.Maximize)], [new("HP", ConstraintOperator.GreaterThanOrEqual, 100000)]);

        var (unnarrowed, narrowed, _) = await RunUnnarrowedAndNarrowed(MixedStatGear(), request, cooperative);

        narrowed.FitnessScore.Should().BeGreaterThanOrEqualTo(unnarrowed.FitnessScore - 1e-9);
    }

    [Fact]
    public async Task Optimize_Diagnostics_ReportsFewerCandidates()
    {
        var rings = new List<GearItem>
        {
            new() { Name = "A", Jobs = AllJobs, Type = "Ring", HP = 50 },
            new() { Name = "B", Jobs = AllJobs, Type = "Ring", HP = 40 },
            new() { Name = "C", Jobs = AllJobs, Type = "Ring", HP = 30 },
            new() { Name = "D", Jobs = AllJobs, Type = "Ring", HP = 20 },
        };
        var gear = new Dictionary<string, List<GearItem>> { ["ring1"] = rings, ["ring2"] = rings };
        var request = NarrowingRequest([new("HP", OptimizationTarget.Maximize)]);
        var ct = TestContext.Current.CancellationToken;

        var unnarrowedService = CreateNarrowingFixture(gear, disableNarrowing: true, cooperative: false);
        await unnarrowedService.OptimizeAsync(request, ct);
        var narrowedService = CreateNarrowingFixture(gear, disableNarrowing: false, cooperative: false);
        await narrowedService.OptimizeAsync(request, ct);

        var diagnostics = narrowedService.LastDiagnostics!;
        diagnostics.Narrowed.Should().BeTrue();
        diagnostics.CandidatesBefore["ring1"].Should().Be(5); // four rings and the empty choice
        diagnostics.CandidatesAfter["ring1"].Should().BeLessThan(diagnostics.CandidatesBefore["ring1"]);
        diagnostics.Evaluations.Should().BeLessThan(unnarrowedService.LastDiagnostics!.Evaluations);
        unnarrowedService.LastDiagnostics.Narrowed.Should().BeFalse();
        unnarrowedService.LastDiagnostics.CandidatesAfter["ring1"].Should().Be(5);
    }

    [Fact]
    public async Task Optimize_Diagnostics_NotNarrowedWhenTheSourceGivesNoItemStats()
    {
        // The stat source gives no stats for single items, so every slot is skipped.
        List<GearItem> rings =
        [
            new GearItem { Name = "A", Jobs = AllJobs, Type = "Ring", HP = 50 },
            new GearItem { Name = "B", Jobs = AllJobs, Type = "Ring", HP = 40 },
        ];
        var service = CreateNarrowingFixture(new() { ["ring1"] = rings, ["ring2"] = rings }, disableNarrowing: false, cooperative: false,
            stats: new TestStatSource { NoNarrowingStats = true });

        await service.OptimizeAsync(NarrowingRequest([new("HP", OptimizationTarget.Maximize)]), TestContext.Current.CancellationToken);

        service.LastDiagnostics!.Narrowed.Should().BeFalse();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Optimize_PdtFloorCountsPdtAndDt(bool cooperative)
    {
        // PDT reduction is -(PDT + DT): only the PDT ring plus the DT ring reach 25; MDT counts for nothing here.
        GearItem Item(string name, int pdt = 0, int mdt = 0, int dt = 0, int hp = 0) =>
            new() { Name = name, Jobs = AllJobs, Type = "Ring", PDT = pdt, MDT = mdt, DT = dt, HP = hp };
        var gear = new Dictionary<string, List<GearItem>>
        {
            ["ring1"] = [Item("PDT Ring", pdt: -15), Item("MDT Ring A", mdt: -20), Item("HP Ring A", hp: 30)],
            ["ring2"] = [Item("DT Ring", dt: -10), Item("MDT Ring B", mdt: -20), Item("HP Ring B", hp: 25)],
        };
        var request = NarrowingRequest(
            [new("HP", OptimizationTarget.Maximize, 1)],
            [new("PDT", ConstraintOperator.GreaterThanOrEqual, 25)]);

        var (unnarrowed, narrowed, _) = await RunUnnarrowedAndNarrowed(gear, request, cooperative);

        new[] { narrowed.BestSet["ring1"]?.Name, narrowed.BestSet["ring2"]?.Name }.Should().Equal("PDT Ring", "DT Ring");
        narrowed.FitnessScore.Should().Be(unnarrowed.FitnessScore);
        TestStatSource.Linear("PDT", narrowed.BestSet).Should().Be(25);
        TestStatSource.Linear("MDT", narrowed.BestSet).Should().Be(10);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Optimize_TankyDtFloorReachable(bool cooperative)
    {
        // DT through the GearItem.DT property, as gear JSON binds it; the DT items sum to exactly 30% reduction.
        GearItem Item(string name, string type, int dt = 0, int hp = 0) =>
            new() { Name = name, Jobs = AllJobs, Type = type, DT = dt, HP = hp };
        var gear = new Dictionary<string, List<GearItem>>
        {
            ["ring1"] = [Item("Defending Ring", "Ring", dt: -10), Item("HP Ring A", "Ring", hp: 15)],
            ["ring2"] = [Item("Gelatinous Ring", "Ring", dt: -7), Item("HP Ring B", "Ring", hp: 12)],
            ["ear1"] = [Item("DT Earring A", "Earring", dt: -4), Item("HP Earring A", "Earring", hp: 6)],
            ["ear2"] = [Item("DT Earring B", "Earring", dt: -3), Item("HP Earring B", "Earring", hp: 5)],
            ["body"] = [Item("DT Body", "Equipment", dt: -6), Item("HP Body", "Equipment", hp: 10)],
        };
        var request = NarrowingRequest(
            [new("HP", OptimizationTarget.Maximize, 5), new("DT", OptimizationTarget.Maximize, 10)],
            [new("DT", ConstraintOperator.GreaterThanOrEqual, 30)]);

        var (unnarrowed, narrowed, _) = await RunUnnarrowedAndNarrowed(gear, request, cooperative);

        TestStatSource.Linear("DT", narrowed.BestSet).Should().BeGreaterThanOrEqualTo(30);
        narrowed.FitnessScore.Should().Be(unnarrowed.FitnessScore);
        new[] { "ring1", "ring2", "ear1", "ear2", "body" }.Select(slot => narrowed.BestSet[slot]?.Name).Should().Equal(
            "Defending Ring", "Gelatinous Ring", "DT Earring A", "DT Earring B", "DT Body");
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Optimize_FloorReachedWhenHpWinsEachSlot(bool cooperative)
    {
        // In every slot the HP item beats the DT item on the weights alone (5 x HP > 10 x DT reduction), but the
        // DT items together reach exactly 30% reduction. Only a penalty that shrinks with the shortfall lets the
        // hill-climb leave the all-HP set one slot at a time; a flat penalty scores every unmet set alike.
        GearItem Item(string name, string type, int dt = 0, int hp = 0) =>
            new() { Name = name, Jobs = AllJobs, Type = type, DT = dt, HP = hp };
        var gear = new Dictionary<string, List<GearItem>>
        {
            ["ring1"] = [Item("Defending Ring", "Ring", dt: -10), Item("HP Ring A", "Ring", hp: 25)],
            ["ring2"] = [Item("Gelatinous Ring", "Ring", dt: -7), Item("HP Ring B", "Ring", hp: 15)],
            ["ear1"] = [Item("DT Earring A", "Earring", dt: -4), Item("HP Earring A", "Earring", hp: 9)],
            ["ear2"] = [Item("DT Earring B", "Earring", dt: -3), Item("HP Earring B", "Earring", hp: 7)],
            ["body"] = [Item("DT Body", "Equipment", dt: -6), Item("HP Body", "Equipment", hp: 13)],
        };
        var request = NarrowingRequest(
            [new("HP", OptimizationTarget.Maximize, 5), new("DT", OptimizationTarget.Maximize, 10)],
            [new("DT", ConstraintOperator.GreaterThanOrEqual, 30)]);

        var (unnarrowed, narrowed, _) = await RunUnnarrowedAndNarrowed(gear, request, cooperative);

        TestStatSource.Linear("DT", narrowed.BestSet).Should().BeGreaterThanOrEqualTo(30);
        narrowed.FitnessScore.Should().Be(unnarrowed.FitnessScore);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Optimize_NegativeWeight_MatchesUnnarrowed(bool cooperative)
    {
        // HP Maximize with weight -1 wants the lower-HP body; the DT floor rules out the empty choice.
        var gear = new Dictionary<string, List<GearItem>>
        {
            ["body"] =
            [
                new() { Name = "High HP Body", Jobs = AllJobs, Type = "Equipment", DT = -5, HP = 50 },
                new() { Name = "Low HP Body", Jobs = AllJobs, Type = "Equipment", DT = -5, HP = 10 },
            ],
        };
        var request = NarrowingRequest(
            [new("HP", OptimizationTarget.Maximize, -1)], [new("DT", ConstraintOperator.GreaterThanOrEqual, 5)]);

        var (unnarrowed, narrowed, _) = await RunUnnarrowedAndNarrowed(gear, request, cooperative);

        narrowed.FitnessScore.Should().Be(unnarrowed.FitnessScore);
        narrowed.BestSet["body"]?.Name.Should().Be("Low HP Body");
    }

    [Fact]
    public async Task OptimizeAsync_ForceCooperative_YieldsDuringNarrowing()
    {
        // Narrowing runs after the seed's evaluation and before the search's second one. The search's first
        // slot yields once in that window too; every other yield there comes from narrowing.
        var gear = MixedStatGear();
        var stats = new TestStatSource();
        int yieldsBeforeSecondEvaluation = 0;
        var service = CreateNarrowingFixture(gear, disableNarrowing: false, cooperative: true, yieldAsync: () =>
        {
            if (stats.Reads <= 1) yieldsBeforeSecondEvaluation++;
            return Task.CompletedTask;
        }, stats: stats);

        await service.OptimizeAsync(NarrowingRequest([new("HP", OptimizationTarget.Maximize)]), TestContext.Current.CancellationToken);

        int narrowedSlots = gear.Count(kv => kv.Value.Count >= 2);
        service.LastDiagnostics!.Narrowed.Should().BeTrue();
        (yieldsBeforeSecondEvaluation - 1).Should().BeGreaterThanOrEqualTo(narrowedSlots);
    }
}
