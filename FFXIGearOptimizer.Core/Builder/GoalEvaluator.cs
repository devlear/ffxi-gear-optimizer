namespace FFXIGearOptimizer.Core.Builder;

/// <summary>
/// Turns raw per-stat vectors (BaseAdjustment included) into scored totals, feasibility, shortfall
/// and a lexicographic objective. Vector index i corresponds to <see cref="ActiveGoals"/>[i].
/// </summary>
public sealed class GoalEvaluator
{
    private const double Epsilon = 1e-9;

    private readonly StatGoal[] _goals;
    private readonly double[] _caps;
    private readonly bool[] _max; // per goal: StatAggregation.Max (the largest item value counts, not the sum)
    private readonly int[] _priorities; // distinct Maximize/Minimize priorities, ascending
    private readonly int[] _priorityIndex; // per goal: index into _priorities, or -1 for requirements

    /// <param name="setBonuses">Gear set bonuses the search adds for the pieces a set holds; null for none.</param>
    public GoalEvaluator(IReadOnlyList<StatGoal> goals, Gear.SetBonusCatalog? setBonuses = null)
    {
        ArgumentNullException.ThrowIfNull(goals);
        _goals = goals.ToArray();
        _caps = new double[_goals.Length];
        _max = new bool[_goals.Length];

        for (var i = 0; i < _goals.Length; i++)
        {
            var g = _goals[i] ?? throw new ArgumentException($"Goal {i + 1} is null.", nameof(goals));
            BuilderStatDefinition def;
            try { def = BuilderStatCatalog.Get(g.StatId); }
            catch (KeyNotFoundException) { throw new ArgumentException($"Unknown stat '{g.StatId}'.", nameof(goals)); }

            if (g.Kind is StatGoalKind.AtLeast or StatGoalKind.AtMost && g.Value == null)
                throw new ArgumentException($"Goal '{g.StatId}' ({g.Kind}) requires a Value.", nameof(goals));

            _caps[i] = g.Cap ?? def.DefaultCap ?? double.PositiveInfinity;
            _max[i] = def.Aggregation == StatAggregation.Max;
        }

        _priorities = _goals
            .Where(g => g.Kind is StatGoalKind.Maximize or StatGoalKind.Minimize)
            .Select(g => g.Priority).Distinct().OrderBy(p => p).ToArray();
        SetBonuses = BuilderSetBonuses.Create(setBonuses, _goals);
        _priorityIndex = _goals
            .Select(g => g.Kind is StatGoalKind.Maximize or StatGoalKind.Minimize
                ? Array.IndexOf(_priorities, g.Priority)
                : -1)
            .ToArray();
    }

    public IReadOnlyList<StatGoal> ActiveGoals => _goals;

    /// <summary>The set bonuses that move an active goal; null when none do.</summary>
    internal BuilderSetBonuses? SetBonuses { get; }

    /// <summary>
    /// The start of every set's raw vector. A Max stat starts at max(0, BaseAdjustment), so it stays >= 0 and
    /// adding an item can only raise it (the search's bounds rely on that).
    /// </summary>
    public double[] BaseVector() =>
        _goals.Select((g, i) => _max[i] ? Math.Max(0, g.BaseAdjustment) : g.BaseAdjustment).ToArray();

    /// <summary>True when goal i's stat takes the largest item value rather than the sum (<see cref="StatAggregation.Max"/>).</summary>
    public bool IsMax(int i) => _max[i];

    /// <summary>
    /// Adds a choice's (or item's) vector <paramref name="b"/> to <paramref name="a"/>: a sum per stat, or the
    /// larger value for a Max stat. <paramref name="into"/> may be <paramref name="a"/>.
    /// </summary>
    public void Combine(ReadOnlySpan<double> a, ReadOnlySpan<double> b, Span<double> into)
    {
        for (var i = 0; i < into.Length; i++)
            into[i] = _max[i] ? Math.Max(a[i], b[i]) : a[i] + b[i];
    }

    /// <summary>Goal.Cap ?? catalogue default ?? +infinity.</summary>
    public double EffectiveCap(int i) => _caps[i];

