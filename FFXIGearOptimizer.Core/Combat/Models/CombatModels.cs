namespace FFXIGearOptimizer.Core.Combat.Models;

public class BuffState
{
    // White Magic
    public bool Haste { get; set; }
    public bool Haste2 { get; set; }
    public bool BoostStr { get; set; }
    public bool ProtectV { get; set; }
    public bool ShellV { get; set; }
    public bool ShellIV { get; set; }
    public bool ProtectIV { get; set; }
    public int EnhancingMagicSkill { get; set; } = 500;

    // RDM Specialized
    public bool Phalanx { get; set; }
    public bool Phalanx2 { get; set; }
    public bool Flurry { get; set; }
    public bool Flurry2 { get; set; }

    // SCH Specialized
    public bool Storm { get; set; }
    public bool Storm2 { get; set; }
    /// <summary>
    /// The element of the player's Storm / Storm II ("Fire" ... "Dark", see <c>GearWeather.Elements</c>), or "None".
    /// Gear weather stats (<c>GearItem.WeatherStats</c>) of this element count while Storm or Storm II is on.
    /// </summary>
    public string StormElement { get; set; } = "None";
    /// <summary>Celerity: halves white magic casting time after the 80% casting-time cap (<c>SpellTiming.CastTime</c>).</summary>
    public bool Celerity { get; set; }
    /// <summary>Alacrity: halves black magic casting time after the 80% casting-time cap (<c>SpellTiming.CastTime</c>).</summary>
    public bool Alacrity { get; set; }
    /// <summary>
    /// Light Arts: gear "Arts" casting time counts for every spell, and "Grimoire" casting time for white magic
    /// (<c>SpellTiming.CastTime</c>).
    /// </summary>
    public bool LightArts { get; set; }
    /// <summary>
    /// Dark Arts: gear "Arts" casting time counts for every spell, and "Grimoire" casting time for black magic
    /// (<c>SpellTiming.CastTime</c>).
    /// </summary>
    public bool DarkArts { get; set; }
    public bool Embrava { get; set; }

    // SMN Specialized
    public bool AvatarFavor { get; set; }
    public int AvatarFavorPlus { get; set; }
    public int SummoningSkill { get; set; } = 500;

    // BLU Specialized
    public bool MightyGuard { get; set; }

    // Bard Songs
    public int SongPlus { get; set; } = 9;
    public string Song1 { get; set; } = "None";
    public string Song2 { get; set; } = "None";
    public string Song3 { get; set; } = "None";
    public string Song4 { get; set; } = "None";
    public string Song5 { get; set; } = "None";
    public bool SoulVoice { get; set; }
    public bool Marcato { get; set; }

    // Corsair Rolls
    public int RollPlus { get; set; } = 8;
    public string Roll1 { get; set; } = "None";
    public int Roll1Value { get; set; } = 11;
    public string Roll2 { get; set; } = "None";
    public int Roll2Value { get; set; } = 11;
    public bool CrookedCards { get; set; }

    // Geomancy
    public int GeoPlus { get; set; } = 10;
    public string Indi { get; set; } = "None";
    public string Geo { get; set; } = "None";
    public string Entrust { get; set; } = "None";
    public int GeoPotency { get; set; } = 50;
    public bool Bolster { get; set; }
    public bool BlazeOfGlory { get; set; }

    // System Toggles
    // Food
    public string FoodType { get; set; } = "None";

    // Abilities
    public bool MightyStrikes { get; set; }
    public bool Berserk { get; set; }
    public bool Warcry { get; set; }
    public bool Aggressor { get; set; }
    public bool Defender { get; set; }
    public bool Restraint { get; set; }
    public bool BloodRage { get; set; }
    public bool Focus { get; set; }
    public bool Dodge { get; set; }
    public bool Footwork { get; set; }
    public bool Impetus { get; set; }
    public bool SneakAttack { get; set; }
    public bool TrickAttack { get; set; }
    public bool LastResort { get; set; }
    public bool Hasso { get; set; }
    public bool Seigan { get; set; }
    public bool Meditate { get; set; }
    public bool VelocityShot { get; set; }
    public bool Innin { get; set; }
    public bool Yonin { get; set; }
    public bool SaberDance { get; set; }
    public bool FanDance { get; set; }
    public bool Manafont { get; set; }
    public bool Manawell { get; set; }
    public bool Chainspell { get; set; }
    public bool Composure { get; set; }
    public bool Temper { get; set; }
    public bool Temper2 { get; set; }
    public bool Conspirator { get; set; }
    public bool DivineEmblem { get; set; }
    public bool Enlight2 { get; set; }
    public bool Endark2 { get; set; }
    public bool Sharpshot { get; set; }
    public bool Barrage { get; set; }
    public bool DoubleShot { get; set; }
    public bool HoverShot { get; set; }
    public bool Sange { get; set; }
    public bool Futae { get; set; }
    public bool TripleShot { get; set; }
    public bool BuildingFlourish { get; set; }
    public bool ClosedPosition { get; set; }
    public bool Ebullience { get; set; }
    public bool Enlightenment { get; set; }
    public bool Klimaform { get; set; }
    public bool TheurgicFocus { get; set; }
    public bool Swordplay { get; set; }
    public bool Rage { get; set; }
    public bool FrenziedRage { get; set; }

    /// <summary>A copy that later changes to this state don't reach (every property is a value or a string).</summary>
    public BuffState Clone() => (BuffState)MemberwiseClone();
}

public class DebuffState
{
    public string DiaLevel { get; set; } = "None";
    public string DefenseDownEffect { get; set; } = "None";
    public string EvasionDownEffect { get; set; } = "None";
    public int BoxStepLevel { get; set; } = 0;
    public bool LightShot { get; set; }

    /// <summary>A copy that later changes to this state don't reach (every property is a value or a string).</summary>
    public DebuffState Clone() => (DebuffState)MemberwiseClone();
}
