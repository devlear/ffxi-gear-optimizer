using FFXIGearOptimizer.Engine.Buffs;
using FFXIGearOptimizer.Engine.ItemEffects;
using FFXIGearOptimizer.Engine.WeaponSkills;

namespace FFXIGearOptimizer.Engine.Spells;

/// <summary>
/// The caster as a damage spell sees it (spec 08 §5.1). Build it with <see cref="From"/> or give the values directly.
/// </summary>
/// <param name="AffinityPercent">Elemental affinity % per element; a missing key means 0.</param>
/// <param name="ObiElements">Elements whose day/weather procs are forced by the Waist item.</param>
/// <param name="MagicCritRateII">% chance of Magic Critical Hit II, 0…100.</param>
/// <param name="GunDamage">Ranged item DMG when its Type is "Gun", else null.</param>
/// <param name="BulletDamage">Ammo item DMG when its Type is "Bullet", else null.</param>
/// <param name="NinMain">Main job is NIN (ninjutsu skill potency, spec 08 §3.4).</param>
public sealed record SpellCaster(int Int, int Agi, int MagicAttackBonus, int MagicAccuracy, int MagicAccuracySkill,
    int MagicDamage, int MagicBurstDamage, int ElementalMagicSkill, int DarkMagicSkill, int NinjutsuSkill,
    IReadOnlyDictionary<Element, int> AffinityPercent, IReadOnlySet<Element> ObiElements, bool TwilightCape, int MagicCritRateII,
    int MagicBurstAccuracy, int EbullienceBonus, int KlimaformDamagePercent, int FutaeBonus, int NinjutsuMagicAttack,
    int NinjutsuDamagePercent, int QuickDrawDamage, int QuickDrawDamagePercent, int QuickDrawMagicAccuracy,
    int? GunDamage, int? BulletDamage, bool NinMain)
{
    /// <summary>Erratum S7 (spec 01 E15): BLM Group 2 merit magic accuracy for Nuke, Ja, Helix and Impact (25 capped). Default 0.</summary>
    public int ElementalMagicAccuracyMerit { get; init; }

    /// <summary>Erratum S8 (spec 01 E16): NIN Group 2 merit magic accuracy for ninjutsu (25 capped). Default 0.</summary>
    public int NinjutsuMagicAccuracyMerit { get; init; }

    /// <summary>Erratum S8 (spec 01 E17): "Elemental Ninjutsu Effect" job point magic damage added to ninjutsu D (40 capped). Default 0.</summary>
    public int NinjutsuMagicDamageJp { get; init; }

    /// <summary>
    /// Spec 08 §5.1: from a computed stat sheet, the gear it was computed with and the build.
    /// <para>
    /// Item effects (erratum S4). A spell cast has no context of its own in spec 07: the caller resolves the totals in the
    /// <see cref="EffectContext"/> it chooses (typically <see cref="EffectContext.Default"/> with the current weather and target
    /// distance), passes them here, and computes <paramref name="stats"/> with the same totals.
    /// </para>
    /// <list type="bullet">
    /// <item><c>null</c>: no spec 07 totals. Obis and Twilight Cape are recognised by item name, and Orpheus's Sash's raw
    /// <c>Elemental Bonus</c> key is counted as it is in the export.</item>
    /// <item><see cref="ItemEffectTotals.None"/>: no item effects at all. No obi, no Twilight Cape, and the raw keys spec 07 replaces
    /// (Orpheus's <c>Elemental Bonus</c>) are skipped when the catalog is loaded.</item>
    /// <item>Other totals: obis (<see cref="ItemEffectTotals.ForcedDayWeatherElements"/>), Twilight Cape
    /// (<see cref="ItemEffectTotals.DayWeatherBonusPercent"/>) and Orpheus's affinity (<see cref="ItemEffectTotals.AffinityPercent"/>)
    /// come from the totals, in place of the raw keys they replace (as for spec 05's <c>WsCaster</c>).</item>
    /// </list>
    /// <para>
    /// The other fields come from <paramref name="stats"/> (spec 01) and from raw gear keys summed over spec 01's counted slots
    /// (<c>Magic Burst Accuracy</c>, <c>Ebullience Bonus</c>, <c>Klimaform Damage%</c>, <c>Futae Bonus</c>,
    /// <c>Ninjutsu Damage%</c>, <c>Quick Draw Damage</c>, <c>Quick Draw Damage%</c>, <c>Quick Draw Magic Accuracy</c>). The gun and bullet
    /// DMG come from the Ranged item (Type "Gun") and the Ammo item (Type "Bullet"), and <c>NinMain</c> from the build's main job.
    /// </para>
    /// </summary>
    /// <param name="itemEffects">Spec 07 totals resolved by the caller, <see cref="ItemEffectTotals.None"/>, or null (see above).</param>
    /// <exception cref="InvalidOperationException">The totals are not <see cref="ItemEffectTotals.None"/> and
    /// <c>gear.Data.ItemEffects</c> is null (spec 07 erratum I6).</exception>
    public static SpellCaster From(PlayerStats stats, GearSet gear, CharacterBuild build, ItemEffectTotals? itemEffects = null)
    {
        ArgumentNullException.ThrowIfNull(stats);
        ArgumentNullException.ThrowIfNull(gear);
        ArgumentNullException.ThrowIfNull(build);
        if (itemEffects is not null && !ReferenceEquals(itemEffects, ItemEffectTotals.None) && gear.Data.ItemEffects is null)
            throw new InvalidOperationException(
                "Item effect totals were given but the gear's GameData has no item effect catalog; raw keys spec 07 replaces would be counted twice (spec 07 erratum I6).");

        bool subCounts = CountedSlots.SubCounts(gear[GearSlot.Main], gear[GearSlot.Sub], stats[Stat.DualWield] > 0);
        var (affinity, obi, twilight, mcrit) = WsCaster.ElementalGear(gear, subCounts, itemEffects);

        int mbAcc = 0, ebullience = 0, klimaform = 0, futae = 0, ninDmg = 0, qd = 0, qdPct = 0, qdMacc = 0;
        for (int s = 0; s < GearSet.SlotCount; s++)
        {
            var slot = (GearSlot)s;
            var item = gear[slot];
            if (item is null || (slot == GearSlot.Sub && !subCounts)) continue;
            mbAcc += I(item.GetStat("Magic Burst Accuracy"));
            ebullience += I(item.GetStat("Ebullience Bonus"));
            klimaform += I(item.GetStat("Klimaform Damage%"));
            futae += I(item.GetStat("Futae Bonus"));
            ninDmg += I(item.GetStat("Ninjutsu Damage%"));
            qd += I(item.GetStat("Quick Draw Damage"));
            qdPct += I(item.GetStat("Quick Draw Damage%"));
            qdMacc += I(item.GetStat("Quick Draw Magic Accuracy"));
        }

        var ranged = gear[GearSlot.Ranged];
        var ammo = gear[GearSlot.Ammo];
        int? gun = ranged is not null && ranged.Type == "Gun" ? I(ranged.Damage) : null;
        int? bullet = ammo is not null && ammo.Type == "Bullet" ? I(ammo.Damage) : null;

        return new SpellCaster(
            Int: I(stats[Stat.INT]),
            Agi: I(stats[Stat.AGI]),
            MagicAttackBonus: I(stats[Stat.MagicAttackBonus]),
            MagicAccuracy: I(stats[Stat.MagicAccuracy]),
            MagicAccuracySkill: I(stats[Stat.MagicAccuracySkill]),
            MagicDamage: I(stats[Stat.MagicDamage]),
            MagicBurstDamage: I(stats[Stat.MagicBurstDamage]),
            ElementalMagicSkill: I(stats[Stat.ElementalMagicSkill]),
            DarkMagicSkill: I(stats[Stat.DarkMagicSkill]),
            NinjutsuSkill: I(stats[Stat.NinjutsuSkill]),
            AffinityPercent: affinity,
            ObiElements: obi,
            TwilightCape: twilight,
            MagicCritRateII: mcrit,
            MagicBurstAccuracy: mbAcc,
            EbullienceBonus: ebullience,
            KlimaformDamagePercent: klimaform,
            FutaeBonus: futae,
            // Erratum S8: spec 01's NinjutsuMagicAttack is G[Ninjutsu Magic Attack] (same counted slots) plus the NIN merit.
            NinjutsuMagicAttack: I(stats[Stat.NinjutsuMagicAttack]),
            NinjutsuDamagePercent: ninDmg,
            QuickDrawDamage: qd,
            QuickDrawDamagePercent: qdPct,
            QuickDrawMagicAccuracy: qdMacc,
            GunDamage: gun,
            BulletDamage: bullet,
            NinMain: build.MainJob == Job.Nin)
        {
            ElementalMagicAccuracyMerit = I(stats[Stat.ElementalMagicAccuracyMerit]),
            NinjutsuMagicAccuracyMerit = I(stats[Stat.NinjutsuMagicAccuracyMerit]),
            NinjutsuMagicDamageJp = I(stats[Stat.NinjutsuMagicDamageJp]),
        };
    }

    /// <summary>Affinity % for one element (missing key = 0).</summary>
    internal int Affinity(Element element) => AffinityPercent.TryGetValue(element, out var v) ? v : 0;

    /// <summary>Spec 01 outputs are whole numbers stored as double; round to the nearest to absorb binary noise.</summary>
    private static int I(double v) => (int)Math.Round(v, MidpointRounding.AwayFromZero);
}

