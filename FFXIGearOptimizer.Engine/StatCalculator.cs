using FFXIGearOptimizer.Engine.Buffs;
using FFXIGearOptimizer.Engine.ItemEffects;

namespace FFXIGearOptimizer.Engine;

/// <summary>Spec 01: a level-99 player's total stats from build, gear and buffs.</summary>
public static class StatCalculator
{
    private static readonly int N = PlayerStats.Count;

    // Skill → its gear key index, or −1 (Evasion, Guard, Handbell have no gear key).
    private static readonly int[] SkillGearKey = Enum.GetValues<Skill>()
        .Select(s => SkillInfo.GearKeyOf(s) is { } k ? (int)k : -1).ToArray();

    private static readonly Stat[] SkillStat = Enum.GetValues<Skill>().Select(SkillInfo.StatOf).ToArray();

    // Attribute order STR…CHR, explicit (review M4).
    private static readonly BuffStat[] AttributeBuff =
        [BuffStat.STR, BuffStat.DEX, BuffStat.VIT, BuffStat.AGI, BuffStat.INT, BuffStat.MND, BuffStat.CHR];
    private static readonly Stat[] AttributeStat = [Stat.STR, Stat.DEX, Stat.VIT, Stat.AGI, Stat.INT, Stat.MND, Stat.CHR];

    private enum Role { Other, MainWeapon, SubWeapon, Ranged, Ammo }

    /// <summary>Computes the stat sheet. Allocates only the returned <see cref="PlayerStats"/>.</summary>
    public static PlayerStats Compute(CharacterBuild build, GearSet gear, BuffSelection buffs)
    {
        ArgumentNullException.ThrowIfNull(buffs);
        ArgumentNullException.ThrowIfNull(gear);
        if (buffs.IsEmpty) return Compute(build, gear, BuffEffects.None);
        var resolver = gear.Data.Resolver
            ?? throw new InvalidOperationException("GameData was loaded without buffs.json; only BuffSelection.None can be computed.");
        return Compute(build, gear, resolver.Resolve(buffs));
    }

    /// <summary>
    /// Spec 07 §7.2: computes the stat sheet with the <see cref="ItemEffectTotals.Stats"/> of resolved item effects added in
    /// spec 02 order (flat stats at §5 step 3, AttackPct/RangedAttackPct in ΣPct at step 4, rates at step 6, JobAbilityHaste
    /// in 1024ths before its cap). Resolve the totals for the situation being computed (a WS or a melee round): their
    /// phase filter decides which stats apply. <see cref="ItemEffectTotals.None"/> gives the same sheet as
    /// <see cref="Compute(CharacterBuild, GearSet, BuffSelection)"/>.
    /// </summary>
    public static PlayerStats Compute(CharacterBuild build, GearSet gear, BuffSelection buffs, ItemEffectTotals itemEffects)
    {
        ArgumentNullException.ThrowIfNull(buffs);
        ArgumentNullException.ThrowIfNull(gear);
        ArgumentNullException.ThrowIfNull(itemEffects);
        if (buffs.IsEmpty) return Compute(build, gear, BuffEffects.None, itemEffects);
        var resolver = gear.Data.Resolver
            ?? throw new InvalidOperationException("GameData was loaded without buffs.json; only BuffSelection.None can be computed.");
        return Compute(build, gear, resolver.Resolve(buffs), itemEffects);
    }

    /// <summary>Test seam (spec 01 §7): compute with resolved buff effects.</summary>
    internal static PlayerStats Compute(CharacterBuild build, GearSet gear, BuffEffects effects) => Compute(build, gear, effects, null);

