namespace FFXIGearOptimizer.Engine;

/// <summary>Internal index of every summed gear stat key (spec 01 §2.4). Item and set stats are precompiled into these.</summary>
internal enum GearKey
{
    STR, DEX, VIT, AGI, INT, MND, CHR,
    HP, MP, HPPercent, MPPercent,
    Accuracy, Attack, RangedAccuracy, RangedAttack, Evasion, Defense,
    MagicAccuracy, MagicAttack, MagicDefense, MagicEvasion, MagicDamage,
    GearHaste, DualWield, MartialArts,
    DA, TA, QA, CritRate, CritDamage, StoreTP, WeaponSkillDamage, TPBonus, PDL,
    DT, PDT, MDT, BDT, PDT2, MDT2,
    SubtleBlow, SubtleBlowII, Enmity, FastCast, SkillchainBonus, MagicBurstDamage, MagicBurstDamageII,
    // Skills (the first block is the combat weapon skills in Skill order)
    HandToHandSkill, DaggerSkill, SwordSkill, GreatSwordSkill, AxeSkill, GreatAxeSkill, ScytheSkill, PolearmSkill,
    KatanaSkill, GreatKatanaSkill, ClubSkill, StaffSkill, ArcherySkill, MarksmanshipSkill, ThrowingSkill,
    ShieldSkill, ParryingSkill,
    DivineMagicSkill, HealingMagicSkill, EnhancingMagicSkill, EnfeeblingMagicSkill, ElementalMagicSkill, DarkMagicSkill,
    SummoningMagicSkill, NinjutsuSkill, SingingSkill, StringInstrumentSkill, WindInstrumentSkill, BlueMagicSkill, GeomancySkill,
    MagicAccuracySkill,
    // Pass-through
    WeaponSkillAccuracy, Zanshin, Daken, KickAttacks, Counter, ConserveMP, ConserveTP, DoubleShot, TripleShot, TrueShot,
    Snapshot, RapidShot, Barrage, Recycle, Regain, Refresh, Regen, FUA, DoubleDamage, DADamage, TADamage,
    OA2, OA3, OA4, OA5, OA6, OA7, OA8, Fencer, CurePotency, CurePotencyII, SIRD,
    // Spec 06 §2.4
    KickAttacksDamage,
    // Spec 01 erratum E16 (spec 08 §5.1 raw key)
    NinjutsuMagicAttack,
}

internal static class GearKeys
{
    public static readonly int Count = Enum.GetValues<GearKey>().Length;

    public static bool IsSkill(GearKey key) => key >= GearKey.HandToHandSkill && key <= GearKey.MagicAccuracySkill;

