namespace FFXIGearOptimizer.Core.Combat.Models;

public class BuffState
{
    public bool Haste { get; set; }
    public bool Haste2 { get; set; }
    public bool BoostStr { get; set; }
    public bool BoostDex { get; set; }
    public bool BoostVit { get; set; }
    public bool BoostAgi { get; set; }
    public bool BoostInt { get; set; }
    public bool BoostMnd { get; set; }
    public bool BoostChr { get; set; }
    public bool ProtectV { get; set; }
    public bool ShellV { get; set; }
    public bool ShellIV { get; set; }
    public bool ProtectIV { get; set; }
    public int EnhancingMagicSkill { get; set; } = 500;

    public bool Phalanx { get; set; }
    public bool Phalanx2 { get; set; }
    public bool Flurry { get; set; }
    public bool Flurry2 { get; set; }

    public bool Storm { get; set; }
    public bool Storm2 { get; set; }
    public string StormElement { get; set; } = "None";
    public bool Celerity { get; set; }
    public bool Alacrity { get; set; }
    public bool LightArts { get; set; }
    public bool DarkArts { get; set; }
    public bool Embrava { get; set; }

    public bool AvatarFavor { get; set; }
    public int AvatarFavorPlus { get; set; }
    public int SummoningSkill { get; set; } = 500;

    public bool MightyGuard { get; set; }

    public int SongPlus { get; set; } = 9;
    public string Song1 { get; set; } = "None";
    public string Song2 { get; set; } = "None";
    public string Song3 { get; set; } = "None";
    public string Song4 { get; set; } = "None";
    public string Song5 { get; set; } = "None";
    public bool SoulVoice { get; set; }
    public bool Marcato { get; set; }

    public int RollPlus { get; set; } = 8;
    public string Roll1 { get; set; } = "None";
    public int Roll1Value { get; set; } = 11;
    public string Roll2 { get; set; } = "None";
    public int Roll2Value { get; set; } = 11;
    public bool CrookedCards { get; set; }

    public int GeoPlus { get; set; } = 10;
    public string Indi { get; set; } = "None";
    public string Geo { get; set; } = "None";
    public string Entrust { get; set; } = "None";
    public int GeoPotency { get; set; } = 50;
    public bool Bolster { get; set; }
    public bool BlazeOfGlory { get; set; }

    public string FoodType { get; set; } = "None";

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
    public bool ClimacticFlourish { get; set; }
    public bool Ebullience { get; set; }
    public bool Enlightenment { get; set; }
    public bool Klimaform { get; set; }
    public bool TheurgicFocus { get; set; }
    public bool Swordplay { get; set; }
    public bool Rage { get; set; }
    public bool FrenziedRage { get; set; }

    public BuffState Clone() => (BuffState)MemberwiseClone();
}

public class DebuffState
{
    public string DiaLevel { get; set; } = "None";
    public string DefenseDownEffect { get; set; } = "None";
    public string EvasionDownEffect { get; set; } = "None";
    public int BoxStepLevel { get; set; } = 0;
    public bool LightShot { get; set; }

    public DebuffState Clone() => (DebuffState)MemberwiseClone();
}