    /// <summary>Test seam: resolved buff effects plus spec 07 item-effect stats (null = none).</summary>
    internal static PlayerStats Compute(CharacterBuild build, GearSet gear, BuffEffects effects, ItemEffectTotals? itemEffects)
    {
        ArgumentNullException.ThrowIfNull(build);
        ArgumentNullException.ThrowIfNull(gear);
        ArgumentNullException.ThrowIfNull(effects);
        ItemStatExtras ix = default;
        if (itemEffects is not null && itemEffects.Stats.Count > 0) effects = Merge(effects, itemEffects, out ix);
        var p = gear.Data.Profile(build);
        var sets = gear.Data.Items.Sets;

        // ---- 1. Which slots count (§5.3), Dual Wield (§5.4).
        var main = gear.Get(GearSlot.Main);
        var sub = gear.Get(GearSlot.Sub);
        var ranged = gear.Get(GearSlot.Ranged);
        var ammo = gear.Get(GearSlot.Ammo);

        // Every weapons.json item has a combat Skill Type (checked at load), so class and type always agree.
        var mainClass = main is null ? WeaponClass.HandToHand : main.WeaponClass;
        var mainType = main is null ? Skill.HandToHand : main.WeaponSkill!.Value;
        bool dwActive = p.Trait[(int)TraitStat.DualWield] > 0;

        bool subCounts = CountedSlots.SubCounts(main, sub, dwActive);
        bool offHandWeapon = subCounts && sub!.IsWeapon;

        // R: the Ranged item; or a throwing Ammo when Ranged is empty (§4.3). Erratum E11: an untyped shuriken throws.
        bool ammoThrows = ammo is not null && (ammo.WeaponSkill == Skill.Throwing || IsUntypedShuriken(ammo));
        Item? r = ranged ?? (ammoThrows ? ammo : null);
        Skill? rangedType = ranged is not null ? ranged.WeaponSkill : ammoThrows ? Skill.Throwing : null;
        int rangedKey = rangedType is { } rt ? SkillGearKey[(int)rt] : -1;

        // ---- 2. Gear sums (§2.4, §5.3) and set bonuses (§2.5).
        Span<double> g = stackalloc double[GearKeys.Count];
        g.Clear();
        double mainHandBonus = 0, offHandBonus = 0, rangedBonus = 0, mainCrit = 0, subCrit = 0;
        Span<int> setCounts = stackalloc int[sets.Count];
        setCounts.Clear();

        for (int slot = 0; slot < GearSet.SlotCount; slot++)
        {
            var item = gear.Get((GearSlot)slot);
            if (item is null) continue;
            Role role;
            int ownKey = -1;
            switch ((GearSlot)slot)
            {
                case GearSlot.Main:
                    role = Role.MainWeapon;
                    ownKey = SkillGearKey[(int)mainType];
                    break;
                case GearSlot.Sub:
                    if (!subCounts) continue; // an ignored item contributes nothing, not even to set counts
                    role = item.IsWeapon ? Role.SubWeapon : Role.Other;
                    if (item.IsWeapon && item.WeaponSkill is { } st) ownKey = SkillGearKey[(int)st];
                    break;
                case GearSlot.Ranged: role = Role.Ranged; ownKey = rangedKey; break;
                case GearSlot.Ammo: role = Role.Ammo; ownKey = rangedKey; break;
                default: role = Role.Other; break;
            }

            Add(g, item.Stats, role, ownKey, ref mainHandBonus, ref offHandBonus, ref rangedBonus, ref mainCrit, ref subCrit);
            if (role == Role.SubWeapon && item.TpBonusAnyHand) g[(int)GearKey.TPBonus] += item.GetStat("TP Bonus");
            if ((GearSlot)slot == GearSlot.Ear2)
                Add(g, item.Ear2Stats, Role.Other, -1, ref mainHandBonus, ref offHandBonus, ref rangedBonus, ref mainCrit, ref subCrit);

            var ids = item.SetIds;
            for (int i = 0; i < ids.Length; i++) setCounts[ids[i]]++;
        }

        int mainBit = 1 << (int)p.Main;
        for (int s = 0; s < setCounts.Length; s++)
        {
            int count = setCounts[s];
            if (count == 0) continue;
            var set = sets[s];
            if ((set.JobMask & mainBit) == 0) continue;
            int best = -1;
            for (int t = 0; t < set.TierCounts.Length; t++)
                if (set.TierCounts[t] <= count) best = t;
            if (best >= 0)
                Add(g, set.TierStats[best], Role.Other, -1, ref mainHandBonus, ref offHandBonus, ref rangedBonus, ref mainCrit, ref subCrit);
        }

        var v = new double[2 * N];
        var T = p.Trait;
        var B = effects;
        // Hasso works only with a two-handed main weapon (spec 02 §2.8): otherwise its share is taken back out.
        var hasso = B.HassoRequiresTwoHanded && mainClass != WeaponClass.TwoHanded ? B.Hasso : default;
        var gift = p.Gift;
        var jp = p.JobPoints;

        // ---- 3. Attributes (§4.1), then spec 02 §5 step 1: flat base-stat buffs.
        for (int a = 0; a < 7; a++) Set(v, AttributeStat[a], p.Attributes[a] + g[(int)GearKey.STR + a] + B.FlatD(AttributeBuff[a]));
        if (hasso.Str != 0) Set(v, Stat.STR, v[(int)Stat.STR] - hasso.Str);
        double STR = v[(int)Stat.STR], DEX = v[(int)Stat.DEX], VIT = v[(int)Stat.VIT], AGI = v[(int)Stat.AGI];

        // ---- 4. Skills (§4.3).
        for (int s = 0; s < SkillInfo.Count; s++)
            Set(v, SkillStat[s], SkillValue(p, g, s));
        double mainHandSkill = SkillValue(p, g, (int)mainType) + mainHandBonus;
        double offHandSkill = offHandWeapon && sub!.WeaponSkill is { } subType ? SkillValue(p, g, (int)subType) + offHandBonus : 0;
        double rangedSkill = rangedType is { } rty ? SkillValue(p, g, (int)rty) + rangedBonus : 0;
        Set(v, Stat.MainHandSkill, mainHandSkill);
        Set(v, Stat.OffHandSkill, offHandSkill);
        Set(v, Stat.RangedSkill, rangedSkill);
        Set(v, Stat.MagicAccuracySkill, g[(int)GearKey.MagicAccuracySkill]);

        // ---- 5. HP/MP (§4.2).
        // Spec 02 §5 step 1: HP/MP flat buffs. Errata B3/B6: HPPct/MPPct buffs (Diabolic Eye) and food HP%/MP% are
        // percentages of maximum HP/MP: reported in HPPercent/MPPercent, not applied to the bonus-only HP/MP.
        Set(v, Stat.HP, PoolBuff(g[(int)GearKey.HP] + p.MeritHP + 7 * p.MasterLevel + T[(int)TraitStat.MaxHP], B, BuffStat.HP));
        Set(v, Stat.MP, p.HasMp
            ? PoolBuff(g[(int)GearKey.MP] + p.MeritMP + 2 * p.MasterLevel + T[(int)TraitStat.MaxMP], B, BuffStat.MP)
            : 0);
        Set(v, Stat.HPPercent, g[(int)GearKey.HPPercent] + B.FlatD(BuffStat.HPPct) + FoodPct(B, BuffStat.HP));
        Set(v, Stat.MPPercent, g[(int)GearKey.MPPercent] + B.FlatD(BuffStat.MPPct) + FoodPct(B, BuffStat.MP));

        // ---- 6. Accuracy and attack (§4.4).
        double accFlat = g[(int)GearKey.Accuracy] + T[(int)TraitStat.AccuracyFlat] + gift[(int)Bonus.AccuracyFlat];
        double dexAcc = Math.Floor(DEX * 0.75);
        // Spec 02 §5 steps 3–5 are applied to each derived stat by Buffed(...).
        Set(v, Stat.Accuracy, Buffed(AccFromSkill(mainHandSkill) + dexAcc + accFlat + p.MeritAccuracy, B, BuffStat.AccuracyFlat, null, 1m, -hasso.Accuracy));
        Set(v, Stat.AccuracyOffHand, offHandWeapon
            ? Buffed(AccFromSkill(offHandSkill) + dexAcc + accFlat + p.MeritAccuracy, B, BuffStat.AccuracyFlat, null, 1m, -hasso.Accuracy)
            : 0);
        Set(v, Stat.RangedAccuracy, rangedSkill > 0
            ? Buffed(AccFromSkill(rangedSkill) + Math.Floor(AGI * 0.75) + g[(int)GearKey.RangedAccuracy] + T[(int)TraitStat.AccuracyFlat]
              + gift[(int)Bonus.AccuracyFlat] + jp[(int)Bonus.RangedAccuracyFlat], B, BuffStat.RangedAccuracyFlat, null, 1m)
            : 0);

        double atkFlat = g[(int)GearKey.Attack] + T[(int)TraitStat.AttackFlat] + gift[(int)Bonus.AttackFlat];
        // Erratum E12: a hand-to-hand Main (including unarmed) uses floor(STR × 0.75); other mains keep STR at 1.0.
        double mainStr = mainClass == WeaponClass.HandToHand ? Math.Floor(STR * 0.75) : STR;
        double pre = 8 + mainHandSkill + mainStr + atkFlat;
        double smite = T[(int)TraitStat.Smite];
        double attack0 = mainClass is WeaponClass.TwoHanded or WeaponClass.HandToHand ? Math.Floor(pre * (256 + smite) / 256) : pre;
        Set(v, Stat.Attack, Buffed(attack0, B, BuffStat.AttackFlat, BuffStat.AttackPct, B.MeleeAttackMultiplier));
        Set(v, Stat.AttackOffHand, offHandWeapon
            ? Buffed(8 + offHandSkill + Math.Floor(STR / 2) + atkFlat, B, BuffStat.AttackFlat, BuffStat.AttackPct, B.MeleeAttackMultiplier)
            : 0);
        Set(v, Stat.RangedAttack, rangedSkill > 0
            ? Buffed(8 + rangedSkill + STR + g[(int)GearKey.RangedAttack] + T[(int)TraitStat.AttackFlat] + gift[(int)Bonus.AttackFlat],
                B, BuffStat.RangedAttackFlat, BuffStat.RangedAttackPct, B.RangedAttackMultiplier)
            : 0);

        // ---- 7. Defensive and magic stats (§4.5).
        Set(v, Stat.Evasion, Buffed(Math.Floor(AGI / 2) + EvaFromSkill(v[(int)Stat.EvasionSkill]) + g[(int)GearKey.Evasion]
            + T[(int)TraitStat.EvasionFlat] + gift[(int)Bonus.EvasionFlat], B, BuffStat.EvasionFlat, null, 1m));
        Set(v, Stat.Defense, Buffed(Math.Floor(VIT * 1.5) + 122 + g[(int)GearKey.Defense] + T[(int)TraitStat.DefenseFlat]
            + gift[(int)Bonus.DefenseFlat], B, BuffStat.DefenseFlat, BuffStat.DefensePct, 1m));
        Set(v, Stat.MagicAttackBonus, Buffed(g[(int)GearKey.MagicAttack] + T[(int)TraitStat.MagicAttackBonus]
            + gift[(int)Bonus.MagicAttackBonus] + jp[(int)Bonus.MagicAttackBonus], B, BuffStat.MagicAttackBonus, null, 1m));
        Set(v, Stat.MagicAccuracy, Buffed(g[(int)GearKey.MagicAccuracy] + T[(int)TraitStat.MagicAccuracy]
            + gift[(int)Bonus.MagicAccuracy] + jp[(int)Bonus.MagicAccuracy] + p.MeritMagicAccuracy, B, BuffStat.MagicAccuracy, null, 1m));
        Set(v, Stat.MagicEvasion, Buffed(g[(int)GearKey.MagicEvasion] + T[(int)TraitStat.MagicEvasion] + gift[(int)Bonus.MagicEvasion],
            B, BuffStat.MagicEvasion, null, 1m));
        Set(v, Stat.MagicDefenseBonus, Buffed(g[(int)GearKey.MagicDefense] + T[(int)TraitStat.MagicDefenseBonus]
            + gift[(int)Bonus.MagicDefenseBonus], B, BuffStat.MagicDefenseBonus, null, 1m));
        Set(v, Stat.MagicDamage, g[(int)GearKey.MagicDamage] + gift[(int)Bonus.MagicDamage] + jp[(int)Bonus.MagicDamage] + ix.MagicDamage);

        // ---- 8. Haste and delay (§4.6).
        double gearHasteRaw = g[(int)GearKey.GearHaste];
        double magicRaw = effects.MagicHaste1024 * 100.0 / 1024;
        double jaRaw = (effects.JobAbilityHaste1024 - hasso.JobAbilityHaste1024) * 100.0 / 1024;
        double gearHaste = Math.Min(gearHasteRaw, 25), magicHaste = Math.Min(magicRaw, 43.75), jaHaste = Math.Min(jaRaw, 25);
        SetCapped(v, Stat.GearHaste, gearHaste, gearHasteRaw);
        SetCapped(v, Stat.MagicHaste, magicHaste, magicRaw);
        SetCapped(v, Stat.JobAbilityHaste, jaHaste, jaRaw);
        double hasteTotal = gearHaste + magicHaste + jaHaste;
        SetCapped(v, Stat.HasteTotal, hasteTotal, gearHasteRaw + magicRaw + jaRaw);

        double dualWield = dwActive ? T[(int)TraitStat.DualWield] + g[(int)GearKey.DualWield] : 0;
        SetCapped(v, Stat.DualWield, dualWield, dwActive ? dualWield : g[(int)GearKey.DualWield]);

        double h = hasteTotal / 100, dw = dualWield / 100;
        double dMain = main?.Delay ?? 0;
        double baseDelay, rawDelay;
        if (mainClass == WeaponClass.HandToHand)
        {
            baseDelay = 480 + dMain;
            rawDelay = (480 + dMain - p.MartialArtsReduction - g[(int)GearKey.MartialArts]) * (1 - h);
        }
        else if (offHandWeapon)
        {
            baseDelay = (dMain + sub!.Delay) / 2;
            rawDelay = baseDelay * (1 - dw) * (1 - h);
        }
        else
        {
            baseDelay = dMain;
            rawDelay = dMain * (1 - h);
        }
        double delay = Math.Max(rawDelay, 0.2 * baseDelay);
        SetCapped(v, Stat.DelayMain, delay, rawDelay);
        SetCapped(v, Stat.DelayOffHand, offHandWeapon ? delay : 0, offHandWeapon ? rawDelay : 0);
        SetCapped(v, Stat.DelayReduction, baseDelay > 0 ? 1 - delay / baseDelay : 0, baseDelay > 0 ? 1 - rawDelay / baseDelay : 0);
        Set(v, Stat.DelayRanged, ranged?.Delay ?? (r is not null ? r.Delay : 0));

        // ---- 9. TP, multi-attack, crits (§4.7–§4.9).
        // Spec 02 §5 step 6: rates and counts add to the totals (before any cap spec 01 applies).
        Set(v, Stat.StoreTP, g[(int)GearKey.StoreTP] + T[(int)TraitStat.StoreTP] + p.MeritStoreTP + gift[(int)Bonus.StoreTP] + B.FlatD(BuffStat.StoreTP));
        double daTrait = B.SuppressDoubleAttackTrait ? 0 : T[(int)TraitStat.DoubleAttack]; // Saber Dance
        Set(v, Stat.DoubleAttack, g[(int)GearKey.DA] + daTrait + p.MeritDoubleAttack + B.FlatD(BuffStat.DoubleAttack));
        Set(v, Stat.TripleAttack, g[(int)GearKey.TA] + T[(int)TraitStat.TripleAttack] + p.MeritTripleAttack + gift[(int)Bonus.TripleAttack]
            + B.FlatD(BuffStat.TripleAttack));
        Set(v, Stat.QuadAttack, g[(int)GearKey.QA] + ix.QuadAttack);

        bool fencerActive = main is not null && mainClass == WeaponClass.OneHanded && !offHandWeapon;
        int fencerTier = p.FencerTraitTier > 0 ? (int)Math.Min(8, p.FencerTraitTier + g[(int)GearKey.Fencer]) : 0;
        double fencerTP = fencerActive ? p.FencerTP[fencerTier] + gift[(int)Bonus.FencerTP] : 0;
        double fencerCrit = fencerActive ? p.FencerCrit[fencerTier] : 0;
        Set(v, Stat.TPBonus, g[(int)GearKey.TPBonus] + fencerTP + ix.TpBonus);

        double critCommon = 5 + g[(int)GearKey.CritRate] + p.MeritCritRate + gift[(int)Bonus.CritRate] + B.FlatD(BuffStat.CriticalHitRate);
        Set(v, Stat.CritRate, critCommon + mainCrit + fencerCrit + ix.CritMainOnly);
        Set(v, Stat.CritRateOffHand, offHandWeapon ? critCommon + subCrit + ix.CritOffOnly : 0);
        double critDamage = g[(int)GearKey.CritDamage] + T[(int)TraitStat.CritDamage] + gift[(int)Bonus.CritDamage] + ix.CritDamage;
        SetCapped(v, Stat.CritDamage, Math.Min(critDamage, 100), critDamage);
        Set(v, Stat.WeaponSkillDamage, g[(int)GearKey.WeaponSkillDamage] + gift[(int)Bonus.WeaponSkillDamage] + ix.WeaponSkillDamage);
        Set(v, Stat.PDL, g[(int)GearKey.PDL] + ix.Pdl + B.FlatD(BuffStat.PDL)); // erratum B9: Aria of Passion
        Set(v, Stat.DamageLimitTrait, T[(int)TraitStat.DamageLimit]);

        // ---- 10. Damage taken (§4.10).
        double dt = g[(int)GearKey.DT], pdt = g[(int)GearKey.PDT], mdt = g[(int)GearKey.MDT], bdt = g[(int)GearKey.BDT];
        double pdt2 = g[(int)GearKey.PDT2], mdt2 = g[(int)GearKey.MDT2];
        SetCapped(v, Stat.DamageTaken, Math.Max(dt, -50), dt);
        SetCapped(v, Stat.PhysicalDamageTaken, Math.Max(Math.Max(dt + pdt, -50) + pdt2, -87.5), dt + pdt + pdt2);
        SetCapped(v, Stat.MagicDamageTaken, Math.Max(Math.Max(dt + mdt, -50) + mdt2, -87.5), dt + mdt + mdt2);
        SetCapped(v, Stat.BreathDamageTaken, Math.Max(dt + bdt, -50), dt + bdt);

        // ---- 11. Other combat and magic (§4.11).
        double sb = g[(int)GearKey.SubtleBlow] + T[(int)TraitStat.SubtleBlow] + p.MeritSubtleBlow + B.FlatD(BuffStat.SubtleBlow);
        double sb2 = g[(int)GearKey.SubtleBlowII];
        SetCapped(v, Stat.SubtleBlow, Math.Min(sb, 50), sb);
        SetCapped(v, Stat.SubtleBlowII, Math.Min(sb2, 50), sb2);
        double sbTotal = Math.Min(sb, 50) + Math.Min(sb2, 50);
        SetCapped(v, Stat.SubtleBlowTotal, Math.Min(sbTotal, 75), sbTotal);
        double enmityGear = g[(int)GearKey.Enmity];
        // Erratum B4: food Enmity is reported in BuffEffects only, not applied.
        SetCapped(v, Stat.Enmity, Math.Clamp(enmityGear, -50, 200) + p.MeritEnmity, enmityGear + p.MeritEnmity);
        double fc = g[(int)GearKey.FastCast] + T[(int)TraitStat.FastCast] + B.FlatD(BuffStat.FastCast);
        SetCapped(v, Stat.FastCast, Math.Min(fc, 80), fc);
        // Erratum E4: gear, trait and gift are one term under the 50 cap.
        double sc = g[(int)GearKey.SkillchainBonus] + T[(int)TraitStat.SkillchainBonus] + gift[(int)Bonus.SkillchainBonus]
                    + B.FlatD(BuffStat.SkillchainBonus);
        SetCapped(v, Stat.SkillchainBonus, Math.Min(sc, 50), sc);
        double mbdRest = g[(int)GearKey.MagicBurstDamageII] + T[(int)TraitStat.MagicBurstBonus]
                         + gift[(int)Bonus.MagicBurstBonus] + jp[(int)Bonus.MagicBurstBonus] + ix.MagicBurstBonus;
        double mbd1 = g[(int)GearKey.MagicBurstDamage];
        SetCapped(v, Stat.MagicBurstDamage, Math.Min(mbd1, 40) + mbdRest, mbd1 + mbdRest);

        // ---- 12. Pass-through (§2.4, §4.11).
        Set(v, Stat.WeaponSkillAccuracy, g[(int)GearKey.WeaponSkillAccuracy]);
        Set(v, Stat.Zanshin, g[(int)GearKey.Zanshin] + T[(int)TraitStat.Zanshin] + p.MeritZanshin + gift[(int)Bonus.Zanshin] + ix.Zanshin);
        Set(v, Stat.Daken, g[(int)GearKey.Daken] + T[(int)TraitStat.Daken]); // erratum E1
        Set(v, Stat.KickAttacks, g[(int)GearKey.KickAttacks] + T[(int)TraitStat.KickAttacks] + B.FlatD(BuffStat.KickAttacks));
        Set(v, Stat.Counter, g[(int)GearKey.Counter] + T[(int)TraitStat.Counter] + gift[(int)Bonus.Counter] + B.FlatD(BuffStat.Counter));
        Set(v, Stat.ConserveMP, g[(int)GearKey.ConserveMP] + T[(int)TraitStat.ConserveMP] + B.FlatD(BuffStat.ConserveMP));
        Set(v, Stat.ConserveTP, g[(int)GearKey.ConserveTP] + T[(int)TraitStat.ConserveTP] + gift[(int)Bonus.ConserveTP]);
        // Erratum E6: the RNG Double Shot / COR Triple Shot JP categories need the job ability; not passive.
        Set(v, Stat.DoubleShot, g[(int)GearKey.DoubleShot]);
        Set(v, Stat.TripleShot, g[(int)GearKey.TripleShot]);
        Set(v, Stat.TrueShot, g[(int)GearKey.TrueShot] + T[(int)TraitStat.TrueShot] + gift[(int)Bonus.TrueShot]);
        Set(v, Stat.Snapshot, g[(int)GearKey.Snapshot] + T[(int)TraitStat.Snapshot] + B.FlatD(BuffStat.Snapshot));
        Set(v, Stat.RapidShot, g[(int)GearKey.RapidShot] + T[(int)TraitStat.RapidShot] + p.MeritRapidShot);
        Set(v, Stat.Barrage, g[(int)GearKey.Barrage]);
        Set(v, Stat.Recycle, g[(int)GearKey.Recycle] + T[(int)TraitStat.Recycle]);  // erratum E4
        Set(v, Stat.Regain, g[(int)GearKey.Regain] + B.FlatD(BuffStat.Regain));
        Set(v, Stat.Refresh, g[(int)GearKey.Refresh] + T[(int)TraitStat.Refresh] + B.FlatD(BuffStat.Refresh));  // Auto Refresh (E4)
        Set(v, Stat.Regen, g[(int)GearKey.Regen] + T[(int)TraitStat.Regen] + B.FlatD(BuffStat.Regen));          // Auto Regen (E4)
        Set(v, Stat.FollowUpAttack, g[(int)GearKey.FUA]);
        Set(v, Stat.DoubleDamage, g[(int)GearKey.DoubleDamage]);
        Set(v, Stat.DoubleAttackDamage, g[(int)GearKey.DADamage]);
        Set(v, Stat.TripleAttackDamage, g[(int)GearKey.TADamage]);
        for (int i = 0; i < 7; i++) Set(v, Stat.OA2 + i, g[(int)GearKey.OA2 + i]);
        Set(v, Stat.Fencer, g[(int)GearKey.Fencer]);
        Set(v, Stat.CurePotency, g[(int)GearKey.CurePotency] + gift[(int)Bonus.CurePotency]);
        Set(v, Stat.CurePotencyII, g[(int)GearKey.CurePotencyII]);
        Set(v, Stat.SpellInterruptionRate, g[(int)GearKey.SIRD] + p.MeritSpellInterruption);

        // ---- 13. Spec 06 §2.4: the hand-to-hand delay reduction before haste, and Kick Attacks base damage.
        Set(v, Stat.MartialArts, mainClass == WeaponClass.HandToHand ? p.MartialArtsReduction + g[(int)GearKey.MartialArts] : 0);
        Set(v, Stat.KickAttacksDamage, g[(int)GearKey.KickAttacksDamage]);

        // ---- 14. Errata E15–E17: elemental magic and ninjutsu terms that only spec 08 reads.
        Set(v, Stat.ElementalMagicAccuracyMerit, p.MeritElementalMagicAccuracy);
        Set(v, Stat.NinjutsuMagicAccuracyMerit, p.MeritNinjutsuMagicAccuracy);
        Set(v, Stat.NinjutsuMagicAttack, g[(int)GearKey.NinjutsuMagicAttack] + p.MeritNinjutsuMagicAttack);
        Set(v, Stat.NinjutsuMagicDamageJp, p.NinjutsuMagicDamageJp);

        return new PlayerStats(v);
    }

