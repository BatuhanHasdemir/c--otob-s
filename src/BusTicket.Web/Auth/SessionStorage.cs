using Microsoft.JSInterop;

namespace BusTicket.Web.Auth;

/// <summary>Shared refresh token and lock, plus tab-local connecting purchase cleanup.</summary>
public interface ISessionStorage
{
    ValueTask<string?> GetRefreshTokenAsync();

    ValueTask SetRefreshTokenAsync(string refreshToken);

    ValueTask ClearRefreshTokenAsync();

    ValueTask ClearConnectingAttemptsAsync(Guid userId);

    /// <summary>Runs <paramref name="action"/> while no other tab runs one (cross-tab mutual exclusion).</summary>
    Task<T> RunExclusiveAsync<T>(Func<Task<T>> action);
}

/// <summary>Browser storage and the Web Locks API (wwwroot/js/session.js).</summary>
public sealed class BrowserSessionStorage(IJSRuntime js) : ISessionStorage, IAsyncDisposable
{
    private Task<IJSObjectReference>? _module;

    public async ValueTask<string?> GetRefreshTokenAsync() =>
        await (await ModuleAsync()).InvokeAsync<string?>("getRefreshToken");

    public async ValueTask SetRefreshTokenAsync(string refreshToken) =>
        await (await ModuleAsync()).InvokeVoidAsync("setRefreshToken", refreshToken);

    public async ValueTask ClearRefreshTokenAsync() =>
        await (await ModuleAsync()).InvokeVoidAsync("clearRefreshToken");

    public async ValueTask ClearConnectingAttemptsAsync(Guid userId) =>
        await (await ModuleAsync()).InvokeVoidAsync("clearConnectingAttempts", userId.ToString("N"));

    public async Task<T> RunExclusiveAsync<T>(Func<Task<T>> action)
    {
        T result = default!;
        var callback = new ExclusiveCallback(async () => result = await action());
        using var reference = DotNetObjectReference.Create(callback);
        await (await ModuleAsync()).InvokeVoidAsync("runExclusive", reference);
        callback.ThrowIfFailed();
        return result;
    }

    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
        {
            await (await _module).DisposeAsync();
        }
    }

    private Task<IJSObjectReference> ModuleAsync() =>
        _module ??= js.InvokeAsync<IJSObjectReference>("import", "./js/session.js").AsTask();

    /// <summary>Called back from JavaScript once the lock is held; the lock is released when it completes.</summary>
    private sealed class ExclusiveCallback(Func<Task> action)
    {
        private Exception? _failure;

        [JSInvokable]
        public async Task RunAsync()
        {
            try
            {
                await action();
            }
            catch (Exception exception)
            {
                // Rethrown in .NET after the lock is released, with the original type (not a JSException).
                _failure = exception;
            }
        }

        public void ThrowIfFailed()
        {
            if (_failure is not null)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(_failure).Throw();
            }
        }
    }
}
