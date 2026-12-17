using FFXIGearOptimizer.Core.Enemies.Models;
using FFXIGearOptimizer.Core.Models;
using System.Diagnostics.CodeAnalysis;
using FFXIGearOptimizer.Engine;
using FFXIGearOptimizer.Engine.Enemies;
using EngineEnemy = FFXIGearOptimizer.Engine.Enemies.Enemy;
using EngineJob = FFXIGearOptimizer.Engine.Job;

namespace FFXIGearOptimizer.Core.Engine;

public sealed partial class EngineMapping(EngineHost host)
{
    public EngineHost Host { get; } = host ?? throw new ArgumentNullException(nameof(host));

    private static readonly Dictionary<string, GearSlot> SlotsByKey = new(StringComparer.OrdinalIgnoreCase)
    {
        ["main"] = GearSlot.Main, ["sub"] = GearSlot.Sub, ["ranged"] = GearSlot.Ranged, ["range"] = GearSlot.Ranged,
        ["ammo"] = GearSlot.Ammo, ["head"] = GearSlot.Head, ["neck"] = GearSlot.Neck,
        ["ear1"] = GearSlot.Ear1, ["ear2"] = GearSlot.Ear2, ["left_ear"] = GearSlot.Ear1, ["right_ear"] = GearSlot.Ear2,
        ["body"] = GearSlot.Body, ["hands"] = GearSlot.Hands,
        ["ring1"] = GearSlot.Ring1, ["ring2"] = GearSlot.Ring2, ["left_ring"] = GearSlot.Ring1, ["right_ring"] = GearSlot.Ring2,
        ["back"] = GearSlot.Back, ["waist"] = GearSlot.Waist, ["legs"] = GearSlot.Legs, ["feet"] = GearSlot.Feet,
    };

    public static GearSlot? ToSlot(string? slotKey) =>
        slotKey is not null && SlotsByKey.TryGetValue(slotKey, out var slot) ? slot : null;

    public GearMapping MapGear(IEnumerable<KeyValuePair<string, GearItem?>> slots)
    {
        ArgumentNullException.ThrowIfNull(slots);
        var data = Host.Data;
        var gear = new GearSet(data);
        List<GearSlot>? emptied = null;
        List<EngineWarning>? warnings = null;

        foreach (var (key, item) in slots)
        {
            if (item is null || (string.IsNullOrWhiteSpace(item.Name) && string.IsNullOrWhiteSpace(item.Name2))) continue;
            string shown = string.IsNullOrWhiteSpace(item.Name2) ? item.Name : item.Name2;
            if (ToSlot(key) is not { } slot)
            {
                (warnings ??= []).Add(new($"{key}: {shown}", "is in a slot the engine does not know; it is ignored."));
                continue;
            }

            var found = Host.FindItem(data, string.IsNullOrWhiteSpace(item.Name2) ? item.Name : item.Name2, slot);
            if (found is null)
            {
                (emptied ??= []).Add(slot);
                (warnings ??= []).Add(new($"{key}: {shown}",
                    "is not in the engine's item catalog for this slot (renamed, or from an older export); the slot counts as empty."));
                continue;
            }
            gear[slot] = found;
        }
        return new(gear, (IReadOnlyList<GearSlot>?)emptied ?? [], (IReadOnlyList<EngineWarning>?)warnings ?? []);
    }

    public static bool TryParseJob(string? text, out EngineJob job)
    {
        job = default;
        if (string.IsNullOrWhiteSpace(text) || !text.Trim().All(char.IsLetter)) return false;
        return JobInfo.TryParse(text.Trim(), out job);
    }

    public static BuildMapping CreateBuild(string? mainJob, string? subJob) =>
        CreateBuild(mainJob, subJob, new BuildInputs(CharacterBuild.MaxMasterLevel, JobPointSet.MaxSpent));