    /// <summary>Spec 07 stats that spec 02 has no buff category for; added to the spec 01 output of the same name (before its cap).</summary>
    private struct ItemStatExtras
    {
        public double MagicDamage, CritDamage, QuadAttack, Zanshin, Pdl, MagicBurstBonus, WeaponSkillDamage, TpBonus, CritMainOnly, CritOffOnly;
    }

    /// <summary>
    /// Spec 07 §7.2: adds the item-effect stats to the buff effects at their spec 02 step (a copy; the input is not changed).
    /// Critical hit rate from a <c>hand: self</c> effect goes to that hand only.
    /// </summary>
    private static BuffEffects Merge(BuffEffects e, ItemEffectTotals t, out ItemStatExtras x)
    {
        x = default;
        var flat = new Dictionary<BuffStat, decimal>(e.Flat);
        var pct = new Dictionary<BuffStat, decimal>(e.Percent);
        int jaHaste = e.JobAbilityHaste1024;
        foreach (var (stat, value) in t.Stats)
        {
            switch (stat)
            {
                // Erratum I1: WS-phase Accuracy goes to spec 04's WeaponSkillAccuracy (WsAttacker), not through spec 02.
                case ItemEffectStat.Accuracy: AddTo(flat, BuffStat.AccuracyFlat, value - t.WeaponSkillPhaseAccuracy); break;
                case ItemEffectStat.RangedAccuracy: AddTo(flat, BuffStat.RangedAccuracyFlat, value); break;
                case ItemEffectStat.Attack: AddTo(flat, BuffStat.AttackFlat, value); break;
                case ItemEffectStat.RangedAttack: AddTo(flat, BuffStat.RangedAttackFlat, value); break;
                case ItemEffectStat.AttackPct: AddTo(pct, BuffStat.AttackPct, value / 100m); break;
                case ItemEffectStat.RangedAttackPct: AddTo(pct, BuffStat.RangedAttackPct, value / 100m); break;
                case ItemEffectStat.MagicAccuracy: AddTo(flat, BuffStat.MagicAccuracy, value); break;
                case ItemEffectStat.MagicAttackBonus: AddTo(flat, BuffStat.MagicAttackBonus, value); break;
                case ItemEffectStat.DoubleAttack: AddTo(flat, BuffStat.DoubleAttack, value); break;
                case ItemEffectStat.TripleAttack: AddTo(flat, BuffStat.TripleAttack, value); break;
                case ItemEffectStat.StoreTP: AddTo(flat, BuffStat.StoreTP, value); break;
                case ItemEffectStat.SubtleBlow: AddTo(flat, BuffStat.SubtleBlow, value); break;
                case ItemEffectStat.KickAttacks: AddTo(flat, BuffStat.KickAttacks, value); break;
                case ItemEffectStat.Snapshot: AddTo(flat, BuffStat.Snapshot, value); break;
                case ItemEffectStat.SkillchainBonus: AddTo(flat, BuffStat.SkillchainBonus, value); break;
                case ItemEffectStat.CritRate:
                {
                    decimal mainOnly = t.MainHandOnly(stat), offOnly = t.OffHandOnly(stat);
                    AddTo(flat, BuffStat.CriticalHitRate, value - mainOnly - offOnly);
                    x.CritMainOnly = (double)mainOnly;
                    x.CritOffOnly = (double)offOnly;
                    break;
                }
                case ItemEffectStat.JobAbilityHaste: jaHaste += (int)Math.Floor(value * 1024m / 100m); break;
                case ItemEffectStat.MagicDamage: x.MagicDamage += (double)value; break;
                case ItemEffectStat.CritDamage: x.CritDamage += (double)value; break;
                case ItemEffectStat.QuadAttack: x.QuadAttack += (double)value; break;
                case ItemEffectStat.Zanshin: x.Zanshin += (double)value; break;
                case ItemEffectStat.PDL: x.Pdl += (double)value; break;
                case ItemEffectStat.MagicBurstBonus: x.MagicBurstBonus += (double)value; break;
                case ItemEffectStat.WeaponSkillDamage: x.WeaponSkillDamage += (double)value; break;
                case ItemEffectStat.TPBonus: x.TpBonus += (double)value; break;
            }
        }
        return e with { Flat = flat, Percent = pct, JobAbilityHaste1024 = jaHaste };
    }

