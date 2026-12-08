namespace FFXIGearOptimizer.Engine;

/// <summary>
/// Combat skills (weapon and defensive, the first 19) and magic skills.
/// The order of the first 19 and the remaining 14 matters: <see cref="SkillInfo.IsCombat"/>.
/// </summary>
public enum Skill
{
    HandToHand, Dagger, Sword, GreatSword, Axe, GreatAxe, Scythe, Polearm, Katana, GreatKatana, Club, Staff,
    Archery, Marksmanship, Throwing, Shield, Parrying, Evasion, Guard,
    DivineMagic, HealingMagic, EnhancingMagic, EnfeeblingMagic, ElementalMagic, DarkMagic, SummoningMagic,
    Ninjutsu, Singing, StringInstrument, WindInstrument, BlueMagic, Geomancy, Handbell,
}

/// <summary>Skill helpers and the name maps used by the data files.</summary>
public static class SkillInfo
{
    public const int Count = 33;
    public const int CombatCount = 19;

    public static bool IsCombat(this Skill skill) => (int)skill < CombatCount;

    /// <summary>Names used in skill_caps.json.</summary>
    internal static bool TryFromCapName(string name, out Skill skill)
    {
        skill = name switch
        {
            "Hand-to-Hand" => Skill.HandToHand, "Dagger" => Skill.Dagger, "Sword" => Skill.Sword,
            "Great Sword" => Skill.GreatSword, "Axe" => Skill.Axe, "Great Axe" => Skill.GreatAxe, "Scythe" => Skill.Scythe,
            "Polearm" => Skill.Polearm, "Katana" => Skill.Katana, "Great Katana" => Skill.GreatKatana, "Club" => Skill.Club,
            "Staff" => Skill.Staff, "Archery" => Skill.Archery, "Marksmanship" => Skill.Marksmanship, "Throwing" => Skill.Throwing,
            "Shield" => Skill.Shield, "Parrying" => Skill.Parrying, "Evasion" => Skill.Evasion, "Guard" => Skill.Guard,
            "Divine" => Skill.DivineMagic, "Healing" => Skill.HealingMagic, "Enhancing" => Skill.EnhancingMagic,
            "Enfeebling" => Skill.EnfeeblingMagic, "Elemental" => Skill.ElementalMagic, "Dark" => Skill.DarkMagic,
            "Summoning" => Skill.SummoningMagic, "Ninjutsu" => Skill.Ninjutsu, "Singing" => Skill.Singing,
            "String Instrument" => Skill.StringInstrument, "Wind Instrument" => Skill.WindInstrument,
            "Blue Magic" => Skill.BlueMagic, "Geomancy" => Skill.Geomancy, "Handbell" => Skill.Handbell,
            _ => (Skill)(-1),
        };
        return (int)skill >= 0;
    }

    /// <summary>Names used after "Skill:" in job_gifts.json.</summary>
    internal static bool TryFromGiftName(string name, out Skill skill)
    {
        skill = name switch
        {
            "guard" => Skill.Guard, "healing" => Skill.HealingMagic, "divine" => Skill.DivineMagic,
            "elemental" => Skill.ElementalMagic, "dark" => Skill.DarkMagic, "enfeebling" => Skill.EnfeeblingMagic,
            "enhancing" => Skill.EnhancingMagic, "singing" => Skill.Singing, "string instrument" => Skill.StringInstrument,
            "wind instrument" => Skill.WindInstrument, "summoning" => Skill.SummoningMagic, "ninjutsu" => Skill.Ninjutsu,
            "blue" => Skill.BlueMagic, "geomancy" => Skill.Geomancy, "handbell" => Skill.Handbell,
            _ => (Skill)(-1),
        };
        return (int)skill >= 0;
    }

    /// <summary>The item "Skill Type" value of a combat weapon ("Great Axe").</summary>
    internal static bool TryFromSkillType(string? type, out Skill skill)
    {
        skill = (Skill)(-1);
        if (type is null) return false;
        if (!TryFromCapName(type, out skill)) return false;
        return skill <= Skill.Throwing;
    }

