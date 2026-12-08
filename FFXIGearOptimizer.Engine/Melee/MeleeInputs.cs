using FFXIGearOptimizer.Engine.Buffs;
using FFXIGearOptimizer.Engine.ItemEffects;

namespace FFXIGearOptimizer.Engine.Melee;

/// <summary>
/// Spec 06 §6.4 test seam: every input of §2.1–§2.3 as plain values. OA tables are indexed by the attack count
/// (index 2…8 = OA2…OA8 in percent; indexes 0 and 1 are ignored).
/// </summary>
internal sealed record MeleeInputs
{
    internal static readonly double[] NoOA = new double[9];
    private static readonly string[] OaKeys = ["", "", "OA2", "OA3", "OA4", "OA5", "OA6", "OA7", "OA8"];

    // S30 Category:Shurikens (rev 613419): the 17 member names.
    private static readonly HashSet<string> Shurikens = new(StringComparer.Ordinal)
    {
        "Juji Shuriken", "Manji Shuriken", "Fuma Shuriken", "Nokizaru Shuriken", "Koga Shuriken", "Iga Shuriken",
        "Date Shuriken", "Hachiya Shuriken", "Happo Shuriken", "Happo Shuriken +1", "Roppo Shuriken", "Roppo Shuriken +1",
        "Sasuke Shuriken", "Sasuke Shuriken +1", "Seki Shuriken", "Suppa Shuriken", "Togakushi Shuriken",
    };

    // ---- Weapons (§2.2)
    public MeleeWeaponClass WeaponClass { get; init; }
    public bool DualWielding { get; init; }
    /// <summary>Hand-to-hand only: 1 or 2.</summary>
    public int Fists { get; init; }
    public double MainDamage { get; init; }
    public double MainDelay { get; init; }
    public double[] MainOA { get; init; } = NoOA;
    public double SubDamage { get; init; }
    public double SubDelay { get; init; }
    public double[] SubOA { get; init; } = NoOA;
    /// <summary>Ammo is a shuriken (S30).</summary>
    public bool HasShuriken { get; init; }
    public double ShurikenDamage { get; init; }
    public double ShurikenDelay { get; init; }

    // ---- Job and buffs (§2.2, §2.3)
    public Job MainJob { get; init; }
    /// <summary><see cref="BuffEffects.HassoRequiresTwoHanded"/>: Hasso is selected.</summary>
    public bool HassoActive { get; init; }
    /// <summary><see cref="BuffEffects.MeleeDelayReductionPct"/> (Blitzer's Roll), percent.</summary>
    public int BlitzerPct { get; init; }
    public bool AllMeleeHitsCritical { get; init; }

    // ---- Stats (§2.1, §2.4)
    public int Str { get; init; }
    public int Dex { get; init; }
    public int Agi { get; init; }
    public int Accuracy { get; init; }
    public int AccuracyOffHand { get; init; }
    public double Attack { get; init; }
    public double AttackOffHand { get; init; }
    public int RangedAccuracy { get; init; }
    public double RangedAttack { get; init; }
    public int MainHandSkill { get; init; }
    public int HandToHandSkill { get; init; }
    public double HasteTotal { get; init; }
    public double DualWield { get; init; }
    public double StoreTP { get; init; }
    public double DoubleAttack { get; init; }
    public double TripleAttack { get; init; }
    public double QuadAttack { get; init; }
    public double CritRate { get; init; }
    public double CritRateOffHand { get; init; }
    public double CritDamage { get; init; }
    public double Pdl { get; init; }
    public double DamageLimitTrait { get; init; }
    public double Zanshin { get; init; }
    public double KickAttacks { get; init; }
    public double Daken { get; init; }
    public double MartialArts { get; init; }
    public double KickAttacksDamage { get; init; }

