using System.Net;
using System.Net.Http.Json;
using BusTicket.Application.Auth;
using BusTicket.Application.Contracts.Auth;
using BusTicket.Infrastructure.Identity;
using BusTicket.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;

namespace BusTicket.IntegrationTests.Auth;

public sealed class RegistrationTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task Register_creates_a_passenger_and_returns_tokens()
    {
        var email = NewEmail();

        var auth = await RegisterAsync(factory.CreateClient(), email);

        Assert.Equal(email, auth.User.Email);
        Assert.Equal(Roles.Passenger, auth.User.Role);
        Assert.Null(auth.User.CompanyId);
        Assert.Equal(RefreshTokenCrypto.TokenLength, auth.RefreshToken.Length);
        Assert.InRange(auth.RefreshTokenExpiresAtUtc, DateTime.UtcNow.AddDays(14).AddMinutes(-1), DateTime.UtcNow.AddDays(14).AddMinutes(1));
    }

    [Fact]
    public async Task Access_token_carries_the_planned_claims()
    {
        var auth = await RegisterAsync(factory.CreateClient());
        var jwt = factory.Services.GetRequiredService<IOptions<JwtOptions>>().Value;

        var token = new JsonWebToken(auth.AccessToken);

        Assert.Equal("HS256", token.Alg);
        Assert.Equal(jwt.Issuer, token.Issuer);
        Assert.Equal(jwt.Audience, Assert.Single(token.Audiences));
        Assert.Equal(auth.User.Id.ToString(), token.Subject);
        Assert.Equal(auth.User.Email, token.GetClaim(AuthClaims.Email).Value);
        Assert.Equal(Roles.Passenger, token.GetClaim(AuthClaims.Role).Value);
        Assert.False(string.IsNullOrEmpty(token.Id));
        Assert.False(token.TryGetClaim(AuthClaims.CompanyId, out _));
        Assert.InRange(token.ValidTo - token.ValidFrom, TimeSpan.FromMinutes(15) - TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(15));
    }

    [Fact]
    public async Task Register_ignores_a_requested_role()
    {
        var response = await factory.CreateClient().PostAsJsonAsync(
            "/api/auth/register",
            new { email = NewEmail(), password = DefaultPassword, fullName = "Sneaky", role = Roles.PlatformAdmin },
            Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(Ct);
        Assert.Equal(Roles.Passenger, auth!.User.Role);
    }

    [Fact]
    public async Task Register_with_existing_email_returns_409()
    {
        var email = NewEmail();
        await RegisterAsync(factory.CreateClient(), email);

        var response = await factory.CreateClient().PostAsJsonAsync(
            "/api/auth/register", new RegisterRequest(email.ToUpperInvariant(), DefaultPassword, "Again"), Ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("email_already_registered", await ReadErrorCodeAsync(response));
    }

    [Theory]
    [InlineData("not-an-email", DefaultPassword, "Valid Name")]
    [InlineData("short@busticket.test", "123456789", "Valid Name")]
    [InlineData("name@busticket.test", DefaultPassword, "A")]
    [InlineData("", DefaultPassword, "Valid Name")]
    public async Task Register_with_invalid_input_returns_400(string email, string password, string fullName)
    {
        var response = await factory.CreateClient().PostAsJsonAsync(
            "/api/auth/register", new RegisterRequest(email, password, fullName), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_failed", await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task Concurrent_registrations_with_same_email_create_exactly_one_account()
    {
        var email = NewEmail("race");
        const int attempts = 10;

        var responses = await Task.WhenAll(Enumerable.Range(0, attempts).Select(_ =>
            factory.CreateClient().PostAsJsonAsync(
                "/api/auth/register", new RegisterRequest(email, DefaultPassword, "Racer"), Ct)));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(attempts - 1, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.DoesNotContain(responses, r => (int)r.StatusCode >= 500);
    }

    [Fact]
    public async Task Auth_responses_are_not_cacheable()
    {
        var response = await factory.CreateClient().PostAsJsonAsync(
            "/api/auth/register", new RegisterRequest(NewEmail(), DefaultPassword, "Cache Test"), Ct);

        Assert.True(response.Headers.CacheControl?.NoStore);
    }
}