    public static BuildMapping CreateBuild(string? mainJob, string? subJob, BuildInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        if (!TryParseJob(mainJob, out var main)) return new(null, $"'{mainJob}' is not a job the engine knows.");
        if (!TryParseJob(subJob, out var sub)) return new(null, $"'{subJob}' is not a sub job the engine knows (a sub job is required).");
        if (main == sub) return new(null, "The sub job must differ from the main job.");

        CharacterBuild build;
        NinjutsuMeritExtra extra;
        try
        {
            var merits = Merits(main, inputs, out extra);
            build = new CharacterBuild(main, sub, inputs.MasterLevel, merits, JobPoints(main, inputs.JobPoints));
        }
        catch (ArgumentException e)
        {
            return new(null, e.Message);
        }

        var warnings = new List<EngineWarning>();
        if (inputs.MainJobLevel < 99)
            warnings.Add(new($"Main job level {inputs.MainJobLevel}", "the engine computes a level 99 main job."));
        if (inputs.SubJobLevel is { } subLevel && subLevel < build.SubJobLevel)
            warnings.Add(new($"Sub job level {subLevel}", $"the engine uses the master level's sub job level, {build.SubJobLevel}."));
        return new(build, null) { Warnings = warnings, NinjutsuExtra = extra };
    }

    private static readonly Merit[] OtherMerits =
        [Merit.CriticalHitRate, Merit.EnemyCriticalHitRate, Merit.Enmity, Merit.SpellInterruptionRate];

    private static readonly Dictionary<string, Merit> GroupMeritsByKey = new(StringComparer.OrdinalIgnoreCase)
    {
        ["g1-double-attack-rate"] = Merit.WarDoubleAttackRate,
        ["g1-berserk-recast"] = Merit.WarBerserkRecast,
        ["g1-triple-attack-rate"] = Merit.ThfTripleAttackRate,
        ["g1-store-tp-effect"] = Merit.SamStoreTP,
        ["g1-zanshin-attack-rate"] = Merit.SamZanshin,
        ["g1-subtle-blow-effect"] = Merit.NinSubtleBlow,
        ["g1-rapid-shot-rate"] = Merit.RngRapidShot,
        ["g2-magic-accuracy"] = Merit.RdmMagicAccuracy,
        ["g2-accuracy"] = Merit.RdmAccuracy,
        ["g2-elemental-magic-magic-accuracy"] = Merit.BlmElementalMagicAccuracy,
    };

    private static readonly Dictionary<Merit, EngineJob> GroupMeritJobs = new()
    {
        [Merit.WarDoubleAttackRate] = EngineJob.War, [Merit.WarBerserkRecast] = EngineJob.War,
        [Merit.ThfTripleAttackRate] = EngineJob.Thf, [Merit.SamStoreTP] = EngineJob.Sam, [Merit.SamZanshin] = EngineJob.Sam,
        [Merit.NinSubtleBlow] = EngineJob.Nin, [Merit.RngRapidShot] = EngineJob.Rng,
        [Merit.RdmMagicAccuracy] = EngineJob.Rdm, [Merit.RdmAccuracy] = EngineJob.Rdm,
        [Merit.BlmElementalMagicAccuracy] = EngineJob.Blm,
    };

    internal const string NinjutsuMagicAccuracyKey = "g2-ninjutsu-magic-accuracy";
    internal const string NinjutsuMagicAttackKey = "g2-ninjutsu-magic-attack-bonus";

