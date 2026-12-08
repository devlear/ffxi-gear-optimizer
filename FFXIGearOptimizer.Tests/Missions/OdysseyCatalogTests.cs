using AwesomeAssertions;
using FFXIGearOptimizer.Core.Missions;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Tests.Missions;

public class OdysseyCatalogTests
{
    [Theory]
    [InlineData("Nyame Mail R25B", "Nyame", 25)]
    [InlineData("Acrontica R0", "Acrontica", 0)]
    [InlineData("Nyame Mail", "Nyame", 0)]
    [InlineData("Gleti's Crown R30", "Gleti's", 30)]
    [InlineData("Tsuru R20", "Tsuru", 20)]
    [InlineData("Tsuru", "Tsuru", 0)]
    [InlineData("Epitaph R15", "Epitaph", 15)]
    public void TryGetRank_ReadsFamilyAndRank(string name, string family, int rank)
    {
        OdysseyCatalog.TryGetRank(new GearItem { Name = name }, out var f, out var r).Should().BeTrue();
        f.Should().Be(family);
        r.Should().Be(rank);
    }

    // M2: a trailing parenthesised suffix must not hide the rank (it read R0 before).
    [Theory]
    [InlineData("Nyame Mail R30B (Augmented)", "Nyame", 30)]
    [InlineData("Gleti's Crown R25 (Path A)", "Gleti's", 25)]
    [InlineData("Tsuru R20 (Augmented)", "Tsuru", 20)]
    public void TryGetRank_ParenthesisedSuffix_ReadsTheRankBeforeIt(string name, string family, int rank)
    {
        OdysseyCatalog.TryGetRank(new GearItem { Name = name }, out var f, out var r).Should().BeTrue();
        f.Should().Be(family);
        r.Should().Be(rank);
    }

    [Fact]
    public void TryGetRank_ParenthesisedSuffixOnName2_ReadsTheRankBeforeIt()
    {
        OdysseyCatalog.TryGetRank(new GearItem { Name = "Schere Earring", Name2 = "Schere Earring R30 (Augmented)" },
            out var f, out var r).Should().BeTrue();
        f.Should().Be("Schere Earring");
        r.Should().Be(30);
    }

    [Theory]
    [InlineData("Moonlight Ring")]
    [InlineData("Tsurumaru")]
    [InlineData("Kusanagi-no-Tsurugi")]
    public void TryGetRank_NonOdyssey_ReturnsFalse(string name)
        => OdysseyCatalog.TryGetRank(new GearItem { Name = name }, out _, out _).Should().BeFalse();

    [Theory]
    [InlineData("Schere Earring", "Schere Earring R30", "Schere Earring", 30)]
    [InlineData("Ikenga's Axe", "Ikenga's Axe R25", "Ikenga's", 25)]
    [InlineData("Tsuru", "Tsuru", "Tsuru", 0)]
    [InlineData("Gleti's Crown R20", "Gleti's Crown R30", "Gleti's", 20)] // the name's own suffix wins
    public void TryGetRank_BaseNameWithRankInName2_ReadsTheRankFromName2(string name, string name2, string family, int rank)
    {
        OdysseyCatalog.TryGetRank(new GearItem { Name = name, Name2 = name2 }, out var f, out var r).Should().BeTrue();
        f.Should().Be(family);
        r.Should().Be(rank);
    }

    [Fact]
    public void Allows_CapsAVariantWhoseRankIsOnlyInName2()
    {
        var r30 = new GearItem { Name = "Schere Earring", Name2 = "Schere Earring R30" };
        var r25 = new GearItem { Name = "Schere Earring", Name2 = "Schere Earring R25" };
        var cap25 = new GearAvailability(new Dictionary<string, string>(), 25, 25, SuggestRewards: false);

        cap25.Allows(r30).Should().BeFalse();
        cap25.Allows(r25).Should().BeTrue();
    }
}
