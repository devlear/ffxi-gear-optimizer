using FFXIGearOptimizer.Core.Data;
using FFXIGearOptimizer.Core.Data.StaticData;
using FFXIGearOptimizer.Core.Data.UserData;
using FFXIGearOptimizer.Data;
using FFXIGearOptimizer.UI.Shared.Services;
using FFXIGearOptimizer.UI.Shared.Services.GearSwap;
using FFXIGearOptimizer.UI.Wasm;
using FFXIGearOptimizer.UI.Wasm.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.Extensions.DependencyInjection.Extensions;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// Static game data is fetched from GameData/ beside index.html (same origin). StaticDataGate (Routes.razor)
// loads it on first render and shows "Loading data…" until it is ready.
builder.Services.AddSingleton(_ => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
builder.Services.AddStaticDataStore();
builder.Services.AddSingleton<IStaticDataSource, HttpStaticDataSource>();
builder.Services.AddCoreDataServices();
// Saved data (characters, settings) lives in the visitor's browser (localStorage). One visitor per app instance,
// so the store is a singleton, replacing the in-memory default.
builder.Services.Replace(ServiceDescriptor.Singleton<IUserDataStore, BrowserUserDataStore>());
// Per-user UI state (OptimizerState, PlayerState, ...) is scoped; see AddSharedUiServices.
builder.Services.AddSharedUiServices();
// The hill-climb's Web Worker pool (js/searchWorkers.js): warmed up by the hill-climb page, used by OptimizationService
// for large batches once ready. ?workers=off in the page URL turns it off.
builder.Services.AddHillClimbWorkerPool();
builder.Services.AddSingleton<CharacterRepository>();
// No disk access in a browser: GearSwap files are the ones the visitor picks.
builder.Services.AddSingleton<IGearSwapSource, PickedFilesGearSwapSource>();
builder.Services.AddSingleton<IGearSwapFolderPicker, NullFolderPicker>();
builder.Services.AddSingleton<IFormFactor, FormFactor>();

await builder.Build().RunAsync();