    private static bool IsRequirement(StatGoal g) => g.Kind is StatGoalKind.AtLeast or StatGoalKind.AtMost;

    private bool Met(int i, double raw) => _goals[i].Kind switch
    {
        StatGoalKind.AtLeast => raw >= _goals[i].Value!.Value - Epsilon,
        StatGoalKind.AtMost => raw <= _goals[i].Value!.Value + Epsilon,
        _ => true
    };

    /// <summary>Raw distance from an unmet requirement, in the stat's unit; 0 when met or not a requirement.</summary>
    private double GapOf(int i, double raw)
    {
        var g = _goals[i];
        if (!IsRequirement(g)) return 0;
        var required = g.Value!.Value;
        var gap = g.Kind == StatGoalKind.AtLeast ? required - raw : raw - required;
        return gap <= Epsilon ? 0 : gap;
    }

    private double ShortfallOf(int i, double raw)
    {
        var gap = GapOf(i, raw);
        return gap == 0 ? 0 : gap / Math.Max(Math.Abs(_goals[i].Value!.Value), 1);
    }

    /// <summary>Raw value, clamped by the cap: min(raw, cap), or max(raw, -cap) for Minimize.</summary>
    private double Scored(int i, double raw) => _goals[i].Kind switch
    {
        StatGoalKind.Minimize => Math.Max(raw, -_caps[i]),
        StatGoalKind.AtMost => raw,
        _ => Math.Min(raw, _caps[i])
    };

    /// <summary>True when every AtLeast/AtMost requirement holds. Caps do not affect feasibility.</summary>
    public bool IsFeasible(ReadOnlySpan<double> raw)
    {
        for (var i = 0; i < _goals.Length; i++)
            if (!Met(i, raw[i])) return false;
        return true;
    }

    /// <summary>Sum over unmet requirements of the normalized shortfall.</summary>
    public double Shortfall(ReadOnlySpan<double> raw)
    {
        double total = 0;
        for (var i = 0; i < _goals.Length; i++)
            total += ShortfallOf(i, raw[i]);
        return total;
    }

    /// <summary>One entry per distinct priority, ascending; larger is better.</summary>
    public double[] Objective(ReadOnlySpan<double> raw)
    {
        var terms = new double[_priorities.Length];
        ObjectiveInto(raw, terms);
        return terms;
    }

    /// <summary>Number of entries in <see cref="Objective"/> (distinct Maximize/Minimize priorities).</summary>
    public int ObjectiveLength => _priorities.Length;

    /// <summary>Allocation-free <see cref="Objective"/>: writes the terms into <paramref name="terms"/>.</summary>
    public void ObjectiveInto(ReadOnlySpan<double> raw, Span<double> terms)
    {
        terms[.._priorities.Length].Clear();
        for (var i = 0; i < _goals.Length; i++)
        {
            var p = _priorityIndex[i];
            if (p < 0) continue;
            var scored = Scored(i, raw[i]);
            terms[p] += _goals[i].Kind == StatGoalKind.Minimize ? -scored : scored;
        }
    }

    /// <summary>Lexicographic comparison with epsilon 1e-9; positive when a is better.</summary>
    public static int Compare(double[] a, double[] b) => CompareSpans(a, b);

    /// <summary>Span form of <see cref="Compare"/>.</summary>
    public static int CompareSpans(ReadOnlySpan<double> a, ReadOnlySpan<double> b)
    {
        var n = Math.Min(a.Length, b.Length);
        for (var i = 0; i < n; i++)
        {
            var d = a[i] - b[i];
            if (d > Epsilon) return 1;
            if (d < -Epsilon) return -1;
        }
        return 0;
    }

    public IReadOnlyList<StatTotal> Totals(ReadOnlySpan<double> raw)
    {
        var result = new StatTotal[_goals.Length];
        for (var i = 0; i < _goals.Length; i++)
        {
            double? cap = double.IsPositiveInfinity(_caps[i]) ? null : _caps[i];
            result[i] = new StatTotal(_goals[i].StatId, raw[i], Scored(i, raw[i]), cap, _goals[i],
                Met(i, raw[i]), ShortfallOf(i, raw[i]), GapOf(i, raw[i]));
        }
        return result;
    }
}
