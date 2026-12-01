using System.Net;
using System.Net.Http.Json;
using BusTicket.Application.Contracts.Auth;
using BusTicket.IntegrationTests.Infrastructure;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;

namespace BusTicket.IntegrationTests.Auth;

public sealed class ChangePasswordTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    private const string NewPassword = "a-brand-new-password";

    [Fact]
    public async Task Change_password_revokes_all_sessions_and_starts_a_new_one()
    {
        var email = NewEmail();
        var sessionA = await RegisterAsync(factory.CreateClient(), email);
        var sessionB = await LoginAsync(factory.CreateClient(), email, DefaultPassword);

        var response = await factory.CreateAuthenticatedClient(sessionA.AccessToken).PostAsJsonAsync(
            "/api/auth/change-password", new ChangePasswordRequest(DefaultPassword, NewPassword), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var fresh = (await response.Content.ReadFromJsonAsync<AuthResponse>(Ct))!;

        // Every earlier refresh token is dead; the one returned now works.
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostRefreshAsync(factory.CreateClient(), sessionA.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostRefreshAsync(factory.CreateClient(), sessionB.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PostRefreshAsync(factory.CreateClient(), fresh.RefreshToken)).StatusCode);

        // Only the new password signs in.
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostLoginAsync(factory.CreateClient(), email, DefaultPassword)).StatusCode);
        await LoginAsync(factory.CreateClient(), email, NewPassword);
    }

    [Fact]
    public async Task Wrong_current_password_returns_400()
    {
        var auth = await RegisterAsync(factory.CreateClient());

        var response = await factory.CreateAuthenticatedClient(auth.AccessToken).PostAsJsonAsync(
            "/api/auth/change-password", new ChangePasswordRequest("not-my-password", NewPassword), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("current_password_incorrect", await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task Too_short_new_password_returns_400()
    {
        var auth = await RegisterAsync(factory.CreateClient());

        var response = await factory.CreateAuthenticatedClient(auth.AccessToken).PostAsJsonAsync(
            "/api/auth/change-password", new ChangePasswordRequest(DefaultPassword, "short"), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_failed", await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task Change_password_requires_authentication()
    {
        var response = await factory.CreateClient().PostAsJsonAsync(
            "/api/auth/change-password", new ChangePasswordRequest(DefaultPassword, NewPassword), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("unauthorized", await ReadErrorCodeAsync(response));
    }
}
