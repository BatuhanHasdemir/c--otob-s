using BusTicket.Contracts.Auth;
using BusTicket.Web.Api;
using Microsoft.JSInterop;

namespace BusTicket.Web.Auth;

/// <summary>The signed-in user as this tab knows it. The access token lives only here, in memory.</summary>
public sealed record UserSession(string AccessToken, DateTime AccessTokenExpiresAtUtc, UserInfo User);

/// <summary>
/// Owns the client session (PLAN.md §7): the access token in memory, the refresh token in
/// <see cref="ISessionStorage"/>. Refreshes are single-flight inside the tab (<see cref="SemaphoreSlim"/>) and
/// mutually exclusive across tabs (Web Locks), because a refresh token is single-use: two tabs sending the same
/// one would trip the server's reuse detection and revoke the whole session.
/// Every write of the stored refresh token happens under the cross-tab lock.
/// </summary>
public sealed class SessionManager
{
    /// <summary>An access token this close to expiry is refreshed before use instead of risking a 401.</summary>
    public static readonly TimeSpan RefreshAhead = TimeSpan.FromSeconds(30);

    private readonly IAuthApi _authApi;
    private readonly ISessionStorage _storage;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SessionManager> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Lazy<Task> _restore;
    // Published together so a logout never combines one login with another login's token.
    private sealed class Generation
    {
        // Accessed only under _gate, including by queued duplicate logouts.
        public bool LogoutStarted { get; set; }
    }

    private sealed class SessionState(UserSession? session, string? token, Generation generation)
    {
        public UserSession? Session { get; } = session;
        public string? Token { get; } = token;
        public Generation Generation { get; } = generation;
    }

    private SessionState _state = new(null, null, new Generation());
    private SessionState State => Volatile.Read(ref _state);
    internal object LoginGeneration => State.Generation;

    public SessionManager(IAuthApi authApi, ISessionStorage storage, TimeProvider timeProvider, ILogger<SessionManager> logger)
    {
        _authApi = authApi;
        _storage = storage;
        _timeProvider = timeProvider;
        _logger = logger;
        _restore = new Lazy<Task>(RestoreCoreAsync);
    }

    /// <summary>Raised whenever <see cref="Current"/> changes (sign-in, refresh, sign-out).</summary>
    public event Action? Changed;

    public UserSession? Current => State.Session;

    /// <summary>
    /// Silent sign-in after a page load: exchanges the stored refresh token once. Idempotent; everything that
    /// needs the session awaits it first.
    /// </summary>
    public Task EnsureRestoredAsync() => _restore.Value;

