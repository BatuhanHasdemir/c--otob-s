using System.Net;
using System.Net.Http.Json;
using BusTicket.Contracts.Auth;
using BusTicket.Web.Api;
using BusTicket.Web.Auth;

namespace BusTicket.Web.Tests;

public sealed class AuthMessageHandlerTests
{
    private readonly FakeAuthApi _api = new();
    private readonly FakeSessionStorage _storage = new();

    private static HttpClient Client(SessionManager session, RecordingHandler inner) =>
        new(new AuthMessageHandler(session) { InnerHandler = inner }) { BaseAddress = new Uri("https://api.test/") };

    private async Task<SessionManager> SignedInAsync()
    {
        var session = Sessions.Create(_api, _storage);
        await session.LoginAsync(new LoginRequest("zeynep@example.com", "parola-parola"), TestContext.Current.CancellationToken);
        return session;
    }

    [Fact]
    public async Task Anonymous_requests_carry_no_token_and_never_refresh()
    {
        var session = Sessions.Create(_api, _storage);
        var inner = new RecordingHandler(_ => RecordingHandler.Status(HttpStatusCode.Unauthorized));

        using var response = await Client(session, inner).GetAsync("api/bookings", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(Assert.Single(inner.Sent).Authorization);
        Assert.Empty(_api.RefreshCalls);
    }

    [Fact]
    public async Task A_401_is_refreshed_and_the_request_replayed_once_with_the_same_body_and_key()
    {
        var session = await SignedInAsync();
        var firstToken = session.Current!.AccessToken;
        var inner = new RecordingHandler(
            _ => RecordingHandler.Status(HttpStatusCode.Unauthorized),
            _ => RecordingHandler.Json(HttpStatusCode.Created, "{}"));
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/bookings")
        {
            Content = JsonContent.Create(new { tripId = "t-1", paymentToken = "tok_success" }),
        };
        request.Headers.Add(BusTicketApi.IdempotencyKeyHeader, "key-123456");

        using var response = await Client(session, inner).SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(2, inner.Sent.Count);
        Assert.Equal($"Bearer {firstToken}", inner.Sent[0].Authorization);
        Assert.Equal($"Bearer {session.Current!.AccessToken}", inner.Sent[1].Authorization);
        Assert.NotEqual(inner.Sent[0].Authorization, inner.Sent[1].Authorization);
        Assert.Equal(inner.Sent[0].Body, inner.Sent[1].Body);
        Assert.Contains("tok_success", inner.Sent[1].Body);
        Assert.Equal("application/json", inner.Sent[1].MediaType);
        Assert.Equal("key-123456", inner.Sent[1].IdempotencyKey);
        Assert.Equal(HttpMethod.Post, inner.Sent[1].Method);
        Assert.Single(_api.RefreshCalls);
    }

    [Fact]
    public async Task A_second_401_after_the_replay_is_returned_without_another_refresh()
    {
        var session = await SignedInAsync();
        var inner = new RecordingHandler(_ => RecordingHandler.Status(HttpStatusCode.Unauthorized));

        using var response = await Client(session, inner).GetAsync("api/bookings", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(2, inner.Sent.Count);
        Assert.Single(_api.RefreshCalls);
    }

    [Fact]
    public async Task When_the_refresh_is_rejected_the_401_is_returned_and_the_session_ends()
    {
        var session = await SignedInAsync();
        _api.OnRefresh = _ => Task.FromResult<AuthResponse?>(null);
        var inner = new RecordingHandler(_ => RecordingHandler.Status(HttpStatusCode.Unauthorized));

        using var response = await Client(session, inner).GetAsync("api/bookings", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Single(inner.Sent);
        Assert.Null(session.Current);
    }

    [Fact]
    public async Task Other_failures_are_passed_through_untouched()
    {
        var session = await SignedInAsync();
        var inner = new RecordingHandler(_ => RecordingHandler.Status(HttpStatusCode.Forbidden));

        using var response = await Client(session, inner).GetAsync("api/bookings", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Single(inner.Sent);
        Assert.Empty(_api.RefreshCalls);
    }

    [Fact]
    public async Task Clone_copies_method_uri_headers_options_and_body()
    {
        using var original = new HttpRequestMessage(HttpMethod.Put, "https://api.test/api/x")
        {
            Content = new StringContent("""{"a":1}""", System.Text.Encoding.UTF8, "application/json"),
        };
        original.Headers.Add("X-Test", "1");
        original.Options.Set(new HttpRequestOptionsKey<string>("browser-option"), "value");

        using var clone = await AuthMessageHandler.CloneAsync(original, TestContext.Current.CancellationToken);

        Assert.NotSame(original, clone);
        Assert.Equal(HttpMethod.Put, clone.Method);
        Assert.Equal(original.RequestUri, clone.RequestUri);
        Assert.Equal("1", clone.Headers.GetValues("X-Test").Single());
        Assert.True(clone.Options.TryGetValue(new HttpRequestOptionsKey<string>("browser-option"), out var option));
        Assert.Equal("value", option);
        Assert.Equal("""{"a":1}""", await clone.Content!.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal("application/json", clone.Content.Headers.ContentType?.MediaType);
    }
}
