using AwesomeAssertions;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.PlayerConfig;

namespace FFXIGearOptimizer.Tests.Player;

public class EndgameSupportTests
{
    [Fact]
    public void Load_AddsCorBrdGeo_WithTheDefaultBuffs()
    {
        var state = new OptimizerState();

        state.LoadEndgameSupport();

        state.ActivePartyMembers.Select(m => m.MainJob).Should().Equal("cor", "brd", "geo");
        var b = state.Buffs;
        (b.RollPlus, b.Roll1, b.Roll1Value, b.CrookedCards, b.Roll2, b.Roll2Value)
            .Should().Be((8, "Chaos Roll", 11, true, "Samurai Roll", 11));
        (b.SongPlus, b.SoulVoice, b.Marcato).Should().Be((9, false, false));
        new[] { b.Song1, b.Song2, b.Song3, b.Song4, b.Song5 }
            .Should().Equal("Honor March", "Aria of Passion", "Valor Minuet V", "Valor Minuet IV", "Blade Madrigal");
        (b.GeoPlus, b.Indi, b.Geo, b.Entrust, b.Bolster, b.BlazeOfGlory)
            .Should().Be((10, "Fury", "Frailty", "None", false, false));
    }

    [Fact]
    public void Load_UsesNamesThePanelsOffer()
    {
        var state = new OptimizerState();

        state.LoadEndgameSupport();

        var b = state.Buffs;
        PartyBuffCatalog.Songs.Should().Contain([b.Song1, b.Song2, b.Song3, b.Song4, b.Song5]);
        PartyBuffCatalog.Rolls.Should().Contain([b.Roll1, b.Roll2]);
        PartyBuffCatalog.GeoSpells.Should().Contain([b.Indi, b.Geo]);
    }

    [Fact]
    public void Load_ReplacesTheSameJobs_AndKeepsTheRest()
    {
        var state = new OptimizerState();
        state.AddPartyMember("whm");
        state.AddPartyMember("BRD");
        state.SetPartyMemberSelection(state.ActivePartyMembers[1].Id, "Song1", "Knight's Minne V");
        state.SetPartyMemberSelection(state.ActivePartyMembers[1].Id, "SoulVoice", true);

        state.LoadEndgameSupport();
        state.LoadEndgameSupport();

        state.ActivePartyMembers.Select(m => m.MainJob).Should().Equal("whm", "cor", "brd", "geo");
        state.Buffs.Song1.Should().Be("Honor March");
        state.Buffs.SoulVoice.Should().BeFalse();
    }

    [Fact]
    public void Load_NotifiesOnce()
    {
        var state = new OptimizerState();
        int changes = 0;
        state.StateChanged += () => changes++;

        state.LoadEndgameSupport();

        changes.Should().Be(1);
    }
}
