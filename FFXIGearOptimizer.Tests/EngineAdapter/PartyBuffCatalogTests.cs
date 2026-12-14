using AwesomeAssertions;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Engine.Buffs;

namespace FFXIGearOptimizer.Tests.EngineAdapter;

public class PartyBuffCatalogTests
{
    [Fact]
    public void Songs_AreEverySongTheEngineHas_OnceEach()
    {
        var ids = PartyBuffCatalog.Songs.Select(s => EngineMapping.ParseSong(s)).ToList();

        ids.Should().NotContainNulls();
        ids.Should().OnlyHaveUniqueItems();
        ids.Select(i => i!.Value).Should().BeEquivalentTo(Enum.GetValues<SongId>());
    }

    [Fact]
    public void Rolls_AreEveryRollTheEngineHas_OnceEach()
    {
        var ids = PartyBuffCatalog.Rolls.Select(r => EngineMapping.ParseRoll(r)).ToList();

        ids.Should().NotContainNulls();
        ids.Should().OnlyHaveUniqueItems();
        ids.Select(i => i!.Value).Should().BeEquivalentTo(Enum.GetValues<RollId>());
    }

    [Fact]
    public void GeoSpells_AreEveryPlayerSideSpellAndEveryDebuff_OnceEach()
    {
        PartyBuffCatalog.GeoSpells.Should().OnlyHaveUniqueItems();
        PartyBuffCatalog.GeoSpells.Except(EngineMapping.GeomancyDebuffs)
            .Select(s => Enum.Parse<GeoSpell>(s)).Should().BeEquivalentTo(Enum.GetValues<GeoSpell>());
        PartyBuffCatalog.GeoSpells.Should().Contain(EngineMapping.GeomancyDebuffs);
    }
}
