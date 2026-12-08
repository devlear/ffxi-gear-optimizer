namespace FFXIGearOptimizer.Engine;

/// <summary>
/// Everything that depends only on the <see cref="CharacterBuild"/>: attributes before gear, skills before gear,
/// trait values, gifts, job point categories and merits. Computed once per distinct build (spec 01 §5.7).
/// </summary>
internal sealed class BuildProfile
{
    public static readonly int TraitCount = Enum.GetValues<TraitStat>().Length;
    public static readonly int BonusCount = Enum.GetValues<Bonus>().Length;

    public Job Main { get; private init; }
    public Job Sub { get; private init; }
    public int MasterLevel { get; private init; }
    public int SubLevel { get; private init; }
    public bool HasMp { get; private init; }

    /// <summary>base[main] + sub_bonus[sub] + ML + attribute merits (§4.1), STR…CHR.</summary>
    public readonly double[] Attributes = new double[7];
    /// <summary>max(mainCap, subCap) + Gift(s) (§4.3), by <see cref="Skill"/>.</summary>
    public readonly double[] SkillBase = new double[SkillInfo.Count];
    /// <summary>T(x): the single highest tier from main or sub (§5.2), by <see cref="TraitStat"/>.</summary>
    public readonly double[] Trait = new double[TraitCount];
    public readonly double[] Gift = new double[BonusCount];
    public readonly double[] JobPoints = new double[BonusCount];

    public int FencerTraitTier { get; private set; }
    /// <summary>Fencer TP Bonus / crit rate by tier 0–8.</summary>
    public readonly double[] FencerTP = new double[9];
    public readonly double[] FencerCrit = new double[9];
    /// <summary>480 − Martial Arts base delay, or 0 with no trait.</summary>
    public double MartialArtsReduction { get; private set; }

    // Merit effects (§2.1.1, §3.2). Group merits are already filtered to the main job.
    public double MeritHP, MeritMP, MeritCritRate, MeritEnmity, MeritSpellInterruption;
    public double MeritDoubleAttack, MeritTripleAttack, MeritStoreTP, MeritZanshin, MeritSubtleBlow, MeritRapidShot;
    public double MeritMagicAccuracy, MeritAccuracy;
    /// <summary>Errata E15–E17: elemental-magic / ninjutsu-only terms.</summary>
    public double MeritElementalMagicAccuracy, MeritNinjutsuMagicAccuracy, MeritNinjutsuMagicAttack, NinjutsuMagicDamageJp;

