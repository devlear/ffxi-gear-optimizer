using System.Collections.Concurrent;
using System.Text.Json;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.Spells;
using FFXIGearOptimizer.Engine;
using FFXIGearOptimizer.Engine.Enemies;
using FFXIGearOptimizer.Engine.ItemEffects;
using FFXIGearOptimizer.Engine.WeaponSkills;
using AppSpell = FFXIGearOptimizer.Core.Spells.Models.Spell;
using EngineSpell = FFXIGearOptimizer.Engine.Spells.Spell;

namespace FFXIGearOptimizer.Core.Engine;

/// <summary>
/// The hill climb's goals read from the engine. Per run (<see cref="ForRun"/>) it makes the <see cref="EnginePlayerSetup"/> (the
/// request's build, or the capped character when it carries none, and the run's buffs), the enemy after its debuffs, the weapon
/// skill and spell, translates each goal once (<see cref="EngineStatNames"/>), and maps every candidate item to its engine item
/// once. Per gear set it computes only what the goals read: the stat sheet (shared by stat goals, the spell and its timing) and
/// the weapon skill. The figures are <see cref="EngineCalculator"/>'s own (<see cref="EngineCalculator.StatsCore"/>,
/// <see cref="EngineCalculator.WsCore"/>, <see cref="EngineCalculator.SpellCore"/>), so the calculator and the hill climb agree.
/// A goal the engine cannot read is skipped with a warning, never read as 0. Only the user's own set's unknown items are reported:
/// a candidate the catalog lacks simply never helps (and is never chosen over an empty slot for its stats). Register as a singleton.
/// </summary>
public sealed class EngineHillClimbStats(EngineCalculator calculator, ISetBonusService? setBonuses = null) : IHillClimbStatSource
{
    private readonly EngineCalculator _calculator = calculator ?? throw new ArgumentNullException(nameof(calculator));

    public IHillClimbRunStats ForRun(HillClimbRunContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return new Run(_calculator, setBonuses?.Catalog ?? SetBonusCatalog.Empty, context);
    }

    /// <summary>The <see cref="BuildInputs"/> a run computes with: the request's own, or its levels and job points with capped merits.</summary>
    public static BuildInputs BuildOf(OptimizationRequest request) => request.Build ?? BuildInputs.From(request);

    /// <summary>The seconds a set with no Time to TP scores: one day, finite so a requirement's shortfall stays finite.</summary>
    public const double NoTimeToTp = 86400;

    private enum GoalKind { Skipped, Stat, GearTotal, WeaponSkill, Spell, CastTime, Recast, TimeToTp }

    internal sealed class Run : IHillClimbRunStats
    {
        private static readonly int SlotCount = Enum.GetValues<GearSlot>().Length;

        private readonly EngineCalculator _calculator;
        private readonly SetBonusCatalog _setBonuses;
        private readonly HillClimbRunContext _context;
        private readonly GameData _data;
        private readonly EnginePlayerSetup _setup;
        private readonly EngineEnemySetup? _enemy;
        private readonly WeaponSkill? _ws;
        private readonly EngineSpell? _spell;
        private readonly EngineStatTranslation[] _goals;
        private readonly GoalKind[] _kinds;
        private readonly bool _needStats;
        private readonly List<EngineWarning> _warnings = [];

        /// <summary>Each slot's candidates, mapped once when the run starts (read-only after, so safe to read in parallel).</summary>
        private readonly Dictionary<GearItem, Item?>[] _premapped;

        /// <summary>
        /// Any other item the run meets, by the name the catalog is searched with (a worker decodes a new copy of an off-list item
        /// in every batch; the catalog's answer depends on the name and slot only).
        /// </summary>
        private readonly ConcurrentDictionary<string, Item?>[] _late;

