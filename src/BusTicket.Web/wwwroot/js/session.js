// Session persistence for the Blazor client (PLAN.md §7).
// The refresh token lives in localStorage (decided in the plan); the access token never leaves .NET memory.
// runExclusive serializes token refreshes across all tabs of this browser with the Web Locks API, so two tabs
// never send the same (single-use) refresh token and trip the server's reuse detection.

const refreshTokenKey = "busticket.refreshToken";
const refreshLockName = "busticket.refresh";

export function getRefreshToken() {
    return localStorage.getItem(refreshTokenKey);
}

export function setRefreshToken(token) {
    localStorage.setItem(refreshTokenKey, token);
}

export function clearRefreshToken() {
    localStorage.removeItem(refreshTokenKey);
}

export async function runExclusive(callback) {
    if (navigator.locks && typeof navigator.locks.request === "function") {
        await navigator.locks.request(refreshLockName, () => callback.invokeMethodAsync("RunAsync"));
        return;
    }

    // Older browsers: no cross-tab lock, the in-tab single flight still applies.
    await callback.invokeMethodAsync("RunAsync");
}
