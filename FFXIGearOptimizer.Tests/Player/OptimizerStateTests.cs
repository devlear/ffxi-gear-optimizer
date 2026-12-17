using System;
using System.Linq;
using Xunit;
using FFXIGearOptimizer.Core.PlayerConfig;
using FFXIGearOptimizer.Core.Combat.Models;

namespace FFXIGearOptimizer.Tests.Player;

public class OptimizerStateTests
{
    [Fact]
    public void AddPartyMember_ShouldAllowDuplicateJobs()
    {
        var state = new OptimizerState();
        state.AddPartyMember("BRD");
        state.AddPartyMember("BRD");

        Assert.Equal(2, state.ActivePartyMembers.Count);
        Assert.All(state.ActivePartyMembers, m => Assert.Equal("BRD", m.MainJob));
    }

    [Theory]
    [InlineData("WAR", "Warcry", "BloodRage")]
    [InlineData("WAR", "BloodRage", "Warcry")]
    [InlineData("WHM", "BoostDex", "BoostStr")]
    public void SharedSlot_TurningOneOn_TurnsTheOtherOffAcrossTheParty(string job, string turnedOn, string cleared)
    {
        var state = new OptimizerState();
        state.AddPartyMember(job);
        state.AddPartyMember(job);
        var first = state.ActivePartyMembers[0].Id;
        var second = state.ActivePartyMembers[1].Id;
        state.SetPartyMemberSelection(first, cleared, true);

        state.SetPartyMemberSelection(second, turnedOn, true);

        Assert.True((bool)typeof(BuffState).GetProperty(turnedOn)!.GetValue(state.Buffs)!);
        Assert.False((bool)typeof(BuffState).GetProperty(cleared)!.GetValue(state.Buffs)!);
        Assert.False(state.ActivePartyMembers[0].GetValue(cleared, false));
    }

    [Fact]
    public void UpdateConsolidatedBuffs_ShouldMergeBooleans()
    {
        var state = new OptimizerState();
        state.AddPartyMember("WHM");
        state.AddPartyMember("WAR");

        var whmId = state.ActivePartyMembers[0].Id;
        var warId = state.ActivePartyMembers[1].Id;

        // Haste (WHM) and Warcry (WAR) are both registry-managed
        state.SetPartyMemberSelection(whmId, "Haste", true);
        state.SetPartyMemberSelection(warId, "Warcry", true);

        Assert.True(state.Buffs.Haste);
        Assert.True(state.Buffs.Warcry);
        Assert.False(state.Buffs.Embrava); // unset registry prop stays false

        // Turn off Haste from WHM
        state.SetPartyMemberSelection(whmId, "Haste", false);
        Assert.False(state.Buffs.Haste);
    }

    [Fact]
    public void UpdatePartyMemberSubJob_ShouldNotifyAndConsolidate()
    {
        var state = new OptimizerState();
        state.AddPartyMember("WAR");
        var memberId = state.ActivePartyMembers[0].Id;

        bool notified = false;
        state.StateChanged += () => notified = true;

        state.UpdatePartyMemberSubJob(memberId, "SAM");

        Assert.Equal("SAM", state.ActivePartyMembers[0].SubJob);
        Assert.True(notified);
    }

    [Fact]
    public void SetPartyMemberSelection_ShouldNotifyAndConsolidate()
    {
        var state = new OptimizerState();
        state.AddPartyMember("WAR");
        var memberId = state.ActivePartyMembers[0].Id;

        bool notified = false;
        state.StateChanged += () => notified = true;

        // Warcry is registry-managed — should propagate to Buffs
        state.SetPartyMemberSelection(memberId, "Warcry", true);

        Assert.True(state.Buffs.Warcry);
        Assert.True(notified);
    }

    [Fact]
    public void UpdateConsolidatedBuffs_ShouldNotOverwriteNonRegistryProps()
    {
        var state = new OptimizerState();

        // SongPlus has a default of 9 and is NOT registry-managed
        int defaultSongPlus = state.Buffs.SongPlus;

        state.AddPartyMember("BRD");
        var brdId = state.ActivePartyMembers[0].Id;

        // Even if we try to set it, it should not change Buffs.SongPlus
        state.SetPartyMemberSelection(brdId, "SongPlus", 5);

        Assert.Equal(defaultSongPlus, state.Buffs.SongPlus);
    }

    [Fact]
    public void SetPartyMemberSelection_ShouldIgnoreInvalidKeys()
    {
        var state = new OptimizerState();
        state.AddPartyMember("WAR");
        var memberId = state.ActivePartyMembers[0].Id;

        state.SetPartyMemberSelection(memberId, "InvalidBuff", true);

        Assert.Empty(state.ActivePartyMembers[0].Selections);
    }

    [Theory]
    [InlineData("BRD", "SoulVoice")]
    [InlineData("BRD", "Marcato")]
    [InlineData("COR", "CrookedCards")]
    [InlineData("GEO", "Bolster")]
    [InlineData("GEO", "BlazeOfGlory")]
    public void UpdateConsolidatedBuffs_MergesSupportEnhancers(string job, string enhancer)
    {
        var state = new OptimizerState();
        state.AddPartyMember("WAR");
        state.AddPartyMember(job);
        var member = state.ActivePartyMembers[1];
        var prop = typeof(BuffState).GetProperty(enhancer)!;

        member.SetValue(enhancer, true);
        state.UpdateConsolidatedBuffs();
        Assert.True((bool)prop.GetValue(state.Buffs)!);

        member.SetValue(enhancer, false);
        state.UpdateConsolidatedBuffs();
        Assert.False((bool)prop.GetValue(state.Buffs)!);
    }

    [Theory]
    [InlineData("BRD", "Song1", "Honor March", "SongPlus", 5)]
    [InlineData("COR", "Roll1", "Chaos Roll", "RollPlus", 3)]
    [InlineData("GEO", "Geo", "Geo-Fury", "GeoPlus", 4)]
    public void UpdateConsolidatedBuffs_TakesThePlusFromTheCaster(string job, string spellKey, string spell, string plusKey, int plus)
    {
        var state = new OptimizerState();
        state.AddPartyMember("WAR");
        state.AddPartyMember(job);
        var caster = state.ActivePartyMembers[1];
        caster.SetValue(spellKey, spell);
        caster.SetValue(plusKey, plus);

        state.UpdateConsolidatedBuffs();

        Assert.Equal(plus, (int)typeof(BuffState).GetProperty(plusKey)!.GetValue(state.Buffs)!);
    }

    [Theory]
    [InlineData("BRD", "Song1", "Honor March", "SongPlus", 9)]
    [InlineData("COR", "Roll1", "Chaos Roll", "RollPlus", 8)]
    [InlineData("GEO", "Geo", "Geo-Fury", "GeoPlus", 10)]
    public void UpdateConsolidatedBuffs_UsesThePanelDefaultPlus_WhenTheCasterNeverChangedIt(
        string job, string spellKey, string spell, string plusKey, int expected)
    {
        var state = new OptimizerState();
        state.AddPartyMember(job);
        state.ActivePartyMembers[0].SetValue(spellKey, spell);
        typeof(BuffState).GetProperty(plusKey)!.SetValue(state.Buffs, 0);

        state.UpdateConsolidatedBuffs();

        Assert.Equal(expected, (int)typeof(BuffState).GetProperty(plusKey)!.GetValue(state.Buffs)!);
    }
}
