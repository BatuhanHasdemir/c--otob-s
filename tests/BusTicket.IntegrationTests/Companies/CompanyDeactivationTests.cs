using System.Net;
using System.Net.Http.Json;
using BusTicket.Application.Contracts.Companies;
using BusTicket.Infrastructure.Persistence;
using BusTicket.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.FleetTestHelpers;

namespace BusTicket.IntegrationTests.Companies;

/// <summary>Decision of phase 2: an inactive company is closed for its admins (trips follow in phases 3–4).</summary>
public sealed class CompanyDeactivationTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task Deactivating_a_company_closes_it_for_all_its_admins()
    {
        var platform = await PlatformAdminClientAsync(factory);
        var first = await FleetTestHelpers.CompanyAdminAsync(factory);
        var second = await FleetTestHelpers.CompanyAdminAsync(factory, first.CompanyId);
        var company = (await platform.GetFromJsonAsync<CompanyDto>($"/api/admin/companies/{first.CompanyId}", Ct))!;

        var deactivate = await platform.PutAsJsonAsync(
            $"/api/admin/companies/{company.Id}", new UpdateCompanyRequest(company.Name, false), Ct);
        Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);

        foreach (var session in new[] { first, second })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await session.Client.GetAsync("/api/company/bus-types", Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await PostRefreshAsync(factory.CreateClient(), session.Auth.RefreshToken)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await PostLoginAsync(factory.CreateClient(), session.User.Email, session.User.Password)).StatusCode);
        }

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.False(await db.RefreshTokens.AnyAsync(
                t => (t.UserId == first.User.Id || t.UserId == second.User.Id) && t.RevokedAtUtc == null, Ct));
        }

        var reactivate = await platform.PutAsJsonAsync(
            $"/api/admin/companies/{company.Id}", new UpdateCompanyRequest(company.Name, true), Ct);
        Assert.Equal(HttpStatusCode.OK, reactivate.StatusCode);
        await LoginAsync(factory.CreateClient(), first.User.Email, first.User.Password);
    }

    [Fact]
    public async Task Other_companies_are_not_affected()
    {
        var platform = await PlatformAdminClientAsync(factory);
        var closing = await FleetTestHelpers.CompanyAdminAsync(factory);
        var bystander = await FleetTestHelpers.CompanyAdminAsync(factory);
        var company = (await platform.GetFromJsonAsync<CompanyDto>($"/api/admin/companies/{closing.CompanyId}", Ct))!;

        await platform.PutAsJsonAsync($"/api/admin/companies/{company.Id}", new UpdateCompanyRequest(company.Name, false), Ct);

        Assert.Equal(HttpStatusCode.OK, (await bystander.Client.GetAsync("/api/company/bus-types", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PostRefreshAsync(factory.CreateClient(), bystander.Auth.RefreshToken)).StatusCode);
    }
}
