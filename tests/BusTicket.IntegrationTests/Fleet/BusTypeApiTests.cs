using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BusTicket.Application.Contracts.Fleet;
using BusTicket.IntegrationTests.Infrastructure;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.FleetTestHelpers;

namespace BusTicket.IntegrationTests.Fleet;

public sealed class BusTypeApiTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task Create_stores_the_layout_and_get_returns_it()
    {
        var admin = await CompanyAdminAsync(factory);
        var layout = TwoPlusOne(13);

        var created = await CreateBusTypeAsync(admin.Client, "Travego 2+1", layout);
        var fetched = await admin.Client.GetFromJsonAsync<BusTypeDto>($"/api/company/bus-types/{created.Id}", Ct);

        Assert.Equal("Travego 2+1", fetched!.Name);
        Assert.Equal(39, fetched.Seats.Count);
        Assert.Equal(layout.OrderBy(s => s.Row).ThenBy(s => s.Column), fetched.Seats);
    }

    [Fact]
    public async Task Invalid_layout_is_422_with_every_problem_listed()
    {
        var admin = await CompanyAdminAsync(factory);
        var seats = new List<SeatDto> { new(1, 1, 1, 2), new(2, 1, 3, null), new(3, 1, 3, null) };

        var response = await admin.Client.PostAsJsonAsync("/api/company/bus-types", new SaveBusTypeRequest("Bozuk", seats), Ct);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("invalid_seat_layout", await ReadErrorCodeAsync(response));
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        Assert.True(body.RootElement.GetProperty("errors").GetArrayLength() >= 2);
    }

    [Theory]
    [InlineData("""{ "name": "Boş", "seats": [] }""")]
    [InlineData("""{ "seats": [ { "seatNumber": 1, "row": 1, "column": 1 } ] }""")]
    [InlineData("""{ "name": "Sınır", "seats": [ { "seatNumber": 1, "row": 99, "column": 1 } ] }""")]
    public async Task Malformed_request_is_400(string json)
    {
        var admin = await CompanyAdminAsync(factory);

        var response = await admin.Client.PostAsync(
            "/api/company/bus-types", new StringContent(json, System.Text.Encoding.UTF8, "application/json"), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_failed", await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task Names_are_unique_within_a_company_only()
    {
        var first = await CompanyAdminAsync(factory);
        var second = await CompanyAdminAsync(factory);
        await CreateBusTypeAsync(first.Client, "Neoplan 2+2", TwoPlusTwo(2));

        var duplicate = await first.Client.PostAsJsonAsync(
            "/api/company/bus-types", new SaveBusTypeRequest("NEOPLAN 2+2", TwoPlusTwo(2)), Ct);
        var otherCompany = await second.Client.PostAsJsonAsync(
            "/api/company/bus-types", new SaveBusTypeRequest("Neoplan 2+2", TwoPlusTwo(2)), Ct);

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("bus_type_name_taken", await ReadErrorCodeAsync(duplicate));
        Assert.Equal(HttpStatusCode.Created, otherCompany.StatusCode);
    }

    [Fact]
    public async Task Update_replaces_the_layout_even_when_seats_swap_places()
    {
        var admin = await CompanyAdminAsync(factory);
        var busType = await CreateBusTypeAsync(admin.Client, seats: [new(1, 1, 1, null), new(2, 1, 3, null)]);

        // Seat 1 and seat 2 trade positions: the unique (row, column) index must not trip mid-update.
        var swapped = new List<SeatDto> { new(1, 1, 3, null), new(2, 1, 1, null), new(3, 2, 1, null) };
        var response = await admin.Client.PutAsJsonAsync(
            $"/api/company/bus-types/{busType.Id}", new SaveBusTypeRequest("Yeni Düzen", swapped), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var fetched = await admin.Client.GetFromJsonAsync<BusTypeDto>($"/api/company/bus-types/{busType.Id}", Ct);
        Assert.Equal("Yeni Düzen", fetched!.Name);
        Assert.Equal(swapped.OrderBy(s => s.Row).ThenBy(s => s.Column), fetched.Seats);
    }

    [Fact]
    public async Task List_reports_seat_and_bus_counts()
    {
        var admin = await CompanyAdminAsync(factory);
        var busType = await CreateBusTypeAsync(admin.Client, seats: TwoPlusTwo(10));
        await CreateBusAsync(admin.Client, busType.Id);
        await CreateBusAsync(admin.Client, busType.Id);

        var list = await admin.Client.GetFromJsonAsync<List<BusTypeSummaryDto>>("/api/company/bus-types", Ct);

        var summary = Assert.Single(list!);
        Assert.Equal(new BusTypeSummaryDto(busType.Id, busType.Name, 40, 2), summary);
    }

    [Fact]
    public async Task Unused_bus_type_can_be_deleted()
    {
        var admin = await CompanyAdminAsync(factory);
        var busType = await CreateBusTypeAsync(admin.Client);

        var delete = await admin.Client.DeleteAsync($"/api/company/bus-types/{busType.Id}", Ct);

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.Client.GetAsync($"/api/company/bus-types/{busType.Id}", Ct)).StatusCode);
    }

    [Fact]
    public async Task Bus_type_used_by_a_bus_cannot_be_deleted()
    {
        var admin = await CompanyAdminAsync(factory);
        var busType = await CreateBusTypeAsync(admin.Client);
        await CreateBusAsync(admin.Client, busType.Id);

        var delete = await admin.Client.DeleteAsync($"/api/company/bus-types/{busType.Id}", Ct);

        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
        Assert.Equal("bus_type_in_use", await ReadErrorCodeAsync(delete));
    }
}
