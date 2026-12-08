using FFXIGearOptimizer.UI.Desktop.Services;
using FFXIGearOptimizer.UI.Shared.Services;
using FFXIGearOptimizer.UI.Shared.Services.GearSwap;
using FFXIGearOptimizer.Core.Data;
using FFXIGearOptimizer.Core.Data.StaticData;
using FFXIGearOptimizer.Core.Data.UserData;
using FFXIGearOptimizer.Data;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace FFXIGearOptimizer.UI.Desktop;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
            });

        // Add device-specific services used by the Shared project
        builder.Services.AddSingleton<IGearSwapFolderPicker, MauiFolderPicker>();
        builder.Services.AddSingleton<IFormFactor, FormFactor>();

        // Same DataPaths as FFXIGearOptimizer.API/appsettings.json. Bare filenames map to data/<file> in the static data store.
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DataPaths:Jobs"] = "jobs.json",
            ["DataPaths:Enemies"] = "enemies.json",
            ["DataPaths:Weapons"] = "weapons.json",
            ["DataPaths:Shields"] = "shields.json",
            ["DataPaths:Grip"] = "grip.json",
            ["DataPaths:Ammo"] = "ammo.json",
            ["DataPaths:Ranged"] = "ranged.json",
            ["DataPaths:Head"] = "head.json",
            ["DataPaths:Neck"] = "neck.json",
            ["DataPaths:Earrings"] = "earrings.json",
            ["DataPaths:Body"] = "body.json",
            ["DataPaths:Hands"] = "hands.json",
            ["DataPaths:Rings"] = "rings.json",
            ["DataPaths:Back"] = "back.json",
            ["DataPaths:Waist"] = "waist.json",
            ["DataPaths:Legs"] = "legs.json",
            ["DataPaths:Feet"] = "feet.json",
            ["DataPaths:Spells"] = "spells.json",
        });

        // Repositories + domain services (gear, jobs, weapon skills, calculator, ...) run in-process.
        // Static game data is packaged as MauiAsset items (GameData/...). StaticDataGate (Routes.razor) loads it
        // asynchronously on first render and shows "Loading data…" until it is ready.
        builder.Services.AddStaticDataStore();
        builder.Services.AddSingleton<IStaticDataSource, MauiAssetStaticDataSource>();
        builder.Services.AddCoreDataServices();
        // Saved data (characters, settings) under %AppData%\FFXIGearOptimizer; imports the legacy files once.
        builder.Services.AddFileUserDataStore(UserDataServiceCollectionExtensions.DesktopRoot);
        // Per-user UI state (OptimizerState, PlayerState, ...) is scoped; see AddSharedUiServices.
        builder.Services.AddSharedUiServices();
        builder.Services.AddSingleton<CharacterRepository>();
        builder.Services.AddSingleton<IGearSwapSource, FolderGearSwapSource>();

        builder.Services.AddMauiBlazorWebView();

#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
