using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Builder;

/// <summary>
/// Raw vector layout: entries [0, goals) hold each goal's BaseAdjustment + the run's stat base (Sum goals) + its items' contributions (a derived
/// goal's entry only its BaseAdjustment); then, per derived goal, one entry per component holding Direction × the
/// items' key total, so a larger entry always helps. A derived goal's value is
/// Value(base + Direction × entry per component, base and entry summed over the component's keys) + its BaseAdjustment.
/// </summary>
public sealed class GoalEvaluator
{
    private const double Epsilon = 1e-9;

    private readonly StatGoal[] _goals;
    private readonly BuilderStatDefinition[] _defs;
    private readonly double[] _caps;
    private readonly bool[] _max;
    private readonly int[] _priorities;
    private readonly int[] _priorityIndex;
    private readonly int[] _componentStart;
    private readonly DerivedComponent[] _components;
    private readonly double[] _componentBase;
    private readonly double[] _goalBase;
    private readonly DerivedContext _context;
    private readonly ThreadLocal<Dictionary<string, double>[]>? _scratch;

    public GoalEvaluator(IReadOnlyList<StatGoal> goals, Gear.SetBonusCatalog? setBonuses = null,
        DerivedContext? context = null, IReadOnlyDictionary<string, double>? statBase = null)
    {
        ArgumentNullException.ThrowIfNull(goals);
        _goals = goals.ToArray();
        _defs = new BuilderStatDefinition[_goals.Length];
        _caps = new double[_goals.Length];
        _componentStart = new int[_goals.Length];
        _context = context is null ? new DerivedContext(null, null) : context with { Buffs = context.Buffs?.Clone() };
        var components = new List<DerivedComponent>();
        var engineGoals = new List<int>();

        for (var i = 0; i < _goals.Length; i++)
        {
            var g = _goals[i] ?? throw new ArgumentException($"Goal {i + 1} is null.", nameof(goals));
            BuilderStatDefinition def;
            try { def = BuilderStatCatalog.Get(g.StatId); }
            catch (KeyNotFoundException) { throw new ArgumentException($"Unknown stat '{g.StatId}'.", nameof(goals)); }

            if (g.Kind is StatGoalKind.AtLeast or StatGoalKind.AtMost && g.Value == null)
                throw new ArgumentException($"Goal '{g.StatId}' ({g.Kind}) requires a Value.", nameof(goals));

            if (def.EngineGoal)
            {
                var lowerKind = g.Kind is StatGoalKind.Minimize or StatGoalKind.AtMost;
                if (def.EngineGoalLowerIsBetter && !lowerKind)
                    throw new ArgumentException($"{def.Id} can only be minimized or capped with At most.", nameof(goals));
                if (!def.EngineGoalLowerIsBetter && lowerKind)
                    throw new ArgumentException($"{def.Id} can only be maximized or required with At least.", nameof(goals));
                if (def.EngineGoalLowerIsBetter && g.Cap is { } engineCap && !double.IsPositiveInfinity(engineCap))
                    throw new ArgumentException($"{def.Id} has no cap.", nameof(goals));
                if (engineGoals.Count > 0)
                    throw new ArgumentException(BuilderGoalValidation.TwoEngineGoals, nameof(goals));
                engineGoals.Add(i);
            }

            _defs[i] = def;
            _caps[i] = g.Cap ?? def.DefaultCap ?? double.PositiveInfinity;
            _componentStart[i] = -1;
            if (def.Derived is { } derived)
            {
                ValidateDerived(g, def, derived, _context);
                _componentStart[i] = _goals.Length + components.Count;
                components.AddRange(derived.Components);
            }
        }

        EngineGoals = engineGoals;
        _components = components.ToArray();
        VectorLength = _goals.Length + _components.Length;
        _max = new bool[VectorLength];
        for (var i = 0; i < _goals.Length; i++) _max[i] = _defs[i].Aggregation == StatAggregation.Max;

        var stats = statBase ?? new Dictionary<string, double>();
        _goalBase = _goals.Select((g, i) => IsDerived(i) || _max[i] || _defs[i].EngineGoal ? 0 : stats.GetValueOrDefault(g.StatId, 0)).ToArray();
        _componentBase = _components.Select(c => c.Keys.Sum(k => stats.GetValueOrDefault(k, 0))).ToArray();
        if (_components.Length > 0)
            _scratch = new ThreadLocal<Dictionary<string, double>[]>(() =>
                _goals.Select(_ => stats.ToDictionary(kv => kv.Key, kv => kv.Value)).ToArray());

        _priorities = _goals
            .Where(g => g.Kind is StatGoalKind.Maximize or StatGoalKind.Minimize)
            .Select(g => g.Priority).Distinct().OrderBy(p => p).ToArray();
        _priorityIndex = _goals
            .Select(g => g.Kind is StatGoalKind.Maximize or StatGoalKind.Minimize
                ? Array.IndexOf(_priorities, g.Priority)
                : -1)
            .ToArray();
        SetBonuses = BuilderSetBonuses.Create(setBonuses, this);
    }

