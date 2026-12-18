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

    public BuffState? Buffs { get; }

    public CharacterBuild? Build { get; }
    public string? Error { get; }
    public bool Ok => Build is not null;

    public BuffSelection Selection { get; }

    public BuffEffects Effects { get; }

    public Element? Storm { get; }

    public IReadOnlyList<EngineWarning> Warnings { get; }

    public NinjutsuMeritExtra NinjutsuExtra { get; init; } = NinjutsuMeritExtra.None;
}

public sealed record EnginePlayer(EnginePlayerSetup Setup, GearSet? Gear, PlayerStats? Stats, ItemEffectTotals ItemEffects,
    IReadOnlyList<GearSlot> EmptiedSlots, IReadOnlyList<EngineWarning> Warnings, string? Error)
{
    public bool Ok => Stats is not null;
}

public sealed record EngineEnemySetup(EnemyStats? Stats, string? Error, IReadOnlyList<EngineWarning> Warnings)
{
    public bool Ok => Stats is not null;
}

public sealed class EngineCalculator(EngineMapping mapping)
{
    public const int WeaponItemLevel = 119;

    private static readonly Lazy<EnemyStats> NeutralTarget = new(() =>
        EnemyCalculator.Apply(new EngineEnemy("(no target)", 1, 100, 100, 100, 100, 100, 100, 100, 0, 0, 0), DebuffSelection.None));

    public EngineMapping Mapping { get; } = mapping ?? throw new ArgumentNullException(nameof(mapping));

