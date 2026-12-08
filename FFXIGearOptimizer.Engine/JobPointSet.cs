namespace FFXIGearOptimizer.Engine;

/// <summary>
/// Job points per job: total spent (0–2100) and the level (0–20) of each of the job's 10 categories, indexed in the
/// order of that job's <c>allJobPointCategories</c> in the rebuilt job_gifts.json ([Job Points] page order).
/// Immutable with value equality. Only the main job's entry is used (spec 01 §2.1).
/// </summary>
public sealed class JobPointSet : IEquatable<JobPointSet>
{
    public const int MaxSpent = 2100;
    public const int CategoriesPerJob = 10;
    public const int MaxCategoryLevel = 20;

    private readonly int[] _spent;      // per job
    private readonly int[] _categories; // job * 10 + category

    private readonly int _hash; // immutable: hashed once (the build cache looks it up on every Compute)

    private JobPointSet(int[] spent, int[] categories)
    {
        _spent = spent;
        _categories = categories;
        int h = 17;
        foreach (var v in _spent) h = h * 31 + v;
        foreach (var v in _categories) h = h * 31 + v;
        _hash = h;
    }

    public static JobPointSet None { get; } = new(new int[JobInfo.Count], new int[JobInfo.Count * CategoriesPerJob]);

    /// <summary>2,100 JP spent in <paramref name="main"/> with all 10 categories at 20 (spec 01 §3.1).</summary>
    public static JobPointSet Capped(Job main)
    {
        var set = None.WithSpent(main, MaxSpent);
        for (int c = 0; c < CategoriesPerJob; c++) set = set.WithCategory(main, c, MaxCategoryLevel);
        return set;
    }

    public int Spent(Job job) => _spent[(int)job];

    public int CategoryLevel(Job job, int category) => _categories[(int)job * CategoriesPerJob + category];

    /// <summary>A copy with <paramref name="job"/>'s total spent set; throws outside 0–2100 or below the categories' cost.</summary>
    public JobPointSet WithSpent(Job job, int spent)
    {
        var s = (int[])_spent.Clone();
        s[(int)job] = spent;
        var result = new JobPointSet(s, _categories);
        result.Validate(job);
        return result;
    }

    /// <summary>
    /// A copy with one category level set. Raises the job's total spent if needed to cover the categories
    /// (a level-L category costs 1+2+…+L JP, [Job Points]).
    /// </summary>
    public JobPointSet WithCategory(Job job, int category, int level)
    {
        if (category is < 0 or >= CategoriesPerJob) throw new ArgumentException("A job has 10 job point categories.", nameof(category));
        if (level is < 0 or > MaxCategoryLevel) throw new ArgumentException("A job point category has 0–20 levels.", nameof(level));
        var c = (int[])_categories.Clone();
        c[(int)job * CategoriesPerJob + category] = level;
        var s = (int[])_spent.Clone();
        s[(int)job] = Math.Max(s[(int)job], CategoryCost(c, job));
        var result = new JobPointSet(s, c);
        result.Validate(job);
        return result;
    }

    private int CategoryCost(Job job) => CategoryCost(_categories, job);

    private static int CategoryCost(int[] categories, Job job)
    {
        int cost = 0;
        for (int i = 0; i < CategoriesPerJob; i++) { int l = categories[(int)job * CategoriesPerJob + i]; cost += l * (l + 1) / 2; }
        return cost;
    }

    private void Validate(Job job)
    {
        int spent = _spent[(int)job];
        if (spent is < 0 or > MaxSpent) throw new ArgumentException("Job points spent must be 0–2100.");
        if (spent < CategoryCost(job)) throw new ArgumentException("Job points spent cannot be less than the categories' cost.");
    }

    public bool Equals(JobPointSet? other) =>
        other is not null && (ReferenceEquals(this, other)
            || (_spent.AsSpan().SequenceEqual(other._spent) && _categories.AsSpan().SequenceEqual(other._categories)));

    public override bool Equals(object? obj) => Equals(obj as JobPointSet);

    public override int GetHashCode() => _hash;
}

/// <summary>Jobs, master level, merits and job points (spec 01 §2.1).</summary>
public sealed record CharacterBuild(Job MainJob, Job SubJob, int MasterLevel, MeritSet Merits, JobPointSet JobPoints)
{
    public const int MaxMasterLevel = 50;

    public Job MainJob { get; init; } = Enum.IsDefined(MainJob) ? MainJob : throw new ArgumentException("Unknown main job.", nameof(MainJob));

    public Job SubJob { get; init; } = SubJob == MainJob
        ? throw new ArgumentException("The sub job must differ from the main job.", nameof(SubJob))
        : Enum.IsDefined(SubJob) ? SubJob : throw new ArgumentException("Unknown sub job.", nameof(SubJob));

    /// <summary>0–50 ([Master Levels]: "the cap on Master Levels is 50 per job").</summary>
    public int MasterLevel { get; init => field = CheckMasterLevel(value); } = CheckMasterLevel(MasterLevel);

    private static int CheckMasterLevel(int value) => value is >= 0 and <= MaxMasterLevel
        ? value : throw new ArgumentException("Master level must be 0–50.", nameof(MasterLevel));

    public MeritSet Merits { get; init; } = Merits ?? throw new ArgumentNullException(nameof(Merits));

    public JobPointSet JobPoints { get; init; } = JobPoints ?? throw new ArgumentNullException(nameof(JobPoints));

    /// <summary>Spec 01 §5.1: min(99, 49 + floor(ML / 5)).</summary>
    public int SubJobLevel => Math.Min(99, 49 + MasterLevel / 5);

    /// <summary>The capped default (spec 01 §3): ML 50, capped merits, 2,100 JP and every gift in the main job.</summary>
    public static CharacterBuild Capped(Job main, Job sub) =>
        new(main, sub, MaxMasterLevel, MeritSet.Capped(main), JobPointSet.Capped(main));
}
