using Microsoft.JSInterop;

namespace FFXIGearOptimizer.UI.Shared.Services.Workers;

/// <summary>
/// The browser's worker pool (the <c>js/searchWorkers.js</c> module) behind an interface, so
/// <see cref="WorkerPoolHillClimbEvaluator"/> is tested without a browser.
/// </summary>
internal interface IWorkerPoolTransport
{
    /// <summary>Starts the workers and waits until they are ready. Returns the number of ready workers (0 = unavailable).</summary>
    Task<int> StartAsync(string baseUrl);

    /// <summary>Sends a run's start message to every worker, queued behind each worker's current message.</summary>
    Task BroadcastStartAsync(byte[] utf8Json);

    /// <summary>Sends one batch message (<c>candidates</c> or <c>pairs</c>) to a worker and returns its result JSON.</summary>
    Task<string> SendAsync(int worker, string kind, string json, CancellationToken ct);

    /// <summary>Logs a warning to the browser console.</summary>
    Task WarnAsync(string message);
}

/// <summary>The real transport: JS interop with <c>js/searchWorkers.js</c> (served by the WebAssembly site).</summary>
internal sealed class JsWorkerPoolTransport(IJSRuntime js) : IWorkerPoolTransport, IAsyncDisposable
{
    /// <summary>Relative to the page's base URL.</summary>
    public const string ModulePath = "./js/searchWorkers.js";

    private Task<IJSObjectReference>? _module;

    private Task<IJSObjectReference> ModuleAsync() =>
        _module ??= js.InvokeAsync<IJSObjectReference>("import", ModulePath).AsTask();

    public async Task<int> StartAsync(string baseUrl) =>
        await (await ModuleAsync()).InvokeAsync<int>("start", baseUrl);

    // A byte array crosses JS interop as binary data; a multi-megabyte string would be JSON-escaped and parsed again.
    public async Task BroadcastStartAsync(byte[] utf8Json) =>
        await (await ModuleAsync()).InvokeVoidAsync("broadcastStart", utf8Json);

    public async Task<string> SendAsync(int worker, string kind, string json, CancellationToken ct) =>
        await (await ModuleAsync()).InvokeAsync<string>("send", ct, worker, kind, json);

    public async Task WarnAsync(string message)
    {
        try
        {
            await (await ModuleAsync()).InvokeVoidAsync("warn", message);
        }
        catch (Exception)
        {
            // The module itself failed to load: stderr shows as console.error in the browser.
            Console.Error.WriteLine(message);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_module == null) return;
        try
        {
            var module = await _module;
            await module.InvokeVoidAsync("terminate");
            await module.DisposeAsync();
        }
        catch (Exception)
        {
            // Disposing with the page: the JS side may already be gone.
        }
    }
}