        public Run(EngineCalculator calculator, SetBonusCatalog setBonuses, HillClimbRunContext context)
        {
            _calculator = calculator;
            _setBonuses = setBonuses;
            _context = context;
            _data = calculator.Mapping.Host.Data;
            var request = context.Request;

            _setup = calculator.CreateSetup(context.MainJob, context.SubJob, context.Buffs, BuildOf(request));
            _warnings.AddRange(_setup.Warnings);
            if (!_setup.Ok)
                _warnings.Add(new("Character", $"{_setup.Error} No goal can be computed."));

            var names = request.Objectives.Select(o => o.Stat).Concat(request.Constraints.Select(c => c.Stat)).ToList();
            _goals = names.Select(n => EngineStatNames.Translate(n, context.WsName)).ToArray();
            _kinds = new GoalKind[_goals.Length];

            bool wantsWs = _goals.Any(g => g.Source == EngineStatSource.WeaponSkillDamage);
            bool wantsSpell = _goals.Any(g => g.Source == EngineStatSource.SpellDamage);
            bool wantsTp = _goals.Any(g => g.Source == EngineStatSource.TimeToTp);
            string? enemyProblem = null;
            if ((wantsWs || wantsSpell || wantsTp) && context.Enemy is { } enemy)
            {
                _enemy = EngineCalculator.CreateEnemy(enemy, context.Debuffs, context.Buffs);
                _warnings.AddRange(_enemy.Warnings);
                if (!_enemy.Ok) enemyProblem = _enemy.Error;
            }
            else enemyProblem = "No enemy is selected.";
            string? tpRangeProblem = context.Tp is < 1000 or > 3000 ? $"TP {context.Tp} is outside 1000–3000." : null;

            string? wsProblem = null;
            if (wantsWs)
            {
                if (string.IsNullOrWhiteSpace(context.WsName)) wsProblem = "No weapon skill is selected.";
                else if (calculator.FindWeaponSkill(context.WsName) is not { } ws)
                    wsProblem = EngineCalculator.MissingWeaponSkillReason(context.WsName);
                else if (tpRangeProblem is not null) wsProblem = tpRangeProblem;
                else _ws = ws;
                wsProblem ??= enemyProblem;
                if (_setup.Ok && wsProblem is null) _warnings.AddRange(EngineCalculator.WsOptionWarnings(_setup));
            }

            string? spellProblem = null;
            string? timingProblem = null;
            if (context.Spell is not { } appSpell) spellProblem = timingProblem = "No spell is selected.";
            else if (wantsSpell)
            {
                _spell = calculator.FindSpell(appSpell.Name);
                spellProblem = _spell is null ? EngineCalculator.MissingSpellReason(appSpell.Name) : enemyProblem;
            }

            string? tpProblem = tpRangeProblem ?? enemyProblem;

            for (int i = 0; i < _goals.Length; i++)
            {
                var goal = _goals[i];
                (_kinds[i], string? problem) = goal.Source switch
                {
                    EngineStatSource.Stat or EngineStatSource.NegatedStat => (GoalKind.Stat, null),
                    EngineStatSource.GearTotal => (GoalKind.GearTotal, null),
                    EngineStatSource.WeaponSkillDamage => _ws is not null && wsProblem is null ? (GoalKind.WeaponSkill, null) : (GoalKind.Skipped, wsProblem),
                    EngineStatSource.SpellDamage => _spell is not null && spellProblem is null ? (GoalKind.Spell, null) : (GoalKind.Skipped, spellProblem),
                    EngineStatSource.CastTime => timingProblem is null ? (GoalKind.CastTime, (string?)null) : (GoalKind.Skipped, timingProblem),
                    EngineStatSource.Recast => timingProblem is null ? (GoalKind.Recast, (string?)null) : (GoalKind.Skipped, timingProblem),
                    EngineStatSource.TimeToTp => tpProblem is null ? (GoalKind.TimeToTp, (string?)null) : (GoalKind.Skipped, tpProblem),
                    _ => (GoalKind.Skipped, goal.Reason),
                };
                if (_kinds[i] == GoalKind.Skipped)
                    _warnings.Add(new($"Goal \"{goal.Name}\"", $"is skipped: {problem ?? "it cannot be computed."}"));
            }
            _needStats = _kinds.Any(k => k is GoalKind.Stat or GoalKind.Spell or GoalKind.CastTime or GoalKind.Recast or GoalKind.TimeToTp);

            _premapped = new Dictionary<GearItem, Item?>[SlotCount];
            _late = new ConcurrentDictionary<string, Item?>[SlotCount];
            for (int s = 0; s < SlotCount; s++)
            {
                _premapped[s] = new Dictionary<GearItem, Item?>(ReferenceEqualityComparer.Instance);
                _late[s] = new ConcurrentDictionary<string, Item?>(StringComparer.Ordinal);
            }
            Item? Premap(string key, GearItem? item)
            {
                if (item is null || EngineMapping.ToSlot(key) is not { } slot) return null;
                var map = _premapped[(int)slot];
                if (map.TryGetValue(item, out var known)) return known;
                return map[item] = Lookup(item, slot);
            }
            foreach (var (key, list) in context.Candidates)
                foreach (var item in list) Premap(key, item);
            var unknown = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var (key, item) in request.CurrentGear)
                if (item is not null && EngineMapping.ToSlot(key) is not null && Premap(key, item) is null) unknown.Add($"{Shown(item)} ({key})");
            if (unknown.Count > 0)
                _warnings.Add(new("Gear", $"{unknown.Count} item(s) of the set are not in the engine's item catalog for their slot and count as empty: " +
                    string.Join(", ", unknown.Take(10)) + (unknown.Count > 10 ? ", …" : ".")));
        }

