// One hill-climb Web Worker (a module worker). It boots the worker app (FFXIGearOptimizer.UI.Wasm.Worker, served at
// worker/_framework/) with dotnet.js, following Microsoft's ".NET on Web Workers" pattern, and relays messages to its
// [JSExport] methods (WorkerExports), JSON strings in and out. The pool sends one message at a time.
//
//   in:  { type: 'init', base } | { type: 'start', json } | { type: 'candidates', id, json } | { type: 'pairs', id, json }
//   out: { type: 'ready' }      | { type: 'result', id, json } | { type: 'error', id?, message }
//
// 'base' is the site root (the page's base URL), where the worker app fetches appsettings.json and GameData/.
// 'start' has no reply unless it fails. Every failure, including a failed boot, is an error reply, never an unhandled
// rejection; a failed init may be retried with another init.

let exportsLoading = null;
let workerExports = null;

function loadExports() {
    exportsLoading ??= (async () => {
        const { dotnet } = await import('../worker/_framework/dotnet.js');
        const { getAssemblyExports, getConfig } = await dotnet.create();
        const assembly = await getAssemblyExports(getConfig().mainAssemblyName);
        return assembly.FFXIGearOptimizer.UI.Wasm.Worker.WorkerExports;
    })().catch(err => {
        exportsLoading = null;
        throw err;
    });
    return exportsLoading;
}

function requireExports() {
    if (!workerExports) throw new Error('The worker is not initialized; send init first.');
    return workerExports;
}

function messageOf(err) {
    return (err && err.message) || String(err);
}

self.addEventListener('message', async e => {
    const msg = e.data || {};
    try {
        switch (msg.type) {
            case 'init': {
                const api = await loadExports();
                await api.Init(String(msg.base));
                workerExports = api;
                self.postMessage({ type: 'ready' });
                break;
            }
            case 'start':
                requireExports().StartRun(msg.json);
                break;
            case 'candidates':
                self.postMessage({ type: 'result', id: msg.id, json: await requireExports().EvaluateCandidates(msg.json) });
                break;
            case 'pairs':
                self.postMessage({ type: 'result', id: msg.id, json: await requireExports().EvaluatePairs(msg.json) });
                break;
            default:
                throw new Error('Unknown message type: ' + msg.type);
        }
    } catch (err) {
        const reply = { type: 'error', message: messageOf(err) };
        if (msg.id !== undefined) reply.id = msg.id;
        self.postMessage(reply);
    }
});