    private GameData Data => Mapping.Host.Data;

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
        return new(mainJob, subJob, buffs, build, null, buffMapping.Selection, effects, warnings)
            { NinjutsuExtra = buildMapping.NinjutsuExtra };
    }

    public static EngineEnemySetup CreateEnemy(EnemyDto enemy, DebuffState? debuffs, BuffState? buffs)
    {
        ArgumentNullException.ThrowIfNull(enemy);
        var debuffMapping = EngineMapping.MapDebuffs(debuffs, buffs);
        if (!EngineMapping.TryToEnemy(enemy, out var engineEnemy, out var error))
            return new(null, error, debuffMapping.Warnings);
        return new(EnemyCalculator.Apply(engineEnemy, debuffMapping.Selection), null, debuffMapping.Warnings);
    }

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

    public static Dictionary<string, double> TimingStats(EnginePlayer player, IEnumerable<KeyValuePair<string, GearItem?>> gear)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(gear);
        return TimingStats(player.Stats, player.Gear, gear);
    }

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
        var o = WsCore(setup, target, ws, tp, gearMapping.Gear, breakdown, warnings, ClimacticDamagePercent(gear));
        if (o.Status != CalculationStatus.Ok) return Fail(o.Status, o.Reason!);
        return new(o.Damage, breakdown) { TpReturn = o.TpReturn, Warnings = warnings, AttackCapped = o.AttackCapped };
    }

    internal WeaponSkill? FindWeaponSkill(string? wsName) =>
        string.IsNullOrWhiteSpace(wsName) ? null : Data.WeaponSkills?.Find(wsName);

    internal static string MissingWeaponSkillReason(string? wsName) =>
        $"'{wsName}' is not in the engine's weapon skill data; it has no damage figure.";

    internal EngineOutcome WsCore(EnginePlayerSetup setup, EnemyStats target, WeaponSkill ws, int tp, GearSet gearSet,
        Dictionary<string, object>? breakdown, List<EngineWarning>? warnings, decimal climacticDamagePercent = 0)
    {
        var build = setup.Build!;
        try
        {
            var totals = Totals(gearSet, new EffectContext(WeaponSkill: ws, TpSpent: tp, Weather: Weather(setup)));
            var stats = StatCalculator.Compute(build, gearSet, setup.Selection, totals);
            var options = WsOptionsFor(setup, climacticDamagePercent);
            var conditions = new WsConditions { Storm = setup.Storm };
            switch (ws.Kind)
            {
                case WsKind.Physical:
                {
                    var r = WeaponSkillCalculator.Physical(WsAttacker.From(stats, gearSet, totals), target, ws, tp, options);
                    if (r.Status != WsStatus.Ok) return EngineOutcome.Failed(ToStatus(r.Status), WsReason(ws, r.Status, r.Message));
                    if (breakdown is not null) AddPhysical(breakdown, r);
                    if (warnings is not null) Append(warnings, r.Warnings);
                    return new(CalculationStatus.Ok, (double)r.ExpectedDamage, (double)r.ExpectedTpReturn, null, AllCapped(r));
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
                    return new(CalculationStatus.Ok, (double)m.ExpectedDamage, (double)p.ExpectedTpReturn, null, AllCapped(p));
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

    private static WsOptions WsOptionsFor(EnginePlayerSetup setup, decimal climacticDamagePercent)
    {
        var build = setup.Build!;
        bool thf = Thief(build);
        bool climactic = Climactic(setup);
        return new WsOptions
        {
            MightyStrikes = setup.Effects.AllMeleeHitsCritical,
            Sharpshot = setup.Selection.JobAbilities.Any(a => a.Ability == JobAbility.Sharpshot),
            SneakAttack = !climactic && thf && setup.Buffs?.SneakAttack == true,
            TrickAttack = thf && setup.Buffs?.TrickAttack == true,
            ThiefMainJob = build.MainJob == EngineJob.Thf,
            ClimacticFlourish = climactic,
            ClimacticDamagePercent = climactic ? climacticDamagePercent : 0,
        };
    }

    private static bool Thief(CharacterBuild build) => build.MainJob == EngineJob.Thf || build.SubJob == EngineJob.Thf;

    private static bool Climactic(EnginePlayerSetup setup) =>
        setup.Buffs?.ClimacticFlourish == true && setup.Build?.MainJob == EngineJob.Dnc;

    internal static decimal ClimacticDamagePercent(IEnumerable<KeyValuePair<string, GearItem?>> gear)
    {
        decimal sum = 0;
        foreach (var (key, item) in gear)
            if (item?.AbilityStats is { } abilities && EngineMapping.ToSlot(key) is not null
                && abilities.TryGetValue(ClimacticFlourishAbility, out var stats) && stats is not null
                && stats.TryGetValue("Crit Damage", out var value))
                sum += (decimal)value;
        return Math.Max(0, sum);
    }

    internal const string ClimacticFlourishAbility = "Climactic Flourish";

    internal static IEnumerable<EngineWarning> WsOptionWarnings(EnginePlayerSetup setup)
    {
        if (setup.Build is not { } build) yield break;
        if (setup.Buffs?.ClimacticFlourish == true && build.MainJob != EngineJob.Dnc)
            yield return new("Climactic Flourish", "needs DNC as the main job; it is not applied.");
        bool thf = Thief(build);
        if (setup.Buffs?.SneakAttack == true)
        {
            if (!thf) yield return new("Sneak Attack", "needs THF as the main or sub job; it is not applied.");
            else if (Climactic(setup)) yield return new("Sneak Attack", "cannot be combined with Climactic Flourish; it is not applied.");
        }
        if (setup.Buffs?.TrickAttack == true && !thf) yield return new("Trick Attack", "needs THF as the main or sub job; it is not applied.");
    }

    private static bool AllCapped(WsResult r) => r.HitGroups.Count > 0 && r.HitGroups.All(g => g.AttackCapped);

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

    internal FFXIGearOptimizer.Engine.Spells.Spell? FindSpell(string? spellName) =>
        string.IsNullOrWhiteSpace(spellName) ? null : Data.Spells?.Find(spellName);

    internal static string MissingSpellReason(string? spellName) =>
        $"'{spellName}' is not in the engine's spell damage data; it has no damage figure.";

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
        bool burst = magicBurst && !quickDraw;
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
            ExtraMagicAccuracy = ninjutsu && build.MainJob == EngineJob.Nin ? setup.NinjutsuExtra.MagicAccuracy : 0,
            ExtraMagicAttackBonus = ninjutsu && build.MainJob == EngineJob.Nin ? setup.NinjutsuExtra.MagicAttack : 0,
        };
    }

    private static bool Scholar(CharacterBuild build) => build.MainJob == EngineJob.Sch || build.SubJob == EngineJob.Sch;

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

    public TimeToTpResult ComputeTimeToTp(EnginePlayerSetup setup, EngineEnemySetup enemy, int targetTp,
        IEnumerable<KeyValuePair<string, GearItem?>> gear)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(enemy);
        ArgumentNullException.ThrowIfNull(gear);
        var player = ComputePlayer(setup, gear);
        var warnings = new List<EngineWarning>(player.Warnings);
        warnings.AddRange(enemy.Warnings);

        TimeToTpResult Fail(CalculationStatus status, string reason) =>
            new(0) { Status = status, Reason = reason, Warnings = warnings };

        if (player.Stats is not { } stats) return Fail(CalculationStatus.InvalidInput, player.Error!);
        if (enemy.Stats is not { } target) return Fail(CalculationStatus.InvalidInput, enemy.Error!);
        if (targetTp is < 1000 or > 3000) return Fail(CalculationStatus.InvalidInput, $"TP {targetTp} is outside 1000–3000.");
        var o = TimeToTpCore(setup, target, targetTp, player.Gear!, stats, player.ItemEffects);
        if (o.Status != CalculationStatus.Ok) return Fail(o.Status, o.Reason!);
        return new(o.Seconds) { Warnings = warnings };
    }

    internal static TimeToTpOutcome TimeToTpCore(EnginePlayerSetup setup, EnemyStats target, int targetTp, GearSet gear,
        PlayerStats stats, ItemEffectTotals totals)
    {
        if (gear[GearSlot.Main] is null) return TimeToTpOutcome.Failed(CalculationStatus.NoDamage, "No weapon is in the main hand.");
        try
        {
            var round = MeleeRoundCalculator.Compute(stats, target, MeleeLoadout.From(setup.Build!, gear), setup.Effects, totals,
                new MeleeOptions { TargetTP = targetTp });
            return double.IsFinite(round.SecondsToTarget)
                ? new(CalculationStatus.Ok, round.SecondsToTarget, null)
                : TimeToTpOutcome.Failed(CalculationStatus.NoDamage, "The set gains no TP from melee rounds.");
        }
        catch (ArgumentException e)
        {
            return TimeToTpOutcome.Failed(CalculationStatus.InvalidInput, e.Message);
        }
    }

    internal static EffectContext PlayerContext(EnginePlayerSetup setup) => new(Weather: Weather(setup));

    internal ItemEffectTotals Totals(GearSet gear, EffectContext context) =>
        gear.Data.ItemEffects is { } catalog ? ItemEffectResolver.Resolve(catalog, gear, context) : ItemEffectTotals.None;

    private static WeatherCondition? Weather(EnginePlayerSetup setup) =>
        setup.Storm is { } storm ? new WeatherCondition(storm, false) : null;

    private static void Append(List<EngineWarning> warnings, IEnumerable<string> engineNotes)
    {
        foreach (var note in engineNotes) warnings.Add(new("Engine", note));
    }

    internal static string Format(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}

internal readonly record struct EngineOutcome(CalculationStatus Status, double Damage, double TpReturn, string? Reason,
    bool AttackCapped = false)
{
    public static EngineOutcome Failed(CalculationStatus status, string reason) => new(status, 0, 0, reason);
}

internal readonly record struct TimeToTpOutcome(CalculationStatus Status, double Seconds, string? Reason)
{
    public static TimeToTpOutcome Failed(CalculationStatus status, string reason) => new(status, 0, reason);
}
