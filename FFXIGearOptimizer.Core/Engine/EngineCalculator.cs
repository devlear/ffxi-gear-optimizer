using System.Globalization;
using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Enemies.Models;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.Spells;
using FFXIGearOptimizer.Engine;
using FFXIGearOptimizer.Engine.Buffs;
using FFXIGearOptimizer.Engine.Enemies;
using FFXIGearOptimizer.Engine.ItemEffects;
using FFXIGearOptimizer.Engine.Melee;
using FFXIGearOptimizer.Engine.Spells;
using FFXIGearOptimizer.Engine.WeaponSkills;
using AppSpell = FFXIGearOptimizer.Core.Spells.Models.Spell;
using EngineEnemy = FFXIGearOptimizer.Engine.Enemies.Enemy;
using EngineJob = FFXIGearOptimizer.Engine.Job;

namespace FFXIGearOptimizer.Core.Engine;

/// <summary>
/// The gear-independent half of an engine computation for one player and one set of buffs: the <see cref="CharacterBuild"/>, the buffs mapped to a <see cref="BuffSelection"/> and resolved
/// once, and the storm the spell and WS conditions read. Immutable and thread-safe; make one per run and reuse it for every
/// gear set. <see cref="Error"/> is set (and <see cref="Build"/> null) when the jobs or the build inputs are not valid.
/// </summary>
public sealed class EnginePlayerSetup
{
    internal EnginePlayerSetup(string mainJob, string subJob, BuffState? buffs, CharacterBuild? build, string? error,
        BuffSelection selection, BuffEffects effects, IReadOnlyList<EngineWarning> warnings)
    {
        MainJob = mainJob;
        SubJob = subJob;
        Buffs = buffs;
        Build = build;
        Error = error;
        Selection = selection;
        Effects = effects;
        Warnings = warnings;
        Storm = EngineMapping.StormElement(buffs);
    }

    public string MainJob { get; }
    public string SubJob { get; }

    /// <summary>The app's buffs the setup was made for (the spell conditions and casting time read them too).</summary>
    public BuffState? Buffs { get; }

    public CharacterBuild? Build { get; }
    public string? Error { get; }
    public bool Ok => Build is not null;

    /// <summary>The buffs as the engine takes them.</summary>
    public BuffSelection Selection { get; }

    /// <summary><see cref="Selection"/> resolved (the melee round and Mighty Strikes read it).</summary>
    public BuffEffects Effects { get; }

    /// <summary>The element of the player's storm, or null (spell and WS conditions, item effect weather).</summary>
    public Element? Storm { get; }

    /// <summary>Build and buff warnings (what the engine cannot take as picked).</summary>
    public IReadOnlyList<EngineWarning> Warnings { get; }
}

/// <summary>
/// A player computed by the engine: the gear as the engine found it, and the stat sheet
/// for a melee round's situation (item effects resolved with no weapon skill). <see cref="Stats"/> is null when
/// <see cref="Error"/> is set. <see cref="Warnings"/> holds the setup's warnings, then the gear's.
/// </summary>
public sealed record EnginePlayer(EnginePlayerSetup Setup, GearSet? Gear, PlayerStats? Stats, ItemEffectTotals ItemEffects,
    IReadOnlyList<GearSlot> EmptiedSlots, IReadOnlyList<EngineWarning> Warnings, string? Error)
{
    public bool Ok => Stats is not null;
}

/// <summary>The target after its debuffs (engine spec 03), or the reason there is none (a user-made enemy the engine rejects).</summary>
public sealed record EngineEnemySetup(EnemyStats? Stats, string? Error, IReadOnlyList<EngineWarning> Warnings)
{
    public bool Ok => Stats is not null;
}

