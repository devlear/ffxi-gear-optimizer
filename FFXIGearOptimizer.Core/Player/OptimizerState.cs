using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Enemies.Models;
using FFXIGearOptimizer.Core.Mechanics.Services;

namespace FFXIGearOptimizer.Core.PlayerConfig;

public class OptimizerState
{
    private static readonly HashSet<string> _registryPropertyNames =
        new(BuffRegistry.AllPropertyNames, StringComparer.OrdinalIgnoreCase);

    private static readonly PropertyInfo[] _boolBuffProps = typeof(BuffState).GetProperties()
        .Where(p => p.PropertyType == typeof(bool) && p.CanWrite && _registryPropertyNames.Contains(p.Name))
        .ToArray();

    private static readonly PropertyInfo[] _intBuffProps = typeof(BuffState).GetProperties()
        .Where(p => p.PropertyType == typeof(int) && p.CanWrite && _registryPropertyNames.Contains(p.Name))
        .ToArray();

    private static readonly HashSet<string> _buffPropertyNames = new(
        typeof(BuffState).GetProperties().Where(p => p.CanWrite).Select(p => p.Name),
        StringComparer.OrdinalIgnoreCase
    );

    private string? _selectedEnemyId;
    private EnemyDto? _selectedEnemy;
    private string? _selectedWeaponSkill;
    private int _selectedTpLevel = 1000;

    public BuffState Buffs { get; } = new();
    public DebuffState Debuffs { get; } = new();

    public string? SelectedEnemyId 
    { 
        get => _selectedEnemyId; 
        set { if (_selectedEnemyId != value) { _selectedEnemyId = value; NotifyChanged(); } }
    }

    public EnemyDto? SelectedEnemy
    {
        get => _selectedEnemy;
        set { if (_selectedEnemy != value) { _selectedEnemy = value; NotifyChanged(); } }
    }

    public string? SelectedWeaponSkill 
    { 
        get => _selectedWeaponSkill; 
        set { if (_selectedWeaponSkill != value) { _selectedWeaponSkill = value; NotifyChanged(); } }
    }

    private string? _selectedSpell;
    private bool _magicBurst;

    public string? SelectedSpell
    {
        get => _selectedSpell;
        set { if (_selectedSpell != value) { _selectedSpell = value; NotifyChanged(); } }
    }

    public bool MagicBurst
    {
        get => _magicBurst;
        set { if (_magicBurst != value) { _magicBurst = value; NotifyChanged(); } }
    }

    public int SelectedTpLevel
    {
        get => _selectedTpLevel; 
        set { if (_selectedTpLevel != value) { _selectedTpLevel = value; NotifyChanged(); } }
    }

    public List<PartyMemberState> ActivePartyMembers { get; private set; } = new();

    public bool UseCharacterGearFilter { get; set; } = false;

    public HashSet<GearOwnershipStatus> GearFilterStatuses { get; set; } =
        new() { GearOwnershipStatus.Owned, GearOwnershipStatus.WorkingOn };

    public HashSet<string> SessionIgnoredItems { get; } = new(StringComparer.OrdinalIgnoreCase);

    public void AddPartyMember(string job)
    {
        ActivePartyMembers.Add(new PartyMemberState { MainJob = job });
        UpdateConsolidatedBuffs();
        NotifyChanged();
    }

    /// <summary>Puts the usual endgame COR, BRD and GEO in the party, replacing any already there; other members stay.</summary>
    public void LoadEndgameSupport()
    {
        PartyMemberState[] support =
        [
            Support("cor", ("RollPlus", 8), ("Roll1", "Chaos Roll"), ("Roll1Value", 11), ("CrookedCards", true),
                ("Roll2", "Samurai Roll"), ("Roll2Value", 11)),
            Support("brd", ("SongPlus", 9), ("Song1", "Honor March"), ("Song2", "Aria of Passion"),
                ("Song3", "Valor Minuet V"), ("Song4", "Valor Minuet IV"), ("Song5", "Blade Madrigal")),
            Support("geo", ("GeoPlus", 10), ("Indi", "Fury"), ("Geo", "Frailty")),
        ];
        ActivePartyMembers.RemoveAll(m => support.Any(s => s.MainJob.Equals(m.MainJob, StringComparison.OrdinalIgnoreCase)));
        ActivePartyMembers.AddRange(support);
        UpdateConsolidatedBuffs();
        NotifyChanged();
    }

    private static PartyMemberState Support(string job, params (string Key, object Value)[] selections)
    {
        var member = new PartyMemberState { MainJob = job };
        foreach (var (key, value) in selections) member.SetValue(key, value);
        return member;
    }

    public void RemovePartyMember(Guid id)
    {
        ActivePartyMembers.RemoveAll(m => m.Id == id);
        UpdateConsolidatedBuffs();
        NotifyChanged();
    }

    public void UpdatePartyMemberSubJob(Guid id, string subJob)
    {
        var member = ActivePartyMembers.FirstOrDefault(m => m.Id == id);
        if (member != null)
        {
            member.SubJob = subJob;
            UpdateConsolidatedBuffs();
            NotifyChanged();
        }
    }