    public async Task<UserInfo> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        await EnsureRestoredAsync();
        var response = await _authApi.LoginAsync(request, cancellationToken);
        await AcceptAsync(response);
        return response.User;
    }

    public async Task<UserInfo> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        await EnsureRestoredAsync();
        var response = await _authApi.RegisterAsync(request, cancellationToken);
        await AcceptAsync(response);
        return response.User;
    }

    /// <summary>Adopts a session the server issued (login, register, change-password).</summary>
    public async Task AcceptAsync(AuthResponse response)
    {
        await EnsureRestoredAsync();
        await _gate.WaitAsync();
        try
        {
            await _storage.RunExclusiveAsync(async () =>
            {
                await _storage.SetRefreshTokenAsync(response.RefreshToken);
                return true;
            });
            SetCurrent(response);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Signs out locally at once, then asks the server to revoke the refresh token family.</summary>
    public async Task LogoutAsync()
    {
        await EnsureRestoredAsync();
        var outgoing = State;
        if (outgoing.Session is null || outgoing.Token is null)
        {
            return;
        }

        await _gate.WaitAsync();
        try
        {
            if (outgoing.Generation.LogoutStarted)
            {
                return;
            }
            outgoing.Generation.LogoutStarted = true;

            var current = State;
            if (current.Generation == outgoing.Generation && current.Session is not null)
            {
                try
                {
                    await _storage.RunExclusiveAsync(async () =>
                    {
                        // Another tab may have replaced the shared token. Only our own
                        // credential can be deleted.
                        if (await _storage.GetRefreshTokenAsync() == current.Token)
                        {
                            await _storage.ClearRefreshTokenAsync();
                        }
                        else
                        {
                            _logger.LogWarning("Stored refresh token changed or missing during logout.");
                        }
                        return true;
                    });
                }
                catch (Exception exception) when (exception is JSException or OperationCanceledException)
                {
                    _logger.LogWarning("Could not clear refresh token ({Error}).", exception.GetType().Name);
                }

                SetCurrent(null);
            }

            // Attempts are keyed by user, so a new login by the same user shares this namespace.
            if (current.Generation == outgoing.Generation || current.Session?.User.Id != outgoing.Session.User.Id)
            {
                // End checkout before cleanup and release the gate before the HTTP request.
                try
                {
                    await _storage.ClearConnectingAttemptsAsync(outgoing.Session.User.Id);
                }
                catch (Exception exception) when (exception is JSException or OperationCanceledException)
                {
                    // A browser storage failure must not prevent server-side revocation.
                    _logger.LogWarning("Could not clear connecting attempts ({Error}).", exception.GetType().Name);
                }
            }
        }
        finally
        {
            _gate.Release();
        }

        try
        {
            // Even a rotated token identifies its original family on the server.
            await _authApi.LogoutAsync(outgoing.Token);
        }
        catch (Exception exception) when (exception is HttpRequestException or ApiException or OperationCanceledException)
        {
            // The local session is gone either way; the refresh token simply expires on the server.
            _logger.LogWarning("Server-side logout failed ({Error}).", exception.GetType().Name);
        }
    }

    /// <summary>The access token for the next request (refreshed ahead of expiry), or null when signed out.</summary>
    public async Task<string?> GetAccessTokenAsync(CancellationToken cancellationToken = default)
    {
        await EnsureRestoredAsync();
        var session = Current;
        if (session is null)
        {
            return null;
        }

        var remaining = session.AccessTokenExpiresAtUtc - _timeProvider.GetUtcNow().UtcDateTime;
        return remaining > RefreshAhead ? session.AccessToken : await RefreshAsync(session.AccessToken, cancellationToken);
    }

    /// <summary>
    /// Called when <paramref name="staleAccessToken"/> was rejected or is about to expire. Concurrent callers
    /// share one refresh: whoever enters after it finished gets the new token without another round trip.
    /// </summary>
    /// <returns>A fresh access token, or null when the session has ended (the user must sign in again).</returns>
    public async Task<string?> RefreshAsync(string staleAccessToken, CancellationToken cancellationToken = default)
    {
        await EnsureRestoredAsync();
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var session = Current;
            if (session is null)
            {
                return null;
            }

            if (!string.Equals(session.AccessToken, staleAccessToken, StringComparison.Ordinal))
            {
                return session.AccessToken;
            }

            return await RefreshUnderGateAsync(cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task RestoreCoreAsync()
    {
        await _gate.WaitAsync();
        try
        {
            if (await _storage.GetRefreshTokenAsync() is null)
            {
                return;
            }

            await RefreshUnderGateAsync(CancellationToken.None);
        }
        catch (Exception exception) when (exception is HttpRequestException or ApiException or TaskCanceledException)
        {
            // API unreachable or busy: start signed out but keep the stored token for the next page load.
            _logger.LogWarning("Could not restore the session ({Error}).", exception.GetType().Name);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<string?> RefreshUnderGateAsync(CancellationToken cancellationToken)
    {
        var response = await _storage.RunExclusiveAsync(async () =>
        {
            // Read inside the lock: another tab may have rotated the token since this tab last saw it.
            var refreshToken = await _storage.GetRefreshTokenAsync();
            if (refreshToken is null)
            {
                return null;
            }

            var refreshed = await _authApi.RefreshAsync(refreshToken, cancellationToken);
            if (refreshed is null)
            {
                await _storage.ClearRefreshTokenAsync();
                return null;
            }

            await _storage.SetRefreshTokenAsync(refreshed.RefreshToken);
            return refreshed;
        });

        SetCurrent(response, rotation: true);
        return response?.AccessToken;
    }

    private void SetCurrent(AuthResponse? response, bool rotation = false)
    {
        var next = response is null
            ? null
            : new UserSession(response.AccessToken, response.AccessTokenExpiresAtUtc, response.User);
        var previous = State;
        var generation = next is null || (rotation && previous.Session?.User.Id == next.User.Id)
            ? previous.Generation : new Generation();
        Volatile.Write(ref _state, new SessionState(next, response?.RefreshToken, generation));
        if (previous.Session is not null || next is not null)
        {
            Changed?.Invoke();
        }
    }
}