    // ---- Spec 07 item effects (X5); the defaults are "no effect".
    /// <summary>Hand-to-hand second fist's OA table when it differs from <see cref="MainOA"/> (Mythic Lv3 self / Offhand Only); null = MainOA.</summary>
    public double[]? SecondFistOA { get; init; }
    /// <summary>Expected damage factor of the first main-hand swing of the round (Relic first swing, Verethragna aftermath).</summary>
    public double MainFirstSwingFactor { get; init; } = 1;
    /// <summary>Expected damage factor of every hit of the Main weapon (Empyrean aftermath): main hand, its Zanshin, a second fist.</summary>
    public double MainAllHitsFactor { get; init; } = 1;
    /// <summary>Expected damage factor of every hit of the Sub weapon.</summary>
    public double OffAllHitsFactor { get; init; } = 1;
    /// <summary>Hachimonji (spec 07 §3.10): Store TP becomes multi-attack; multi-attack hits gain TP without Store TP.</summary>
    public StoreTpToMultiAttackEffect? StoreTpMultiAttack { get; init; }
    /// <summary>Store TP added on critical hits only (Karambit).</summary>
    public double CritHitStoreTP { get; init; }

    /// <summary>Spec 07 §7.2 / X5: a copy with the round's item effects (occasional attacks and damage, Hachimonji, Karambit).</summary>
    internal MeleeInputs WithItemEffects(ItemEffectTotals t)
    {
        ArgumentNullException.ThrowIfNull(t);
        bool h2h = WeaponClass == MeleeWeaponClass.HandToHand;
        var rawMain = MainOA;
        var x = this with
        {
            MainOA = AddOa(rawMain, t.MainHandOccasionalAttacks),
            SubOA = DualWielding ? AddOa(SubOA, t.OffHandOccasionalAttacks) : SubOA,
            SecondFistOA = h2h && (t.MainHandOccasionalAttacks is not null || t.OffHandOccasionalAttacks is not null)
                ? AddOa(rawMain, t.OffHandOccasionalAttacks) : SecondFistOA,
            StoreTpMultiAttack = t.StoreTpMultiAttack ?? StoreTpMultiAttack,
            CritHitStoreTP = CritHitStoreTP + (double)t.StoreTpOnCriticalHits,
        };
        double first = x.MainFirstSwingFactor, mainAll = x.MainAllHitsFactor, offAll = x.OffAllHitsFactor;
        foreach (var od in t.OccasionalDamage)
        {
            double extra = (double)od.ExpectedFactor - 1;
            switch (od.Hits, od.Slot)
            {
                case (OccasionalDamageHits.FirstMainHandSwing or OccasionalDamageHits.FirstHitOfWeaponMainHand, GearSlot.Main): first += extra; break;
                case (OccasionalDamageHits.AllHitsOfWeapon, GearSlot.Main): mainAll += extra; break;
                case (OccasionalDamageHits.AllHitsOfWeapon, GearSlot.Sub): offAll += extra; break;
                // Ranged shots: not part of a melee round (spec 06 scope).
            }
        }
        return x with { MainFirstSwingFactor = first, MainAllHitsFactor = mainAll, OffAllHitsFactor = offAll };
    }

    private static double[] AddOa(double[] table, OccasionalAttacks? extra)
    {
        if (extra is null || extra.Distribution.Count == 0) return table;
        var oa = (double[])table.Clone();
        foreach (var (n, pct) in extra.Distribution)
            if (n is >= 2 and <= 8) oa[n] += (double)pct;
        return oa;
    }

    /// <summary>Builds the seam from spec 01's stat sheet, the loadout and the buff effects that produced the sheet.</summary>
    internal static MeleeInputs From(PlayerStats player, MeleeLoadout loadout, BuffEffects buffs)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(loadout);
        ArgumentNullException.ThrowIfNull(buffs);

        var main = loadout.Main;
        var cls = ClassOf(main);
        bool h2h = cls == MeleeWeaponClass.HandToHand;
        // §2.1: DelayOffHand > 0 is the dual-wield signal.
        bool dw = !h2h && player[Stat.DelayOffHand] > 0;
        var sub = dw ? loadout.Sub ?? throw new ArgumentException("DelayOffHand > 0 (dual wield) but the Sub slot is empty.", nameof(loadout)) : null;
        var ammo = loadout.Ammo;
        bool shuriken = ammo is not null && Shurikens.Contains(ammo.Name);

