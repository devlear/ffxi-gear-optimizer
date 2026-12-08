using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Services;
using FFXIGearOptimizer.Core.Jobs.Services;
using FFXIGearOptimizer.Core.Data.StaticData;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Engine;

namespace FFXIGearOptimizer.Core.PlayerConfig;

public class PlayerState : INotifyPropertyChanged
{
    private string _mainJob = "war";
    private string _subJob = "thf";
    private int _mainJobLevel = 99;
    private int _subJobLevel = 59;
    private int _masterLevel = 50;
    private int _jobPoints = 2100;
    private int _meritHP = 45;
    private int _meritMP = 45;
    private int _meritSTR = 15;
    private int _meritDEX = 15;
    private int _meritVIT = 15;
    private int _meritAGI = 15;
    private int _meritINT = 15;
    private int _meritMND = 15;
    private int _meritCHR = 15;
    private int _meritCritRate = 5;
    private CharacterAttributes _finalStats = new();
    public string MainJobAbbreviation => MainJob;
    public string SubJobAbbreviation => SubJob;

    public Dictionary<string, EquipmentSlotState> Equipment { get; } = new();

    private readonly ISkillService? _skillService;
    private readonly EngineCalculator? _engine;
    private readonly OptimizerState? _optimizerState;

    /// <summary>Legacy-calculation state without skills or buffs (used where only base stats and gear matter).</summary>
    public PlayerState(StaticDataStore store)
    {
        (_jobStats, _masteryBonuses) = LoadJobData(store);
        InitializeEquipment();
        Recalculate();
    }

    /// <summary>The app's state: stats from the engine (<see cref="EngineCalculator"/>) with the character's build and the buffs.</summary>
    public PlayerState(ISkillService skillService, EngineCalculator engine, OptimizerState optimizerState, StaticDataStore store)
    {
        (_jobStats, _masteryBonuses) = LoadJobData(store);
        _skillService = skillService;
        _engine = engine;
        _optimizerState = optimizerState;
        InitializeEquipment();

        if (_optimizerState != null)
        {
            _optimizerState.StateChanged += () => Recalculate();
        }

        Recalculate();
    }

    private void InitializeEquipment()
    {
        var slots = new[] { "main", "sub", "ranged", "ammo", "head", "neck", "ear1", "ear2", "body", "hands", "ring1", "ring2", "back", "waist", "legs", "feet" };
        foreach (var slot in slots)
        {
            var slotState = new EquipmentSlotState { SlotName = slot };
            slotState.PropertyChanged += (s, e) => {
                Recalculate();
                if (e.PropertyName == nameof(EquipmentSlotState.EquippedItem))
                {
                    SelectedEquipmentChanged?.Invoke(slotState.SlotName, slotState.EquippedItem);
                }
            };
            Equipment[slot] = slotState;
        }
    }

    public string MainJob
    {
        get => _mainJob;
        set
        {
            var newVal = MapJobNameToAbbreviation(value);
            if (newVal != null && _mainJob != newVal)
            {
                _mainJob = newVal;
                // If subjob is now the same as main, set subjob to none
                if (_mainJob == _subJob)
                {
                    _subJob = "none";
                    OnPropertyChanged(nameof(SubJob));
                    SubJobChanged?.Invoke(_subJob);
                }
                OnPropertyChanged();
                MainJobChanged?.Invoke(_mainJob);
                Recalculate();
            }
        }
    }

    public string SubJob
    {
        get => _subJob;
        set
        {
            var newVal = MapJobNameToAbbreviation(value);
            // Allow "none" as a valid subjob, but prevent it being same as main
            if (newVal == "none" || (newVal != null && _subJob != newVal && newVal != _mainJob))
            {
                _subJob = newVal ?? "none";
                OnPropertyChanged();
                SubJobChanged?.Invoke(_subJob);
                Recalculate();
            }
        }
    }

    public int MainJobLevel
    {
        get => _mainJobLevel;
        set
        {
            if (_mainJobLevel != value)
            {
                _mainJobLevel = value;
                OnPropertyChanged();
                Recalculate();
            }
        }
    }

    public int MaxSubJobLevel => 49 + (_masterLevel / 5);

    public int SubJobLevel
    {
        get => _subJobLevel;
        set
        {
            int cappedValue = Math.Min(value, MaxSubJobLevel);
            if (_subJobLevel != cappedValue)
            {
                _subJobLevel = cappedValue;
                OnPropertyChanged();
                Recalculate();
            }
        }
    }

