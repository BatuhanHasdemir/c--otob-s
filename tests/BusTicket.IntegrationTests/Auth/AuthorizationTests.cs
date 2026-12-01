using System.Net;
using System.Net.Http.Json;
using BusTicket.Application.Auth;
using BusTicket.IntegrationTests.Infrastructure;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;

namespace BusTicket.IntegrationTests.Auth;

/// <summary>PLAN.md §3 / §11 "Yetki": role mismatch is 403, missing or invalid token is 401.</summary>
public sealed class AuthorizationTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Theory]
    [InlineData(Roles.Passenger, "/test/auth/passenger", HttpStatusCode.OK)]
    [InlineData(Roles.Passenger, "/test/auth/company", HttpStatusCode.Forbidden)]
    [InlineData(Roles.Passenger, "/test/auth/platform", HttpStatusCode.Forbidden)]
    [InlineData(Roles.CompanyAdmin, "/test/auth/company", HttpStatusCode.OK)]
    [InlineData(Roles.CompanyAdmin, "/test/auth/passenger", HttpStatusCode.Forbidden)]
    [InlineData(Roles.CompanyAdmin, "/test/auth/platform", HttpStatusCode.Forbidden)]
    [InlineData(Roles.PlatformAdmin, "/test/auth/platform", HttpStatusCode.OK)]
    [InlineData(Roles.PlatformAdmin, "/test/auth/company", HttpStatusCode.Forbidden)]
    [InlineData(Roles.PlatformAdmin, "/test/auth/passenger", HttpStatusCode.Forbidden)]
    public async Task Policies_allow_only_their_role(string role, string url, HttpStatusCode expected)
    {
        var client = await SignInAsync(role, role == Roles.CompanyAdmin ? Guid.NewGuid() : null);

        var response = await client.GetAsync(url, Ct);

        Assert.Equal(expected, response.StatusCode);
        if (expected == HttpStatusCode.Forbidden)
        {
            Assert.Equal("forbidden", await ReadErrorCodeAsync(response));
        }
    }

    [Theory]
    [InlineData("/test/auth/default")]
    [InlineData("/test/auth/passenger")]
    [InlineData("/test/auth/company")]
    [InlineData("/test/auth/platform")]
    public async Task Anonymous_requests_get_401_problem_details(string url)
    {
        var response = await factory.CreateClient().GetAsync(url, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("unauthorized", await ReadErrorCodeAsync(response));
        Assert.Contains(response.Headers.WwwAuthenticate, h => h.Scheme == "Bearer");
    }

    [Fact]
    public async Task Endpoint_without_attributes_requires_sign_in_but_no_role()
    {
        var client = await SignInAsync(Roles.Passenger);

        var response = await client.GetAsync("/test/auth/default", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Current_user_comes_from_the_token()
    {
        var companyId = Guid.NewGuid();
        var user = await CreateUserAsync(factory, Roles.CompanyAdmin, companyId);
        var auth = await LoginAsync(factory.CreateClient(), user.Email, user.Password);

        var view = await factory.CreateAuthenticatedClient(auth.AccessToken)
            .GetFromJsonAsync<CurrentUserView>("/test/auth/company", Ct);

        Assert.NotNull(view);
        Assert.True(view.IsAuthenticated);
        Assert.Equal(user.Id, view.UserId);
        Assert.Equal(Roles.CompanyAdmin, view.Role);
        Assert.Equal(companyId, view.CompanyId);
        Assert.Equal(companyId, auth.User.CompanyId);
    }

    [Fact]
    public async Task Company_admin_token_without_company_claim_is_forbidden()
    {
        var token = CreateToken(factory, ClaimsFor(Guid.NewGuid(), Roles.CompanyAdmin, companyId: null));

        var response = await factory.CreateAuthenticatedClient(token).GetAsync("/test/auth/company", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Token_signed_with_another_key_is_rejected()
    {
        var token = CreateToken(
            factory, ClaimsFor(Guid.NewGuid(), Roles.PlatformAdmin), signingKey: "attacker-controlled-key-0123456789abcdef");

        var response = await factory.CreateAuthenticatedClient(token).GetAsync("/test/auth/platform", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Expired_token_is_rejected()
    {
        var token = CreateToken(factory, ClaimsFor(Guid.NewGuid(), Roles.Passenger), expiresUtc: DateTime.UtcNow.AddMinutes(-5));

        var response = await factory.CreateAuthenticatedClient(token).GetAsync("/test/auth/passenger", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Token_from_another_issuer_is_rejected()
    {
        var token = CreateToken(factory, ClaimsFor(Guid.NewGuid(), Roles.Passenger), issuer: "someone-else");

        var response = await factory.CreateAuthenticatedClient(token).GetAsync("/test/auth/passenger", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Malformed_token_is_rejected()
    {
        var response = await factory.CreateAuthenticatedClient("not.a.jwt").GetAsync("/test/auth/default", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<HttpClient> SignInAsync(string role, Guid? companyId = null)
    {
        var user = await CreateUserAsync(factory, role, companyId);
        var auth = await LoginAsync(factory.CreateClient(), user.Email, user.Password);
        return factory.CreateAuthenticatedClient(auth.AccessToken);
    }
}
