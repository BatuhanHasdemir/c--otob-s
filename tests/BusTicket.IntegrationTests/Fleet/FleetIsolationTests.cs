using System.Net;
using System.Net.Http.Json;
using BusTicket.Application.Contracts.Fleet;
using BusTicket.IntegrationTests.Infrastructure;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.FleetTestHelpers;

namespace BusTicket.IntegrationTests.Fleet;

/// <summary>
/// PLAN.md §3 / §11 "Yetki": company A's admin gets 404 (not 403) for company B's resources, so their
/// existence does not leak; a passenger gets 403 on company endpoints.
/// </summary>
public sealed class FleetIsolationTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task Another_companys_bus_type_is_404_for_every_operation()
    {
        var owner = await CompanyAdminAsync(factory);
        var intruder = await CompanyAdminAsync(factory);
        var busType = await CreateBusTypeAsync(owner.Client);
        var url = $"/api/company/bus-types/{busType.Id}";

        var get = await intruder.Client.GetAsync(url, Ct);
        var put = await intruder.Client.PutAsJsonAsync(url, new SaveBusTypeRequest("Ele Geçirildi", TwoPlusOne(1)), Ct);
        var delete = await intruder.Client.DeleteAsync(url, Ct);

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, put.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.Equal(busType.Name, (await owner.Client.GetFromJsonAsync<BusTypeDto>(url, Ct))!.Name);
    }

    [Fact]
    public async Task Another_companys_bus_is_404_for_every_operation()
    {
        var owner = await CompanyAdminAsync(factory);
        var intruder = await CompanyAdminAsync(factory);
        var bus = await CreateBusAsync(owner.Client, (await CreateBusTypeAsync(owner.Client)).Id);
        var intruderType = await CreateBusTypeAsync(intruder.Client);
        var url = $"/api/company/buses/{bus.Id}";

        var get = await intruder.Client.GetAsync(url, Ct);
        var put = await intruder.Client.PutAsJsonAsync(url, new UpdateBusRequest(NewPlate(), intruderType.Id, false), Ct);
        var delete = await intruder.Client.DeleteAsync(url, Ct);

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, put.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.True((await owner.Client.GetFromJsonAsync<BusDto>(url, Ct))!.IsActive);
    }

    [Fact]
    public async Task A_bus_cannot_use_another_companys_bus_type()
    {
        var owner = await CompanyAdminAsync(factory);
        var intruder = await CompanyAdminAsync(factory);
        var foreignType = await CreateBusTypeAsync(owner.Client);

        var response = await intruder.Client.PostAsJsonAsync("/api/company/buses", new CreateBusRequest(NewPlate(), foreignType.Id), Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Lists_contain_only_the_callers_company()
    {
        var first = await CompanyAdminAsync(factory);
        var second = await CompanyAdminAsync(factory);
        var firstType = await CreateBusTypeAsync(first.Client);
        await CreateBusAsync(first.Client, firstType.Id);
        await CreateBusAsync(second.Client, (await CreateBusTypeAsync(second.Client)).Id);

        var types = await first.Client.GetFromJsonAsync<List<BusTypeSummaryDto>>("/api/company/bus-types", Ct);
        var buses = await first.Client.GetFromJsonAsync<List<BusDto>>("/api/company/buses", Ct);

        Assert.Equal(firstType.Id, Assert.Single(types!).Id);
        Assert.Equal(firstType.Id, Assert.Single(buses!).BusTypeId);
    }

    [Theory]
    [InlineData("/api/company/bus-types")]
    [InlineData("/api/company/buses")]
    public async Task Passengers_are_forbidden_on_company_endpoints(string url)
    {
        var passenger = await RegisterAsync(factory.CreateClient());

        var response = await factory.CreateAuthenticatedClient(passenger.AccessToken).GetAsync(url, Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Company_id_in_a_crafted_token_must_match_the_users_company()
    {
        // A real admin's token re-signed with another company's id (as if the key had leaked)
        // still fails the database check of the CompanyAdmin policy.
        var owner = await CompanyAdminAsync(factory);
        var victimCompanyId = await CreateCompanyAsync(factory);
        var forged = CreateToken(factory, ClaimsFor(owner.User.Id, Application.Auth.Roles.CompanyAdmin, victimCompanyId));

        var response = await factory.CreateAuthenticatedClient(forged).GetAsync("/api/company/bus-types", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
