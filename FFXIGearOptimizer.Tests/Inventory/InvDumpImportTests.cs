using AwesomeAssertions;
using FFXIGearOptimizer.Core.Data;
using FFXIGearOptimizer.Core.Data.UserData;
using FFXIGearOptimizer.Core.GearSets;
using FFXIGearOptimizer.Core.Inventory;
using FFXIGearOptimizer.Core.PlayerConfig;

namespace FFXIGearOptimizer.Tests.Inventory;

public class InvDumpImportTests
{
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

        state.ApplyInvDumpImport(c, ["Nyame Helm R20B", "Moonshade Earring"], ["Old Ring"], []);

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

        state.ApplyInvDumpImport(c, ["Clemency Kote (R30)"], [], defs);

        c.GearOwnership.Should().ContainSingle(o => o.ItemName == "Clemency Kote (R30)" && o.Status == GearOwnershipStatus.Owned);
    }
}
