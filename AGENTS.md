---
description: Repository Information Overview
alwaysApply: true
---

# FFXI Gear Optimizer Information

## Summary
The FFXI Gear Optimizer is a .NET 10 solution designed to optimize character equipment for Final Fantasy XI. It features a modular architecture with a shared core for the app's own logic, a damage and stats engine built from BG Wiki, a JSON-backed data layer, a Minimal API for data access, and a Blazor WebAssembly static website and a .NET MAUI desktop app. The project is orchestrated using .NET Aspire.

## Structure
- **FFXIGearOptimizer.AppHost**: .NET Aspire orchestration project that manages service discovery and startup for the API and the WebAssembly site.
- **FFXIGearOptimizer.API**: ASP.NET Core Minimal API providing endpoints for jobs, enemies, equipment and weapon skills.
- **FFXIGearOptimizer.Engine**: The game mechanics engine (player stats, buffs, enemy debuffs, weapon skills, spells, melee rounds, item effects), written from the specs in `docs/engine-specs/` and BG Wiki only. Its rebuilt data lives in `docs/engine-specs/data/` and ships to every host as `GameData/engine/`.
- **FFXIGearOptimizer.Engine.Tests**: XUnit tests of the engine, from the specs' BG Wiki worked examples.
- **FFXIGearOptimizer.Core**: The app's domain logic: gear models, player state, the hill climb and gear builder, service interfaces, and the engine adapter (`Core/Engine/`: `EngineHost`, `EngineMapping`, `EngineCalculator`, `EngineHillClimbStats`) that translates the app's models to the engine's.
- **FFXIGearOptimizer.Data**: Implementation of JSON-based repositories for persisting and retrieving gear and game data.
- **FFXIGearOptimizer.UI.Shared**: Shared Blazor components, pages, and services used by both the WebAssembly site and the desktop app.
- **FFXIGearOptimizer.UI.Wasm**: Blazor WebAssembly static site; all calculation runs in the browser.
- **FFXIGearOptimizer.UI.Wasm.Worker**: Minimal .NET WebAssembly app (Core and Data only, no UI) that each Web Worker boots to run hill-climb evaluations; UI.Wasm builds it and serves it under `worker/`.
- **FFXIGearOptimizer.UI.Desktop**: .NET MAUI Blazor Hybrid application for cross-platform desktop access.
- **FFXIGearOptimizer.Tests**: XUnit test suite for the app's logic, the engine adapter and data handling.
- **FFXIGearOptimizer.ServiceDefaults**: Shared Aspire configurations for resilience, service discovery, and telemetry.
- **tools/**: `GearStatEnricher` (bakes gear stat fixes into the gear files) and `CleanRoom` (sets up the separate workspace the engine is written in).

## Engine rules
- Never edit `FFXIGearOptimizer.Engine/` or `FFXIGearOptimizer.Engine.Tests/` from app work. The engine is written in a clean room from the specs; an engine gap becomes a spec erratum that a clean agent fixes.
- App code reaches the engine only through the adapter in `FFXIGearOptimizer.Core/Engine/`. Anything the engine cannot take as picked (an unknown item, a goal with no engine stat, a weapon skill or spell with no figure) becomes an `EngineWarning` that the UI shows.

## Language & Runtime
**Language**: C# 13  
**Version**: .NET 10.0  
**Build System**: MSBuild / .NET CLI  
**Package Manager**: NuGet

## Dependencies
**Main Dependencies**:
- `Microsoft.Extensions.Http.Resilience`
- `Microsoft.Extensions.ServiceDiscovery`
- `Aspire.Hosting.AppHost`
- `Microsoft.AspNetCore.OpenApi`
- `Swashbuckle.AspNetCore`
- `Microsoft.AspNetCore.Components.WebAssembly`
- `MudBlazor`

**Development Dependencies**:
- `xunit.v3`
- `Moq`
- `AwesomeAssertions`
- `coverlet.collector`

## Build & Installation
```bash
# Restore dependencies
dotnet restore

# Build the entire solution
dotnet build

# Run via Aspire AppHost
dotnet run --project FFXIGearOptimizer.AppHost
```

## Main Files & Resources
- **FFXIGearOptimizer.API/Program.cs**: Entry point for the backend service and API endpoint mapping.
- **FFXIGearOptimizer.AppHost/AppHost.cs**: Orchestration logic defining service relationships.
- **FFXIGearOptimizer.Data/data/**: JSON files for equipment, jobs, enemies and spells.
- **docs/engine-specs/data/**: The engine's rebuilt data (traits, skill caps, buffs, weapon skills, spell damage, item effects).
- **FFXIGearOptimizer.Core/Data/StaticData/StaticDataManifest.cs**: Every static data file the app reads, shipped to each host under `GameData/`.
- **FFXIGearOptimizer.UI.Shared/Pages/**: Shared UI views like `Equipment.razor` and `Calculator.razor`.

## Testing
**Framework**: xUnit  
**Test Location**: `FFXIGearOptimizer.Tests/`, `FFXIGearOptimizer.Engine.Tests/`  
**Naming Convention**: `*Tests.cs`  
**Configuration**: `FFXIGearOptimizer.Tests.csproj`, `FFXIGearOptimizer.Engine.Tests.csproj`

**Run Command**:
```bash
dotnet test
```
