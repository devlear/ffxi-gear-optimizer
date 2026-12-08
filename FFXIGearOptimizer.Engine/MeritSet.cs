namespace FFXIGearOptimizer.Engine;

/// <summary>
/// Merit items that are not skills (spec 01 §2.1.1, §3.2). Skill merits use <see cref="MeritSet.WithSkill"/>.
/// Group 1/Group 2 items belong to one job and apply only when that job is the main job.
/// </summary>
public enum Merit
{
    // HP/MP
    HP, MP,
    // Attributes
    STR, DEX, VIT, AGI, INT, MND, CHR,
    // Other
    CriticalHitRate, EnemyCriticalHitRate,
    /// <summary>Signed: −5…+5 levels, ±1 enmity per level.</summary>
    Enmity,
    SpellInterruptionRate,
    // Group 1 (job-specific)
    WarDoubleAttackRate, WarBerserkRecast, ThfTripleAttackRate, SamStoreTP, SamZanshin, NinSubtleBlow, RngRapidShot,
    /// <summary>Any Group 1 item with no spec-01 stat effect (recasts, spells, abilities).</summary>
    Group1Other,
    // Group 2 (job-specific)
    /// <summary>RDM Group 2: +5 Magic Accuracy / +5 Accuracy per level (spec 01 erratum E14).</summary>
    RdmMagicAccuracy, RdmAccuracy,
    /// <summary>BLM Group 2: +5 elemental magic accuracy per level (spec 01 erratum E15).</summary>
    BlmElementalMagicAccuracy,
    /// <summary>NIN Group 2 elemental ninjutsu: +5 ninjutsu magic accuracy and +4 Ninjutsu Magic Attack per level (erratum E16).</summary>
    NinElementalNinjutsu,
    /// <summary>Any Group 2 item with no spec-01 stat effect.</summary>
    Group2Other,
}

/// <summary>
/// Merit levels by category with the [Merit Points] limits. Immutable, with value equality (it is part of the
/// <see cref="CharacterBuild"/> cache key). Breaking a limit throws <see cref="ArgumentException"/>.
/// </summary>
public sealed class MeritSet : IEquatable<MeritSet>
{
    private static readonly int MeritCount = Enum.GetValues<Merit>().Length;
    private readonly int[] _levels; // [0, MeritCount): Merit; then one entry per Skill

    private readonly int _hash; // immutable: hashed once (the build cache looks it up on every Compute)

    private MeritSet(int[] levels)
    {
        _levels = levels;
        int h = 17;
        foreach (var v in levels) h = h * 31 + v;
        _hash = h;
    }

    /// <summary>No merits.</summary>
    public static MeritSet None { get; } = new(new int[MeritCount + SkillInfo.Count]);

    /// <summary>
    /// Spec 01 §3: HP 15, MP 15, 15 in every attribute, 8 in every combat and magic skill (only the main job's
    /// own skills count, [Merit Points]), Critical Hit Rate 5, Enemy Critical Hit Rate 5, and the §3.2 group choices.
    /// </summary>
    public static MeritSet Capped(Job main)
    {
        var m = None.With(Merit.HP, 15).With(Merit.MP, 15)
            .With(Merit.STR, 15).With(Merit.DEX, 15).With(Merit.VIT, 15).With(Merit.AGI, 15)
            .With(Merit.INT, 15).With(Merit.MND, 15).With(Merit.CHR, 15)
            .With(Merit.CriticalHitRate, 5).With(Merit.EnemyCriticalHitRate, 5);
        foreach (var skill in Enum.GetValues<Skill>()) m = m.WithSkill(skill, 8);
        return main switch
        {
            Job.War => m.With(Merit.WarDoubleAttackRate, 5).With(Merit.WarBerserkRecast, 5),
            Job.Thf => m.With(Merit.ThfTripleAttackRate, 5).With(Merit.Group1Other, 5),
            Job.Sam => m.With(Merit.SamStoreTP, 5).With(Merit.SamZanshin, 5),
            Job.Nin => m.With(Merit.NinSubtleBlow, 5).With(Merit.Group1Other, 5).With(Merit.NinElementalNinjutsu, 5),
            Job.Blm => m.With(Merit.BlmElementalMagicAccuracy, 5),
            Job.Rng => m.With(Merit.RngRapidShot, 5).With(Merit.Group1Other, 5),
            Job.Rdm => m.With(Merit.RdmMagicAccuracy, 5).With(Merit.RdmAccuracy, 5),
            _ => m,
        };
    }

    public int this[Merit merit] => _levels[(int)merit];