        public int GoalCount => _goals.Length;

        public bool IsSkipped(int goal) => _kinds[goal] == GoalKind.Skipped
            || (!_setup.Ok && _kinds[goal] is GoalKind.WeaponSkill or GoalKind.Spell or GoalKind.TimeToTp);

        public IReadOnlyList<EngineWarning> Warnings => _warnings;

        public void Read(IReadOnlyDictionary<string, GearItem?> set, Span<double> values)
        {
            values.Clear();
            if (!_setup.Ok) return;
            var gear = Gear(set);

            PlayerStats? stats = null;
            ItemEffectTotals totals = ItemEffectTotals.None;
            if (_needStats) stats = _calculator.StatsCore(_setup, gear, out totals, out _);
            Dictionary<string, double>? timing = null;
            double? ws = null, spell = null, timeToTp = null;

            for (int i = 0; i < _goals.Length; i++)
            {
                switch (_kinds[i])
                {
                    case GoalKind.Stat:
                        values[i] = stats is not null && _goals[i].TryRead(stats, out var v) ? v : 0;
                        break;
                    case GoalKind.GearTotal:
                        values[i] = _goals[i].TryRead(gear, out var total) ? total : 0;
                        break;
                    case GoalKind.WeaponSkill:
                        ws ??= Figure(_calculator.WsCore(_setup, _enemy!.Stats!, _ws!, _context.Tp, gear, null, null));
                        values[i] = ws.Value;
                        break;
                    case GoalKind.Spell:
                        spell ??= stats is null ? 0 : Figure(_calculator.SpellCore(_setup, _enemy!.Stats!, _spell!, _context.MagicBurst, gear,
                            stats, totals, null, null));
                        values[i] = spell.Value;
                        break;
                    case GoalKind.TimeToTp:
                        timeToTp ??= stats is null ? NoTimeToTp : Seconds(EngineCalculator.TimeToTpCore(_setup, _enemy!.Stats!, _context.Tp,
                            gear, stats, totals));
                        values[i] = timeToTp.Value;
                        break;
                    case GoalKind.CastTime:
                        timing ??= EngineCalculator.TimingStats(stats, gear, set);
                        values[i] = SpellTiming.CastTime(timing, _context.Spell!, _context.Buffs);
                        break;
                    case GoalKind.Recast:
                        timing ??= EngineCalculator.TimingStats(stats, gear, set);
                        values[i] = SpellTiming.Recast(timing, _context.Spell!);
                        break;
                }
            }
        }

        /// <summary>A set with no figure (the weapon cannot use the weapon skill, the engine's data is incomplete) scores 0.</summary>
        private static double Figure(EngineOutcome outcome) => outcome.Status == CalculationStatus.Ok ? outcome.Damage : 0;

        /// <summary>A set with no time (no TP gained, no melee weapon, an engine error) scores <see cref="NoTimeToTp"/>, never 0.</summary>
        private static double Seconds(TimeToTpOutcome outcome) =>
            outcome.Status == CalculationStatus.Ok && double.IsFinite(outcome.Seconds) ? outcome.Seconds : NoTimeToTp;

        public IReadOnlyList<EngineWarning> Explain(IReadOnlyDictionary<string, GearItem?> set)
        {
            ArgumentNullException.ThrowIfNull(set);
            var warnings = new List<EngineWarning>(_warnings);
            if (!_setup.Ok) return Distinct(warnings);
            warnings.AddRange(_calculator.ComputePlayer(_setup, set).Warnings);
            if (_kinds.Contains(GoalKind.WeaponSkill))
            {
                var r = _calculator.ComputeWs(_setup, _enemy!, _context.WsName!, _context.Tp, set);
                warnings.AddRange(r.Warnings);
                if (r.Status != CalculationStatus.Ok) warnings.Add(new(_context.WsName!, $"has no damage figure for this set: {r.Reason}"));
            }
            if (_kinds.Contains(GoalKind.Spell))
            {
                var r = _calculator.ComputeSpell(_setup, _enemy!, _context.Spell!, _context.MagicBurst, set);
                warnings.AddRange(r.Warnings);
                if (r.Status != CalculationStatus.Ok) warnings.Add(new(_context.Spell!.Name, $"has no damage figure for this set: {r.Reason}"));
            }
            if (_kinds.Contains(GoalKind.TimeToTp))
            {
                var r = _calculator.ComputeTimeToTp(_setup, _enemy!, _context.Tp, set);
                warnings.AddRange(r.Warnings);
                if (r.Status != CalculationStatus.Ok)
                    warnings.Add(new($"Goal \"{EngineStatNames.TimeToTp}\"", $"has no time for this set: {r.Reason}"));
            }
            return Distinct(warnings);
        }

