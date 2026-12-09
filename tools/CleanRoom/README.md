# Clean room

The damage engine (`FFXIGearOptimizer.Engine`) is written from BG Wiki, in a separate workspace that holds only what the engine may be built from.

- **Specs** live in `docs/engine-specs/`. They are written from BG Wiki pages and cite them.
- **The clean workspace** (`C:\Coding\FFXIGO-CleanRoom` by default) holds only the specs, the engine projects, the permitted data files and `BRIEF.md` (the rules every clean agent follows).
- **Never copied out:** the app's code, git history, and the data files derived from other tools (`weaponskills.json`, `spells.json`, `buff_definitions.json`, `job_traits.json`, `enemies.json`). Their BG Wiki rebuilds live in `docs/engine-specs/data/`.

```powershell
./tools/CleanRoom/Sync-CleanRoom.ps1 -Direction Out   # specs, data and engine -> workspace
./tools/CleanRoom/Sync-CleanRoom.ps1 -Direction In    # engine projects and rebuilt data -> repository
```

`-Direction In` copies back only the two engine project folders and `data/rebuilt`, and warns about any other workspace file that differs from the repository.