/// <summary>
/// The app's calculations on the engine: player stats, weapon skills, spells and TP per hit. Each takes a setup made once
/// (<see cref="CreateSetup"/>, <see cref="CreateEnemy"/>) and an app gear set, translates them with <see cref="EngineMapping"/>
/// and calls the engine the way the comparison harness does (item effects resolved for the situation, then the stat sheet
/// with the same totals). Nothing is dropped silently: every result carries the warnings of its inputs, and a result the
/// engine cannot give carries its status and reason instead of a 0. Register as a singleton.
/// </summary>
public sealed class EngineCalculator(EngineMapping mapping)
{
    /// <summary>
    /// The item level the magical weapon skill formula is given for the weapon (spec 05 [A1]). The gear data has no item
    /// level; every weapon the optimizer works with is item level 119.
    /// </summary>
    public const int WeaponItemLevel = 119;

    /// <summary>A target for the enemy-independent parts of a melee round (TP per hit).</summary>
    private static readonly Lazy<EnemyStats> NeutralTarget = new(() =>
        EnemyCalculator.Apply(new EngineEnemy("(no target)", 1, 100, 100, 100, 100, 100, 100, 100, 0, 0, 0), DebuffSelection.None));

    public EngineMapping Mapping { get; } = mapping ?? throw new ArgumentNullException(nameof(mapping));

    private GameData Data => Mapping.Host.Data;

    // ------------------------------------------------------------------------------------------------ setups

    /// <summary>
    /// The player's build (<paramref name="inputs"/>, or the capped character when null) and buffs, mapped and resolved once.
    /// Never throws for bad user input: an unknown job or an invalid merit gives <see cref="EnginePlayerSetup.Error"/>.
    /// </summary>
    public EnginePlayerSetup CreateSetup(string mainJob, string subJob, BuffState? buffs, BuildInputs? inputs = null)
    {
        var buildMapping = inputs is null ? EngineMapping.CreateBuild(mainJob, subJob) : EngineMapping.CreateBuild(mainJob, subJob, inputs);
        if (buildMapping.Build is not { } build)
            return new(mainJob, subJob, buffs, null, buildMapping.Error, BuffSelection.None, BuffEffects.None, buildMapping.Warnings);

        var warnings = new List<EngineWarning>(buildMapping.Warnings);
        var buffMapping = Mapping.MapBuffs(buffs, build);
        warnings.AddRange(buffMapping.Warnings);
        warnings.AddRange(ConditionWarnings(buffs, build));
        var effects = buffMapping.Selection == BuffSelection.None || Data.Resolver is null
            ? BuffEffects.None
            : Data.Resolver.Resolve(buffMapping.Selection);
        return new(mainJob, subJob, buffs, build, null, buffMapping.Selection, effects, warnings);
    }

    /// <summary>
    /// <paramref name="enemy"/> with the target's debuffs and the player's party Geomancy debuffs (from <paramref name="buffs"/>)
    /// applied (spec 03). A user-made enemy the engine rejects gives <see cref="EngineEnemySetup.Error"/>.
    /// </summary>
    public static EngineEnemySetup CreateEnemy(EnemyDto enemy, DebuffState? debuffs, BuffState? buffs)
    {
        ArgumentNullException.ThrowIfNull(enemy);
        var debuffMapping = EngineMapping.MapDebuffs(debuffs, buffs);
        if (!EngineMapping.TryToEnemy(enemy, out var engineEnemy, out var error))
            return new(null, error, debuffMapping.Warnings);
        return new(EnemyCalculator.Apply(engineEnemy, debuffMapping.Selection), null, debuffMapping.Warnings);
    }

    // ------------------------------------------------------------------------------------------------ player

    /// <summary>The player with <paramref name="gear"/> (app slot key → item; null = empty).</summary>
    public EnginePlayer ComputePlayer(EnginePlayerSetup setup, IEnumerable<KeyValuePair<string, GearItem?>> gear)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(gear);
        var slots = gear as IReadOnlyCollection<KeyValuePair<string, GearItem?>> ?? gear.ToList();
        var gearMapping = Mapping.MapGear(slots);
        var warnings = new List<EngineWarning>(setup.Warnings);
        warnings.AddRange(gearMapping.Warnings);
        warnings.AddRange(EngineMapping.GearCoverageWarnings(slots, setup.Buffs));

