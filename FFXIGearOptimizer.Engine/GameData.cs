using System.Collections.Concurrent;
using FFXIGearOptimizer.Engine.Buffs;
using FFXIGearOptimizer.Engine.ItemEffects;
using FFXIGearOptimizer.Engine.Spells;
using FFXIGearOptimizer.Engine.WeaponSkills;

namespace FFXIGearOptimizer.Engine;

/// <summary>
/// Everything spec 01 reads: the item catalog and job tables from the gear data directory, and the traits,
/// skill caps and gifts from the rebuilt data directory. The two folders are passed explicitly because the
/// layout differs between repositories. Also caches the per-build part of the calculation (spec 01 §5.7).
/// </summary>
public sealed class GameData
{
    private readonly ConcurrentDictionary<CharacterBuild, BuildProfile> _profiles = new();

    /// <summary>Spec 10: the name used for the gear data set in <see cref="FileNotFoundException"/> messages.</summary>
    internal const string GearSet = "gear";
    /// <summary>Spec 10: the name used for the rebuilt data set in <see cref="FileNotFoundException"/> messages.</summary>
    internal const string RebuiltSet = "rebuilt";

    private GameData(ItemCatalog items, JobTables tables, BuffData? buffs, ItemEffectCatalog? itemEffects, SpellCatalog? spells,
        WeaponSkillCatalog? weaponSkills)
    {
        Items = items;
        WeaponSkills = weaponSkills;
        Spells = spells;
        ItemEffects = itemEffects;
        Tables = tables;
        Buffs = buffs;
        Resolver = buffs is null ? null : new BuffResolver(buffs);
    }

    public ItemCatalog Items { get; }

    /// <summary>Spec 07: item_effects.json from the rebuilt data directory, or null if that file is absent.</summary>
    public ItemEffectCatalog? ItemEffects { get; }

    /// <summary>Spec 08: spell_damage.json from the rebuilt data directory, or null if that file is absent.</summary>
    public SpellCatalog? Spells { get; }

    /// <summary>Spec 10: weaponskills.json from the rebuilt data, or null if that file is absent.</summary>
    public WeaponSkillCatalog? WeaponSkills { get; }

    internal JobTables Tables { get; }

    /// <summary>The buff tables from buffs.json in the rebuilt data directory, or null if that file is absent.</summary>
    public BuffData? Buffs { get; }

    /// <summary>Resolves selections for <see cref="StatCalculator.Compute(CharacterBuild, GearSet, BuffSelection)"/>.</summary>
    public BuffResolver? Resolver { get; }

    /// <param name="gearDataDirectory">Folder with the item files, set_bonuses.json and job_base_stats.json.</param>
    /// <param name="rebuiltDataDirectory">
    /// Folder with traits.json, skill_caps.json, skill_rank_caps.json, job_gifts.json, ranged_skill_types.json, tp_bonus_any_hand.json
    /// and buffs.json (optional: without it only <see cref="BuffSelection.None"/> can be computed), and item_effects.json
    /// (optional: spec 07, <see cref="ItemEffects"/>), spell_damage.json (optional: spec 08, <see cref="Spells"/>) and
    /// weaponskills.json (optional: <see cref="WeaponSkills"/>).
    /// </param>
    public static GameData Load(string gearDataDirectory, string rebuiltDataDirectory) =>
        Load(FileSources.Directory(gearDataDirectory), FileSources.Directory(rebuiltDataDirectory));

    /// <summary>
    /// Spec 10: loads everything <see cref="Load(string, string)"/> loads, from two sources that map a file name of their set
    /// (no folder) to the file's text, or to null when the file does not exist. Hosts without a file system (the browser and
    /// its workers, packaged desktop assets) use this overload.
    /// </summary>
    /// <param name="gear">The gear set: the item files, set_bonuses.json and job_base_stats.json (all required).</param>
    /// <param name="rebuilt">The rebuilt set: ranged_skill_types.json, tp_bonus_any_hand.json, traits.json, skill_caps.json,
    /// skill_rank_caps.json and job_gifts.json (required); buffs.json, item_effects.json, spell_damage.json and weaponskills.json (optional, null = absent).</param>
    /// <exception cref="FileNotFoundException">A required file's source returned null; the message names the set and the file.</exception>
    public static GameData Load(Func<string, string?> gear, Func<string, string?> rebuilt)
    {
        ArgumentNullException.ThrowIfNull(gear);
        ArgumentNullException.ThrowIfNull(rebuilt);
        var items = ItemCatalog.Load(gear);
        items.ApplyRangedSkillTypesJson(FileSources.Require(rebuilt, RebuiltSet, "ranged_skill_types.json"));
        items.ApplyTpBonusAnyHandJson(FileSources.Require(rebuilt, RebuiltSet, "tp_bonus_any_hand.json"));
        var buffs = rebuilt("buffs.json") is { } b ? BuffData.Parse(b) : null;
        var itemEffects = rebuilt("item_effects.json") is { } e ? ItemEffectCatalog.Parse(e, items) : null;
        var spells = rebuilt("spell_damage.json") is { } s ? SpellCatalog.Parse(s) : null;
        var weaponSkills = rebuilt("weaponskills.json") is { } w ? WeaponSkillCatalog.Parse(w) : null;
        return new(items, JobTables.Load(gear, rebuilt), buffs, itemEffects, spells, weaponSkills);
    }

    /// <summary>Allocation-free on a cache hit (record value equality on the build).</summary>
    internal BuildProfile Profile(CharacterBuild build)
    {
        if (_profiles.TryGetValue(build, out var profile)) return profile;
        return _profiles.GetOrAdd(build, BuildProfile.Create(Tables, build));
    }
}
