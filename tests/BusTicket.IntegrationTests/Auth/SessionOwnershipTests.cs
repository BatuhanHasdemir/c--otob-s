extern alias web;

using System.Net.Http.Json;
using BusTicket.Application.Auth;
using BusTicket.Contracts.Auth;
using BusTicket.Infrastructure.Persistence;
using BusTicket.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using web::BusTicket.Web.Auth;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;
using AuthApi = web::BusTicket.Web.Api.AuthApi;

namespace BusTicket.IntegrationTests.Auth;

public sealed class SessionOwnershipTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task Logout_revokes_only_the_captured_family(bool loginFirst, bool rotateInOtherTab)
    {
        var trace = new Requests();
        using var client = factory.CreateDefaultClient(trace);
        var a = await RegisterAsync(client);
        var b = await RegisterAsync(client);
        var storage = new Storage(loginFirst);
        var api = new AuthApi(client);
        var session = new SessionManager(api, storage, TimeProvider.System, NullLogger<SessionManager>.Instance);
        await session.AcceptAsync(a);
        storage.Attempts.Add(a.User.Id, "A");
        storage.Attempts.Add(b.User.Id, "B");
        var active = rotateInOtherTab ? (await api.RefreshAsync(a.RefreshToken, Ct))! : a;
        storage.Token = active.RefreshToken;

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = db.RefreshTokens.AsNoTracking();
        var activeHash = RefreshTokenCrypto.Hash(active.RefreshToken);
        var before = await rows.SingleAsync(t => t.TokenHash == activeHash, Ct);
        Assert.Equal(a.User.Id, before.UserId);
        Assert.Null(before.RevokedAtUtc);

        storage.Armed = true;
        Task Login() => session.LoginAsync(new LoginRequest(b.User.Email, DefaultPassword), Ct);
        Task first = loginFirst ? Login() : session.LogoutAsync();
        await storage.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10), Ct);
        Assert.Equal(a.User.Id, session.Current?.User.Id);
        Task second = loginFirst ? session.LogoutAsync() : Login();
        Assert.False(second.IsCompleted);
        storage.Release.SetResult();
        await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(10), Ct);

        Assert.Equal(b.User.Id, session.Current?.User.Id);
        Assert.Equal("B", Assert.Single(storage.Attempts).Value);
        Assert.True(storage.Attempts.ContainsKey(b.User.Id));
        var submitted = Assert.Single(trace.Logouts);
        Assert.Equal(RefreshTokenCrypto.Hash(a.RefreshToken), submitted);
        var original = await rows.SingleAsync(t => t.TokenHash == submitted, Ct);
        Assert.Equal(before.FamilyId, original.FamilyId);
        Assert.NotNull(original.RevokedAtUtc);
        Assert.NotNull((await rows.SingleAsync(t => t.Id == before.Id, Ct)).RevokedAtUtc);
        var stored = RefreshTokenCrypto.Hash(storage.Token!);
        var replacement = await rows.SingleAsync(t => t.TokenHash == stored, Ct);
        Assert.Equal(b.User.Id, replacement.UserId);
        Assert.NotEqual(before.FamilyId, replacement.FamilyId);
        Assert.Null(replacement.RevokedAtUtc);
        Assert.Equal(0, trace.Purchases);
        Assert.False(await db.ConnectingPurchases.AnyAsync(Ct));
        Assert.False(await db.Payments.AnyAsync(Ct));
    }

    private sealed class Requests : DelegatingHandler
    {
        public List<string> Logouts { get; } = [];
        public int Purchases { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Post && request.RequestUri!.AbsolutePath == "/api/auth/logout")
            {
                var body = await request.Content!.ReadFromJsonAsync<LogoutRequest>(cancellationToken);
                Logouts.Add(RefreshTokenCrypto.Hash(body!.RefreshToken));
            }
            if (request.Method == HttpMethod.Post && request.RequestUri!.AbsolutePath == "/api/connecting-purchases")
            {
                Purchases++;
            }
            return await base.SendAsync(request, cancellationToken);
        }
    }

    private sealed class Storage(bool loginFirst) : ISessionStorage
    {
        public string? Token { get; set; }
        public bool Armed { get; set; }
        public Dictionary<Guid, string> Attempts { get; } = [];
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<T> RunExclusiveAsync<T>(Func<Task<T>> action) => action();
        public ValueTask<string?> GetRefreshTokenAsync() => ValueTask.FromResult(Token);
        public ValueTask SetRefreshTokenAsync(string refreshToken) => WriteAsync(refreshToken);
        public ValueTask ClearRefreshTokenAsync() => WriteAsync(null);
        public ValueTask ClearConnectingAttemptsAsync(Guid userId)
        {
            Attempts.Remove(userId);
            return ValueTask.CompletedTask;
        }

        private async ValueTask WriteAsync(string? token)
        {
            if (Armed && (token is not null) == loginFirst)
            {
                Entered.SetResult();
                await Release.Task;
            }
            Token = token;
        }
    }
}
