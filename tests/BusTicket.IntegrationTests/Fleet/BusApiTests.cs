using System.Net;
using System.Net.Http.Json;
using BusTicket.Application.Contracts.Fleet;
using BusTicket.IntegrationTests.Infrastructure;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.FleetTestHelpers;

namespace BusTicket.IntegrationTests.Fleet;

public sealed class BusApiTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task Create_normalizes_the_plate_and_returns_it_formatted()
    {
        var admin = await CompanyAdminAsync(factory);
        var busType = await CreateBusTypeAsync(admin.Client, seats: TwoPlusOne(13));
        var plate = NewPlate();

        var bus = await CreateBusAsync(admin.Client, busType.Id, plate.ToLowerInvariant().Replace(' ', '-'));

        Assert.Equal(plate, bus.PlateNumber);
        Assert.Equal(busType.Id, bus.BusTypeId);
        Assert.Equal(busType.Name, bus.BusTypeName);
        Assert.Equal(39, bus.SeatCount);
        Assert.True(bus.IsActive);
        Assert.Equal(bus, await admin.Client.GetFromJsonAsync<BusDto>($"/api/company/buses/{bus.Id}", Ct));
    }

    [Fact]
    public async Task Invalid_plate_is_422()
    {
        var admin = await CompanyAdminAsync(factory);
        var busType = await CreateBusTypeAsync(admin.Client);

        var response = await admin.Client.PostAsJsonAsync("/api/company/buses", new CreateBusRequest("99 ABC 123", busType.Id), Ct);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("invalid_plate_number", await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task Plates_are_unique_across_all_companies()
    {
        var first = await CompanyAdminAsync(factory);
        var second = await CompanyAdminAsync(factory);
        var plate = NewPlate();
        await CreateBusAsync(first.Client, (await CreateBusTypeAsync(first.Client)).Id, plate);

        var sameCompany = await first.Client.PostAsJsonAsync(
            "/api/company/buses", new CreateBusRequest(plate.Replace(" ", string.Empty), (await CreateBusTypeAsync(first.Client)).Id), Ct);
        var otherCompany = await second.Client.PostAsJsonAsync(
            "/api/company/buses", new CreateBusRequest(plate, (await CreateBusTypeAsync(second.Client)).Id), Ct);

        Assert.Equal(HttpStatusCode.Conflict, sameCompany.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, otherCompany.StatusCode);
        Assert.Equal("plate_number_taken", await ReadErrorCodeAsync(otherCompany));
    }

    [Fact]
    public async Task Update_changes_plate_type_and_activity()
    {
        var admin = await CompanyAdminAsync(factory);
        var bus = await CreateBusAsync(admin.Client, (await CreateBusTypeAsync(admin.Client)).Id);
        var otherType = await CreateBusTypeAsync(admin.Client, seats: TwoPlusTwo(11));
        var newPlate = NewPlate();

        var response = await admin.Client.PutAsJsonAsync(
            $"/api/company/buses/{bus.Id}", new UpdateBusRequest(newPlate, otherType.Id, false), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = (await response.Content.ReadFromJsonAsync<BusDto>(Ct))!;
        Assert.Equal(new BusDto(bus.Id, newPlate, otherType.Id, otherType.Name, 44, false), updated);
    }

    [Fact]
    public async Task Update_keeping_its_own_plate_is_not_a_conflict()
    {
        var admin = await CompanyAdminAsync(factory);
        var busType = await CreateBusTypeAsync(admin.Client);
        var bus = await CreateBusAsync(admin.Client, busType.Id);

        var response = await admin.Client.PutAsJsonAsync(
            $"/api/company/buses/{bus.Id}", new UpdateBusRequest(bus.PlateNumber, busType.Id, true), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Update_without_IsActive_is_400()
    {
        var admin = await CompanyAdminAsync(factory);
        var busType = await CreateBusTypeAsync(admin.Client);
        var bus = await CreateBusAsync(admin.Client, busType.Id);

        var response = await admin.Client.PutAsJsonAsync(
            $"/api/company/buses/{bus.Id}", new { plateNumber = bus.PlateNumber, busTypeId = busType.Id }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Delete_removes_the_bus()
    {
        var admin = await CompanyAdminAsync(factory);
        var bus = await CreateBusAsync(admin.Client, (await CreateBusTypeAsync(admin.Client)).Id);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.Client.DeleteAsync($"/api/company/buses/{bus.Id}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.Client.GetAsync($"/api/company/buses/{bus.Id}", Ct)).StatusCode);
    }
}