    private static void AddTo(Dictionary<BuffStat, decimal> d, BuffStat stat, decimal v) =>
        d[stat] = (d.TryGetValue(stat, out var x) ? x : 0) + v;

    /// <summary>
    /// Routes one stat vector into the gear sums (§5.3 per-hand rules): a weapon's own skill and Crit Rate go to its
    /// hand; TP Bonus (except an E18 any-hand weapon's, added by the caller), Parrying Skill and Magic Accuracy Skill count only from Main; skills on Ranged/Ammo count only
    /// as the ranged weapon's skill; everything else counts for both hands.
    /// </summary>
    private static void Add(Span<double> g, in StatVector vector, Role role, int ownKey,
        ref double mainHand, ref double offHand, ref double rangedHand, ref double mainCrit, ref double subCrit)
    {
        var keys = vector.Keys;
        var values = vector.Values;
        for (int i = 0; i < keys.Length; i++)
        {
            var key = keys[i];
            double value = values[i];
            if (role == Role.Other) { g[(int)key] += value; continue; }

            if (GearKeys.IsSkill(key))
            {
                if ((int)key == ownKey)
                {
                    if (role == Role.MainWeapon) mainHand += value;
                    else if (role == Role.SubWeapon) offHand += value;
                    else rangedHand += value;
                }
                else if (role == Role.MainWeapon) g[(int)key] += value;
                else if (role == Role.SubWeapon && key is not (GearKey.ParryingSkill or GearKey.MagicAccuracySkill)) g[(int)key] += value;
                // Ranged/Ammo: other skills are not counted (G_nonweapon excludes these slots).
                continue;
            }

            switch (key)
            {
                case GearKey.CritRate:
                    if (role == Role.MainWeapon) mainCrit += value;
                    else if (role == Role.SubWeapon) subCrit += value;
                    else if (role == Role.Ammo) g[(int)key] += value; // ammo is not a weapon: both hands
                    break;                                              // Ranged weapon crit: not melee
                case GearKey.TPBonus:
                    if (role != Role.SubWeapon) g[(int)key] += value;
                    break;
                default:
                    g[(int)key] += value;
                    break;
            }
        }
    }

