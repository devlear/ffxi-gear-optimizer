var builder = DistributedApplication.CreateBuilder(args);

var api = builder
    .AddProject<Projects.FFXIGearOptimizer_API>("api");

// The static WebAssembly site: no API, game data comes from its own GameData/ folder.
builder.AddProject<Projects.FFXIGearOptimizer_UI_Wasm>("wasm");

builder.Build().Run();
