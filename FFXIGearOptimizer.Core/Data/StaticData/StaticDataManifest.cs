namespace FFXIGearOptimizer.Core.Data.StaticData;

/// <summary>A static data file: path relative to the data root, '/' separators.</summary>
public sealed record StaticDataFile(string Path, bool Optional = false);

/// <summary>
/// Every static file Core and UI.Shared read. Anything that must exist for correct results is required;
/// the store fails loudly if it is missing.
/// </summary>
public static class StaticDataManifest
{
    private static readonly string[] DataGearSlots =
    [
        "ammo", "back", "body", "earrings", "feet", "grip", "hands", "head",
        "legs", "neck", "ranged", "rings", "shields", "waist", "weapons"
    ];

    // The engine's rebuilt data (docs/engine-specs/data), read by EngineHost as GameData.Load's "rebuilt" set. The
    // engine treats buffs, item_effects, spell_damage and weaponskills as optional, but the app needs all of them.
    private static readonly string[] EngineFiles =
    [
        "buffs", "item_effects", "job_gifts", "ranged_skill_types", "skill_caps", "skill_rank_caps", "tp_bonus_any_hand",
        "spell_damage", "traits", "weaponskills"
    ];

    public static IReadOnlyList<StaticDataFile> Files { get; } = Build();

    private static List<StaticDataFile> Build()
    {
        var files = new List<StaticDataFile>();

        // FFXIGearOptimizer.Data/data, read through JsonRepository (DataPaths config).
        foreach (var slot in DataGearSlots) files.Add(new($"data/{slot}.json"));
        files.Add(new("data/jobs.json"));
        files.Add(new("data/enemies.json"));
        files.Add(new("data/spells.json"));
        files.Add(new("data/set_bonuses.json")); // SetBonusService: gear set bonuses

        // Job services (SkillService, GiftService, MasteryBonusService) and PlayerState. TraitService reads engine/traits.json.
        files.Add(new("data/job_skills.json"));
        files.Add(new("data/job_gifts.json"));
        files.Add(new("data/job_mastery_bonuses.json"));
        files.Add(new("data/job_base_stats.json"));

        // Engine (EngineHost): its gear set is the data/ files above; its rebuilt set is engine/. The weapon skill lists
        // (WeaponSkillAccess, WeaponSkillService) and TraitService read engine/ too.
        foreach (var name in EngineFiles) files.Add(new($"engine/{name}.json"));

        // FFXIGearOptimizer.Data/StaticData/gear-sets.json.
        files.Add(new("static/gear-sets.json"));

        return files;
    }
}
