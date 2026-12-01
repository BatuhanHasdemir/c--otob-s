using System.Net;
using System.Net.Http.Json;
using BusTicket.Application.Auth;
using BusTicket.Application.Contracts.Auth;
using BusTicket.Infrastructure.Persistence;
using BusTicket.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;

namespace BusTicket.IntegrationTests.Auth;

public sealed class RefreshTokenTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task Refresh_rotates_the_token_within_the_same_family()
    {
        var first = await RegisterAsync(factory.CreateClient());

        var response = await PostRefreshAsync(factory.CreateClient(), first.RefreshToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var second = (await response.Content.ReadFromJsonAsync<AuthResponse>(Ct))!;
        Assert.NotEqual(first.RefreshToken, second.RefreshToken);
        Assert.NotEqual(first.AccessToken, second.AccessToken);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var old = await db.RefreshTokens.SingleAsync(t => t.TokenHash == RefreshTokenCrypto.Hash(first.RefreshToken), Ct);
        var current = await db.RefreshTokens.SingleAsync(t => t.TokenHash == RefreshTokenCrypto.Hash(second.RefreshToken), Ct);
        Assert.NotNull(old.RevokedAtUtc);
        Assert.Equal(current.Id, old.ReplacedByTokenId);
        Assert.Equal(old.FamilyId, current.FamilyId);
        Assert.Null(current.RevokedAtUtc);
    }

    [Fact]
    public async Task Only_the_hash_of_a_refresh_token_is_stored()
    {
        var auth = await RegisterAsync(factory.CreateClient());

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.RefreshTokens.AnyAsync(t => t.TokenHash == auth.RefreshToken, Ct));
        Assert.True(await db.RefreshTokens.AnyAsync(t => t.TokenHash == RefreshTokenCrypto.Hash(auth.RefreshToken), Ct));
    }

    [Fact]
    public async Task Reusing_a_rotated_token_revokes_the_whole_family()
    {
        var email = NewEmail();
        var first = await RegisterAsync(factory.CreateClient(), email);
        var otherSession = await LoginAsync(factory.CreateClient(), email, DefaultPassword);
        var second = (await (await PostRefreshAsync(factory.CreateClient(), first.RefreshToken))
            .Content.ReadFromJsonAsync<AuthResponse>(Ct))!;

        // The old token is presented again (e.g. stolen and replayed).
        var replay = await PostRefreshAsync(factory.CreateClient(), first.RefreshToken);

        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        Assert.Equal("invalid_refresh_token", await ReadErrorCodeAsync(replay));

        // The legitimate successor is now dead as well...
        var successor = await PostRefreshAsync(factory.CreateClient(), second.RefreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, successor.StatusCode);

        // ...but a separate login (different family) is untouched.
        var unrelated = await PostRefreshAsync(factory.CreateClient(), otherSession.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, unrelated.StatusCode);
    }

    [Fact]
    public async Task Logout_revokes_the_family()
    {
        var auth = await RegisterAsync(factory.CreateClient());

        var logout = await factory.CreateClient().PostAsJsonAsync("/api/auth/logout", new LogoutRequest(auth.RefreshToken), Ct);
        var refresh = await PostRefreshAsync(factory.CreateClient(), auth.RefreshToken);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    [Fact]
    public async Task Logout_with_unknown_token_is_a_no_op()
    {
        var (unknown, _) = RefreshTokenCrypto.Generate();

        var logout = await factory.CreateClient().PostAsJsonAsync("/api/auth/logout", new LogoutRequest(unknown), Ct);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
    }

    [Fact]
    public async Task Unknown_token_is_rejected()
    {
        var (unknown, _) = RefreshTokenCrypto.Generate();

        var response = await PostRefreshAsync(factory.CreateClient(), unknown);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("invalid_refresh_token", await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task Expired_token_is_rejected()
    {
        var auth = await RegisterAsync(factory.CreateClient());

        factory.Clock.Advance(TimeSpan.FromDays(14) + TimeSpan.FromMinutes(1));
        try
        {
            var response = await PostRefreshAsync(factory.CreateClient(), auth.RefreshToken);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
        finally
        {
            factory.Clock.Reset();
        }
    }

    [Fact]
    public async Task Deactivated_user_cannot_refresh()
    {
        var user = await CreateUserAsync(factory, Roles.CompanyAdmin, companyId: Guid.NewGuid());
        var auth = await LoginAsync(factory.CreateClient(), user.Email, user.Password);

        await SetActiveAsync(factory, user.Id, isActive: false);
        var response = await PostRefreshAsync(factory.CreateClient(), auth.RefreshToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    /// <summary>
    /// Deterministic proof that RevokedAtUtc works as a concurrency token: two contexts load the same
    /// active token and both rotate it; only the first save may succeed.
    /// </summary>
    [Fact]
    public async Task Concurrent_rotation_of_the_same_token_lets_only_one_win()
    {
        var auth = await RegisterAsync(factory.CreateClient());
        var hash = RefreshTokenCrypto.Hash(auth.RefreshToken);
        var now = DateTime.UtcNow;

        await using var scopeA = factory.Services.CreateAsyncScope();
        await using var scopeB = factory.Services.CreateAsyncScope();
        var dbA = scopeA.ServiceProvider.GetRequiredService<AppDbContext>();
        var dbB = scopeB.ServiceProvider.GetRequiredService<AppDbContext>();
        var tokenA = await dbA.RefreshTokens.SingleAsync(t => t.TokenHash == hash, Ct);
        var tokenB = await dbB.RefreshTokens.SingleAsync(t => t.TokenHash == hash, Ct);

        dbA.RefreshTokens.Add(tokenA.Rotate(RefreshTokenCrypto.Generate().Hash, now, TimeSpan.FromDays(1), null));
        await dbA.SaveChangesAsync(Ct);

        dbB.RefreshTokens.Add(tokenB.Rotate(RefreshTokenCrypto.Generate().Hash, now, TimeSpan.FromDays(1), null));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => dbB.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task Parallel_refreshes_with_one_token_succeed_at_most_once_and_never_500()
    {
        var auth = await RegisterAsync(factory.CreateClient());

        var responses = await Task.WhenAll(Enumerable.Range(0, 10)
            .Select(_ => PostRefreshAsync(factory.CreateClient(), auth.RefreshToken)));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.OK),
            r => Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode));
    }
}