    public int MasterLevel
    {
        get => _masterLevel;
        set
        {
            int cappedValue = Math.Clamp(value, 0, CharacterProgress.MaxMasterLevel);
            if (_masterLevel != cappedValue)
            {
                _masterLevel = cappedValue;
                OnPropertyChanged();
                OnPropertyChanged(nameof(MaxSubJobLevel));
                
                // If the new cap is lower than current subjob level, lower the level
                if (_subJobLevel > MaxSubJobLevel)
                {
                    _subJobLevel = MaxSubJobLevel;
                    OnPropertyChanged(nameof(SubJobLevel));
                }

                Recalculate();
            }
        }
    }

    public int JobPoints
    {
        get => _jobPoints;
        set
        {
            int cappedValue = Math.Clamp(value, 0, 2100);
            if (_jobPoints != cappedValue)
            {
                _jobPoints = cappedValue;
                OnPropertyChanged();
                Recalculate();
            }
        }
    }

    public int MeritHP
    {
        get => _meritHP;
        set
        {
            if (_meritHP != value) { _meritHP = value; OnPropertyChanged(); Recalculate(); }
        }
    }

    public int MeritMP
    {
        get => _meritMP;
        set
        {
            if (_meritMP != value) { _meritMP = value; OnPropertyChanged(); Recalculate(); }
        }
    }

    public int MeritSTR
    {
        get => _meritSTR;
        set
        {
            if (_meritSTR != value) { _meritSTR = value; OnPropertyChanged(); Recalculate(); }
        }
    }

    public int MeritDEX
    {
        get => _meritDEX;
        set
        {
            if (_meritDEX != value) { _meritDEX = value; OnPropertyChanged(); Recalculate(); }
        }
    }

    public int MeritVIT
    {
        get => _meritVIT;
        set
        {
            if (_meritVIT != value) { _meritVIT = value; OnPropertyChanged(); Recalculate(); }
        }
    }

    public int MeritAGI
    {
        get => _meritAGI;
        set
        {
            if (_meritAGI != value) { _meritAGI = value; OnPropertyChanged(); Recalculate(); }
        }
    }

    public int MeritINT
    {
        get => _meritINT;
        set
        {
            if (_meritINT != value) { _meritINT = value; OnPropertyChanged(); Recalculate(); }
        }
    }

    public int MeritMND
    {
        get => _meritMND;
        set
        {
            if (_meritMND != value) { _meritMND = value; OnPropertyChanged(); Recalculate(); }
        }
    }

    public int MeritCHR
    {
        get => _meritCHR;
        set
        {
            if (_meritCHR != value) { _meritCHR = value; OnPropertyChanged(); Recalculate(); }
        }
    }

    public int MeritCritRate
    {
        get => _meritCritRate;
        set
        {
            if (_meritCritRate != value) { _meritCritRate = value; OnPropertyChanged(); Recalculate(); }
        }
    }

    /// <summary>
    /// The current player as the engine computed it (stat sheet, gear as the engine found it, warnings), set before
    /// <see cref="FinalStats"/> changes; null without the engine (the store-only constructor) or when it has no player.
    /// </summary>
    public EnginePlayer? EnginePlayer { get; private set; }

    /// <summary>
    /// What the engine could not take as picked for the current player (unknown gear, buffs it does not compute, a build input
    /// it cannot take) and, when it could not compute at all, why. Empty without the engine.
    /// </summary>
    public IReadOnlyList<EngineWarning> EngineWarnings { get; private set; } = [];

    /// <summary>
    /// The stats the app's casting-time code reads (<see cref="Spells.SpellTiming"/>) for the current gear and buffs
    /// (<see cref="EngineCalculator.TimingStats"/>); empty without the engine.
    /// </summary>
    public IReadOnlyDictionary<string, double> TimingStats { get; private set; } = new Dictionary<string, double>();

    /// <summary>
    /// The value of a stat or goal name (as the hill climb and the stat lines name them: "Store TP", "MAB", "Quick Cast", "DT",
    /// ...) for the current player, through <see cref="EngineStatNames"/>; null when the name has no engine equivalent, is not a
    /// plain stat (weapon skill or spell damage, casting time), or there is no engine player.
    /// </summary>
    public double? StatValue(string name)
    {
        if (EnginePlayer is not { Stats: { } stats, Gear: { } gear }) return null;
        var translation = EngineStatNames.Translate(name);
        if (translation.TryRead(stats, out var value) || translation.TryRead(gear, out value)) return value;
        return null;
    }

