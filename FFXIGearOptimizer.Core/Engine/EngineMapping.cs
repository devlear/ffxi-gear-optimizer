using FFXIGearOptimizer.Core.Enemies.Models;
using FFXIGearOptimizer.Core.Models;
using System.Diagnostics.CodeAnalysis;
using FFXIGearOptimizer.Engine;
using FFXIGearOptimizer.Engine.Enemies;
using EngineEnemy = FFXIGearOptimizer.Engine.Enemies.Enemy;
using EngineJob = FFXIGearOptimizer.Engine.Job;

namespace FFXIGearOptimizer.Core.Engine;

/// <summary>
/// Translates the app's models to the engine's: gear sets (this file), jobs and enemies (this file), buffs
/// (<c>EngineMapping.Buffs.cs</c>) and debuffs (<c>EngineMapping.Debuffs.cs</c>). Stat and goal names are in
/// <see cref="EngineStatNames"/>. Nothing the user picked is dropped silently: whatever has no engine input comes back as an
/// <see cref="EngineWarning"/>. Register as a singleton beside <see cref="EngineHost"/>.
/// </summary>
public sealed partial class EngineMapping(EngineHost host)
{
    /// <summary>The engine host this mapping looks items, songs and foods up in.</summary>
    public EngineHost Host { get; } = host ?? throw new ArgumentNullException(nameof(host));

    // ------------------------------------------------------------------------------------------------ gear

    /// <summary>The app's slot keys (as in <c>PlayerState.Equipment</c> and the hill climb's sets) → engine slots.</summary>
    private static readonly Dictionary<string, GearSlot> SlotsByKey = new(StringComparer.OrdinalIgnoreCase)
    {
        ["main"] = GearSlot.Main, ["sub"] = GearSlot.Sub, ["ranged"] = GearSlot.Ranged, ["range"] = GearSlot.Ranged,
        ["ammo"] = GearSlot.Ammo, ["head"] = GearSlot.Head, ["neck"] = GearSlot.Neck,
        ["ear1"] = GearSlot.Ear1, ["ear2"] = GearSlot.Ear2, ["left_ear"] = GearSlot.Ear1, ["right_ear"] = GearSlot.Ear2,
        ["body"] = GearSlot.Body, ["hands"] = GearSlot.Hands,
        ["ring1"] = GearSlot.Ring1, ["ring2"] = GearSlot.Ring2, ["left_ring"] = GearSlot.Ring1, ["right_ring"] = GearSlot.Ring2,
        ["back"] = GearSlot.Back, ["waist"] = GearSlot.Waist, ["legs"] = GearSlot.Legs, ["feet"] = GearSlot.Feet,
    };

    /// <summary>The engine slot of an app slot key ("main", "ear1", ...), or null.</summary>
    public static GearSlot? ToSlot(string? slotKey) =>
        slotKey is not null && SlotsByKey.TryGetValue(slotKey, out var slot) ? slot : null;

