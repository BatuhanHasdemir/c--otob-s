using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BusTicket.Application.Contracts.Common;
using BusTicket.Application.Contracts.Fleet;
using BusTicket.Application.Contracts.Trips;
using BusTicket.Domain.Common;
using BusTicket.IntegrationTests.Infrastructure;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.FleetTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.TripTestHelpers;

namespace BusTicket.IntegrationTests.Trips;

public sealed class CompanyTripTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task Single_trip_is_created_with_a_seat_snapshot_of_the_template()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client, TwoPlusOne(3));
        var date = InDays(10);

        var response = await PostTripAsync(admin.Client, TripRequest(fleet.Bus.Id, date, "10:00", 34, 6, 330, 750.50m));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var trip = await ReadAsync<CompanyTripDto>(response);
        Assert.EndsWith($"/api/company/trips/{trip.Id}", response.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(TurkeyTime.ToUtc(date, new TimeOnly(10, 0)), trip.DepartureUtc);
        Assert.Equal(trip.DepartureUtc.AddMinutes(330), trip.ArrivalUtc);
        Assert.Equal(("İstanbul", "Ankara"), (trip.OriginCityName, trip.DestinationCityName));
        Assert.Equal(750.50m, trip.Price);
        Assert.Equal(TripStatusDto.Scheduled, trip.Status);
        Assert.Equal((9, 0), (trip.TotalSeatCount, trip.TakenSeatCount));
        Assert.Equal(fleet.Bus.PlateNumber, trip.BusPlateNumber);

        var stored = Assert.Single(await LoadTripsOfBusAsync(factory, fleet.Bus.Id));
        Assert.Equal(
            fleet.BusType.Seats.Select(s => (s.SeatNumber, s.Row, s.Column, s.AdjacentSeatNumber)).OrderBy(s => s.SeatNumber),
            stored.Seats.Select(s => (s.SeatNumber, s.Row, s.Column, s.AdjacentSeatNumber)).OrderBy(s => s.SeatNumber));
    }

    [Fact]
    public async Task Bulk_creates_one_trip_per_selected_weekday_each_with_all_template_seats()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client, TwoPlusTwo(5));
        var (from, to) = (InDays(10), InDays(37));
        DayOfWeek[] days = [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday];
        var expectedDates = Enumerable.Range(0, to.DayNumber - from.DayNumber + 1)
            .Select(from.AddDays)
            .Where(d => days.Contains(d.DayOfWeek))
            .ToList();

        var response = await PostBulkAsync(admin.Client, BulkRequest(fleet.Bus.Id, from, to, days));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var result = await ReadAsync<BulkCreateTripsResultDto>(response);
        Assert.Equal(expectedDates.Count, result.CreatedCount);
        Assert.Equal(expectedDates, result.Trips.Select(t => TurkeyTime.ToLocalDate(t.DepartureUtc)));
        Assert.All(result.Trips, t => Assert.Equal(20, t.TotalSeatCount));

        var stored = await LoadTripsOfBusAsync(factory, fleet.Bus.Id);
        Assert.Equal(expectedDates.Count * 20, stored.Sum(t => t.Seats.Count));
    }

    [Fact]
    public async Task A_conflict_on_any_date_creates_no_trip_and_names_the_date()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client);
        var clash = InDays(12);
        await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, clash, "09:00", durationMinutes: 120));

        var response = await PostBulkAsync(
            admin.Client, BulkRequest(fleet.Bus.Id, InDays(10), InDays(16), Enum.GetValues<DayOfWeek>(), "10:00", 300));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        Assert.Equal("bus_schedule_conflict", body.RootElement.GetProperty("code").GetString());
        Assert.Equal(
            [clash.ToString("yyyy-MM-dd")],
            body.RootElement.GetProperty("conflictingDates").EnumerateArray().Select(e => e.GetString()));
        Assert.Single(await LoadTripsOfBusAsync(factory, fleet.Bus.Id));
    }

    [Fact]
    public async Task Trips_of_one_request_overlapping_each_other_are_a_conflict()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client);

        var response = await PostBulkAsync(
            admin.Client, BulkRequest(fleet.Bus.Id, InDays(10), InDays(12), Enum.GetValues<DayOfWeek>(), "10:00", 25 * 60));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Empty(await LoadTripsOfBusAsync(factory, fleet.Bus.Id));
    }

    [Fact]
    public async Task Back_to_back_trips_on_one_bus_are_allowed()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client);
        var date = InDays(11);

        await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, date, "08:00", 34, 6, 120));
        var second = await PostTripAsync(admin.Client, TripRequest(fleet.Bus.Id, date, "10:00", 6, 34, 120));

        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
    }

    [Theory]
    [InlineData(-1, "10:00", 34, 6, "750", "departure_in_past")]
    [InlineData(5, "10:00", 34, 34, "750", "same_origin_and_destination")]
    [InlineData(5, "10:00", 34, 6, "10.005", "invalid_price")]
    public async Task Business_rule_violations_are_422(int dayOffset, string time, int origin, int destination, string price, string code)
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client);

        var response = await PostTripAsync(admin.Client, TripRequest(
            fleet.Bus.Id, InDays(dayOffset), time, origin, destination, 120,
            decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture)));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(code, await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task Bulk_limits_are_enforced()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client);

        var tooLong = await PostBulkAsync(admin.Client, BulkRequest(fleet.Bus.Id, InDays(5), InDays(5 + 91), [DayOfWeek.Monday]));
        var noMatch = await PostBulkAsync(admin.Client, BulkRequest(fleet.Bus.Id, InDays(5), InDays(5), [InDays(6).DayOfWeek]));

        Assert.Equal("date_range_too_long", await ReadErrorCodeAsync(tooLong));
        Assert.Equal("no_trips_in_range", await ReadErrorCodeAsync(noMatch));
    }

    [Theory]
    [InlineData("""{ "originCityId": 34, "destinationCityId": 6, "departureDate": "2099-01-01", "localDepartureTime": "25:00", "durationMinutes": 60, "price": 10 }""")]
    [InlineData("""{ "originCityId": 34, "destinationCityId": 6, "departureDate": "2099-01-01", "localDepartureTime": "10:00", "durationMinutes": 5, "price": 10 }""")]
    [InlineData("""{ "originCityId": 34, "destinationCityId": 82, "departureDate": "2099-01-01", "localDepartureTime": "10:00", "durationMinutes": 60, "price": 10 }""")]
    [InlineData("""{ "originCityId": 34, "destinationCityId": 6, "departureDate": "2099-01-01", "localDepartureTime": "10:00", "durationMinutes": 60, "price": 0 }""")]
    public async Task Malformed_trip_request_is_400(string jsonWithoutBus)
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client);
        var json = jsonWithoutBus.Replace("{ ", $"{{ \"busId\": \"{fleet.Bus.Id}\", ", StringComparison.Ordinal);

        var response = await admin.Client.PostAsync(
            "/api/company/trips", new StringContent(json, System.Text.Encoding.UTF8, "application/json"), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Inactive_bus_cannot_get_new_trips()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client);
        await admin.Client.PutAsJsonAsync(
            $"/api/company/buses/{fleet.Bus.Id}", new UpdateBusRequest(fleet.Bus.PlateNumber, fleet.BusType.Id, false), Ct);

        var response = await PostTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(5)));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("bus_inactive", await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task Update_before_any_sale_moves_the_trip_and_copies_the_new_bus_layout()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client, TwoPlusOne(3));
        var otherFleet = await CreateFleetAsync(admin.Client, TwoPlusTwo(4));
        var trip = await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(8)));

        var response = await admin.Client.PutAsJsonAsync(
            $"/api/company/trips/{trip.Id}", TripRequest(otherFleet.Bus.Id, InDays(9), "14:30", 34, 35, 480, 820m), Json, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await ReadAsync<CompanyTripDto>(response);
        Assert.Equal(otherFleet.Bus.Id, updated.BusId);
        Assert.Equal(TurkeyTime.ToUtc(InDays(9), new TimeOnly(14, 30)), updated.DepartureUtc);
        Assert.Equal(("İzmir", 820m, 16), (updated.DestinationCityName, updated.Price, updated.TotalSeatCount));
        Assert.Equal(16, Assert.Single(await LoadTripsOfBusAsync(factory, otherFleet.Bus.Id)).Seats.Count);
    }

    [Fact]
    public async Task A_trip_with_a_taken_seat_can_be_neither_changed_nor_deleted()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client);
        var trip = await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(8)));
        await MarkSeatTakenAsync(factory, trip.Id, 2, Gender.Female);

        var update = await admin.Client.PutAsJsonAsync(
            $"/api/company/trips/{trip.Id}", TripRequest(fleet.Bus.Id, InDays(8), "11:00"), Json, Ct);
        var delete = await admin.Client.DeleteAsync($"/api/company/trips/{trip.Id}", Ct);

        Assert.Equal(HttpStatusCode.Conflict, update.StatusCode);
        Assert.Equal("trip_has_sales", await ReadErrorCodeAsync(update));
        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
        Assert.Equal(1, (await GetAsync<CompanyTripDto>(admin.Client, $"/api/company/trips/{trip.Id}")).TakenSeatCount);
    }

    [Fact]
    public async Task Update_into_another_trip_of_the_bus_is_a_conflict()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client);
        await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(8), "10:00", durationMinutes: 240));
        var other = await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(9), "10:00"));

        var response = await admin.Client.PutAsJsonAsync(
            $"/api/company/trips/{other.Id}", TripRequest(fleet.Bus.Id, InDays(8), "12:00"), Json, Ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("bus_schedule_conflict", await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task Unsold_trip_can_be_deleted_with_its_seats()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client);
        var trip = await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(8)));

        var delete = await admin.Client.DeleteAsync($"/api/company/trips/{trip.Id}", Ct);

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Empty(await LoadTripsOfBusAsync(factory, fleet.Bus.Id));
    }

    [Fact]
    public async Task Editing_the_template_later_leaves_existing_trips_unchanged()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client, TwoPlusOne(3));
        var trip = await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(8)));

        var edit = await admin.Client.PutAsJsonAsync(
            $"/api/company/bus-types/{fleet.BusType.Id}", new SaveBusTypeRequest("Yeni Düzen", TwoPlusTwo(6)), Ct);

        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        Assert.Equal(9, (await GetAsync<CompanyTripDto>(admin.Client, $"/api/company/trips/{trip.Id}")).TotalSeatCount);
        var newTrip = await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(9)));
        Assert.Equal(24, newTrip.TotalSeatCount);
    }

    [Fact]
    public async Task A_bus_with_trips_cannot_be_deleted()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client);
        var trip = await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(8)));

        var blocked = await admin.Client.DeleteAsync($"/api/company/buses/{fleet.Bus.Id}", Ct);
        await admin.Client.DeleteAsync($"/api/company/trips/{trip.Id}", Ct);
        var allowed = await admin.Client.DeleteAsync($"/api/company/buses/{fleet.Bus.Id}", Ct);

        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Equal("bus_has_trips", await ReadErrorCodeAsync(blocked));
        Assert.Equal(HttpStatusCode.NoContent, allowed.StatusCode);
    }

    [Fact]
    public async Task List_is_paged_filtered_by_local_dates_and_sorted()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client);
        await PostBulkAsync(admin.Client, BulkRequest(fleet.Bus.Id, InDays(20), InDays(29), Enum.GetValues<DayOfWeek>()));

        var page = await GetAsync<PagedResult<CompanyTripDto>>(
            admin.Client, $"/api/company/trips?dateFrom={InDays(22):yyyy-MM-dd}&dateTo={InDays(26):yyyy-MM-dd}&page=2&size=2");

        Assert.Equal(5, page.TotalCount);
        Assert.Equal([InDays(24), InDays(25)], page.Items.Select(t => TurkeyTime.ToLocalDate(t.DepartureUtc)));
    }

    [Fact]
    public async Task Other_companies_trips_are_404_and_not_listed()
    {
        var owner = await CompanyAdminAsync(factory);
        var intruder = await CompanyAdminAsync(factory);
        var ownerFleet = await CreateFleetAsync(owner.Client);
        var intruderFleet = await CreateFleetAsync(intruder.Client);
        var trip = await CreateTripAsync(owner.Client, TripRequest(ownerFleet.Bus.Id, InDays(8)));
        var url = $"/api/company/trips/{trip.Id}";

        Assert.Equal(HttpStatusCode.NotFound, (await intruder.Client.GetAsync(url, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await intruder.Client.PutAsJsonAsync(url, TripRequest(intruderFleet.Bus.Id, InDays(8)), Json, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await intruder.Client.DeleteAsync(url, Ct)).StatusCode);
        Assert.Equal(0, (await GetAsync<PagedResult<CompanyTripDto>>(intruder.Client, "/api/company/trips")).TotalCount);

        // Using another company's bus is equally "not found".
        Assert.Equal(HttpStatusCode.NotFound, (await PostTripAsync(intruder.Client, TripRequest(ownerFleet.Bus.Id, InDays(9)))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.Client.GetAsync(url, Ct)).StatusCode);
    }

    [Fact]
    public async Task Passengers_are_forbidden_on_company_trip_endpoints()
    {
        var passenger = await RegisterAsync(factory.CreateClient());

        var response = await factory.CreateAuthenticatedClient(passenger.AccessToken).GetAsync("/api/company/trips", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