    private static MeritSet Merits(EngineJob main, BuildInputs i, out NinjutsuMeritExtra extra)
    {
        extra = NinjutsuMeritExtra.None;
        var m = MeritSet.Capped(main).With(Merit.HP, Math.Min(i.MeritHP, 15)).With(Merit.MP, Math.Min(i.MeritMP, 15))
            .With(Merit.STR, i.MeritSTR).With(Merit.DEX, i.MeritDEX).With(Merit.VIT, i.MeritVIT).With(Merit.AGI, i.MeritAGI)
            .With(Merit.INT, i.MeritINT).With(Merit.MND, i.MeritMND).With(Merit.CHR, i.MeritCHR);

        if (i.GeneralMerits is { } general)
        {
            int Level(string key) => general.GetValueOrDefault(key);
            foreach (var other in OtherMerits) m = m.With(other, 0);
            m = m.With(Merit.CriticalHitRate, i.MeritCritRate)
                .With(Merit.EnemyCriticalHitRate, Level("Enemy Crit Rate"))
                .With(Merit.Enmity, Level("Enmity Increase") - Level("Enmity Decrease"))
                .With(Merit.SpellInterruptionRate, Level("Spell Interruption Rate"));
            foreach (var skill in Enum.GetValues<Skill>()) m = m.WithSkill(skill, 0);
            foreach (var (key, level) in general)
                if (key.StartsWith("skill-", StringComparison.OrdinalIgnoreCase) && TryEnum<Skill>(key[6..], out var skill))
                    m = m.WithSkill(skill, level);
        }
        else
        {
            m = m.With(Merit.CriticalHitRate, i.MeritCritRate);
        }

        if (i.JobMerits is { } job)
        {
            for (var g = Merit.WarDoubleAttackRate; g <= Merit.Group2Other; g++) m = m.With(g, 0);
            foreach (var (key, level) in job)
                if (GroupMeritsByKey.TryGetValue(key, out var merit) && GroupMeritJobs[merit] == main)
                    m = m.With(merit, level);
            if (main == EngineJob.Nin)
            {
                int accuracy = job.GetValueOrDefault(NinjutsuMagicAccuracyKey), attack = job.GetValueOrDefault(NinjutsuMagicAttackKey);
                int shared = Math.Min(accuracy, attack);
                m = m.With(Merit.NinElementalNinjutsu, shared);
                // NinElementalNinjutsu gives +5 ninjutsu MAcc and +4 Ninjutsu Magic Attack per level (erratum E16).
                extra = new(5 * (accuracy - shared), 4 * (attack - shared));
            }
        }
        return m;
    }

    private static JobPointSet JobPoints(EngineJob main, int spent)
    {
        if (spent >= JobPointSet.MaxSpent) return JobPointSet.Capped(main);
        if (spent < 0) throw new ArgumentException("Job points cannot be negative.", nameof(spent));
        // A level-L category costs 1 + 2 + … + L; the same level in all 10 categories costs 10 × L(L+1)/2.
        int level = 0;
        while (level < JobPointSet.MaxCategoryLevel
               && JobPointSet.CategoriesPerJob * (level + 1) * (level + 2) / 2 <= spent) level++;
        var set = JobPointSet.None.WithSpent(main, spent);
        for (int c = 0; c < JobPointSet.CategoriesPerJob; c++) set = set.WithCategory(main, c, level);
        return set;
    }

    public static EngineEnemy ToEnemy(EnemyDto enemy)
    {
        ArgumentNullException.ThrowIfNull(enemy);
        return new(enemy.Name, enemy.Level, enemy.Defense, enemy.Evasion, enemy.VIT, enemy.AGI, enemy.INT, enemy.MND, enemy.CHR,
            enemy.MagicEvasion, enemy.MagicDefense, enemy.MagicDt);
    }

    public static bool TryToEnemy(EnemyDto dto, [NotNullWhen(true)] out EngineEnemy? enemy, [NotNullWhen(false)] out string? error)
    {
        var candidate = ToEnemy(dto);
        try
        {
            EnemyCalculator.Apply(candidate, DebuffSelection.None);
        }
        catch (ArgumentException e)
        {
            enemy = null;
            error = $"{dto.Name}: {e.Message}";
            return false;
        }
        enemy = candidate;
        error = null;
        return true;
    }

    internal static string Key(string? text) => text is null ? "" : new string(text.Where(char.IsLetterOrDigit).ToArray());

    internal static bool TryEnum<T>(string? text, out T value) where T : struct, Enum
    {
        value = default;
        string key = Key(text);
        if (key.Length == 0 || !char.IsLetter(key[0])
            || key.Equals("None", StringComparison.OrdinalIgnoreCase) || key.Equals("Custom", StringComparison.OrdinalIgnoreCase))
            return false;
        return Enum.TryParse(key, ignoreCase: true, out value) && Enum.IsDefined(value);
    }

    internal static bool IsNone(string? text) => string.IsNullOrWhiteSpace(text) || text.Trim().Equals("None", StringComparison.OrdinalIgnoreCase);
}