    /// <summary>
    /// Spec 02 §5 steps 3–5 for one derived stat: B = x0 + flat; X = floor(max(0, B × (1 + ΣPct))); X = floor(X × multiplier);
    /// X += Σ food min(floor(B × pct / 100), cap). <paramref name="adjust"/> removes Hasso's share when it does not apply.
    /// </summary>
    private static double Buffed(double x0, BuffEffects e, BuffStat flat, BuffStat? pct, decimal multiplier, int adjust = 0)
    {
        if (ReferenceEquals(e, BuffEffects.None)) return x0;
        int b = (int)Math.Floor((decimal)x0 + e.FlatOf(flat)) + adjust;
        int x = BuffMath.Scale(b, pct is { } ps ? e.PercentOf(ps) : 0m, multiplier);
        var foods = e.FoodPercents;
        for (int i = 0; i < foods.Count; i++)
            if (foods[i].Stat == flat) x += BuffMath.FoodBonus(b, foods[i]);
        return x;
    }

    /// <summary>Spec 02 §5 step 1 for HP/MP: add the flat buffs (food HP%/MP% go to HPPercent/MPPercent, erratum B6).</summary>
    private static double PoolBuff(double x0, BuffEffects e, BuffStat flat) =>
        ReferenceEquals(e, BuffEffects.None) ? x0 : x0 + e.FlatD(flat);