/// <summary>Battle conditions for one cast (spec 08 §5.2). Every field has its default in <see cref="None"/>.</summary>
public sealed record SpellConditions
{
    public static SpellConditions None { get; } = new();

    /// <summary>The current day's element; null = ignore the day.</summary>
    public Element? Day { get; init; }
    /// <summary>Area weather; null = no elemental weather.</summary>
    public WeatherCondition? Weather { get; init; }
    /// <summary>A SCH storm on the caster: single weather of its element, replaces <see cref="Weather"/> (§3.8).</summary>
    public Element? Storm { get; init; }
    /// <summary>Enemy resistance rank % for the spell's element (during a burst: after the skillchain lowered it, [A4]).</summary>
    public int ResistanceRankPercent { get; init; } = 100;
    /// <summary>Number of weapon skills in the skillchain being burst (≥ 2); null = no magic burst.</summary>
    public int? MagicBurstSteps { get; init; }
    /// <summary>Targets hit by an area spell (≥ 1); used only by the -ja spells (§3.9).</summary>
    public int Targets { get; init; } = 1;
    /// <summary>Ebullience is active (Black Magic families).</summary>
    public bool Ebullience { get; init; }
    /// <summary>Ebullience job-point magic damage, 0–40.</summary>
    public int EbullienceMagicDamage { get; init; }
    /// <summary>Klimaform is active (Black Magic families, matching weather).</summary>
    public bool Klimaform { get; init; }
    /// <summary>Futae is active (ninjutsu only).</summary>
    public bool Futae { get; init; }
    /// <summary>Futae job-point magic damage, ≥ 0.</summary>
    public int FutaeMagicDamage { get; init; }
    /// <summary>Innin's ninjutsu damage bonus %, 0 or 10–30 (ninjutsu only).</summary>
    public int InninPercent { get; init; }
    /// <summary>Element boosted by Cumulative Magic; null = none.</summary>
    public Element? CumulativeElement { get; init; }
    /// <summary>Cumulative Magic bonus %, 0–25 in steps of 5.</summary>
    public int CumulativeMagicPercent { get; init; }
    /// <summary>Helix merits, 0–5 (+2% each).</summary>
    public int HelixMerits { get; init; }
    /// <summary>Dark Arts' helix base-damage bonus, ≥ 0 ([A12], [C3]).</summary>
    public int HelixBaseDamageBonus { get; init; }
    /// <summary>Quick Draw Effect job points, 0–40.</summary>
    public int QuickDrawJobPointDamage { get; init; }
    /// <summary>Extra magic attack bonus added in the MAB/MDB step.</summary>
    public int ExtraMagicAttackBonus { get; init; }
    /// <summary>Extra magic accuracy.</summary>
    public int ExtraMagicAccuracy { get; init; }
    /// <summary>Extra magic damage added to D.</summary>
    public int ExtraMagicDamage { get; init; }
    /// <summary>Extra affinity % (e.g. ninjutsu Group 1 merits, [A24]).</summary>
    public int ExtraAffinityPercent { get; init; }
    /// <summary>Other potency multiplier %, 0–1000.</summary>
    public int ExtraPotencyPercent { get; init; }
}
