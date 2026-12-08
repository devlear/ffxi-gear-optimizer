using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Engine.WeaponSkills;

namespace FFXIGearOptimizer.Core.WeaponSkills.Services;

/// <summary>
/// Which weapon skills a weapon can use, from the engine's weaponskills.json (BG Wiki): a weapon skill needs a weapon of its
/// weapon type, and the ones only some weapons unlock (relic, mythic, empyrean, prime and the like) also need one of the weapons
/// its page lists with "Weapon skill access". The WS lists of the calculator and the hill climb's weapon filter both read it.
/// Register as a singleton; the store must be loaded before it is first read.
/// </summary>
public sealed class WeaponSkillAccess
{
    private const string AccessText = "Weapon skill access";

    private readonly Func<WeaponSkillCatalog?> _catalog;
    private readonly object _gate = new();
    private volatile Index? _index;

    public WeaponSkillAccess(EngineHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        _catalog = () => host.Data.WeaponSkills;
    }

    /// <summary>Over a given catalog (tests).</summary>
    public WeaponSkillAccess(WeaponSkillCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        _catalog = () => catalog;
    }

    /// <summary>Every weapon skill, in the data's order.</summary>
    public IReadOnlyList<string> All => Get().Names;

    /// <summary>The weapon skill's weapon type ("Sword", "Marksmanship"), or null for a name the data does not have.</summary>
    public string? WeaponType(string? weaponSkill) => Find(weaponSkill)?.WeaponType;

    /// <summary>The slot whose weapon performs <paramref name="weaponSkill"/>: "ranged" for archery and marksmanship, else "main"; null when unknown.</summary>
    public string? Slot(string? weaponSkill) => WeaponType(weaponSkill) is { } type ? SlotOf(type) : null;

    /// <summary>
    /// The weapons BG Wiki lists as giving access to <paramref name="weaponSkill"/> (base names, without "(Level 119 II)");
    /// empty when any weapon of its type can use it.
    /// </summary>
    public IReadOnlyList<string> AccessWeapons(string? weaponSkill) =>
        weaponSkill is not null && Get().Access.TryGetValue(weaponSkill, out var weapons) ? weapons : [];

    /// <summary>Whether <paramref name="weapon"/> can perform <paramref name="weaponSkill"/>: its skill type matches and, for a restricted weapon skill, it is one of the access weapons.</summary>
    public bool CanUse(string? weaponSkill, GearItem? weapon)
    {
        if (weapon is null || Find(weaponSkill) is not { } ws) return false;
        if (!string.Equals(weapon.SkillType, ws.WeaponType, StringComparison.OrdinalIgnoreCase)) return false;
        var access = AccessWeapons(ws.Name);
        return access.Count == 0 || access.Any(a => IsNamed(weapon, a));
    }

    /// <summary>The weapon skills <paramref name="weapon"/> can perform, in the data's order.</summary>
    public IReadOnlyList<string> ForWeapon(GearItem? weapon)
    {
        if (weapon is null || string.IsNullOrEmpty(weapon.SkillType)) return [];
        return Get().ByType.TryGetValue(weapon.SkillType, out var names) ? names.Where(n => CanUse(n, weapon)).ToList() : [];
    }

    /// <summary>The weapon skills of <paramref name="weaponType"/> that need no particular weapon (e.g. hand-to-hand fought unarmed).</summary>
    public IReadOnlyList<string> UnrestrictedForType(string weaponType) =>
        Get().ByType.TryGetValue(weaponType, out var names) ? names.Where(n => AccessWeapons(n).Count == 0).ToList() : [];

    internal static string SlotOf(string weaponType) =>
        weaponType.Equals("Archery", StringComparison.OrdinalIgnoreCase) || weaponType.Equals("Marksmanship", StringComparison.OrdinalIgnoreCase)
            ? "ranged" : "main";

    // "Kusanagi" on BG Wiki is the item "Kusanagi-no-Tsurugi"; a longer name only matches at a word break ("Caliburn" is not "Caliburnus").
    private static bool IsNamed(GearItem weapon, string baseName) => Matches(weapon.Name, baseName) || Matches(weapon.Name2, baseName);

    private static bool Matches(string? name, string baseName) =>
        name is not null && name.StartsWith(baseName, StringComparison.OrdinalIgnoreCase)
        && (name.Length == baseName.Length || name[baseName.Length] is ' ' or '-' or '(');

    /// <summary>
    /// The access weapons in a weaponskills.json <c>notes</c> text: its "Equipment:" list is "names: effects" entries split by
    /// "; ", and the entries whose effects include "Weapon skill access" name the weapons. The list ends at the first ". ".
    /// </summary>
    internal static IReadOnlyList<string> ParseAccessWeapons(string? notes)
    {
        if (string.IsNullOrEmpty(notes)) return [];
        int start = notes.IndexOf("Equipment:", StringComparison.Ordinal);
        if (start < 0) return [];
        string list = notes[(start + "Equipment:".Length)..];
        int end = list.IndexOf(". ", StringComparison.Ordinal);
        if (end >= 0) list = list[..end];
        list = list.TrimEnd('.', ' ');

        var weapons = new List<string>();
        foreach (var entry in list.Split("; "))
        {
            int colon = entry.IndexOf(": ", StringComparison.Ordinal);
            if (colon < 0 || !entry[(colon + 2)..].Contains(AccessText, StringComparison.Ordinal)) continue;
            foreach (var raw in entry[..colon].Split(", "))
            {
                string name = raw.Trim();
                int level = name.IndexOf(" (", StringComparison.Ordinal);
                if (level >= 0) name = name[..level];
                if (name.Length > 0 && !weapons.Contains(name, StringComparer.OrdinalIgnoreCase)) weapons.Add(name);
            }
        }
        return weapons;
    }

    private WeaponSkill? Find(string? name) =>
        string.IsNullOrEmpty(name) ? null : Get().ByName.GetValueOrDefault(name);

    private Index Get()
    {
        if (_index is { } index) return index;
        lock (_gate)
        {
            // Not Lazy<T>: it would cache the exception of a read before the store has loaded.
            return _index ??= Index.Build(_catalog());
        }
    }

    private sealed record Index(
        IReadOnlyList<string> Names,
        Dictionary<string, WeaponSkill> ByName,
        Dictionary<string, List<string>> ByType,
        Dictionary<string, IReadOnlyList<string>> Access)
    {
        public static Index Build(WeaponSkillCatalog? catalog)
        {
            var byName = new Dictionary<string, WeaponSkill>(StringComparer.OrdinalIgnoreCase);
            var byType = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var access = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
            var names = new List<string>();
            foreach (var ws in catalog?.All ?? [])
            {
                if (!byName.TryAdd(ws.Name, ws)) continue;
                names.Add(ws.Name);
                if (!byType.TryGetValue(ws.WeaponType, out var list)) byType[ws.WeaponType] = list = [];
                list.Add(ws.Name);
                var weapons = ParseAccessWeapons(ws.Notes);
                if (weapons.Count > 0) access[ws.Name] = weapons;
            }
            return new Index(names, byName, byType, access);
        }
    }
}