    private static void ValidateDerived(StatGoal g, BuilderStatDefinition def, DerivedStat derived, DerivedContext context)
    {
        var lowerKind = g.Kind is StatGoalKind.Minimize or StatGoalKind.AtMost;
        if (derived.LowerIsBetter && !lowerKind)
            throw new ArgumentException($"{def.Id} can only be minimized or capped with At most.", "goals");
        if (!derived.LowerIsBetter && lowerKind)
            throw new ArgumentException($"{def.Id} can only be maximized or required with At least.", "goals");
        if (derived.LowerIsBetter && g.Cap is { } cap && !double.IsPositiveInfinity(cap))
            throw new ArgumentException($"{def.Id} has no cap.", "goals");
        if (derived.NeedsSpell && context.Spell == null)
            throw new ArgumentException($"{def.Id} needs a selected spell.", "goals");
    }

    public IReadOnlyList<StatGoal> ActiveGoals => _goals;

    public IReadOnlyList<int> EngineGoals { get; }

    public int VectorLength { get; }

    internal BuilderSetBonuses? SetBonuses { get; }

    internal bool IsDerived(int goal) => _componentStart[goal] >= 0;

    internal IEnumerable<int> ComponentEntries(int goal) =>
        IsDerived(goal) ? Enumerable.Range(_componentStart[goal], _defs[goal].Derived!.Components.Count) : [];

    public double[] BaseVector()
    {
        var v = new double[VectorLength];
        for (var i = 0; i < _goals.Length; i++)
        {
            if (BaseAdjustmentEntry(i) is int entry) v[entry] += _goals[i].BaseAdjustment;
            else v[i] = _max[i] ? Math.Max(0, _goals[i].BaseAdjustment) : _goals[i].BaseAdjustment + _goalBase[i];
        }
        return v;
    }

    private int? BaseAdjustmentEntry(int goal)
    {
        if (_defs[goal].Derived?.BaseAdjustmentKey is not { } key) return null;
        var components = _defs[goal].Derived!.Components;
        for (var k = 0; k < components.Count; k++)
            if (components[k].Key == key) return _componentStart[goal] + k;
        return null;
    }

    public bool IsMax(int i) => _max[i];

    public bool LowerIsBetter(int i) =>
        i < _goals.Length && _goals[i].Kind is StatGoalKind.Minimize or StatGoalKind.AtMost;

    public double[] ItemVector(GearItem? item, string? weather = null, string? slot = null)
    {
        var v = new double[VectorLength];
        if (item == null) return v;
        for (var i = 0; i < _goals.Length; i++)
            if (!IsDerived(i) && !_defs[i].EngineGoal) v[i] = GearStatReader.Contribution(item, _defs[i], weather, slot);
        for (var k = 0; k < _components.Length; k++)
        {
            double sum = 0;
            foreach (var key in _components[k].Keys) sum += GearStatReader.Get(item, key, weather, slot) + AbilityStat(item, key);
            v[_goals.Length + k] = _components[k].Direction * sum + 0.0;
        }
        return v;
    }