        if (setup.Build is null)
            return new(setup, gearMapping.Gear, null, ItemEffectTotals.None, gearMapping.EmptiedSlots, warnings, setup.Error);
        var stats = StatsCore(setup, gearMapping.Gear, out var totals, out var error);
        return new(setup, gearMapping.Gear, stats, totals, gearMapping.EmptiedSlots, warnings, error);
    }

    /// <summary>
    /// The stat sheet of <paramref name="gear"/> in a melee round's situation (item effects resolved with no weapon skill and the
    /// storm's weather), as <see cref="ComputePlayer"/> and <see cref="ComputeSpell"/> use it; null with <paramref name="error"/>
    /// when the setup has no build or the engine rejects the input. The hill climb's hot path: no gear mapping, no warnings.
    /// </summary>
    internal PlayerStats? StatsCore(EnginePlayerSetup setup, GearSet gear, out ItemEffectTotals totals, out string? error)
    {
        totals = ItemEffectTotals.None;
        if (setup.Build is not { } build)
        {
            error = setup.Error;
            return null;
        }
        totals = Totals(gear, PlayerContext(setup));
        try
        {
            error = null;
            return StatCalculator.Compute(build, gear, setup.Selection, totals);
        }
        catch (ArgumentException e)
        {
            error = e.Message;
            return null;
        }
    }

    /// <summary>
    /// The stats the app's own casting-time code reads (<see cref="SpellTiming"/>), named as it reads them: "Fast Cast", "Gear Haste"
    /// (percent), "Magic Haste" (a fraction), every casting-time and recast gear key summed over the engine's gear, and the
    /// Arts / Grimoire ability keys of the app items (<see cref="GearAbilityStats"/>), which the engine does not carry.
    /// </summary>
    public static Dictionary<string, double> TimingStats(EnginePlayer player, IEnumerable<KeyValuePair<string, GearItem?>> gear)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(gear);
        return TimingStats(player.Stats, player.Gear, gear);
    }

    /// <summary><see cref="TimingStats(EnginePlayer, IEnumerable{KeyValuePair{string, GearItem?}})"/> from a stat sheet and the engine's gear.</summary>
    internal static Dictionary<string, double> TimingStats(PlayerStats? stats, GearSet? engineGear, IEnumerable<KeyValuePair<string, GearItem?>> gear)
    {
        var timing = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        if (stats is { } s)
        {
            timing["Fast Cast"] = s[Stat.FastCast];
            timing["Gear Haste"] = s[Stat.GearHaste];
            timing["Magic Haste"] = s[Stat.MagicHaste] / 100;
        }
        if (engineGear is { } g)
            foreach (var key in SpellTiming.AllCastTimeKeys.Concat(SpellTiming.AllRecastKeys))
            {
                double sum = 0;
                foreach (var slot in AllSlots)
                    if (g[slot] is { } item) sum += item.GetStat(key);
                if (sum != 0) timing[key] = sum;
            }
        foreach (var (key, item) in gear)
        {
            if (item is null || EngineMapping.ToSlot(key) is not { } slot || engineGear?[slot] is null) continue;
            foreach (var (abilityKey, value) in GearAbilityStats.KeyedStats(item))
                timing[abilityKey] = timing.GetValueOrDefault(abilityKey) + value;
        }
        return timing;
    }

    private static readonly GearSlot[] AllSlots = Enum.GetValues<GearSlot>();

    // ------------------------------------------------------------------------------------------------ weapon skills

    /// <summary>
    /// The expected damage of <paramref name="wsName"/> at <paramref name="tp"/> (1000–3000) on <paramref name="enemy"/>: physical
    /// (spec 04), magical or hybrid (spec 05). Item effects are resolved for this WS and TP and the storm's weather; Mighty
    /// Strikes, Sharpshot, Sneak Attack and Trick Attack are the WS options; the storm is the magical part's weather.
    /// </summary>
    public WsCalculationResult ComputeWs(EnginePlayerSetup setup, EngineEnemySetup enemy, string wsName, int tp,
        IEnumerable<KeyValuePair<string, GearItem?>> gear)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(enemy);
        ArgumentNullException.ThrowIfNull(gear);
        var slots = gear as IReadOnlyCollection<KeyValuePair<string, GearItem?>> ?? gear.ToList();
        var gearMapping = Mapping.MapGear(slots);
        var warnings = new List<EngineWarning>(setup.Warnings);
        warnings.AddRange(WsOptionWarnings(setup));
        warnings.AddRange(enemy.Warnings);
        warnings.AddRange(gearMapping.Warnings);
        warnings.AddRange(EngineMapping.GearCoverageWarnings(slots, setup.Buffs));

        WsCalculationResult Fail(CalculationStatus status, string reason) =>
            new(0, new Dictionary<string, object>()) { Status = status, Reason = reason, Warnings = warnings };

        if (setup.Build is null) return Fail(CalculationStatus.InvalidInput, setup.Error!);
        if (enemy.Stats is not { } target) return Fail(CalculationStatus.InvalidInput, enemy.Error!);
        if (tp is < 1000 or > 3000) return Fail(CalculationStatus.InvalidInput, $"TP {tp} is outside 1000–3000.");
        if (FindWeaponSkill(wsName) is not { } ws)
            return Fail(CalculationStatus.MissingData, MissingWeaponSkillReason(wsName));

        var breakdown = new Dictionary<string, object> { ["kind"] = ws.Kind.ToString(), ["tp"] = tp };
        var o = WsCore(setup, target, ws, tp, gearMapping.Gear, breakdown, warnings);
        if (o.Status != CalculationStatus.Ok) return Fail(o.Status, o.Reason!);
        return new(o.Damage, breakdown) { TpReturn = o.TpReturn, Warnings = warnings };
    }

    /// <summary>The engine's weapon skill called <paramref name="wsName"/>, or null.</summary>
    internal WeaponSkill? FindWeaponSkill(string? wsName) =>
        string.IsNullOrWhiteSpace(wsName) ? null : Data.WeaponSkills?.Find(wsName);

    internal static string MissingWeaponSkillReason(string? wsName) =>
        $"'{wsName}' is not in the engine's weapon skill data; it has no damage figure.";

    /// <summary>
    /// <see cref="ComputeWs"/>'s calculation on an engine gear set, for a setup with a build and a TP in 1000–3000. With
    /// <paramref name="breakdown"/> and <paramref name="warnings"/> null (the hill climb's hot path) nothing is allocated beyond the
    /// engine's own results; otherwise they are filled as <see cref="ComputeWs"/> reports them (the engine's notes only when Ok).
    /// </summary>
    internal EngineOutcome WsCore(EnginePlayerSetup setup, EnemyStats target, WeaponSkill ws, int tp, GearSet gearSet,
        Dictionary<string, object>? breakdown, List<EngineWarning>? warnings)
    {
        var build = setup.Build!;
        try
        {
            var totals = Totals(gearSet, new EffectContext(WeaponSkill: ws, TpSpent: tp, Weather: Weather(setup)));
            var stats = StatCalculator.Compute(build, gearSet, setup.Selection, totals);
            var options = WsOptionsFor(setup);
            var conditions = new WsConditions { Storm = setup.Storm };
            switch (ws.Kind)
            {
                case WsKind.Physical:
                {
                    var r = WeaponSkillCalculator.Physical(WsAttacker.From(stats, gearSet, totals), target, ws, tp, options);
                    if (r.Status != WsStatus.Ok) return EngineOutcome.Failed(ToStatus(r.Status), WsReason(ws, r.Status, r.Message));
                    if (breakdown is not null) AddPhysical(breakdown, r);
                    if (warnings is not null) Append(warnings, r.Warnings);
                    return new(CalculationStatus.Ok, (double)r.ExpectedDamage, (double)r.ExpectedTpReturn, null);
                }
                case WsKind.Hybrid:
                {
                    var p = WeaponSkillCalculator.PhysicalPartOfHybrid(WsAttacker.From(stats, gearSet, totals), target, ws, tp, options);
                    if (p.Status != WsStatus.Ok) return EngineOutcome.Failed(ToStatus(p.Status), WsReason(ws, p.Status, p.Message));
                    var caster = WsCaster.From(stats, gearSet, ws, WeaponItemLevel, totals);
                    var m = WeaponSkillCalculator.Hybrid(ws, caster, target, conditions, HybridPhysicalPart.From(p));
                    if (m.Status != WsStatus.Ok) return EngineOutcome.Failed(ToStatus(m.Status), WsReason(ws, m.Status, m.Reason));
                    if (breakdown is not null)
                    {
                        AddPhysical(breakdown, p);
                        breakdown["physical_part"] = (double)m.PhysicalPart;
                        breakdown["magical_part"] = (double)m.MagicalPart;
                        AddMagical(breakdown, m);
                    }
                    if (warnings is not null) Append(warnings, p.Warnings.Concat(m.Warnings.Select(w => w.ToString())));
                    return new(CalculationStatus.Ok, (double)m.ExpectedDamage, (double)p.ExpectedTpReturn, null);
                }
                case WsKind.Magical:
                {
                    var caster = WsCaster.From(stats, gearSet, ws, WeaponItemLevel, totals);
                    var m = WeaponSkillCalculator.Magical(ws, caster, target, tp, conditions);
                    if (m.Status != WsStatus.Ok) return EngineOutcome.Failed(ToStatus(m.Status), WsReason(ws, m.Status, m.Reason));
                    if (breakdown is not null) AddMagical(breakdown, m);
                    if (warnings is not null) Append(warnings, m.Warnings.Select(w => w.ToString()));
                    return new(CalculationStatus.Ok, (double)m.ExpectedDamage, (double)m.ExpectedTpReturn, null);
                }
                default:
                    return EngineOutcome.Failed(CalculationStatus.NoDamage, $"{ws.Name} deals no damage (the engine's data marks it so).");
            }
        }
        catch (ArgumentException e)
        {
            return EngineOutcome.Failed(CalculationStatus.InvalidInput, e.Message);
        }
    }

    private static WsOptions WsOptionsFor(EnginePlayerSetup setup)
    {
        var build = setup.Build!;
        bool thf = Thief(build);
        return new WsOptions
        {
            MightyStrikes = setup.Effects.AllMeleeHitsCritical,
            Sharpshot = setup.Selection.JobAbilities.Any(a => a.Ability == JobAbility.Sharpshot),
            SneakAttack = thf && setup.Buffs?.SneakAttack == true,
            TrickAttack = thf && setup.Buffs?.TrickAttack == true,
            ThiefMainJob = build.MainJob == EngineJob.Thf,
        };
    }

    /// <summary>Sneak Attack (THF 15) and Trick Attack (THF 30) need THF as the main job or the sub job (any sub job level reaches 30).</summary>
    private static bool Thief(CharacterBuild build) => build.MainJob == EngineJob.Thf || build.SubJob == EngineJob.Thf;

    internal static IEnumerable<EngineWarning> WsOptionWarnings(EnginePlayerSetup setup)
    {
        if (setup.Build is not { } build || Thief(build)) yield break;
        if (setup.Buffs?.SneakAttack == true) yield return new("Sneak Attack", "needs THF as the main or sub job; it is not applied.");
        if (setup.Buffs?.TrickAttack == true) yield return new("Trick Attack", "needs THF as the main or sub job; it is not applied.");
    }

    private static void AddPhysical(Dictionary<string, object> b, WsResult r)
    {
        b["ftp"] = (double)r.FtpFirstHit;
        b["ftp_other_hits"] = (double)r.FtpOtherHits;
        b["wsc"] = r.Wsc;
        b["effective_tp"] = r.EffectiveTp;
        b["expected_swings"] = (double)r.ExpectedSwings;
        b["first_hit_rate"] = (double)r.FirstHitRate;
        b["tp_return"] = (double)r.ExpectedTpReturn;
    }

    private static void AddMagical(Dictionary<string, object> b, WsDamageResult m)
    {
        if (m.Breakdown is not { } d) return;
        if (!b.ContainsKey("ftp")) b["ftp"] = (double)d.Ftp;
        if (!b.ContainsKey("wsc")) b["wsc"] = d.Wsc;
        b["dstat"] = d.DStat;
        b["magic_accuracy"] = d.MagicAccuracy;
        b["magic_evasion"] = d.MagicEvasion;
        b["magic_hit_rate"] = (double)d.HitRate;
    }

    private static string WsReason(WeaponSkill ws, WsStatus status, string? detail) => status switch
    {
        WsStatus.MissingData => $"The engine's data for {ws.Name} is incomplete ({detail}); it has no damage figure.",
        WsStatus.Unsupported => $"{ws.Name} is not supported by the engine ({detail}).",
        WsStatus.WeaponMismatch => $"{ws.Name} needs a {ws.WeaponType} weapon ({detail}).",
        WsStatus.NoDamage => $"{ws.Name} deals no damage ({detail}).",
        _ => $"{ws.Name}: {status} ({detail}).",
    };

    private static CalculationStatus ToStatus(WsStatus status) => status switch
    {
        WsStatus.Ok => CalculationStatus.Ok,
        WsStatus.Unsupported => CalculationStatus.Unsupported,
        WsStatus.NoDamage => CalculationStatus.NoDamage,
        WsStatus.NotPhysical => CalculationStatus.NotPhysical,
        WsStatus.MissingData => CalculationStatus.MissingData,
        WsStatus.WeaponMismatch => CalculationStatus.WeaponMismatch,
        _ => CalculationStatus.Unsupported,
    };

    // ------------------------------------------------------------------------------------------------ spells

    /// <summary>
    /// The expected damage of one cast of <paramref name="spell"/> (spec 08), matched by name in the engine's spell data. A
    /// magic burst is a 2-step skillchain that has lowered the target's resistance rank one step (100% → 115%). The storm,
    /// Klimaform, Ebullience, Futae (ninjutsu), Innin (ninjutsu, main NIN) and the Quick Draw and Futae job points are the
    /// spell conditions.
    /// </summary>
    public SpellCalculationResult ComputeSpell(EnginePlayerSetup setup, EngineEnemySetup enemy, AppSpell spell, bool magicBurst,
        IEnumerable<KeyValuePair<string, GearItem?>> gear)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(enemy);
        ArgumentNullException.ThrowIfNull(spell);
        ArgumentNullException.ThrowIfNull(gear);
        var slots = gear as IReadOnlyCollection<KeyValuePair<string, GearItem?>> ?? gear.ToList();
        var gearMapping = Mapping.MapGear(slots);
        var warnings = new List<EngineWarning>(setup.Warnings);
        warnings.AddRange(enemy.Warnings);
        warnings.AddRange(gearMapping.Warnings);
        warnings.AddRange(EngineMapping.GearCoverageWarnings(slots, setup.Buffs));

        SpellCalculationResult Fail(CalculationStatus status, string reason) =>
            new(0, 0, new Dictionary<string, double>()) { Status = status, Reason = reason, Warnings = warnings };

        if (setup.Build is null) return Fail(CalculationStatus.InvalidInput, setup.Error!);
        if (enemy.Stats is not { } target) return Fail(CalculationStatus.InvalidInput, enemy.Error!);
        if (FindSpell(spell.Name) is not { } engineSpell)
            return Fail(CalculationStatus.MissingData, MissingSpellReason(spell.Name));

        var breakdown = new Dictionary<string, double>();
        var o = SpellCore(setup, target, engineSpell, magicBurst, gearMapping.Gear, null, null, breakdown, warnings);
        if (o.Status != CalculationStatus.Ok) return Fail(o.Status, o.Reason!);
        return new(o.Damage, 0, breakdown) { Warnings = warnings };
    }

    /// <summary>The engine's damage spell called <paramref name="spellName"/>, or null.</summary>
    internal FFXIGearOptimizer.Engine.Spells.Spell? FindSpell(string? spellName) =>
        string.IsNullOrWhiteSpace(spellName) ? null : Data.Spells?.Find(spellName);

    internal static string MissingSpellReason(string? spellName) =>
        $"'{spellName}' is not in the engine's spell damage data; it has no damage figure.";

    /// <summary>
    /// <see cref="ComputeSpell"/>'s calculation on an engine gear set, for a setup with a build. <paramref name="stats"/> and
    /// <paramref name="totals"/> are the gear's sheet from <see cref="StatsCore"/> when the caller has it (the spell is cast in the
    /// same situation), else computed here. <paramref name="breakdown"/> and <paramref name="warnings"/> as in <see cref="WsCore"/>.
    /// </summary>
    internal EngineOutcome SpellCore(EnginePlayerSetup setup, EnemyStats target, FFXIGearOptimizer.Engine.Spells.Spell engineSpell,
        bool magicBurst, GearSet gearSet, PlayerStats? stats, ItemEffectTotals? totals, Dictionary<string, double>? breakdown,
        List<EngineWarning>? warnings)
    {
        var build = setup.Build!;
        try
        {
            if (stats is null || totals is null)
            {
                totals = Totals(gearSet, PlayerContext(setup));
                stats = StatCalculator.Compute(build, gearSet, setup.Selection, totals);
            }
            var caster = SpellCaster.From(stats, gearSet, build, totals);
            var r = SpellCalculator.Compute(engineSpell, caster, target, SpellConditionsFor(setup, engineSpell, magicBurst));
            if (r.Status != SpellStatus.Ok)
                return EngineOutcome.Failed(r.Status == SpellStatus.MissingData ? CalculationStatus.MissingData : CalculationStatus.Unsupported,
                    r.Status == SpellStatus.MissingData
                        ? $"The engine's data for {engineSpell.Name} is incomplete ({r.Reason}); it has no damage figure."
                        : $"{engineSpell.Name} cannot be cast for damage here ({r.Reason}).");
            if (breakdown is not null && r.Breakdown is { } d)
            {
                breakdown["D"] = d.D;
                breakdown["MagicAccuracy"] = d.MagicAccuracy;
                breakdown["MagicEvasion"] = d.MagicEvasion;
                breakdown["HitRate"] = (double)d.HitRate;
                breakdown["Mtdr"] = (double)d.Mtdr;
                if (d.MagicBurstPercent is { } mb) breakdown["MagicBurstPercent"] = mb;
                if (d.MagicBurstBonusPercent is { } mbb) breakdown["MagicBurstBonusPercent"] = mbb;
            }
            if (warnings is not null) Append(warnings, r.Warnings.Select(w => w.ToString()));
            return new(CalculationStatus.Ok, (double)r.ExpectedDamage, 0, null);
        }
        catch (ArgumentException e)
        {
            return EngineOutcome.Failed(CalculationStatus.InvalidInput, e.Message);
        }
    }

    private SpellConditions SpellConditionsFor(EnginePlayerSetup setup, FFXIGearOptimizer.Engine.Spells.Spell spell, bool magicBurst)
    {
        var build = setup.Build!;
        var buffs = setup.Buffs;
        bool ninjutsu = spell.Family == SpellFamily.Ninjutsu;
        bool quickDraw = spell.Family == SpellFamily.QuickDraw;
        bool burst = magicBurst && !quickDraw; // Quick Draw cannot burst (spec 08 §6)
        return new SpellConditions
        {
            Storm = setup.Storm,
            MagicBurstSteps = burst ? 2 : null,
            ResistanceRankPercent = burst ? 115 : 100,
            Ebullience = buffs?.Ebullience == true && Scholar(build),
            Klimaform = buffs?.Klimaform == true && Scholar(build),
            Futae = ninjutsu && buffs?.Futae == true && build.MainJob == EngineJob.Nin,
            FutaeMagicDamage = ninjutsu && buffs?.Futae == true && build.MainJob == EngineJob.Nin ? JobPointValue(build, "Futae Effect") : 0,
            // Innin's ninjutsu bonus starts at 30% and decays to 10% (spec 08 [A15]); the app takes it as just used.
            InninPercent = ninjutsu && setup.Selection.JobAbilities.Any(a => a.Ability == JobAbility.Innin) ? 30 : 0,
            QuickDrawJobPointDamage = quickDraw && build.MainJob == EngineJob.Cor ? JobPointValue(build, "Quick Draw Effect") : 0,
        };
    }

    /// <summary>Klimaform (SCH 46) and Ebullience (SCH 55) are in reach of SCH as the main job or any sub job level.</summary>
    private static bool Scholar(CharacterBuild build) => build.MainJob == EngineJob.Sch || build.SubJob == EngineJob.Sch;

    /// <summary>Warnings for spell-condition buffs the player's jobs cannot use (they are then not applied).</summary>
    private static IEnumerable<EngineWarning> ConditionWarnings(BuffState? buffs, CharacterBuild build)
    {
        if (buffs is null) yield break;
        if (!Scholar(build))
        {
            if (buffs.Klimaform) yield return new("Klimaform", "needs SCH as the main or sub job; it is not applied.");
            if (buffs.Ebullience) yield return new("Ebullience", "needs SCH as the main or sub job; it is not applied.");
        }
        if (buffs.Futae && build.MainJob != EngineJob.Nin) yield return new("Futae", "needs NIN as the main job; it is not applied.");
    }

    private int JobPointValue(CharacterBuild build, string category) =>
        Mapping.Host.JobPointCategory(build.MainJob, category) is { } c
            ? c.PerLevel * build.JobPoints.CategoryLevel(build.MainJob, c.Index)
            : 0;

    // ------------------------------------------------------------------------------------------------ TP

    /// <summary>TP per landed melee hit (spec 06) and the hits to 1000 TP.</summary>
    public TpCalculationResult ComputeTp(EnginePlayerSetup setup, IEnumerable<KeyValuePair<string, GearItem?>> gear)
    {
        var player = ComputePlayer(setup, gear);
        if (player.Stats is not { } stats)
            return new(0, 0) { Status = CalculationStatus.InvalidInput, Reason = player.Error, Warnings = player.Warnings };
        try
        {
            var round = MeleeRoundCalculator.Compute(stats, NeutralTarget.Value, MeleeLoadout.From(setup.Build!, player.Gear!),
                setup.Effects, player.ItemEffects);
            int tpPerHit = round.TpPerHit;
            return new(tpPerHit, tpPerHit > 0 ? (int)Math.Ceiling(1000.0 / tpPerHit) : 0) { Warnings = player.Warnings };
        }
        catch (ArgumentException e)
        {
            return new(0, 0) { Status = CalculationStatus.InvalidInput, Reason = e.Message, Warnings = player.Warnings };
        }
    }

    // ------------------------------------------------------------------------------------------------ helpers

    /// <summary>The item-effect situation of the player's sheet, a spell cast and a melee round: no weapon skill, the storm's weather.</summary>
    internal static EffectContext PlayerContext(EnginePlayerSetup setup) => new(Weather: Weather(setup));

    internal ItemEffectTotals Totals(GearSet gear, EffectContext context) =>
        Data.ItemEffects is { } catalog ? ItemEffectResolver.Resolve(catalog, gear, context) : ItemEffectTotals.None;

    /// <summary>The weather item effects see: the storm's, single weather (spec 05: the storm replaces area weather).</summary>
    private static WeatherCondition? Weather(EnginePlayerSetup setup) =>
        setup.Storm is { } storm ? new WeatherCondition(storm, false) : null;

    private static void Append(List<EngineWarning> warnings, IEnumerable<string> engineNotes)
    {
        foreach (var note in engineNotes) warnings.Add(new("Engine", note));
    }

    internal static string Format(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}

/// <summary>The figure of one engine calculation, or its status and the reason there is none.</summary>
internal readonly record struct EngineOutcome(CalculationStatus Status, double Damage, double TpReturn, string? Reason)
{
    public static EngineOutcome Failed(CalculationStatus status, string reason) => new(status, 0, 0, reason);
}
