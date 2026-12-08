// Saved user data in the visitor's browser (localStorage). Keys arrive already prefixed ("ffxigo:...").
// A failed write (QuotaExceededError) rejects the interop call; BrowserUserDataStore turns it into a
// UserDataStoreException.

export function get(key) {
    return window.localStorage.getItem(key);
}

export function set(key, value) {
    window.localStorage.setItem(key, value);
}

export function remove(key) {
    window.localStorage.removeItem(key);
}

export function keys(prefix) {
    const result = [];
    for (let i = 0; i < window.localStorage.length; i++) {
        const key = window.localStorage.key(i);
        if (key !== null && key.startsWith(prefix)) result.push(key);
    }
    return result;
}
