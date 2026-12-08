using FFXIGearOptimizer.Core.WeaponSkills.Services;
using FFXIGearOptimizer.Engine.WeaponSkills;

namespace FFXIGearOptimizer.Tests.Mechanics;

/// <summary>
/// A few weapon skills in the engine's weaponskills.json shape, for unit tests of the hill climb's weapon filter (the real
/// file is for Category=Data tests): a restricted one (Blade: Metsu, Kikoku only), a sword one and an archery one.
/// </summary>
internal static class TestWeaponSkills
{
    private const string Json = """
        [
          {"name": "Blade: Metsu", "weaponType": "Katana", "kind": "physical", "ranged": false, "ftp": [5.0, 5.0, 5.0], "hits": 1,
           "wsc": {"DEX": 0.8}, "effects": [], "flags": [], "notes": "Equipment: Kikoku: Weapon skill access, Relic Aftermath."},
          {"name": "Savage Blade", "weaponType": "Sword", "kind": "physical", "ranged": false, "ftp": [4.0, 10.25, 13.75], "hits": 2,
           "wsc": {"STR": 0.5, "MND": 0.5}, "effects": [], "flags": [], "notes": ""},
          {"name": "Sidewinder", "weaponType": "Archery", "kind": "physical", "ranged": true, "ftp": [5.0, 5.0, 5.0], "hits": 1,
           "wsc": {"STR": 0.2, "AGI": 0.5}, "effects": [], "flags": [], "notes": ""}
        ]
        """;

    public static WeaponSkillAccess Access { get; } = new(WeaponSkillCatalog.Parse(Json));
}