    /// <summary>
    /// The app gear set (slot key → item, null = empty) as an engine <see cref="GearSet"/>. Items are found by name and slot
    /// (Name2, or Name when Name2 is blank). An item the engine's catalog does not have for that slot (renamed, or from an older export)
    /// leaves the slot empty and adds a warning; an unknown slot key adds a warning too. Never throws for bad saved data.
    /// </summary>
    public GearMapping MapGear(IEnumerable<KeyValuePair<string, GearItem?>> slots)
    {
        ArgumentNullException.ThrowIfNull(slots);
        var gear = new GearSet(Host.Data);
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

            // Name2 names the exact variant (augment path, rank). Only when it is blank is Name used: a saved variant that is gone
            // must not quietly become another variant with the same Name.
            var found = Host.FindItem(string.IsNullOrWhiteSpace(item.Name2) ? item.Name : item.Name2, slot);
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

    // ------------------------------------------------------------------------------------------------ jobs

    /// <summary>Parses a job abbreviation or name as the app stores it ("war", "WAR", "War"). "None", numbers and blanks fail.</summary>
    public static bool TryParseJob(string? text, out EngineJob job)
    {
        job = default;
        if (string.IsNullOrWhiteSpace(text) || !text.Trim().All(char.IsLetter)) return false;
        return JobInfo.TryParse(text.Trim(), out job);
    }

    /// <summary>
    /// Main and sub job as the capped build (<see cref="CharacterBuild.Capped"/>: master level 50, capped merits, 2,100 job
    /// points), for when there is no character. Unknown jobs, no sub job, or a sub job equal to the main job give an error.
    /// </summary>
    public static BuildMapping CreateBuild(string? mainJob, string? subJob) =>
        CreateBuild(mainJob, subJob, new BuildInputs(CharacterBuild.MaxMasterLevel, JobPointSet.MaxSpent));

    /// <summary>
    /// The character's build: its master level, main-job job points and general merits from <paramref name="inputs"/>.
    /// Merits the app does not store (skills, enemy critical hit rate, the job's group 1/2 choices) keep their capped values.
    /// The app stores only the job point total, so each of the main job's 10 categories gets the highest level that total
    /// pays for. A main job below 99 or a sub job below the master level's cap is a warning (the engine computes neither).
    /// Invalid values give an error, never an exception.
    /// </summary>
    public static BuildMapping CreateBuild(string? mainJob, string? subJob, BuildInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        if (!TryParseJob(mainJob, out var main)) return new(null, $"'{mainJob}' is not a job the engine knows.");
        if (!TryParseJob(subJob, out var sub)) return new(null, $"'{subJob}' is not a sub job the engine knows (a sub job is required).");
        if (main == sub) return new(null, "The sub job must differ from the main job.");

        CharacterBuild build;
        try
        {
            build = new CharacterBuild(main, sub, inputs.MasterLevel, Merits(main, inputs), JobPoints(main, inputs.JobPoints));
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
        return new(build, null) { Warnings = warnings };
    }

    private static MeritSet Merits(EngineJob main, BuildInputs i)
    {
        var capped = MeritSet.Capped(main);
        // Value equality: a fully capped character gives a build equal to CharacterBuild.Capped (one shared profile cache entry).
        // HP/MP merits have 15 levels; PlayerState's no-character default is 45 (another unit), so anything above 15 is full.
        return capped.With(Merit.HP, Math.Min(i.MeritHP, 15)).With(Merit.MP, Math.Min(i.MeritMP, 15))
            .With(Merit.STR, i.MeritSTR).With(Merit.DEX, i.MeritDEX).With(Merit.VIT, i.MeritVIT).With(Merit.AGI, i.MeritAGI)
            .With(Merit.INT, i.MeritINT).With(Merit.MND, i.MeritMND).With(Merit.CHR, i.MeritCHR)
            .With(Merit.CriticalHitRate, i.MeritCritRate);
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

    // ------------------------------------------------------------------------------------------------ enemy

    /// <summary>
    /// The app's enemy as the engine's base enemy (before debuffs). Values are passed as they are;
    /// <c>EnemyCalculator.Apply</c> validates them (e.g. Defense ≥ 0, MDB ≥ −50).
    /// </summary>
    public static EngineEnemy ToEnemy(EnemyDto enemy)
    {
        ArgumentNullException.ThrowIfNull(enemy);
        return new(enemy.Name, enemy.Level, enemy.Defense, enemy.Evasion, enemy.VIT, enemy.AGI, enemy.INT, enemy.MND, enemy.CHR,
            enemy.MagicEvasion, enemy.MagicDefense, enemy.MagicDt);
    }

    /// <summary>
    /// <see cref="ToEnemy"/>, checked the way <c>EnemyCalculator.Apply</c> checks it (level ≥ 1, no negative defense, evasion
    /// or magic evasion, MDB ≥ −50), so a bad user-made enemy is an error message instead of an exception mid-calculation.
    /// </summary>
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

    // ------------------------------------------------------------------------------------------------ names

    /// <summary>Letters and digits only: "Tachi: Ageha" → "TachiAgeha", "Hunter's Roll" → "HuntersRoll".</summary>
    internal static string Key(string? text) => text is null ? "" : new string(text.Where(char.IsLetterOrDigit).ToArray());

    /// <summary>
    /// <paramref name="text"/> as a member of <typeparamref name="T"/> by its letters (case-insensitive). Numbers, "None" and
    /// "Custom" (which need a value the app does not have) never match.
    /// </summary>
    internal static bool TryEnum<T>(string? text, out T value) where T : struct, Enum
    {
        value = default;
        string key = Key(text);
        if (key.Length == 0 || !char.IsLetter(key[0])
            || key.Equals("None", StringComparison.OrdinalIgnoreCase) || key.Equals("Custom", StringComparison.OrdinalIgnoreCase))
            return false;
        return Enum.TryParse(key, ignoreCase: true, out value) && Enum.IsDefined(value);
    }

    /// <summary>True when an app selection string means "nothing picked".</summary>
    internal static bool IsNone(string? text) => string.IsNullOrWhiteSpace(text) || text.Trim().Equals("None", StringComparison.OrdinalIgnoreCase);
}
