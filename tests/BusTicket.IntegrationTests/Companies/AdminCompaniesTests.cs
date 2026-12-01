using System.Net;
using System.Net.Http.Json;
using BusTicket.Application.Auth;
using BusTicket.Application.Contracts.Companies;
using BusTicket.IntegrationTests.Infrastructure;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.FleetTestHelpers;

namespace BusTicket.IntegrationTests.Companies;

public sealed class AdminCompaniesTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    private static string NewName() => $"Firma {Guid.NewGuid():N}";

    [Fact]
    public async Task Platform_admin_creates_lists_and_gets_a_company()
    {
        var admin = await PlatformAdminClientAsync(factory);
        var name = NewName();

        var create = await admin.PostAsJsonAsync("/api/admin/companies", new CreateCompanyRequest($"  {name}  "), Ct);

        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var company = (await create.Content.ReadFromJsonAsync<CompanyDto>(Ct))!;
        Assert.Equal(name, company.Name);
        Assert.True(company.IsActive);
        Assert.EndsWith($"/api/admin/companies/{company.Id}", create.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);

        var list = await admin.GetFromJsonAsync<List<CompanyDto>>("/api/admin/companies", Ct);
        Assert.Contains(list!, c => c.Id == company.Id);

        var fetched = await admin.GetFromJsonAsync<CompanyDto>($"/api/admin/companies/{company.Id}", Ct);
        Assert.Equal(company, fetched);
    }

    [Fact]
    public async Task Company_names_are_unique_ignoring_case_with_turkish_rules()
    {
        var admin = await PlatformAdminClientAsync(factory);
        var suffix = Guid.NewGuid().ToString("N")[..8];
        await admin.PostAsJsonAsync("/api/admin/companies", new CreateCompanyRequest($"istanbul seyahat {suffix}"), Ct);

        var duplicate = await admin.PostAsJsonAsync(
            "/api/admin/companies", new CreateCompanyRequest($"İSTANBUL SEYAHAT {suffix.ToUpperInvariant()}"), Ct);

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("company_name_taken", await ReadErrorCodeAsync(duplicate));
    }

    [Fact]
    public async Task Update_renames_and_deactivates()
    {
        var admin = await PlatformAdminClientAsync(factory);
        var company = (await (await admin.PostAsJsonAsync("/api/admin/companies", new CreateCompanyRequest(NewName()), Ct))
            .Content.ReadFromJsonAsync<CompanyDto>(Ct))!;
        var newName = NewName();

        var response = await admin.PutAsJsonAsync(
            $"/api/admin/companies/{company.Id}", new UpdateCompanyRequest(newName, false), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new CompanyDto(company.Id, newName, false), await response.Content.ReadFromJsonAsync<CompanyDto>(Ct));
    }

    [Fact]
    public async Task Update_without_IsActive_is_rejected_instead_of_deactivating()
    {
        var admin = await PlatformAdminClientAsync(factory);
        var company = (await (await admin.PostAsJsonAsync("/api/admin/companies", new CreateCompanyRequest(NewName()), Ct))
            .Content.ReadFromJsonAsync<CompanyDto>(Ct))!;

        var response = await admin.PutAsJsonAsync($"/api/admin/companies/{company.Id}", new { name = NewName() }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await admin.GetFromJsonAsync<CompanyDto>($"/api/admin/companies/{company.Id}", Ct))!.IsActive);
    }

    [Fact]
    public async Task Unknown_company_is_404()
    {
        var admin = await PlatformAdminClientAsync(factory);

        var get = await admin.GetAsync($"/api/admin/companies/{Guid.NewGuid()}", Ct);
        var put = await admin.PutAsJsonAsync($"/api/admin/companies/{Guid.NewGuid()}", new UpdateCompanyRequest(NewName(), true), Ct);

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, put.StatusCode);
    }

    [Fact]
    public async Task Only_platform_admins_can_manage_companies()
    {
        var passenger = await RegisterAsync(factory.CreateClient());
        var companyAdmin = await FleetTestHelpers.CompanyAdminAsync(factory);

        var asPassenger = await factory.CreateAuthenticatedClient(passenger.AccessToken).GetAsync("/api/admin/companies", Ct);
        var asCompanyAdmin = await companyAdmin.Client.PostAsJsonAsync("/api/admin/companies", new CreateCompanyRequest(NewName()), Ct);
        var anonymous = await factory.CreateClient().GetAsync("/api/admin/companies", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, asPassenger.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, asCompanyAdmin.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    [Fact]
    public async Task Concurrent_creation_with_the_same_name_creates_one_company_and_never_500()
    {
        var admin = await PlatformAdminClientAsync(factory);
        var name = NewName();

        var responses = await Task.WhenAll(Enumerable.Range(0, 10)
            .Select(_ => admin.PostAsJsonAsync("/api/admin/companies", new CreateCompanyRequest(name), Ct)));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.Created),
            r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
    }

    [Fact]
    public async Task Company_admin_endpoints_are_forbidden_for_platform_admins() =>
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await (await PlatformAdminClientAsync(factory)).GetAsync("/api/company/bus-types", Ct)).StatusCode);

    [Fact]
    public async Task Role_constant_matches_seeded_platform_admin() =>
        Assert.Equal(
            Roles.PlatformAdmin,
            (await LoginAsync(factory.CreateClient(), BusTicketApiFactory.PlatformAdminEmail, BusTicketApiFactory.PlatformAdminPassword)).User.Role);
}
