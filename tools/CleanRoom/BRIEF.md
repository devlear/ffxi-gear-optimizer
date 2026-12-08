# Clean-room brief

You are building part of an FFXI damage engine (`FFXIGearOptimizer.Engine`) from written specs. This folder is everything you may use.

## Rules

1. **Use only this folder and BG Wiki** (https://www.bg-wiki.com). Read the specs in `specs/`, the data in `data/`, and the BG Wiki pages the specs cite.
2. **Do not open anything outside this folder.** In particular, never read `C:\Coding\FFXIGearOptimizer` (or any other copy of that repository), its git history, or the wsdist / wsdist_beta project or any code derived from it, on disk or online. Don't search the web for other FFXI damage calculators' source code.
3. **The spec is the requirement.** If a spec is unclear, wrong, or disagrees with its BG Wiki page, stop and report it with the page and the passage; don't guess silently.
4. **Test first.** Every worked example in a spec becomes a test with the spec's exact numbers. Run it failing, implement, run it passing.
5. **Data you build** (when a request in `specs/data-requests/` asks for it) goes in `data/rebuilt/`, exactly in the requested shape, with the BG Wiki URL on every entry.

## Layout

- `specs/`: what to build, with BG Wiki citations and worked examples.
- `specs/data-requests/`: data tables to build from BG Wiki.
- `data/`: the item export and job tables (read-only).
- `data/rebuilt/`: data built from BG Wiki by earlier tasks (read-only unless your task builds it).
- `FFXIGearOptimizer.Engine/`, `FFXIGearOptimizer.Engine.Tests/`: the engine and its tests. Build and test with `dotnet test CleanRoom.sln -nodeReuse:false`, then `dotnet build-server shutdown`.
