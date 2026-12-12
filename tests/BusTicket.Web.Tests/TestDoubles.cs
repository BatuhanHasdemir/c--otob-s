using System.Buffers.Text;
using System.Net;
using System.Text;
using System.Text.Json;
using BusTicket.Contracts.Auth;
using BusTicket.Web.Api;
using BusTicket.Web.Auth;
using Microsoft.Extensions.Logging.Abstractions;

namespace BusTicket.Web.Tests;

internal sealed class ManualTimeProvider : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => Now;
}

/// <summary>
/// localStorage + Web Locks stand-in. Counts writes made outside the exclusive section, which SessionManager
/// must never do (a write outside the lock could overwrite a token another tab just rotated).
/// </summary>
internal sealed class FakeSessionStorage : ISessionStorage
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private int _depth;

    public string? RefreshToken { get; set; }

    public Action<Guid>? OnClearConnectingAttempts { get; init; }

    public int WritesOutsideLock { get; private set; }

    public int ExclusiveSections { get; private set; }

    public ValueTask<string?> GetRefreshTokenAsync() => ValueTask.FromResult(RefreshToken);

    public Func<string?, Task>? BeforeWrite { get; set; }

    public async ValueTask SetRefreshTokenAsync(string refreshToken)
    {
        CountWrite();
        if (BeforeWrite is not null) await BeforeWrite(refreshToken);
        RefreshToken = refreshToken;
    }

    public async ValueTask ClearRefreshTokenAsync()
    {
        CountWrite();
        if (BeforeWrite is not null) await BeforeWrite(null);
        RefreshToken = null;
    }

    public ValueTask ClearConnectingAttemptsAsync(Guid userId)
    {
        OnClearConnectingAttempts?.Invoke(userId);
        return ValueTask.CompletedTask;
    }

    public async Task<T> RunExclusiveAsync<T>(Func<Task<T>> action)
    {
        await _lock.WaitAsync();
        Interlocked.Increment(ref _depth);
        ExclusiveSections++;
        try
        {
            return await action();
        }
        finally
        {
            Interlocked.Decrement(ref _depth);
            _lock.Release();
        }
    }

    private void CountWrite()
    {
        if (Volatile.Read(ref _depth) == 0)
        {
            WritesOutsideLock++;
        }
    }
}

internal sealed class FakeAuthApi : IAuthApi
{
    private int _issued;

    public List<string> RefreshCalls { get; } = [];

    public List<string> LogoutCalls { get; } = [];

    /// <summary>Decides the outcome of a refresh; by default every refresh succeeds with a new session.</summary>
    public Func<string, Task<AuthResponse?>>? OnRefresh { get; set; }

    public Exception? LogoutFailure { get; set; }

    public DateTime ExpiresAtUtc { get; set; } = new(2026, 12, 2, 9, 15, 0, DateTimeKind.Utc);

    public Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default) =>
        Task.FromResult(Issue());

    public Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default) =>
        Task.FromResult(Issue());

    public Task<AuthResponse?> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        lock (RefreshCalls)
        {
            RefreshCalls.Add(refreshToken);
        }

        return OnRefresh is null ? Task.FromResult<AuthResponse?>(Issue()) : OnRefresh(refreshToken);
    }

    public Task LogoutAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        LogoutCalls.Add(refreshToken);
        return LogoutFailure is null ? Task.CompletedTask : Task.FromException(LogoutFailure);
    }

    public AuthResponse Issue()
    {
        var number = Interlocked.Increment(ref _issued);
        return new AuthResponse(
            TestTokens.Jwt(role: JwtClaims.PassengerRole, name: "Zeynep Arslan", uniqueId: $"at-{number}"),
            ExpiresAtUtc,
            $"rt-{number}",
            ExpiresAtUtc.AddDays(14),
            new UserInfo(Guid.Parse("8f5d7b8e-3c2a-4b8f-9d1e-2a3b4c5d6e7f"), "zeynep@example.com", "Zeynep Arslan", JwtClaims.PassengerRole, null));
    }
}

internal static class TestTokens
{
    /// <summary>An unsigned-looking JWT with the API's claim names (the client never checks signatures).</summary>
    public static string Jwt(string role, string name, string uniqueId = "at", Guid? companyId = null)
    {
        var payload = new Dictionary<string, object?>
        {
            ["sub"] = "8f5d7b8e-3c2a-4b8f-9d1e-2a3b4c5d6e7f",
            ["email"] = "zeynep@example.com",
            ["name"] = name,
            ["role"] = role,
            ["jti"] = uniqueId,
            ["exp"] = 1796200000,
        };
        if (companyId is { } company)
        {
            payload["company_id"] = company.ToString();
        }

        return $"{Encode("""{"alg":"HS256","typ":"JWT"}""")}.{Encode(JsonSerializer.Serialize(payload))}.c2lnbmF0dXJl";
    }

    public static string Encode(string json) => Base64Url.EncodeToString(Encoding.UTF8.GetBytes(json));
}

internal static class Sessions
{
    public static SessionManager Create(FakeAuthApi api, FakeSessionStorage storage, ManualTimeProvider? time = null) =>
        new(api, storage, time ?? new ManualTimeProvider(), NullLogger<SessionManager>.Instance);
}

/// <summary>Plays back canned responses and records what was sent (body read at send time).</summary>
internal sealed class RecordingHandler(params Func<HttpRequestMessage, HttpResponseMessage>[] responses) : HttpMessageHandler
{
    private int _next;

    public List<SentRequest> Sent { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        Sent.Add(new SentRequest(
            request.Method,
            request.RequestUri,
            request.Headers.Authorization?.ToString(),
            request.Headers.TryGetValues(BusTicketApi.IdempotencyKeyHeader, out var keys) ? keys.Single() : null,
            body,
            request.Content?.Headers.ContentType?.MediaType));
        var respond = responses[Math.Min(_next++, responses.Length - 1)];
        return respond(request);
    }

    public static HttpResponseMessage Status(HttpStatusCode status) => new(status);

    public static HttpResponseMessage Json(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
}

internal sealed record SentRequest(
    HttpMethod Method, Uri? Uri, string? Authorization, string? IdempotencyKey, string? Body, string? MediaType);