    public CharacterAttributes FinalStats
    {
        get => _finalStats;
        private set
        {
            if (_finalStats != value)
            {
                _finalStats = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ValidationErrors));
            }
        }
    }

    public List<string> ValidationErrors
    {
        get
        {
            var errors = new List<string>();
            var ranged = Equipment.GetValueOrDefault("ranged")?.EquippedItem;
            var ammo = Equipment.GetValueOrDefault("ammo")?.EquippedItem;

            if (ranged != null && !string.IsNullOrEmpty(ranged.Type))
            {
                if (ranged.Type == "Gun" && ammo != null && ammo.Type != "Bullet" && ammo.Type != "None")
                    errors.Add("Guns require Bullets.");
                if (ranged.Type == "Bow" && ammo != null && ammo.Type != "Arrow" && ammo.Type != "None")
                    errors.Add("Bows require Arrows.");
                if (ranged.Type == "Crossbow" && ammo != null && ammo.Type != "Bolt" && ammo.Type != "None")
                    errors.Add("Crossbows require Bolts.");
            }

            if (ammo != null && !string.IsNullOrEmpty(ammo.Type))
            {
                if (ammo.Type == "Bullet" && (ranged == null || ranged.Type != "Gun"))
                    errors.Add("Bullets require a Gun.");
                if (ammo.Type == "Arrow" && (ranged == null || ranged.Type != "Bow"))
                    errors.Add("Arrows require a Bow.");
                if (ammo.Type == "Bolt" && (ranged == null || ranged.Type != "Crossbow"))
                    errors.Add("Bolts require a Crossbow.");
            }

            // Main and Sub validation
            var main = Equipment.GetValueOrDefault("main")?.EquippedItem;
            var sub = Equipment.GetValueOrDefault("sub")?.EquippedItem;

            if (!GearCompatibility.CanEquipIn(main, "main"))
                errors.Add($"{main!.Name2} goes only in the Sub slot.");
            if (!GearCompatibility.CanEquipIn(sub, "sub"))
                errors.Add($"{sub!.Name2} goes only in the Main slot: its augments work only in the main hand.");

            if (main != null)
            {
                if (main.Type == "Grip" || main.Type == "Shield")
                    errors.Add($"{main.Type}s cannot be equipped in the Main slot.");

                // Hand-to-Hand is validated like a two-handed weapon here (long-standing PlayerState behaviour).
                if (GearCompatibility.Is2H(main) || GearCompatibility.IsHandToHand(main))
                {
                    if (sub != null && !GearCompatibility.IsGrip(sub))
                        errors.Add("Two-handed weapons only allow Grips in the Sub slot.");
                }
                else if (GearCompatibility.Is1H(main))
                {
                    if (sub != null)
                    {
                        if (GearCompatibility.IsGrip(sub))
                            errors.Add("Grips cannot be equipped with one-handed weapons.");
                        // Sub weapons are classified by SkillType: weapons.json leaves "Type" unset for most weapons.
                        if (GearCompatibility.IsWeapon(sub))
                        {
                            if (!GearCompatibility.Is1H(sub))
                                errors.Add("Only one-handed weapons can be dual-wielded.");
                            // Note: Dual Wield trait check could be added here if we had trait access in PlayerState
                        }
                    }
                }
            }
            else if (sub != null)
            {
                if (GearCompatibility.IsGrip(sub))
                    errors.Add("Grips require a two-handed weapon in the Main slot.");
                else if (GearCompatibility.IsWeapon(sub))
                    errors.Add("A weapon in the Sub slot requires a one-handed weapon in the Main slot.");
            }

            // Global Rare/Exclusive validation
            var equippedRareItems = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var slot in Equipment)
            {
                var item = slot.Value.EquippedItem;
                if (item != null && GearCompatibility.IsRare(item))
                {
                    if (equippedRareItems.TryGetValue(item.Name, out var otherSlot))
                    {
                        errors.Add($"Rare item conflict: {item.Name} is equipped in both {otherSlot.ToUpper()} and {slot.Key.ToUpper()}.");
                    }
                    else
                    {
                        equippedRareItems[item.Name] = slot.Key;
                    }
                }
            }

            return errors;
        }
    }

    public int Level => MainJobLevel + MasterLevel;
    public int Strength => FinalStats.STR;
    public int Dexterity => FinalStats.DEX;
    public int Vitality => FinalStats.VIT;
    public int Agility => FinalStats.AGI;
    public int Attack => FinalStats.Attack;
    public int Defense => FinalStats.Defense;

    public void LoadFromCharacter(Character character, CharacterJob job)
    {
        MainJob = job.JobId;
        MainJobLevel = job.Level;
        JobPoints = job.JobPoints;
        MasterLevel = job.MasterLevel;

        int Merit(string key) => character.GeneralMerits.GetValueOrDefault(key);
        MeritHP = Merit("HP");
        MeritMP = Merit("MP");
        MeritSTR = Merit("STR");
        MeritDEX = Merit("DEX");
        MeritVIT = Merit("VIT");
        MeritAGI = Merit("AGI");
        MeritINT = Merit("INT");
        MeritMND = Merit("MND");
        MeritCHR = Merit("CHR");
        MeritCritRate = Merit("Crit Rate");
    }

    public void SetMainJob(string? jobName)
    {
        MainJob = jobName ?? "war";
    }

    public void SetSubJob(string? jobName)
    {
        SubJob = jobName ?? "thf";
    }

    public bool HasEquippedGear()
    {
        return Equipment.Values.Any(s => s.EquippedItem != null);
    }

    public void ResetGear()
    {
        foreach (var slot in Equipment.Values)
        {
            slot.EquippedItem = null;
        }
    }

    public event Action<string?> MainJobChanged;
    public event Action<string?> SubJobChanged;
    public event Action<string, GearItem?>? SelectedEquipmentChanged;
    public event PropertyChangedEventHandler? PropertyChanged;

    // Parsed once per instance from the in-memory store, so every lookup below stays synchronous.
    // Instance fields (not static): states built over different stores must not share data.
    private readonly Dictionary<string, JobStats> _jobStats;
    private readonly Dictionary<string, Dictionary<string, double>> _masteryBonuses;

    private static (Dictionary<string, JobStats>, Dictionary<string, Dictionary<string, double>>) LoadJobData(StaticDataStore store)
    {
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        return (
            Parse<Dictionary<string, JobStats>>(store.GetText("data/job_base_stats.json"), options),
            Parse<Dictionary<string, Dictionary<string, double>>>(store.GetText("data/job_mastery_bonuses.json"), options));
    }

    private static T Parse<T>(string json, JsonSerializerOptions options) where T : new()
    {
        try { return JsonSerializer.Deserialize<T>(json, options) ?? new T(); }
        catch (JsonException) { return new T(); }
    }

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    private void Recalculate()
    {
        // The engine's stats when it is available (it has its own job data).
        if (_engine != null && _optimizerState != null && TryEngineStats())
            return;

        var cachedStats = _jobStats;
        var masteryBonuses = _masteryBonuses;

        if (cachedStats.TryGetValue(MainJob.ToLower(), out var mainStats))
        {
            // Legacy calculation without the engine (the store-only constructor), or when the engine has no player
            int str = mainStats.Base.GetValueOrDefault("STR");
            int dex = mainStats.Base.GetValueOrDefault("DEX");
            int vit = mainStats.Base.GetValueOrDefault("VIT");
            int agi = mainStats.Base.GetValueOrDefault("AGI");
            int @int = mainStats.Base.GetValueOrDefault("INT");
            int mnd = mainStats.Base.GetValueOrDefault("MND");
            int chr = mainStats.Base.GetValueOrDefault("CHR");

            if (_subJob.ToLower() != "none" && cachedStats.TryGetValue(_subJob.ToLower(), out var subStats))
            {
                str += subStats.SubBonus.GetValueOrDefault("STR");
                dex += subStats.SubBonus.GetValueOrDefault("DEX");
                vit += subStats.SubBonus.GetValueOrDefault("VIT");
                agi += subStats.SubBonus.GetValueOrDefault("AGI");
                @int += subStats.SubBonus.GetValueOrDefault("INT");
                mnd += subStats.SubBonus.GetValueOrDefault("MND");
                chr += subStats.SubBonus.GetValueOrDefault("CHR");
            }

            // Add Master Level bonuses: +1 to all stats per ML
            str += _masterLevel;
            dex += _masterLevel;
            vit += _masterLevel;
            agi += _masterLevel;
            @int += _masterLevel;
            mnd += _masterLevel;
            chr += _masterLevel;

            // Add Merit bonuses
            str += _meritSTR;
            dex += _meritDEX;
            vit += _meritVIT;
            agi += _meritAGI;
            @int += _meritINT;
            mnd += _meritMND;
            chr += _meritCHR;

            // Add Gear stats
            int gearSTR = 0, gearDEX = 0, gearVIT = 0, gearAGI = 0, gearINT = 0, gearMND = 0, gearCHR = 0;
            int gearHP = 0, gearMP = 0, gearAttack = 0, gearAccuracy = 0, gearCritRate = 0;
            int gearRangedAttack = 0, gearRangedAccuracy = 0, gearMagicAttack = 0, gearMagicAccuracy = 0;
            int gearDefense = 0, gearEvasion = 0, gearMagicEvasion = 0, gearMagicDefense = 0;
            int gearHaste = 0, gearStoreTP = 0, gearDA = 0, gearTA = 0, gearQA = 0, gearDW = 0;
            int gearPDT = 0, gearMDT = 0, gearDT = 0, gearSIRD = 0;
            int gearCritDamage = 0, gearPDL = 0, gearWSD = 0, gearSCBonus = 0;
            int gearMagicDamage = 0, gearMBD = 0, gearSubtleBlow = 0, gearTPBonus = 0;
            int gearEnhancingSkill = 0, gearElementalSkill = 0, gearDarkSkill = 0, gearDivineSkill = 0, gearEnfeeblingSkill = 0;
            int gearEnhancingDuration = 0;

            foreach (var slot in Equipment.Values)
            {
                if (slot.EquippedItem != null)
                {
                    var item = slot.EquippedItem;
                    gearSTR += item.STR;
                    gearDEX += item.DEX;
                    gearVIT += item.VIT;
                    gearAGI += item.AGI;
                    gearINT += item.INT;
                    gearMND += item.MND;
                    gearCHR += item.CHR;
                    gearHP += item.HP;
                    gearMP += item.MP;
                    gearAttack += item.Attack;
                    gearAccuracy += item.Accuracy;
                    gearCritRate += item.CriticalHitRate;
                    gearRangedAttack += item.RangedAttack;
                    gearRangedAccuracy += item.RangedAccuracy;
                    gearMagicAttack += item.MagicAttack;
                    gearMagicAccuracy += item.MagicAccuracy;
                    gearDefense += item.Defense;
                    gearEvasion += item.Evasion;
                    gearMagicEvasion += item.MagicEvasion;
                    gearMagicDefense += item.MagicDefense;
                    gearHaste += item.Haste;
                    gearStoreTP += item.StoreTP;
                    gearDA += item.DoubleAttack;
                    gearTA += item.TripleAttack;
                    gearQA += item.QuadrupleAttack;
                    gearDW += item.DualWield;
                    gearPDT += item.PDT;
                    gearMDT += item.MDT;
                    gearDT += item.DT;
                    gearSIRD += item.SIRD;
                    gearCritDamage += item.CriticalHitDamage;
                    gearWSD += item.WeaponSkillDamage;
                    gearSCBonus += item.SkillchainBonus;
                    gearMagicDamage += item.MagicDamage;
                    gearMBD += item.MagicBurstDamage;
                    gearSubtleBlow += item.SubtleBlow;
                    gearTPBonus += item.TPBonus;
                    gearEnhancingSkill += item.EnhancingMagicSkill;
                    gearElementalSkill += item.ElementalMagicSkill;
                    gearDarkSkill += item.DarkMagicSkill;
                    gearDivineSkill += item.DivineMagicSkill;
                    gearEnfeeblingSkill += item.EnfeeblingMagicSkill;
                    gearEnhancingDuration += item.EnhancingMagicDuration;
                }
            }

            str += gearSTR;
            dex += gearDEX;
            vit += gearVIT;
            agi += gearAGI;
            @int += gearINT;
            mnd += gearMND;
            chr += gearCHR;

            // Combat Skill Calculations
            int mainSkillLevel = 0;
            int subSkillLevel = 0;
            int evasionSkillLevel = 0;
            int archerySkillLevel = 0;
            int marksmanshipSkillLevel = 0;
            int throwingSkillLevel = 0;

            if (_skillService != null)
            {
                // Base skills for main job
                evasionSkillLevel = _skillService.GetSkillValue(MainJob, "Evasion Skill") + _masterLevel + 16;
                
                var mainItem = Equipment["main"].EquippedItem;
                if (mainItem != null && !string.IsNullOrEmpty(mainItem.SkillType))
                {
                    string skillName = mainItem.SkillType + " Skill";
                    mainSkillLevel = _skillService.GetSkillValue(MainJob, skillName) + _masterLevel + 16;
                }

                var subItem = Equipment["sub"].EquippedItem;
                if (subItem != null && subItem.Type == "Weapon" && !string.IsNullOrEmpty(subItem.SkillType))
                {
                    string skillName = subItem.SkillType + " Skill";
                    subSkillLevel = _skillService.GetSkillValue(MainJob, skillName) + _masterLevel + 16;
                }

                archerySkillLevel = _skillService.GetSkillValue(MainJob, "Archery Skill") + _masterLevel + 16;
                marksmanshipSkillLevel = _skillService.GetSkillValue(MainJob, "Marksmanship Skill") + _masterLevel + 16;
                throwingSkillLevel = _skillService.GetSkillValue(MainJob, "Throwing Skill") + _masterLevel + 16;
            }

            // Accuracy & Attack base logic
            int baseAcc = 8 + (int)(dex * 0.75) + GetSkillAccuracy(mainSkillLevel);
            int baseAttack = 8 + str + mainSkillLevel;
            
            int baseRangedAcc = 8 + (int)(agi * 0.75);
            int baseRangedAttack = 0;

            var rangedItem = Equipment["ranged"].EquippedItem;
            if (rangedItem != null)
            {
                if (rangedItem.SkillType == "Archery")
                {
                    baseRangedAcc += GetSkillAccuracy(archerySkillLevel);
                    baseRangedAttack = 8 + str + archerySkillLevel;
                }
                else if (rangedItem.SkillType == "Marksmanship")
                {
                    baseRangedAcc += GetSkillAccuracy(marksmanshipSkillLevel);
                    baseRangedAttack = 8 + str + marksmanshipSkillLevel;
                }
            }
            
            var ammoItem = Equipment["ammo"].EquippedItem;
            if (ammoItem != null && ammoItem.SkillType == "Throwing")
            {
                baseRangedAcc += GetSkillAccuracy(throwingSkillLevel);
                baseRangedAttack = 8 + str + throwingSkillLevel;
            }

            int baseEvasion = (int)(agi * 0.5) + (evasionSkillLevel > 300 ? (int)(300 + (evasionSkillLevel - 300) * 0.8) : evasionSkillLevel);

            // Apply Mastery Bonuses (at 2100 JP)
            if (_jobPoints >= 2100 && masteryBonuses.TryGetValue(MainJob.ToLower(), out var mastery))
            {
                baseAttack += (int)mastery.GetValueOrDefault("Attack");
                baseAcc += (int)mastery.GetValueOrDefault("Accuracy");
                baseRangedAttack += (int)mastery.GetValueOrDefault("Ranged Attack");
                baseRangedAcc += (int)mastery.GetValueOrDefault("Ranged Accuracy");
                baseEvasion += (int)mastery.GetValueOrDefault("Evasion");
                gearDA += (int)mastery.GetValueOrDefault("Double Attack");
                gearTA += (int)mastery.GetValueOrDefault("Triple Attack");
                gearQA += (int)mastery.GetValueOrDefault("Quadruple Attack");
                gearCritRate += (int)mastery.GetValueOrDefault("Crit Rate");
                gearCritDamage += (int)mastery.GetValueOrDefault("Crit Damage");
                gearWSD += (int)mastery.GetValueOrDefault("Weapon Skill Damage");
                gearMagicAccuracy += (int)mastery.GetValueOrDefault("Magic Accuracy");
                gearMagicAttack += (int)mastery.GetValueOrDefault("Magic Attack");
                gearMagicEvasion += (int)mastery.GetValueOrDefault("Magic Evasion");
                gearMagicDefense += (int)mastery.GetValueOrDefault("Magic Defense");
            }

            FinalStats = new CharacterAttributes
            {
                STR = str,
                DEX = dex,
                VIT = vit,
                AGI = agi,
                INT = @int,
                MND = mnd,
                CHR = chr,
                Attack = baseAttack + gearAttack,
                Accuracy = baseAcc + gearAccuracy,
                RangedAttack = baseRangedAttack + gearRangedAttack,
                RangedAccuracy = baseRangedAcc + gearRangedAccuracy,
                MagicAttack = gearMagicAttack,
                MagicAccuracy = gearMagicAccuracy,
                Defense = gearDefense,
                Evasion = baseEvasion + gearEvasion,
                MagicEvasion = gearMagicEvasion,
                MagicDefense = gearMagicDefense,
                Haste = gearHaste,
                StoreTP = gearStoreTP,
                DoubleAttack = gearDA,
                TripleAttack = gearTA,
                QuadrupleAttack = gearQA,
                DualWield = gearDW,
                PDT = gearPDT,
                MDT = gearMDT,
                DT = gearDT,
                CriticalHitDamage = gearCritDamage,
                PDL = gearPDL,
                WeaponSkillDamage = gearWSD,
                SkillchainBonus = gearSCBonus,
                MagicDamage = gearMagicDamage,
                MagicBurstDamage = gearMBD,
                SubtleBlow = gearSubtleBlow,
                TPBonus = gearTPBonus,
                EnhancingMagicSkill = gearEnhancingSkill,
                ElementalMagicSkill = gearElementalSkill,
                DarkMagicSkill = gearDarkSkill,
                DivineMagicSkill = gearDivineSkill,
                EnfeeblingMagicSkill = gearEnfeeblingSkill,
                EnhancingMagicDuration = gearEnhancingDuration,
                MaxHP = (_meritHP * 10) + (_masterLevel * 7) + gearHP, 
                MaxMP = (_meritMP * 10) + (_masterLevel * 2) + gearMP, 
                CriticalHitRate = 5 + _meritCritRate + gearCritRate 
            };
        }
    }

    /// <summary>
    /// Computes the player with the engine and sets <see cref="EnginePlayer"/>, the warnings, the timing stats and
    /// <see cref="FinalStats"/>. False when the engine has no player (bad jobs or build inputs, or game data that cannot be
    /// built): the warnings then say why, and the legacy calculation fills <see cref="FinalStats"/>.
    /// </summary>
    private bool TryEngineStats()
    {
        var gear = Equipment.Select(e => new KeyValuePair<string, GearItem?>(e.Key, e.Value.EquippedItem)).ToList();
        EnginePlayer player;
        try
        {
            var setup = _engine!.CreateSetup(MainJob, SubJob, _optimizerState!.Buffs, BuildInputs.From(this));
            player = _engine.ComputePlayer(setup, gear);
        }
        catch (Exception e) when (e is InvalidOperationException or System.IO.InvalidDataException or KeyNotFoundException
                                       or JsonException or ArgumentException)
        {
            // The game data could not be built (a missing or bad file): keep the app usable and say so.
            EnginePlayer = null;
            TimingStats = new Dictionary<string, double>();
            EngineWarnings = [new EngineWarning("Game data", $"the engine could not load it ({e.Message}); the stats shown are a rough estimate.")];
            return false;
        }

        EnginePlayer = player;
        if (player.Stats is not { } s)
        {
            TimingStats = new Dictionary<string, double>();
            EngineWarnings = [.. player.Warnings, new EngineWarning($"{MainJob}/{SubJob}", player.Error ?? "the engine has no stats for this player.")];
            return false;
        }
        EngineWarnings = player.Warnings;
        TimingStats = EngineCalculator.TimingStats(player, gear);
        FinalStats = ToAttributes(s, player.Gear!);
        return true;
    }

    private static int Whole(double v) => (int)Math.Round(v, MidpointRounding.AwayFromZero);

    /// <summary>
    /// The engine's stat sheet in the app's <see cref="CharacterAttributes"/>. Haste is in percent (the total and each capped
    /// part); PDT and MDT are the parts beyond DT (the engine's PDT and MDT include DT, the app adds DT back), so
    /// <c>PDT + DT</c> is the engine's physical damage taken. Stats the sheet does not carry are gear totals of the raw key.
    /// </summary>
    internal static CharacterAttributes ToAttributes(PlayerStats s, GearSet gear)
    {
        double G(string key)
        {
            double sum = 0;
            foreach (var slot in Enum.GetValues<GearSlot>())
                if (gear[slot] is { } item) sum += item.GetStat(key);
            return sum;
        }

        int I(Stat stat) => Whole(s[stat]);

        return new CharacterAttributes
        {
            STR = I(Stat.STR), DEX = I(Stat.DEX), VIT = I(Stat.VIT), AGI = I(Stat.AGI),
            INT = I(Stat.INT), MND = I(Stat.MND), CHR = I(Stat.CHR),
            MaxHP = I(Stat.HP), MaxMP = I(Stat.MP),
            Attack = I(Stat.Attack), Accuracy = I(Stat.Accuracy),
            RangedAttack = I(Stat.RangedAttack), RangedAccuracy = I(Stat.RangedAccuracy),
            MagicAttack = I(Stat.MagicAttackBonus), MagicAccuracy = I(Stat.MagicAccuracy),
            Defense = I(Stat.Defense), Evasion = I(Stat.Evasion),
            MagicEvasion = I(Stat.MagicEvasion), MagicDefense = I(Stat.MagicDefenseBonus),
            DT = I(Stat.DamageTaken),
            PDT = Whole(s[Stat.PhysicalDamageTaken] - s[Stat.DamageTaken]),
            MDT = Whole(s[Stat.MagicDamageTaken] - s[Stat.DamageTaken]),
            SIRD = I(Stat.SpellInterruptionRate),
            Haste = I(Stat.HasteTotal), GearHaste = I(Stat.GearHaste), MagicHaste = I(Stat.MagicHaste),
            JaHaste = I(Stat.JobAbilityHaste), DelayReduction = s[Stat.DelayReduction],
            DualWield = I(Stat.DualWield), MartialArts = I(Stat.MartialArts), StoreTP = I(Stat.StoreTP),
            DoubleAttack = I(Stat.DoubleAttack), TripleAttack = I(Stat.TripleAttack), QuadrupleAttack = I(Stat.QuadAttack),
            Daken = I(Stat.Daken), Zanshin = I(Stat.Zanshin), KickAttacks = I(Stat.KickAttacks),
            DoubleShot = I(Stat.DoubleShot), TripleShot = I(Stat.TripleShot), QuadShot = Whole(G("Quad Shot")),
            CriticalHitRate = I(Stat.CritRate), CriticalHitDamage = I(Stat.CritDamage),
            PDL = I(Stat.PDL), PDLTrait = I(Stat.DamageLimitTrait), WeaponSkillDamage = I(Stat.WeaponSkillDamage),
            SkillchainBonus = I(Stat.SkillchainBonus), MagicDamage = I(Stat.MagicDamage),
            MagicBurstDamage = I(Stat.MagicBurstDamage), MagicBurstDamage2 = Whole(G("Magic Burst Damage II")),
            SubtleBlow = I(Stat.SubtleBlow), SubtleBlow2 = I(Stat.SubtleBlowII), TPBonus = I(Stat.TPBonus),
            Regain = I(Stat.Regain),
            EnhancingMagicSkill = I(Stat.EnhancingMagicSkill), ElementalMagicSkill = I(Stat.ElementalMagicSkill),
            DarkMagicSkill = I(Stat.DarkMagicSkill), DivineMagicSkill = I(Stat.DivineMagicSkill),
            EnfeeblingMagicSkill = I(Stat.EnfeeblingMagicSkill), EnhancingMagicDuration = Whole(G("Enhancing Magic Duration")),
        };
    }

    private int GetSkillAccuracy(int skillLevel)
    {
        int skillAccuracy = 0;
        if (skillLevel > 200)
            skillAccuracy += (int)((Math.Min(skillLevel, 400) - 200) * 0.9) + 200;
        else
            skillAccuracy += skillLevel;
        
        if (skillLevel > 400)
            skillAccuracy += (int)((Math.Min(skillLevel, 600) - 400) * 0.8);
        
        if (skillLevel > 600)
            skillAccuracy += (int)((skillLevel - 600) * 0.9);

        return skillAccuracy;
    }

    private static string? MapJobNameToAbbreviation(string? jobName)
    {
        if (string.IsNullOrWhiteSpace(jobName))
            return null;

        var name = jobName.Trim().ToLowerInvariant();
        if (name.Length == 3) return name;

        return name switch
        {
            "none" => "none",
            "warrior" => "war",
            "monk" => "mnk",
            "white mage" => "whm",
            "black mage" => "blm",
            "red mage" => "rdm",
            "thief" => "thf",
            "paladin" => "pld",
            "dark knight" => "drk",
            "beastmaster" => "bst",
            "bard" => "brd",
            "ranger" => "rng",
            "samurai" => "sam",
            "ninja" => "nin",
            "dragoon" => "drg",
            "summoner" => "smn",
            "blue mage" => "blu",
            "corsair" => "cor",
            "puppetmaster" => "pup",
            "dancer" => "dnc",
            "scholar" => "sch",
            "geomancer" => "geo",
            "rune fencer" => "run",
            _ => name.Substring(0, Math.Min(3, name.Length))
        };
    }

    private class JobStats
    {
        public Dictionary<string, int> Base { get; set; } = new();
        [JsonPropertyName("sub_bonus")]
        public Dictionary<string, int> SubBonus { get; set; } = new();
    }
}
