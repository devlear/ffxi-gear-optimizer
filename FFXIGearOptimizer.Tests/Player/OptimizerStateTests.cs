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
}