    /// <summary>Item-file key → gear key. Keys not listed are ignored by spec 01 (but stay in <see cref="Item.Raw"/>).</summary>
    public static readonly IReadOnlyDictionary<string, GearKey> ByName = new Dictionary<string, GearKey>(StringComparer.Ordinal)
    {
        ["STR"] = GearKey.STR, ["DEX"] = GearKey.DEX, ["VIT"] = GearKey.VIT, ["AGI"] = GearKey.AGI,
        ["INT"] = GearKey.INT, ["MND"] = GearKey.MND, ["CHR"] = GearKey.CHR,
        ["HP"] = GearKey.HP, ["MP"] = GearKey.MP, ["HP%"] = GearKey.HPPercent, ["MP%"] = GearKey.MPPercent,
        ["Accuracy"] = GearKey.Accuracy, ["Attack"] = GearKey.Attack,
        ["Ranged Accuracy"] = GearKey.RangedAccuracy, ["Ranged Attack"] = GearKey.RangedAttack,
        ["Evasion"] = GearKey.Evasion, ["Defense"] = GearKey.Defense,
        ["Magic Accuracy"] = GearKey.MagicAccuracy, ["Magic Attack"] = GearKey.MagicAttack,
        ["Magic Defense"] = GearKey.MagicDefense, ["Magic Evasion"] = GearKey.MagicEvasion, ["Magic Damage"] = GearKey.MagicDamage,
        ["Gear Haste"] = GearKey.GearHaste, ["Dual Wield"] = GearKey.DualWield, ["Martial Arts"] = GearKey.MartialArts,
        ["DA"] = GearKey.DA, ["TA"] = GearKey.TA, ["QA"] = GearKey.QA,
        ["Crit Rate"] = GearKey.CritRate, ["Crit Damage"] = GearKey.CritDamage, ["Store TP"] = GearKey.StoreTP,
        ["Weapon Skill Damage"] = GearKey.WeaponSkillDamage, ["TP Bonus"] = GearKey.TPBonus, ["PDL"] = GearKey.PDL,
        ["DT"] = GearKey.DT, ["PDT"] = GearKey.PDT, ["MDT"] = GearKey.MDT, ["BDT"] = GearKey.BDT,
        ["PDT2"] = GearKey.PDT2, ["MDT2"] = GearKey.MDT2,
        ["Subtle Blow"] = GearKey.SubtleBlow, ["Subtle Blow II"] = GearKey.SubtleBlowII, ["Enmity"] = GearKey.Enmity,
        ["Fast Cast"] = GearKey.FastCast, ["Skillchain Bonus"] = GearKey.SkillchainBonus,
        ["Magic Burst Damage"] = GearKey.MagicBurstDamage, ["Magic Burst Damage II"] = GearKey.MagicBurstDamageII,
        ["Hand-to-Hand Skill"] = GearKey.HandToHandSkill, ["Dagger Skill"] = GearKey.DaggerSkill, ["Sword Skill"] = GearKey.SwordSkill,
        ["Great Sword Skill"] = GearKey.GreatSwordSkill, ["Axe Skill"] = GearKey.AxeSkill, ["Great Axe Skill"] = GearKey.GreatAxeSkill,
        ["Scythe Skill"] = GearKey.ScytheSkill, ["Polearm Skill"] = GearKey.PolearmSkill, ["Katana Skill"] = GearKey.KatanaSkill,
        ["Great Katana Skill"] = GearKey.GreatKatanaSkill, ["Club Skill"] = GearKey.ClubSkill, ["Staff Skill"] = GearKey.StaffSkill,
        ["Archery Skill"] = GearKey.ArcherySkill, ["Marksmanship Skill"] = GearKey.MarksmanshipSkill,
        ["Throwing Skill"] = GearKey.ThrowingSkill, ["Shield Skill"] = GearKey.ShieldSkill, ["Parrying Skill"] = GearKey.ParryingSkill,
        ["Divine Magic Skill"] = GearKey.DivineMagicSkill, ["Healing Magic Skill"] = GearKey.HealingMagicSkill,
        ["Enhancing Magic Skill"] = GearKey.EnhancingMagicSkill, ["Enfeebling Magic Skill"] = GearKey.EnfeeblingMagicSkill,
        ["Elemental Magic Skill"] = GearKey.ElementalMagicSkill, ["Dark Magic Skill"] = GearKey.DarkMagicSkill,
        ["Summoning Magic Skill"] = GearKey.SummoningMagicSkill, ["Ninjutsu Skill"] = GearKey.NinjutsuSkill,
        ["Singing Skill"] = GearKey.SingingSkill, ["String Instrument Skill"] = GearKey.StringInstrumentSkill,
        ["Wind Instrument Skill"] = GearKey.WindInstrumentSkill, ["Blue Magic Skill"] = GearKey.BlueMagicSkill,
        ["Geomancy Skill"] = GearKey.GeomancySkill, ["Magic Accuracy Skill"] = GearKey.MagicAccuracySkill,
        ["Weapon Skill Accuracy"] = GearKey.WeaponSkillAccuracy, ["Zanshin"] = GearKey.Zanshin, ["Daken"] = GearKey.Daken,
        ["Kick Attacks"] = GearKey.KickAttacks, ["Counter"] = GearKey.Counter, ["Conserve MP"] = GearKey.ConserveMP,
        ["Conserve TP"] = GearKey.ConserveTP, ["Double Shot"] = GearKey.DoubleShot, ["Triple Shot"] = GearKey.TripleShot,
        ["True Shot"] = GearKey.TrueShot, ["Snapshot"] = GearKey.Snapshot, ["Rapid Shot"] = GearKey.RapidShot,
        ["Barrage"] = GearKey.Barrage, ["Recycle"] = GearKey.Recycle, ["Regain"] = GearKey.Regain, ["Refresh"] = GearKey.Refresh,
        ["Regen"] = GearKey.Regen, ["FUA"] = GearKey.FUA, ["Double Damage%"] = GearKey.DoubleDamage,
        ["DA Damage%"] = GearKey.DADamage, ["TA Damage%"] = GearKey.TADamage,
        ["OA2"] = GearKey.OA2, ["OA3"] = GearKey.OA3, ["OA4"] = GearKey.OA4, ["OA5"] = GearKey.OA5,
        ["OA6"] = GearKey.OA6, ["OA7"] = GearKey.OA7, ["OA8"] = GearKey.OA8, ["Fencer"] = GearKey.Fencer,
        ["Cure Potency"] = GearKey.CurePotency, ["Cure Potency II"] = GearKey.CurePotencyII, ["SIRD"] = GearKey.SIRD,
        ["Kick Attacks DMG"] = GearKey.KickAttacksDamage,
        ["Ninjutsu Magic Attack"] = GearKey.NinjutsuMagicAttack,
    };
}

/// <summary>A precompiled sparse stat vector: only the non-zero gear keys.</summary>
internal readonly struct StatVector
{
    public static readonly StatVector Empty = new([], []);

    public readonly GearKey[] Keys;
    public readonly double[] Values;

    public StatVector(GearKey[] keys, double[] values) { Keys = keys; Values = values; }

    public double Get(GearKey key)
    {
        for (int i = 0; i < Keys.Length; i++) if (Keys[i] == key) return Values[i];
        return 0;
    }

    public static StatVector From(IEnumerable<KeyValuePair<string, double>> stats)
    {
        var sum = new SortedDictionary<GearKey, double>();
        foreach (var (name, value) in stats)
        {
            if (!GearKeys.ByName.TryGetValue(name, out var key) || value == 0) continue;
            sum[key] = (sum.TryGetValue(key, out var v) ? v : 0) + value;
        }
        return new StatVector(sum.Keys.ToArray(), sum.Values.ToArray());
    }
}
