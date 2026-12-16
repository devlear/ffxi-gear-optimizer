using AwesomeAssertions;
using FFXIGearOptimizer.Core.Inventory;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Tests.Inventory;

public class InvDumpMatcherTests
{
    private static GearItem G(string name, string name2 = "", params string[] aliases) =>
        new() { Name = name, Name2 = name2, Aliases = aliases.ToList() };

    private static readonly InvDumpMatcher Matcher = new(
    [
        G("Sakpata's Gauntlets"), G("Sakpata's Gauntlets R15"), G("Sakpata's Gauntlets R20"),
        G("Sakpata's Gauntlets R25"), G("Sakpata's Gauntlets R30"),
        G("Nyame Helm"), G("Nyame Helm R20A"), G("Nyame Helm R20B"), G("Nyame Helm R25B"),
        G("Crocea Mors", "Crocea Mors R25C"), G("Crocea Mors R25A"),
        G("Sworn Platemail"), G("Sworn Platemail (R30)"),
        G("Coiste Bodhar", "Coiste Bodhar R0"),
        G("Samurai's Nodowa +2", "Samurai's Nodowa +2 R25"),
        G("Moonshade Earring", "", "Moonshade Ear."),
    ]);

    private static string? M(string name, int? rank = null, string augments = "", string log = "") =>
        Matcher.Match(new InvDumpRow(name, log, rank, augments));

    [Fact] public void Match_Rank23_PicksR20() => M("Sakpata's Gauntlets", 23, "Path: A").Should().Be("Sakpata's Gauntlets R20");
    [Fact] public void Match_RankAndPath_PicksLetter() => M("Nyame Helm", 24, "Path: B").Should().Be("Nyame Helm R20B");
    [Fact] public void Match_RankFromName2_ReturnsName() => M("Crocea Mors", 25, "Path: C").Should().Be("Crocea Mors");
    [Fact] public void Match_RankPathA_PicksOtherVariant() => M("Crocea Mors", 25, "Path: A").Should().Be("Crocea Mors R25A");
    [Fact] public void Match_ParenthesisedRank() => M("Sworn Platemail", 30, "Path: A").Should().Be("Sworn Platemail (R30)");
    [Fact] public void Match_RankBelowAllVariants_ReturnsBase() => M("Sworn Platemail", 21, "Path: A").Should().Be("Sworn Platemail");
    [Fact] public void Match_RankZero() => M("Coiste Bodhar", 10, "Path: A").Should().Be("Coiste Bodhar");
    [Fact] public void Match_FallsBackToLogName() => M("Sam. Nodowa +2", 25, "Path: A", "samurai's nodowa +2").Should().Be("Samurai's Nodowa +2");
    [Fact] public void Match_Alias() => M("Moonshade Ear.").Should().Be("Moonshade Earring");
    [Fact] public void Match_NonGear_ReturnsNull() => M("Wind Crystal", log: "wind crystal").Should().BeNull();
    [Fact] public void Match_NoRank_ReturnsMatchedName() => M("Sakpata's Gauntlets").Should().Be("Sakpata's Gauntlets");
    [Fact] public void Match_CaseInsensitive() => M("sakpata's gauntlets", 30).Should().Be("Sakpata's Gauntlets R30");
}
