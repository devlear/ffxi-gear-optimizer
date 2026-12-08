using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;

namespace FFXIGearOptimizer.UI.Wasm.Worker;

/// <summary>
/// The methods searchWorker.js calls, JSON strings in and out (the <see cref="HillClimbWire"/> format). The bodies are
/// <see cref="HillClimbWorkerHost"/>, which the tests cover; this class only boots it. A thrown exception reaches the
/// worker script as a rejected promise (or a JS error for <see cref="StartRun"/>), which replies with an error message.
/// </summary>
[SupportedOSPlatform("browser")]
public static partial class WorkerExports
{
    private static readonly Lock Gate = new();
    private static Task<HillClimbWorkerHost>? _init;
    private static HillClimbWorkerHost? _host;

    /// <summary>Builds the services, loads static data and the engine's game data once; returns "ready". A failed init may be retried.</summary>
    [JSExport]
    public static async Task<string> Init(string siteBaseUrl)
    {
        Task<HillClimbWorkerHost> init;
        lock (Gate)
            init = _init ??= InitCoreAsync(siteBaseUrl);
        try
        {
            _host = await init;
        }
        catch
        {
            lock (Gate)
            {
                if (ReferenceEquals(_init, init)) _init = null;
            }
            throw;
        }
        return "ready";
    }

    /// <summary>Starts a run from a start message, replacing any earlier run. Throws on a malformed message.</summary>
    [JSExport]
    public static void StartRun(string json) => Host.Start(json);

    /// <summary>Evaluates a candidates message; returns a result or error-result JSON.</summary>
    [JSExport]
    public static Task<string> EvaluateCandidates(string json) => Host.EvaluateCandidatesAsync(json);

    /// <summary>Evaluates a pairs message; returns a result or error-result JSON.</summary>
    [JSExport]
    public static Task<string> EvaluatePairs(string json) => Host.EvaluatePairsAsync(json);

    private static HillClimbWorkerHost Host =>
        _host ?? throw new InvalidOperationException("The worker is not initialized; send init first.");

    private static async Task<HillClimbWorkerHost> InitCoreAsync(string siteBaseUrl)
    {
        var services = await Program.BuildServicesAsync(siteBaseUrl);
        // Loads the static data and builds the engine's GameData once for this worker; every run and batch reuses it.
        return await HillClimbWorkerHost.CreateAsync(services);
    }
}