        private static IReadOnlyList<EngineWarning> Distinct(List<EngineWarning> warnings) => warnings.Distinct().ToList();

        /// <summary>
        /// The item's numeric raw keys and the nested ability stats the timing goals read ("Grimoire: Spellcasting Time%",
        /// SpellTiming) as their own keys. An item the engine does not know counts as an empty slot: no stats.
        /// </summary>
        public IReadOnlyDictionary<string, double>? NarrowingStats(GearItem item, string slot)
        {
            ArgumentNullException.ThrowIfNull(item);
            if (EngineMapping.ToSlot(slot) is not { } s) return null;
            var stats = new Dictionary<string, double>(StringComparer.Ordinal);
            if (ItemFor(item, s) is not { } engineItem) return stats;
            foreach (var (key, value) in engineItem.Raw)
                if (value.ValueKind == JsonValueKind.Number) stats[key] = value.GetDouble();
            foreach (var (key, value) in GearAbilityStats.KeyedStats(item)) stats[key] = value;
            return stats;
        }

        public bool AlwaysKeep(GearItem item, string slot)
        {
            ArgumentNullException.ThrowIfNull(item);
            if (_setBonuses.IsSetPiece(item.Name)) return true;
            return EngineMapping.ToSlot(slot) is { } s && ItemFor(item, s) is { } engineItem
                && _data.ItemEffects?.For(engineItem).Count > 0;
        }

        private readonly ConcurrentDictionary<Item, string> _ammoKinds = new(ReferenceEqualityComparer.Instance);

        /// <summary>
        /// The item's weapon skill. Ammo the engine throws on its own (a shuriken) and ammo that needs a ranged weapon (an arrow)
        /// carry the same keys; which one it is ("Thrown" or "Ammo") shows in the engine's ranged stats with the item alone.
        /// </summary>
        public string? SkillOf(GearItem item, string slot)
        {
            ArgumentNullException.ThrowIfNull(item);
            if (EngineMapping.ToSlot(slot) is not { } s || ItemFor(item, s) is not { } engineItem) return item.SkillType;
            if (engineItem.WeaponSkill is { } skill) return skill.ToString();
            if (s == GearSlot.Ammo && _setup.Ok)
                return _ammoKinds.GetOrAdd(engineItem, ammo =>
                {
                    var gear = new GearSet(_data) { [GearSlot.Ammo] = ammo };
                    var stats = _calculator.StatsCore(_setup, gear, out _, out _);
                    return stats is not null && (stats[Stat.RangedAccuracy] != 0 || stats[Stat.RangedAttack] != 0) ? "Thrown" : "Ammo";
                });
            return item.SkillType;
        }

        /// <summary>The engine gear set of an app set; an item the engine does not know for its slot leaves the slot empty.</summary>
        private GearSet Gear(IReadOnlyDictionary<string, GearItem?> set)
        {
            var gear = new GearSet(_data);
            foreach (var (key, item) in set)
            {
                if (item is null || EngineMapping.ToSlot(key) is not { } slot) continue;
                if (ItemFor(item, slot) is { } engineItem) gear[slot] = engineItem;
            }
            return gear;
        }

        private Item? ItemFor(GearItem item, GearSlot slot)
        {
            if (_premapped[(int)slot].TryGetValue(item, out var found)) return found;
            string name = Shown(item);
            var late = _late[(int)slot];
            if (late.TryGetValue(name, out found)) return found;
            found = Lookup(item, slot);
            late.TryAdd(name, found);
            return found;
        }

        private int _lookups;

        /// <summary>Catalog lookups so far (tests: each item is mapped once per run).</summary>
        internal int LookupCount => Volatile.Read(ref _lookups);

        /// <summary>As <see cref="EngineMapping.MapGear"/>: Name2, or Name only when Name2 is blank.</summary>
        private Item? Lookup(GearItem item, GearSlot slot)
        {
            Interlocked.Increment(ref _lookups);
            return Shown(item) is { Length: > 0 } name && !string.IsNullOrWhiteSpace(name) ? _calculator.Mapping.Host.FindItem(name, slot) : null;
        }

        private static string Shown(GearItem item) => string.IsNullOrWhiteSpace(item.Name2) ? item.Name : item.Name2;
    }
}
