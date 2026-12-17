using AwesomeAssertions;
using FFXIGearOptimizer.Core.Data;
using FFXIGearOptimizer.Core.Data.UserData;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Gear.Custom;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.GearSets;
using FFXIGearOptimizer.Core.Inventory;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace FFXIGearOptimizer.Tests.Inventory;

public class InvDumpImportTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private const string HerculeanBootsRow = "INT+10;\"Dbl.Atk.\"+1;\"Store TP\"+7;Accuracy+10 Attack+10";
    private const string RosmertaTpRow = "DEX+20;Accuracy+20 Attack+20;Accuracy+10;\"Dbl.Atk.\"+10;Damage taken-5%";

    private static readonly IReadOnlySet<string> Known = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "Nyame Helm R20B", "Moonshade Earring", "Sakpata's Gauntlets R20", "Old Ring", "Clemency Kote", "Clemency Kote (R30)",
    };

    private static Character With(params (string Name, GearOwnershipStatus Status)[] owned)
    {
        var c = new Character { Name = "Staesse" };
        foreach (var (name, status) in owned) c.GearOwnership.Add(new GearPieceOwnership { ItemName = name, Status = status });
        return c;
    }

    [Fact]
    public void Plan_FoundItems_ToOwnWithCurrentStatus()
    {
        var c = With(("Nyame Helm R20B", GearOwnershipStatus.Wanted));

        var plan = InvDumpImport.Plan(c, ["Nyame Helm R20B", "Moonshade Earring", "moonshade earring"], Known);

        plan.ToOwn.Should().BeEquivalentTo(new[]
        {
            new InvDumpOwn("Nyame Helm R20B", GearOwnershipStatus.Wanted),
            new InvDumpOwn("Moonshade Earring", null),
        });
        plan.Missing.Should().BeEmpty();
    }

    [Fact]
    public void Plan_AlreadyOwned_InNeitherList()
    {
        var c = With(("Moonshade Earring", GearOwnershipStatus.Owned));

        var plan = InvDumpImport.Plan(c, ["moonshade earring"], Known);

        plan.ToOwn.Should().BeEmpty();
        plan.Missing.Should().BeEmpty();
    }

    [Fact]
    public void Plan_OwnedNotFound_Missing_OnlyWhenKnown()
    {
        var c = With(("Old Ring", GearOwnershipStatus.Owned), ("Gone From Data", GearOwnershipStatus.Owned),
                     ("Sakpata's Gauntlets R20", GearOwnershipStatus.Wanted));

        var plan = InvDumpImport.Plan(c, [], Known);

        plan.Missing.Should().Equal("Old Ring");
    }

    [Fact]
    public void Apply_OwnsAndRemoves()
    {
        var state = new CharacterState(new CharacterRepository(new InMemoryUserDataStore()), new PlayerState(TestStaticData.JobData()));
        var c = With(("Nyame Helm R20B", GearOwnershipStatus.Wanted), ("Old Ring", GearOwnershipStatus.Owned));

        state.ApplyInvDumpImport(c, ["Nyame Helm R20B", "Moonshade Earring"], ["Old Ring"], [], []);

        c.GearOwnership.Should().HaveCount(2);
        c.GearOwnership.Should().OnlyContain(o => o.Status == GearOwnershipStatus.Owned);
        c.GearOwnership.Select(o => o.ItemName).Should().BeEquivalentTo("Nyame Helm R20B", "Moonshade Earring");
    }

    [Fact]
    public void Apply_OneRankOwned_ClearsOtherRank()
    {
        var state = new CharacterState(new CharacterRepository(new InMemoryUserDataStore()), new PlayerState(TestStaticData.JobData()));
        var defs = new List<GearSetDefinition>
        {
            new()
            {
                SetName = "Clemency", OneRankOwned = true,
                Pieces = [new GearPieceDefinition { Slot = "hands", Variants = ["Clemency Kote", "Clemency Kote (R30)"] }],
            },
        };
        var c = With(("Clemency Kote", GearOwnershipStatus.Owned));

        state.ApplyInvDumpImport(c, ["Clemency Kote (R30)"], [], [], defs);

        c.GearOwnership.Should().ContainSingle(o => o.ItemName == "Clemency Kote (R30)" && o.Status == GearOwnershipStatus.Owned);
    }

    private async Task<List<GearItem>> Shipped() => (await factory.Services.GetRequiredService<IGearService>().GetAllEquipment()).ToList();

    private static IReadOnlySet<string> KnownOf(IEnumerable<GearItem> shipped) =>
        shipped.Select(i => i.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static InvDumpImportPlan PlanRows(Character c, List<GearItem> shipped, params (string Item, string Augments)[] rows)
    {
        var matcher = new InvDumpMatcher(shipped);
        var matched = rows
            .Select(r => new InvDumpRow(r.Item, "", null, r.Augments))
            .Select(r => (Row: r, Matched: matcher.Match(r)))
            .Where(m => m.Matched != null)
            .Select(m => (m.Row, m.Matched!))
            .ToList();
        return InvDumpImport.Plan(c, matched, shipped, KnownOf(shipped));
    }

    [Fact]
    public async Task FamilyRow_BecomesNewCustom_NotBaseOwned()
    {
        var shipped = await Shipped();
        var c = With();

        var plan = PlanRows(c, shipped, ("Herculean Boots", HerculeanBootsRow));

        plan.ToOwn.Should().BeEmpty();
        var custom = plan.NewCustom.Should().ContainSingle().Subject.Item;
        custom.Name.Should().Be("Herculean Boots (custom 1)");
        custom.BaseItem.Should().Be("Herculean Boots");
        custom.Source.Should().Be(HerculeanBootsRow);
        custom.Augments.Should().BeEquivalentTo(new Dictionary<string, double>
        {
            ["INT"] = 10, ["DA"] = 1, ["Store TP"] = 7, ["Accuracy"] = 10, ["Attack"] = 10,
        });
        custom.Unread.Should().BeEmpty();
        plan.IsEmpty.Should().BeFalse();
    }

    [Fact]
    public async Task SameSource_MatchesExistingCustom_EvenAfterStatEdit()
    {
        var shipped = await Shipped();
        var c = With();
        c.CustomItems.Add(new CustomItem
        {
            Name = "My Boots", BaseItem = "Herculean Boots", Source = HerculeanBootsRow,
            Augments = new() { ["INT"] = 99 },
        });

        var plan = PlanRows(c, shipped, ("Herculean Boots", HerculeanBootsRow));

        plan.NewCustom.Should().BeEmpty();
        plan.ToOwn.Should().Equal(new InvDumpOwn("My Boots", null));
    }

    [Fact]
    public async Task SameStats_MatchesExistingCustom()
    {
        var shipped = await Shipped();
        var c = With(("My Boots", GearOwnershipStatus.Owned));
        c.CustomItems.Add(new CustomItem
        {
            Name = "My Boots", BaseItem = "Herculean Boots",
            Augments = new() { ["INT"] = 10, ["DA"] = 1, ["Store TP"] = 7, ["Accuracy"] = 10, ["Attack"] = 10 },
        });

        var plan = PlanRows(c, shipped, ("Herculean Boots", HerculeanBootsRow));

        plan.NewCustom.Should().BeEmpty();
        plan.ToOwn.Should().BeEmpty();
        plan.Missing.Should().BeEmpty();
    }

    [Fact]
    public async Task PresetExactMatch_OwnsPreset()
    {
        var shipped = await Shipped();
        var c = With();

        var plan = PlanRows(c, shipped, ("Rosmerta's Cape", RosmertaTpRow));

        plan.NewCustom.Should().BeEmpty();
        plan.ToOwn.Should().Equal(new InvDumpOwn("Rosmerta's Cape (TP)", null));
    }

    [Theory]
    [InlineData("Visucius's Mantle", "STR+20;Accuracy+20 Attack+20;STR+10;\"Dbl.Atk.\"+10;Phys. dmg. taken-10%",
        "Visucius's Mantle (WS STR DA, Howling Fist/Shijin Spiral)")]
    [InlineData("Camulus's Mantle", "AGI+20;Rng.Acc.+20 Rng.Atk.+20;Rng.Acc.+10;\"Store TP\"+10;Phys. dmg. taken-10%",
        "Camulus's Mantle (RA TP)")]
    [InlineData("Camulus's Mantle", "AGI+20;Eva.+20 /Mag. Eva.+20;AGI+10;\"Snapshot\"+10;Phys. dmg. taken-10%",
        "Camulus's Mantle (Snapshot)")]
    [InlineData("Lugh's Cape", "MND+20;Eva.+20 /Mag. Eva.+20;MND+10;\"Cure\" potency +10%;Phys. dmg. taken-10%",
        "Lugh's Cape (Cure)")]
    [InlineData("Lugh's Cape", "HP+60;Eva.+20 /Mag. Eva.+20;HP+20;Enmity-10;Phys. dmg. taken-10%",
        "Lugh's Cape (Idle)")]
    public async Task PdtCapeRow_OwnsShippedPreset(string baseName, string augments, string preset)
    {
        var shipped = await Shipped();

        var plan = PlanRows(With(), shipped, (baseName, augments));

        plan.NewCustom.Should().BeEmpty();
        plan.ToOwn.Should().Equal(new InvDumpOwn(preset, null));
    }

    private static readonly Dictionary<string, string> Wording = new()
    {
        ["HP"] = "HP+{0}", ["MP"] = "MP+{0}", ["STR"] = "STR+{0}", ["DEX"] = "DEX+{0}", ["VIT"] = "VIT+{0}",
        ["AGI"] = "AGI+{0}", ["INT"] = "INT+{0}", ["MND"] = "MND+{0}", ["CHR"] = "CHR+{0}",
        ["Accuracy"] = "Accuracy+{0}", ["Attack"] = "Attack+{0}", ["Evasion"] = "Eva.+{0}", ["Magic Evasion"] = "Mag. Eva.+{0}",
        ["Ranged Accuracy"] = "Rng.Acc.+{0}", ["Ranged Attack"] = "Rng.Atk.+{0}",
        ["Magic Accuracy"] = "Mag. Acc+{0}", ["Magic Damage"] = "Mag. Dmg.+{0}", ["Magic Attack"] = "\"Mag.Atk.Bns.\"+{0}",
        ["DA"] = "\"Dbl.Atk.\"+{0}", ["Store TP"] = "\"Store TP\"+{0}", ["Weapon Skill Damage"] = "Weapon skill damage +{0}%",
        ["Crit Rate"] = "Crit.hit rate+{0}", ["Fast Cast"] = "\"Fast Cast\"+{0}", ["Snapshot"] = "\"Snapshot\"+{0}",
        ["Cure Potency"] = "\"Cure\" potency +{0}%", ["Regen"] = "\"Regen\"+{0}", ["Dual Wield"] = "\"Dual Wield\"+{0}",
        ["Subtle Blow"] = "\"Subtle Blow\"+{0}", ["Gear Haste"] = "Haste+{0}%", ["Enmity"] = "Enmity{1}{0}",
        ["PDT"] = "Phys. dmg. taken{1}{0}%", ["MDT"] = "Magic dmg. taken{1}{0}%", ["DT"] = "Damage taken{1}{0}%",
    };

    [Fact]
    public async Task EveryShippedAmbuscadeCapePreset_MatchesItsStandardAugmentText()
    {
        var shipped = await Shipped();
        var capes = CustomizableFamilies.Pieces.Where(p => p.EndsWith("Cape") || p.EndsWith("Mantle")).ToList();
        var checkedCount = 0;
        var failures = new List<string>();

        foreach (var baseName in capes)
        {
            var plain = CustomItems.FindBase(shipped, baseName)!;
            var plainStats = CustomItems.StatsOf(plain);
            foreach (var preset in shipped.Where(i => i.Name.StartsWith(plain.Name + " (", StringComparison.OrdinalIgnoreCase)))
            {
                var diff = CustomItems.StatsOf(preset)
                    .Select(kv => (kv.Key, Value: kv.Value - plainStats.GetValueOrDefault(kv.Key)))
                    .Where(kv => kv.Value != 0)
                    .ToList();
                if (diff.Any(kv => !Wording.ContainsKey(kv.Key))) continue;

                var text = string.Join(";", diff.Select(kv => string.Format(
                    System.Globalization.CultureInfo.InvariantCulture, Wording[kv.Key], Math.Abs(kv.Value), kv.Value < 0 ? "-" : "+")));
                var plan = PlanRows(With(), shipped, (baseName, text));
                checkedCount++;

                var owned = plan.ToOwn.SingleOrDefault()?.Name;
                if (plan.NewCustom.Count > 0 || owned == null
                    || !CustomItems.StatsEqual(CustomItems.StatsOf(shipped.First(i => i.Name == owned)), CustomItems.StatsOf(preset)))
                    failures.Add($"{preset.Name}: {text}");
            }
        }

        failures.Should().BeEmpty();
        checkedCount.Should().BeGreaterThan(100);
    }

    [Fact]
    public async Task TwoIdenticalCopies_OneCustom()
    {
        var shipped = await Shipped();
        var c = With();

        var plan = PlanRows(c, shipped, ("Herculean Boots", HerculeanBootsRow), ("Herculean Boots", HerculeanBootsRow));

        plan.NewCustom.Should().ContainSingle();
    }

    [Fact]
    public async Task TwoDifferentCopies_TwoCustomsNumberedInTurn()
    {
        var shipped = await Shipped();
        var c = With();

        var plan = PlanRows(c, shipped, ("Herculean Boots", HerculeanBootsRow), ("Herculean Boots", "INT+5"));

        plan.NewCustom.Select(n => n.Item.Name).Should().Equal("Herculean Boots (custom 1)", "Herculean Boots (custom 2)");
    }

    [Fact]
    public async Task OwnedCustomNotInFile_Missing()
    {
        var shipped = await Shipped();
        var c = With(("My Boots", GearOwnershipStatus.Owned));
        c.CustomItems.Add(new CustomItem { Name = "My Boots", BaseItem = "Herculean Boots", Augments = new() { ["INT"] = 1 } });

        var plan = PlanRows(c, shipped);

        plan.Missing.Should().Equal("My Boots");
    }

    [Fact]
    public async Task PathRow_NotUncounted()
    {
        var shipped = await Shipped();

        var plan = PlanRows(With(), shipped, ("Sakpata's Gauntlets", "Path: A"));

        plan.Uncounted.Should().BeEmpty();
        plan.ToOwn.Should().ContainSingle(o => o.Name.StartsWith("Sakpata's Gauntlets"));
    }

    [Fact]
    public async Task EnhancesRow_NotUncounted()
    {
        var shipped = await Shipped();

        var plan = PlanRows(With(), shipped, ("Lanun Gants", "Enhances \"Fold\" effect"),
            ("Kasuga Earring +2", "System: 1 ID: 1676 Val: 0;Accuracy+20"));

        plan.Uncounted.Should().BeEmpty();
        plan.ToOwn.Select(o => o.Name).Should().Contain("Lanun Gants").And.Contain(n => n.StartsWith("Kasuga Earring"));
    }

    [Fact]
    public async Task NonFamilyStatRow_IsUncounted()
    {
        var shipped = await Shipped();
        const string augments = "STR+8;DEX+9;\"Dbl.Atk.\"+3;\"Triple Atk.\"+2";

        var plan = PlanRows(With(), shipped, ("Samnuha Tights", augments));

        plan.Uncounted.Should().Equal(new InvDumpUncounted("Samnuha Tights", augments));
        plan.ToOwn.Should().ContainSingle(o => o.Name == "Samnuha Tights");
    }

    [Fact]
    public void Apply_AddsTickedCustomItemsOwned()
    {
        var state = new CharacterState(new CharacterRepository(new InMemoryUserDataStore()), new PlayerState(TestStaticData.JobData()));
        var c = With();
        var custom = new CustomItem { Name = "Herculean Boots (custom 1)", BaseItem = "Herculean Boots", Augments = new() { ["INT"] = 10 } };

        state.ApplyInvDumpImport(c, [], [], [custom], []);

        c.CustomItems.Should().ContainSingle().Which.Should().BeSameAs(custom);
        c.GearOwnership.Should().ContainSingle(o => o.ItemName == "Herculean Boots (custom 1)" && o.Status == GearOwnershipStatus.Owned);
    }

    [Fact]
    public async Task PetOnlyRow_DoesNotMatchHandMadeEmptyCustom()
    {
        var shipped = await Shipped();
        var c = With();
        c.CustomItems.Add(new CustomItem { Name = "Taeon Boots (custom 1)", BaseItem = "Taeon Boots" });

        var plan = PlanRows(c, shipped, ("Taeon Boots", "Pet: Accuracy+20 Rng.Acc.+20;Pet: \"Dbl.Atk.\"+5"));

        plan.ToOwn.Should().BeEmpty();
        var custom = plan.NewCustom.Should().ContainSingle().Subject.Item;
        custom.Name.Should().Be("Taeon Boots (custom 2)");
        custom.Unread.Should().HaveCount(2);
    }

    [Fact]
    public async Task TwoPetOnlyRows_DifferentText_TwoCustoms()
    {
        var shipped = await Shipped();

        var plan = PlanRows(With(), shipped, ("Taeon Boots", "Pet: Accuracy+20"), ("Taeon Boots", "Pet: Haste+5"));

        plan.NewCustom.Should().HaveCount(2);
    }

    [Fact]
    public async Task SameLinesDifferentOrder_OneCustom()
    {
        var shipped = await Shipped();

        var plan = PlanRows(With(), shipped, ("Herculean Boots", "INT+10;\"Store TP\"+7"), ("Herculean Boots", "\"Store TP\"+7;INT+10"));

        plan.NewCustom.Should().ContainSingle();
    }

    [Fact]
    public void Apply_NewCustomNameTaken_GetsNextFreeName()
    {
        var state = new CharacterState(new CharacterRepository(new InMemoryUserDataStore()), new PlayerState(TestStaticData.JobData()));
        var c = With(("Herculean Boots (custom 1)", GearOwnershipStatus.Wanted));
        var existing = new CustomItem { Name = "Herculean Boots (custom 1)", BaseItem = "Herculean Boots", Augments = new() { ["STR"] = 5 } };
        c.CustomItems.Add(existing);
        var incoming = new CustomItem { Name = "Herculean Boots (custom 1)", BaseItem = "Herculean Boots", Augments = new() { ["INT"] = 10 } };

        state.ApplyInvDumpImport(c, [], [], [incoming], []);

        c.CustomItems.Should().HaveCount(2);
        incoming.Name.Should().Be("Herculean Boots (custom 2)");
        c.GearOwnership.Should().ContainSingle(o => o.ItemName == "Herculean Boots (custom 1)" && o.Status == GearOwnershipStatus.Wanted);
        c.GearOwnership.Should().ContainSingle(o => o.ItemName == "Herculean Boots (custom 2)" && o.Status == GearOwnershipStatus.Owned);
    }
}