    public static BuildProfile Create(JobTables tables, CharacterBuild build)
    {
        if (build.SubJob == build.MainJob) throw new ArgumentException("The sub job must differ from the main job.");
        var main = build.MainJob;
        var sub = build.SubJob;
        var merits = build.Merits;
        int jpSpent = build.JobPoints.Spent(main);

        var p = new BuildProfile
        {
            Main = main, Sub = sub, MasterLevel = build.MasterLevel, SubLevel = build.SubJobLevel,
            HasMp = main.HasMp() || sub.HasMp(),
        };

        // §4.1 attributes before gear.
        for (int a = 0; a < 7; a++)
            p.Attributes[a] = tables.Base[(int)main][a] + tables.SubBonus[(int)sub][a] + build.MasterLevel + merits[Merit.STR + a];

        // §3.3 gifts: every entry whose cost ≤ JP spent in the main job.
        var giftSkill = new double[SkillInfo.Count];
        foreach (var gift in tables.Gifts[(int)main])
        {
            if (gift.Cost > jpSpent) continue;
            if (gift.Skill is { } s) giftSkill[(int)s] += gift.Value;
            else if (gift.Bonus is { } b) p.Gift[(int)b] += gift.Value;
        }

        // §3.4 passive job point categories.
        foreach (var jp in tables.PassiveJobPoints[(int)main])
            p.JobPoints[(int)jp.Bonus] += jp.PerLevel * build.JobPoints.CategoryLevel(main, jp.Category);

        // §4.3 skills before gear.
        var mainSkills = tables.Skills[(int)main];
        var subSkills = tables.Skills[(int)sub];
        foreach (var skill in Enum.GetValues<Skill>())
        {
            double mainCap = mainSkills.TryGetValue(skill, out var mc) ? mc.Cap99 + build.MasterLevel + 2 * merits.SkillLevels(skill) : 0;
            double subCap = subSkills.ContainsKey(skill) ? tables.SubSkillCap(sub, skill, p.SubLevel) : 0;
            p.SkillBase[(int)skill] = Math.Max(mainCap, subCap) + giftSkill[(int)skill];
        }

        // §5.2 traits: highest tier of main (level 99 or JP gift) and sub (sub level, no JP); never added together.
        foreach (var trait in tables.Traits)
        {
            int tier = Math.Max(Tier(trait, main, 99, jpSpent), Tier(trait, sub, p.SubLevel, -1));
            if (tier == 0) continue;
            double value = trait.Values[tier];
            switch (trait.Stat)
            {
                case TraitStat.Fencer:
                    p.FencerTraitTier = tier;
                    p.Trait[(int)TraitStat.Fencer] = tier;
                    break;
                case TraitStat.MartialArts:
                    p.MartialArtsReduction = 480 - value;
                    p.Trait[(int)TraitStat.MartialArts] = value;
                    break;
                default:
                    p.Trait[(int)trait.Stat] = value;
                    break;
            }
            if (trait.Stat == TraitStat.Fencer)
                for (int t = 1; t <= 8; t++)
                {
                    p.FencerTP[t] = trait.Values.TryGetValue(t, out var tp) ? tp : p.FencerTP[t - 1];
                    p.FencerCrit[t] = trait.Crit.TryGetValue(t, out var cr) ? cr : p.FencerCrit[t - 1];
                }
        }

        // Merits.
        p.MeritHP = 10 * merits[Merit.HP];
        p.MeritMP = 10 * merits[Merit.MP];
        p.MeritCritRate = merits[Merit.CriticalHitRate];
        p.MeritEnmity = merits[Merit.Enmity];
        p.MeritSpellInterruption = 2 * merits[Merit.SpellInterruptionRate];
        p.MeritDoubleAttack = merits.GroupLevels(Merit.WarDoubleAttackRate, main);
        p.MeritTripleAttack = merits.GroupLevels(Merit.ThfTripleAttackRate, main);
        p.MeritStoreTP = 2 * merits.GroupLevels(Merit.SamStoreTP, main);
        p.MeritZanshin = merits.GroupLevels(Merit.SamZanshin, main);
        p.MeritSubtleBlow = merits.GroupLevels(Merit.NinSubtleBlow, main);
        p.MeritRapidShot = merits.GroupLevels(Merit.RngRapidShot, main);
        // Erratum E14: "Magic Accuracy +5", "Accuracy +5" per merit level.
        p.MeritMagicAccuracy = 5 * merits.GroupLevels(Merit.RdmMagicAccuracy, main);
        p.MeritAccuracy = 5 * merits.GroupLevels(Merit.RdmAccuracy, main);
        // Errata E15, E16: per level +5 elemental MAcc (BLM); +5 ninjutsu MAcc and +4 Ninjutsu Magic Attack (NIN).
        p.MeritElementalMagicAccuracy = 5 * merits.GroupLevels(Merit.BlmElementalMagicAccuracy, main);
        p.MeritNinjutsuMagicAccuracy = 5 * merits.GroupLevels(Merit.NinElementalNinjutsu, main);
        p.MeritNinjutsuMagicAttack = 4 * merits.GroupLevels(Merit.NinElementalNinjutsu, main);
        // Erratum E17: "Elemental Ninjutsu Effect", magic damage +2 per level, main NIN only.
        if (main == Job.Nin && tables.NinElementalNinjutsuCategory >= 0)
            p.NinjutsuMagicDamageJp = 2 * build.JobPoints.CategoryLevel(main, tables.NinElementalNinjutsuCategory);
        return p;
    }

    private static int Tier(TraitDef trait, Job job, int level, int jobPoints)
    {
        if (!trait.Grants.TryGetValue(job, out var grant)) return 0;
        int best = 0;
        foreach (var (tier, need) in grant.Levels)
            if (need <= level && tier > best && trait.Values.ContainsKey(tier)) best = tier;
        if (jobPoints >= 0)
            foreach (var (tier, need) in grant.JobPointGifts)
                if (need <= jobPoints && tier > best && trait.Values.ContainsKey(tier)) best = tier;
        return best;
    }
}
