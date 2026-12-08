// The hill-climb's Web Worker pool, called from WorkerPoolHillClimbEvaluator (UI.Shared) through JS interop. Each worker
// runs searchWorker.js (beside this file) as a module worker; see its header for the message protocol.
//
//   start(baseUrl)            boots the workers; resolves to the number ready, 0 when the pool is unavailable
//                             (?workers=off in the page URL, no Worker support, a boot error or a 60 s timeout).
//   broadcastStart(utf8)      sends a run's start message (UTF-8 JSON bytes, a Uint8Array) to every worker as a string.
//   send(index, kind, json)   sends a 'candidates' or 'pairs' message to one worker; resolves to its result JSON,
//                             rejects on an error reply, a broken worker or no reply within SEND_TIMEOUT_MS
//                             (the worker is then terminated: it counts as hung, and a late reply can't arrive).
//   warn(message)             console.warn, for the C# side.
//   terminate()               stops every worker.
//
// A worker gets one message at a time: each message waits for the reply to the one before it (a start has no reply, so
// the next message follows it at once). Replies are matched to messages by a per-message id.

const BOOT_TIMEOUT_MS = 60_000;
// Same as WorkerPoolHillClimbEvaluator.DefaultChunkTimeout. A real chunk takes well under a second.
const SEND_TIMEOUT_MS = 30_000;
const PREFIX = '[hill-climb workers]';

let starting = null;
let slots = [];
let nextId = 1;

export function warn(message) {
    console.warn(PREFIX, message);
}

export function start(baseUrl) {
    starting ??= boot(String(baseUrl)).catch(err => {
        warn('Workers unavailable; the hill-climb runs single-thread. ' + messageOf(err));
        return 0;
    });
    return starting;
}

export function broadcastStart(utf8) {
    const json = typeof utf8 === 'string' ? utf8 : new TextDecoder().decode(utf8);
    for (const slot of slots) {
        enqueue(slot, () => {
            if (!slot.failed) slot.worker.postMessage({ type: 'start', json });
        });
    }
}

export function send(workerIndex, kind, json) {
    const slot = slots[workerIndex];
    if (!slot) return Promise.reject(new Error(`No worker ${workerIndex} (the pool has ${slots.length}).`));
    if (kind !== 'candidates' && kind !== 'pairs') return Promise.reject(new Error('Unknown batch kind: ' + kind));
    return enqueue(slot, () => {
        if (slot.failed) throw new Error(`Worker ${slot.index} failed earlier: ${slot.failed}`);
        const id = nextId++;
        return new Promise((resolve, reject) => {
            const timer = setTimeout(() => {
                // A hung worker would block its queue for the rest of the session: stop it for good.
                fail(slot, `No reply within ${SEND_TIMEOUT_MS / 1000} s.`);
                slot.worker.terminate();
            }, SEND_TIMEOUT_MS);
            slot.pending.set(id, { resolve, reject, timer });
            slot.worker.postMessage({ type: kind, id, json });
        });
    });
}

export function terminate() {
    for (const slot of slots) slot.worker.terminate();
    slots = [];
    starting = null;
}

function workersDisabled() {
    return new URLSearchParams(self.location.search).get('workers') === 'off';
}

async function boot(baseUrl) {
    if (workersDisabled()) {
        console.info(PREFIX, 'Turned off by ?workers=off; the hill-climb runs single-thread.');
        return 0;
    }
    if (typeof Worker === 'undefined') throw new Error('This browser has no Web Workers.');

    const count = Math.max(1, Math.min(8, (navigator.hardwareConcurrency || 2) - 1));
    const url = new URL('./searchWorker.js', import.meta.url);
    const created = [];
    let timer;
    try {
        for (let i = 0; i < count; i++) created.push(createSlot(url, i, baseUrl));
        const timeout = new Promise((_, reject) => {
            timer = setTimeout(() => reject(new Error(`Workers not ready after ${BOOT_TIMEOUT_MS / 1000} s.`)), BOOT_TIMEOUT_MS);
        });
        await Promise.race([Promise.all(created.map(s => s.ready)), timeout]);
    } catch (err) {
        for (const slot of created) slot.worker.terminate();
        throw err;
    } finally {
        clearTimeout(timer);
    }
    slots = created;
    console.info(PREFIX, `${count} ready.`);
    return count;
}

function createSlot(url, index, baseUrl) {
    const slot = { index, worker: new Worker(url, { type: 'module' }), tail: Promise.resolve(), pending: new Map(), failed: null };
    slot.ready = new Promise((resolve, reject) => {
        slot.onReady = resolve;
        slot.onBootError = reject;
    });
    slot.worker.onmessage = e => onMessage(slot, e.data || {});
    slot.worker.onerror = e => {
        e.preventDefault();
        fail(slot, 'Worker script error: ' + (e.message || 'unknown error'));
    };
    slot.worker.onmessageerror = () => fail(slot, 'A message from the worker could not be read.');
    slot.worker.postMessage({ type: 'init', base: baseUrl });
    return slot;
}

function onMessage(slot, msg) {
    switch (msg.type) {
        case 'ready':
            slot.onReady();
            break;
        case 'result':
            settle(slot, msg.id, p => p.resolve(msg.json));
            break;
        case 'error':
            if (msg.id !== undefined && slot.pending.has(msg.id)) settle(slot, msg.id, p => p.reject(new Error(msg.message)));
            else fail(slot, msg.message); // a failed init or start: the worker can't be trusted with more batches
            break;
        default:
            fail(slot, 'Unknown reply type: ' + msg.type);
    }
}

function settle(slot, id, action) {
    const pending = slot.pending.get(id);
    if (!pending) return;
    slot.pending.delete(id);
    clearTimeout(pending.timer);
    action(pending);
}

function fail(slot, message) {
    if (!slot.failed) {
        slot.failed = message || 'unknown error';
        warn(`Worker ${slot.index}: ${slot.failed}`);
    }
    slot.onBootError(new Error(`Worker ${slot.index}: ${slot.failed}`));
    for (const pending of slot.pending.values()) {
        clearTimeout(pending.timer);
        pending.reject(new Error(`Worker ${slot.index}: ${slot.failed}`));
    }
    slot.pending.clear();
}

// Runs `work` after the worker's previous message has been answered; returns its result.
function enqueue(slot, work) {
    const result = slot.tail.then(work);
    slot.tail = result.then(() => {}, () => {});
    return result;
}

function messageOf(err) {
    return (err && err.message) || String(err);
}
