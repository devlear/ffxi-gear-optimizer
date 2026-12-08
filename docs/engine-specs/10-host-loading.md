# Spec 10 — Loading data without a file system

**What it does:** lets every host load the engine's data from text it already has in memory. The browser app and its Web Workers have no file system, and the desktop app reads packaged assets. Today every loader in the engine calls `File.*` / `Path.*`.

No BG Wiki content: this spec changes only how the existing data files reach the engine. No formula or number changes.

## 1. Data sources

There are two independent sets of files, because some names exist in both (for example `job_gifts.json`):

- **Gear set** (`data/` in the workspace): `weapons.json`, `shields.json`, `grip.json`, `ammo.json`, `ranged.json`, `head.json`, `neck.json`, `earrings.json`, `body.json`, `hands.json`, `rings.json`, `back.json`, `waist.json`, `legs.json`, `feet.json`, `gear_overrides.json`, `set_bonuses.json`, `job_base_stats.json`, and any other file the engine reads from that folder today.
- **Rebuilt set** (`data/rebuilt/`): `ranged_skill_types.json`, `buffs.json`, `item_effects.json`, `spell_damage.json`, `weaponskills.json`, `traits.json`, `skill_caps.json`, `skill_rank_caps.json`, `job_gifts.json`, and any other file the engine reads from that folder today.

A source is `Func<string, string?>`: given a file name from its set (exactly as above, no folder), it returns the file's full text, or `null` when the file does not exist.

## 2. API

- `GameData.Load(Func<string, string?> gear, Func<string, string?> rebuilt)` loads everything `GameData.Load(string, string)` loads today, with the same rules for required and optional files. Optional files (`buffs.json`, `item_effects.json`, `spell_damage.json`, `weaponskills.json`) behave as they do now when the source returns `null`. A required file that returns `null` throws `FileNotFoundException` naming the set and the file.
- `GameData.Load(string gearDataDirectory, string rebuiltDataDirectory)` stays. It calls the new overload with sources that read `Path.Combine(dir, name)` if the file exists and return `null` otherwise. All existing results are unchanged.
- `GameData` exposes `WeaponSkillCatalog? WeaponSkills`, loaded from the rebuilt `weaponskills.json` (`null` when absent), so a host doesn't need to open that file itself. `WeaponSkillCatalog.Load(path)` stays. Add `WeaponSkillCatalog.Parse(string json)`.
- Each loader that takes a path today (`ItemCatalog`, `JobTables`, `BuffData`, `ItemEffectCatalog`, `SpellCatalog`, `WeaponSkillCatalog`) gets a text-based (or source-based) equivalent. The path-based versions become thin wrappers around them. Outside the directory-reading `Load` overload and the path wrappers, the engine has no `System.IO.File`, `Directory` or `Path` call.

## 3. Tests

1. **Same result:** load `GameData` both ways, from the directories and from in-memory sources that read the same files. For a capped WAR/SAM and a capped BLM/RDM with a real gear set, `StatCalculator.Compute` gives identical `PlayerStats` both ways. So do one physical WS and one spell.
2. **Optional files:** a rebuilt source that returns `null` for `item_effects.json` gives `ItemEffects == null`, and the same for `buffs.json`, `spell_damage.json` and `weaponskills.json`.
3. **Required file:** a gear source that returns `null` for `weapons.json` throws `FileNotFoundException` naming `weapons.json`.
4. **No file access:** a test asserts that no type in the engine assembly outside the allowed wrappers references `System.IO.File`, `System.IO.Directory` or `System.IO.Path`. Do this by reflecting over IL method bodies, or by a source scan of the engine folder, whichever is simpler.
5. `GameData.WeaponSkills.Find("Savage Blade")` is not null when loaded from the workspace data.
