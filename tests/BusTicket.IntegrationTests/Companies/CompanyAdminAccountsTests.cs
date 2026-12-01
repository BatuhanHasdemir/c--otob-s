using System.Net;
using System.Net.Http.Json;
using BusTicket.Application.Auth;
using BusTicket.Application.Contracts.Companies;
using BusTicket.Infrastructure.Persistence;
using BusTicket.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.FleetTestHelpers;

namespace BusTicket.IntegrationTests.Companies;

/// <summary>PLAN.md §3: the platform admin creates and deactivates company admins.</summary>
public sealed class CompanyAdminAccountsTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    private const string InitialPassword = "initial-admin-password";

    [Fact]
    public async Task Created_admin_signs_in_with_the_company_in_the_token()
    {
        var platform = await PlatformAdminClientAsync(factory);
        var companyId = await CreateCompanyAsync(factory);
        var email = NewEmail("admin");

        var create = await platform.PostAsJsonAsync(
            $"/api/admin/companies/{companyId}/admins", new CreateCompanyAdminRequest(email, "Firma Yöneticisi", InitialPassword), Ct);

        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var admin = (await create.Content.ReadFromJsonAsync<CompanyAdminDto>(Ct))!;
        Assert.Equal(email, admin.Email);
        Assert.True(admin.IsActive);

        var auth = await LoginAsync(factory.CreateClient(), email, InitialPassword);
        Assert.Equal(Roles.CompanyAdmin, auth.User.Role);
        Assert.Equal(companyId, auth.User.CompanyId);
        Assert.Equal(companyId.ToString(), new JsonWebToken(auth.AccessToken).GetClaim(AuthClaims.CompanyId).Value);

        var companyEndpoint = await factory.CreateAuthenticatedClient(auth.AccessToken).GetAsync("/api/company/bus-types", Ct);
        Assert.Equal(HttpStatusCode.OK, companyEndpoint.StatusCode);
    }

    [Fact]
    public async Task Admin_list_contains_only_that_companys_admins()
    {
        var platform = await PlatformAdminClientAsync(factory);
        var ownAdmin = await CreateUserAsync(factory, Roles.CompanyAdmin);
        var otherAdmin = await CreateUserAsync(factory, Roles.CompanyAdmin);

        var admins = await platform.GetFromJsonAsync<List<CompanyAdminDto>>(
            $"/api/admin/companies/{ownAdmin.CompanyId}/admins", Ct);

        Assert.Equal(ownAdmin.Id, Assert.Single(admins!).Id);
        Assert.DoesNotContain(admins!, a => a.Id == otherAdmin.Id);
    }

    [Fact]
    public async Task Duplicate_email_is_409()
    {
        var platform = await PlatformAdminClientAsync(factory);
        var companyId = await CreateCompanyAsync(factory);
        var existing = await RegisterAsync(factory.CreateClient());

        var response = await platform.PostAsJsonAsync(
            $"/api/admin/companies/{companyId}/admins", new CreateCompanyAdminRequest(existing.User.Email, "Kopya", InitialPassword), Ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("email_already_registered", await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task Unknown_company_is_404_and_inactive_company_is_409()
    {
        var platform = await PlatformAdminClientAsync(factory);
        var inactiveCompanyId = await CreateCompanyAsync(factory, isActive: false);
        var request = new CreateCompanyAdminRequest(NewEmail("admin"), "Yönetici", InitialPassword);

        var unknown = await platform.PostAsJsonAsync($"/api/admin/companies/{Guid.NewGuid()}/admins", request, Ct);
        var inactive = await platform.PostAsJsonAsync($"/api/admin/companies/{inactiveCompanyId}/admins", request, Ct);

        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, inactive.StatusCode);
        Assert.Equal("company_inactive", await ReadErrorCodeAsync(inactive));
    }

    [Fact]
    public async Task Weak_initial_password_is_400()
    {
        var platform = await PlatformAdminClientAsync(factory);
        var companyId = await CreateCompanyAsync(factory);

        var response = await platform.PostAsJsonAsync(
            $"/api/admin/companies/{companyId}/admins", new CreateCompanyAdminRequest(NewEmail("admin"), "Yönetici", "short"), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Deactivated_admin_loses_access_immediately_and_can_be_reactivated()
    {
        var platform = await PlatformAdminClientAsync(factory);
        var session = await FleetTestHelpers.CompanyAdminAsync(factory);
        Assert.Equal(HttpStatusCode.OK, (await session.Client.GetAsync("/api/company/buses", Ct)).StatusCode);

        var deactivate = await platform.PostAsync(
            $"/api/admin/companies/{session.CompanyId}/admins/{session.User.Id}/deactivate", null, Ct);
        Assert.Equal(HttpStatusCode.NoContent, deactivate.StatusCode);

        // The still-unexpired access token no longer opens company endpoints...
        Assert.Equal(HttpStatusCode.Forbidden, (await session.Client.GetAsync("/api/company/buses", Ct)).StatusCode);
        // ...the session cannot be refreshed and a new sign-in is refused.
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostRefreshAsync(factory.CreateClient(), session.Auth.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostLoginAsync(factory.CreateClient(), session.User.Email, session.User.Password)).StatusCode);
        await AssertNoActiveRefreshTokensAsync(session.User.Id);

        var activate = await platform.PostAsync(
            $"/api/admin/companies/{session.CompanyId}/admins/{session.User.Id}/activate", null, Ct);
        Assert.Equal(HttpStatusCode.NoContent, activate.StatusCode);
        await LoginAsync(factory.CreateClient(), session.User.Email, session.User.Password);
    }

    [Fact]
    public async Task Admin_of_another_company_cannot_be_deactivated_through_the_wrong_company()
    {
        var platform = await PlatformAdminClientAsync(factory);
        var admin = await CreateUserAsync(factory, Roles.CompanyAdmin);
        var otherCompanyId = await CreateCompanyAsync(factory);

        var response = await platform.PostAsync($"/api/admin/companies/{otherCompanyId}/admins/{admin.Id}/deactivate", null, Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await LoginAsync(factory.CreateClient(), admin.Email, admin.Password);
    }

    private async Task AssertNoActiveRefreshTokensAsync(Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.RefreshTokens.AnyAsync(t => t.UserId == userId && t.RevokedAtUtc == null, Ct));
    }
}