    public int SkillLevels(Skill skill) => _levels[MeritCount + (int)skill];

    /// <summary>A copy with one merit at <paramref name="levels"/>; throws if a limit is broken.</summary>
    public MeritSet With(Merit merit, int levels)
    {
        var copy = (int[])_levels.Clone();
        copy[(int)merit] = levels;
        Validate(copy);
        return new MeritSet(copy);
    }

    /// <summary>A copy with one skill merit at <paramref name="levels"/> (+2 skill per level); throws if a limit is broken.</summary>
    public MeritSet WithSkill(Skill skill, int levels)
    {
        var copy = (int[])_levels.Clone();
        copy[MeritCount + (int)skill] = levels;
        Validate(copy);
        return new MeritSet(copy);
    }

    /// <summary>The job whose Group 1/2 item this is, or null for job-agnostic merits.</summary>
    internal static Job? GroupJob(Merit merit) => merit switch
    {
        Merit.WarDoubleAttackRate or Merit.WarBerserkRecast => Job.War,
        Merit.ThfTripleAttackRate => Job.Thf,
        Merit.SamStoreTP or Merit.SamZanshin => Job.Sam,
        Merit.NinSubtleBlow or Merit.NinElementalNinjutsu => Job.Nin,
        Merit.BlmElementalMagicAccuracy => Job.Blm,
        Merit.RngRapidShot => Job.Rng,
        Merit.RdmMagicAccuracy or Merit.RdmAccuracy => Job.Rdm,
        _ => null,
    };

    /// <summary>The level of a job-specific group merit if <paramref name="main"/> owns it, else 0.</summary>
    internal int GroupLevels(Merit merit, Job main) => GroupJob(merit) == main ? _levels[(int)merit] : 0;

    private static void Validate(int[] l)
    {
        static void Check(bool ok, string message) { if (!ok) throw new ArgumentException(message); }

        for (int i = 0; i < l.Length; i++)
            if (i != (int)Merit.Enmity) Check(l[i] >= 0, "Merit levels cannot be negative.");

        // HP/MP: 15 per item, 75 for the category.
        Check(l[(int)Merit.HP] <= 15 && l[(int)Merit.MP] <= 15, "HP and MP merits allow 15 levels each.");
        Check(l[(int)Merit.HP] + l[(int)Merit.MP] <= 75, "The HP/MP category allows 75 levels.");

        // Attributes: 15 each, 105 total.
        int attr = 0;
        for (var m = Merit.STR; m <= Merit.CHR; m++) { Check(l[(int)m] <= 15, "Attribute merits allow 15 levels each."); attr += l[(int)m]; }
        Check(attr <= 105, "The attribute category allows 105 levels.");

        // Skills: 8 each; combat 152, magic 112.
        int combat = 0, magic = 0;
        foreach (var s in Enum.GetValues<Skill>())
        {
            int v = l[MeritCount + (int)s];
            Check(v <= 8, "Skill merits allow 8 levels each.");
            if (s.IsCombat()) combat += v; else magic += v;
        }
        Check(combat <= 152, "The combat skill category allows 152 levels.");
        Check(magic <= 112, "The magic skill category allows 112 levels.");

        // Other: 5 each, 10 total (Enmity counts by its absolute value).
        int enmity = Math.Abs(l[(int)Merit.Enmity]);
        int[] other = [l[(int)Merit.CriticalHitRate], l[(int)Merit.EnemyCriticalHitRate], enmity, l[(int)Merit.SpellInterruptionRate]];
        foreach (var v in other) Check(v <= 5, "Other merits allow 5 levels each.");
        Check(other.Sum() <= 10, "The Other category allows 10 levels.");

        // Groups: 5 per item, 10 per job per group. The *Other items count against every job's group.
        foreach (var job in Enum.GetValues<Job>())
        {
            int g1 = l[(int)Merit.Group1Other], g2 = l[(int)Merit.Group2Other];
            for (var m = Merit.WarDoubleAttackRate; m <= Merit.Group2Other; m++)
            {
                Check(l[(int)m] <= 5, "Group merits allow 5 levels each.");
                if (GroupJob(m) != job) continue;
                if (m < Merit.Group1Other) g1 += l[(int)m]; else g2 += l[(int)m];
            }
            Check(g1 <= 10 && g2 <= 10, "Each merit group allows 10 levels.");
        }
    }

    public bool Equals(MeritSet? other) =>
        other is not null && (ReferenceEquals(this, other) || _levels.AsSpan().SequenceEqual(other._levels));

    public override bool Equals(object? obj) => Equals(obj as MeritSet);

    public override int GetHashCode() => _hash;
}