    /// <summary>The item key for a skill bonus ("Great Axe Skill"), or null when gear never carries it.</summary>
    internal static GearKey? GearKeyOf(Skill skill) => skill switch
    {
        Skill.HandToHand => GearKey.HandToHandSkill, Skill.Dagger => GearKey.DaggerSkill, Skill.Sword => GearKey.SwordSkill,
        Skill.GreatSword => GearKey.GreatSwordSkill, Skill.Axe => GearKey.AxeSkill, Skill.GreatAxe => GearKey.GreatAxeSkill,
        Skill.Scythe => GearKey.ScytheSkill, Skill.Polearm => GearKey.PolearmSkill, Skill.Katana => GearKey.KatanaSkill,
        Skill.GreatKatana => GearKey.GreatKatanaSkill, Skill.Club => GearKey.ClubSkill, Skill.Staff => GearKey.StaffSkill,
        Skill.Archery => GearKey.ArcherySkill, Skill.Marksmanship => GearKey.MarksmanshipSkill, Skill.Throwing => GearKey.ThrowingSkill,
        Skill.Shield => GearKey.ShieldSkill, Skill.Parrying => GearKey.ParryingSkill,
        Skill.DivineMagic => GearKey.DivineMagicSkill, Skill.HealingMagic => GearKey.HealingMagicSkill,
        Skill.EnhancingMagic => GearKey.EnhancingMagicSkill, Skill.EnfeeblingMagic => GearKey.EnfeeblingMagicSkill,
        Skill.ElementalMagic => GearKey.ElementalMagicSkill, Skill.DarkMagic => GearKey.DarkMagicSkill,
        Skill.SummoningMagic => GearKey.SummoningMagicSkill, Skill.Ninjutsu => GearKey.NinjutsuSkill,
        Skill.Singing => GearKey.SingingSkill, Skill.StringInstrument => GearKey.StringInstrumentSkill,
        Skill.WindInstrument => GearKey.WindInstrumentSkill, Skill.BlueMagic => GearKey.BlueMagicSkill,
        Skill.Geomancy => GearKey.GeomancySkill,
        _ => null,
    };

    /// <summary>The output stat that reports a skill.</summary>
    internal static Stat StatOf(Skill skill) => skill switch
    {
        Skill.HandToHand => Stat.HandToHandSkill, Skill.Dagger => Stat.DaggerSkill, Skill.Sword => Stat.SwordSkill,
        Skill.GreatSword => Stat.GreatSwordSkill, Skill.Axe => Stat.AxeSkill, Skill.GreatAxe => Stat.GreatAxeSkill,
        Skill.Scythe => Stat.ScytheSkill, Skill.Polearm => Stat.PolearmSkill, Skill.Katana => Stat.KatanaSkill,
        Skill.GreatKatana => Stat.GreatKatanaSkill, Skill.Club => Stat.ClubSkill, Skill.Staff => Stat.StaffSkill,
        Skill.Archery => Stat.ArcherySkill, Skill.Marksmanship => Stat.MarksmanshipSkill, Skill.Throwing => Stat.ThrowingSkill,
        Skill.Shield => Stat.ShieldSkill, Skill.Parrying => Stat.ParryingSkill, Skill.Evasion => Stat.EvasionSkill,
        Skill.Guard => Stat.GuardSkill,
        Skill.DivineMagic => Stat.DivineMagicSkill, Skill.HealingMagic => Stat.HealingMagicSkill,
        Skill.EnhancingMagic => Stat.EnhancingMagicSkill, Skill.EnfeeblingMagic => Stat.EnfeeblingMagicSkill,
        Skill.ElementalMagic => Stat.ElementalMagicSkill, Skill.DarkMagic => Stat.DarkMagicSkill,
        Skill.SummoningMagic => Stat.SummoningMagicSkill, Skill.Ninjutsu => Stat.NinjutsuSkill, Skill.Singing => Stat.SingingSkill,
        Skill.StringInstrument => Stat.StringInstrumentSkill, Skill.WindInstrument => Stat.WindInstrumentSkill,
        Skill.BlueMagic => Stat.BlueMagicSkill, Skill.Geomancy => Stat.GeomancySkill, Skill.Handbell => Stat.HandbellSkill,
        _ => throw new ArgumentOutOfRangeException(nameof(skill)),
    };
}