    public void SetPartyMemberSelection(Guid id, string key, object value)
    {
        if (!_buffPropertyNames.Contains(key))
        {
            return;
        }

        var member = ActivePartyMembers.FirstOrDefault(m => m.Id == id);
        if (member != null)
        {
            member.SetValue(key, value);
            if (value is true)
                foreach (var other in BuffRegistry.ClearedBy(key))
                {
                    foreach (var m in ActivePartyMembers) m.SetValue(other, false);
                    typeof(BuffState).GetProperty(other)?.SetValue(Buffs, false);
                }
            UpdateConsolidatedBuffs();
            NotifyChanged();
        }
    }

    public void UpdateConsolidatedBuffs()
    {
        foreach (var prop in _boolBuffProps)
        {
            bool isEnabled = ActivePartyMembers.Any(m => m.GetValue<bool>(prop.Name, false));
            prop.SetValue(Buffs, isEnabled);
        }

        foreach (var prop in _intBuffProps)
        {
            int maxVal = ActivePartyMembers
                .Select(m => m.GetValue<int>(prop.Name, 0))
                .DefaultIfEmpty(0)
                .Max();
            prop.SetValue(Buffs, maxVal);
        }

        var allSongs = ActivePartyMembers
            .SelectMany(m => new[] { 
                m.GetValue<string>("Song1", "None"), 
                m.GetValue<string>("Song2", "None"), 
                m.GetValue<string>("Song3", "None"), 
                m.GetValue<string>("Song4", "None"), 
                m.GetValue<string>("Song5", "None") 
            })
            .Where(s => s != "None")
            .Distinct()
            .Take(5)
            .ToList();

        Buffs.Song1 = allSongs.Count > 0 ? allSongs[0] : "None";
        Buffs.Song2 = allSongs.Count > 1 ? allSongs[1] : "None";
        Buffs.Song3 = allSongs.Count > 2 ? allSongs[2] : "None";
        Buffs.Song4 = allSongs.Count > 3 ? allSongs[3] : "None";
        Buffs.Song5 = allSongs.Count > 4 ? allSongs[4] : "None";

        var allRolls = ActivePartyMembers
            .Select(m => new { Name1 = m.GetValue<string>("Roll1", "None"), Val1 = m.GetValue<int>("Roll1Value", 11), Name2 = m.GetValue<string>("Roll2", "None"), Val2 = m.GetValue<int>("Roll2Value", 11) })
            .SelectMany(r => new[] { new { r.Name1, Val = r.Val1 }, new { Name1 = r.Name2, Val = r.Val2 } })
            .Where(r => r.Name1 != "None")
            .GroupBy(r => r.Name1)
            .Select(g => g.OrderByDescending(x => x.Val).First())
            .Take(2)
            .ToList();

        Buffs.Roll1 = allRolls.Count > 0 ? allRolls[0].Name1 : "None";
        Buffs.Roll1Value = allRolls.Count > 0 ? allRolls[0].Val : 11;
        Buffs.Roll2 = allRolls.Count > 1 ? allRolls[1].Name1 : "None";
        Buffs.Roll2Value = allRolls.Count > 1 ? allRolls[1].Val : 11;

        Buffs.Indi = ActivePartyMembers.Select(m => m.GetValue<string>("Indi", "None")).FirstOrDefault(s => s != "None") ?? "None";
        Buffs.Geo = ActivePartyMembers.Select(m => m.GetValue<string>("Geo", "None")).FirstOrDefault(s => s != "None") ?? "None";
        Buffs.Entrust = ActivePartyMembers.Select(m => m.GetValue<string>("Entrust", "None")).FirstOrDefault(s => s != "None") ?? "None";

        foreach (var prop in _enhancerProps)
            prop.SetValue(Buffs, ActivePartyMembers.Any(m => m.GetValue<bool>(prop.Name, false)));

        Buffs.SongPlus = CasterPlus("SongPlus", 9, "Song1", "Song2", "Song3", "Song4", "Song5");
        Buffs.RollPlus = CasterPlus("RollPlus", 8, "Roll1", "Roll2");
        Buffs.GeoPlus = CasterPlus("GeoPlus", 10, "Indi", "Geo", "Entrust");
    }

    private static readonly PropertyInfo[] _enhancerProps =
        new[] { nameof(BuffState.SoulVoice), nameof(BuffState.Marcato), nameof(BuffState.CrookedCards), nameof(BuffState.Bolster), nameof(BuffState.BlazeOfGlory) }
            .Select(n => typeof(BuffState).GetProperty(n)!)
            .ToArray();

    private int CasterPlus(string plusKey, int panelDefault, params string[] spellKeys) =>
        ActivePartyMembers
            .Where(m => spellKeys.Any(k => m.GetValue<string>(k, "None") != "None"))
            .Select(m => m.GetValue(plusKey, panelDefault))
            .DefaultIfEmpty(panelDefault)
            .Max();

    public event Action? StateChanged;
    public void NotifyChanged() => StateChanged?.Invoke();
}