    private static double AbilityStat(GearItem item, string key)
    {
        if (item.AbilityStats is not { Count: > 0 }) return 0;
        double sum = 0;
        foreach (var (abilityKey, value) in Gear.GearAbilityStats.KeyedStats(item))
            if (abilityKey == key) sum += value;
        return sum;
    }

    public void Combine(ReadOnlySpan<double> a, ReadOnlySpan<double> b, Span<double> into)
    {
        for (var i = 0; i < into.Length; i++)
            into[i] = _max[i] ? Math.Max(a[i], b[i]) : a[i] + b[i];
    }

    public double EffectiveCap(int i) => _caps[i];

    private double GoalValue(int i, ReadOnlySpan<double> raw)
    {
        var start = _componentStart[i];
        if (start < 0) return raw[i];
        var derived = _defs[i].Derived!;
        var stats = _scratch!.Value![i];
        var components = derived.Components;
        var offset = start - _goals.Length;
        for (var k = 0; k < components.Count; k++) stats[components[k].Key] = _componentBase[offset + k];
        for (var k = 0; k < components.Count; k++) stats[components[k].Key] += components[k].Direction * raw[start + k];
        return derived.Value(stats, _context) + raw[i];
    }

    private static bool IsRequirement(StatGoal g) => g.Kind is StatGoalKind.AtLeast or StatGoalKind.AtMost;

    private bool Met(int i, double value) => _goals[i].Kind switch
    {
        StatGoalKind.AtLeast => value >= _goals[i].Value!.Value - Epsilon,
        StatGoalKind.AtMost => value <= _goals[i].Value!.Value + Epsilon,
        _ => true
    };

    private double GapOf(int i, double value)
    {
        var g = _goals[i];
        if (!IsRequirement(g)) return 0;
        var required = g.Value!.Value;
        var gap = g.Kind == StatGoalKind.AtLeast ? required - value : value - required;
        return gap <= Epsilon ? 0 : gap;
    }

    // Normalized shortfall: gap / max(|required|, 1).
    private double ShortfallOf(int i, double value)
    {
        var gap = GapOf(i, value);
        return gap == 0 ? 0 : gap / Math.Max(Math.Abs(_goals[i].Value!.Value), 1);
    }

    // Scored: min(value, cap), or max(value, -cap) for Minimize.
    private double Scored(int i, double value) => _goals[i].Kind switch
    {
        StatGoalKind.Minimize => Math.Max(value, -_caps[i]),
        StatGoalKind.AtMost => value,
        _ => Math.Min(value, _caps[i])
    };

    public bool IsFeasible(ReadOnlySpan<double> raw)
    {
        for (var i = 0; i < _goals.Length; i++)
            if (!Met(i, GoalValue(i, raw))) return false;
        return true;
    }

    public double Shortfall(ReadOnlySpan<double> raw)
    {
        double total = 0;
        for (var i = 0; i < _goals.Length; i++)
            total += ShortfallOf(i, GoalValue(i, raw));
        return total;
    }

    public double[] Objective(ReadOnlySpan<double> raw)
    {
        var terms = new double[_priorities.Length];
        ObjectiveInto(raw, terms);
        return terms;
    }

    public int ObjectiveLength => _priorities.Length;

    public void ObjectiveInto(ReadOnlySpan<double> raw, Span<double> terms)
    {
        terms[.._priorities.Length].Clear();
        for (var i = 0; i < _goals.Length; i++)
        {
            var p = _priorityIndex[i];
            if (p < 0) continue;
            var scored = Scored(i, GoalValue(i, raw));
            terms[p] += _goals[i].Kind == StatGoalKind.Minimize ? -scored : scored;
        }
    }

    public static int Compare(double[] a, double[] b) => CompareSpans(a, b);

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
            var value = GoalValue(i, raw);
            result[i] = new StatTotal(_goals[i].StatId, value, Scored(i, value), cap, _goals[i],
                Met(i, value), ShortfallOf(i, value), GapOf(i, value));
        }
        return result;
    }
}