    /// <summary>Sum of the food percentages on one stat (erratum B6: reported for HP/MP; the food's cap stays in FoodPercents).</summary>
    private static double FoodPct(BuffEffects e, BuffStat stat)
    {
        double sum = 0;
        var foods = e.FoodPercents;
        for (int i = 0; i < foods.Count; i++)
            if (foods[i].Stat == stat) sum += (double)foods[i].Pct;
        return sum;
    }

    /// <summary>
    /// Erratum E11: the five members of BG Wiki's Category:Shurikens that data/ammo.json lists without a <c>Skill Type</c>.
    /// They are Throwing. A fixed list, as the erratum says.
    /// </summary>
    private static readonly HashSet<string> UntypedShurikens = new(StringComparer.Ordinal)
    {
        "Togakushi Shuriken", "Seki Shuriken", "Sasuke Shuriken", "Sasuke Shuriken +1", "Date Shuriken",
    };

    /// <summary>Erratum E11: an ammo item with no <c>Skill Type</c> that is one of <see cref="UntypedShurikens"/>.</summary>
    internal static bool IsUntypedShuriken(Item item) =>
        item.Family == ItemFamily.Ammo && item.SkillType is null && item.WeaponSkill is null && UntypedShurikens.Contains(item.Name);

    private static double SkillValue(BuildProfile p, Span<double> g, int skill)
    {
        int key = SkillGearKey[skill];
        return p.SkillBase[skill] + (key >= 0 ? g[key] : 0);
    }

    /// <summary>[Accuracy] skill tiers (also [Ranged Accuracy]).</summary>
    internal static double AccFromSkill(double s) => s switch
    {
        <= 200 => s,
        <= 400 => Math.Floor((s - 200) * 0.9) + 200,
        <= 600 => Math.Floor((s - 400) * 0.8) + 380,
        _ => Math.Floor((s - 600) * 0.9) + 540,
    };

    /// <summary>[Evasion] skill tiers.</summary>
    internal static double EvaFromSkill(double s) => s <= 200 ? s : Math.Floor((s - 200) * 0.9) + 200;

    private static void Set(double[] v, Stat stat, double value)
    {
        v[(int)stat] = value;
        v[N + (int)stat] = value;
    }

    private static void SetCapped(double[] v, Stat stat, double value, double uncapped)
    {
        v[(int)stat] = value;
        v[N + (int)stat] = uncapped;
    }
}