        return new MeleeInputs
        {
            WeaponClass = cls,
            DualWielding = dw,
            Fists = h2h ? (player[Stat.HandToHandSkill] > 0 ? 2 : 1) : 0, // [M17]
            MainDamage = main?.Damage ?? 0,
            MainDelay = main?.Delay ?? 0,
            MainOA = main is null ? NoOA : OaOf(main),
            SubDamage = sub?.Damage ?? 0,
            SubDelay = sub?.Delay ?? 0,
            SubOA = sub is null ? NoOA : OaOf(sub),
            HasShuriken = shuriken,
            ShurikenDamage = shuriken ? ammo!.Damage : 0,
            ShurikenDelay = shuriken ? ammo!.Delay : 0,
            MainJob = loadout.MainJob,
            HassoActive = buffs.HassoRequiresTwoHanded,
            BlitzerPct = buffs.MeleeDelayReductionPct,
            AllMeleeHitsCritical = buffs.AllMeleeHitsCritical,
            Str = I(player[Stat.STR]),
            Dex = I(player[Stat.DEX]),
            Agi = I(player[Stat.AGI]),
            Accuracy = I(player[Stat.Accuracy]),
            AccuracyOffHand = I(player[Stat.AccuracyOffHand]),
            Attack = player[Stat.Attack],
            AttackOffHand = player[Stat.AttackOffHand],
            RangedAccuracy = I(player[Stat.RangedAccuracy]),
            RangedAttack = player[Stat.RangedAttack],
            MainHandSkill = I(player[Stat.MainHandSkill]),
            HandToHandSkill = I(player[Stat.HandToHandSkill]),
            HasteTotal = player[Stat.HasteTotal],
            DualWield = player[Stat.DualWield],
            StoreTP = player[Stat.StoreTP],
            DoubleAttack = player[Stat.DoubleAttack],
            TripleAttack = player[Stat.TripleAttack],
            QuadAttack = player[Stat.QuadAttack],
            CritRate = player[Stat.CritRate],
            CritRateOffHand = player[Stat.CritRateOffHand],
            CritDamage = player[Stat.CritDamage],
            Pdl = player[Stat.PDL],
            DamageLimitTrait = player[Stat.DamageLimitTrait],
            Zanshin = player[Stat.Zanshin],
            KickAttacks = player[Stat.KickAttacks],
            Daken = player[Stat.Daken],
            MartialArts = player[Stat.MartialArts],
            KickAttacksDamage = player[Stat.KickAttacksDamage],
        };
    }

    /// <summary>§2.2 weapon class from Main's skill type; an empty Main is hand-to-hand.</summary>
    internal static MeleeWeaponClass ClassOf(Item? main)
    {
        if (main is null) return MeleeWeaponClass.HandToHand;
        return main.WeaponSkill switch
        {
            Skill.HandToHand => MeleeWeaponClass.HandToHand,
            Skill.Dagger or Skill.Sword or Skill.Axe or Skill.Club or Skill.Katana => MeleeWeaponClass.OneHanded,
            Skill.GreatKatana => MeleeWeaponClass.GreatKatana,
            Skill.GreatSword or Skill.GreatAxe or Skill.Polearm or Skill.Staff => MeleeWeaponClass.TwoHanded,
            Skill.Scythe => MeleeWeaponClass.Scythe,
            _ => throw new ArgumentException($"Main '{main.Name2}' has no melee Skill Type ('{main.SkillType}').", nameof(main)),
        };
    }

    private static double[] OaOf(Item item)
    {
        double[]? oa = null;
        for (int k = 2; k <= 8; k++)
        {
            double v = item.GetStat(OaKeys[k]);
            if (v == 0) continue;
            oa ??= new double[9];
            oa[k] = v;
        }
        return oa ?? NoOA;
    }

    /// <summary>Spec 01 outputs are whole numbers stored as double; round to the nearest to absorb binary noise.</summary>
    private static int I(double v) => (int)Math.Round(v, MidpointRounding.AwayFromZero);
}
