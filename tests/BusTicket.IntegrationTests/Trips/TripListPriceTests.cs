using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BusTicket.Contracts.Audit;
using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Trips;
using BusTicket.IntegrationTests.Infrastructure;
using static BusTicket.IntegrationTests.Infrastructure.AuditTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.BookingTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.FleetTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.TripTestHelpers;

namespace BusTicket.IntegrationTests.Trips;

/// <summary>
/// The optional undiscounted price of a trip (phase 11): set by the company, shown struck through to passengers,
/// never what a ticket costs.
/// </summary>
public sealed class TripListPriceTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task A_discounted_trip_shows_its_list_price_everywhere_it_is_listed()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client);
        var date = InDays(9);

        var trip = await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, date, "10:00", 34, 6, 330, 590m) with { ListPrice = 650m });

        Assert.Equal((590m, 650m), (trip.Price, trip.ListPrice));
        Assert.Equal(650m, (await GetAsync<CompanyTripDto>(admin.Client, $"/api/company/trips/{trip.Id}")).ListPrice);
        var found = Assert.Single(
            (await GetAsync<PagedResult<TripSummaryDto>>(
                factory.CreateClient(), $"/api/trips?originCityId=34&destinationCityId=6&date={date:yyyy-MM-dd}")).Items,
            t => t.TripId == trip.Id);
        Assert.Equal((590m, 650m), (found.Price, found.ListPrice));
        Assert.Equal(650m, (await SeatMapAsync(factory, trip.Id)).Trip.ListPrice);
    }

    [Fact]
    public async Task A_trip_without_a_list_price_is_not_discounted()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client);

        var trip = await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(9)));

        Assert.Null(trip.ListPrice);
        Assert.Null((await SeatMapAsync(factory, trip.Id)).Trip.ListPrice);
    }

    [Theory]
    [InlineData("750")]
    [InlineData("700")]
    [InlineData("0")]
    [InlineData("100000.01")]
    public async Task A_list_price_not_above_the_price_is_400(string listPrice)
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client);
        var list = decimal.Parse(listPrice, System.Globalization.CultureInfo.InvariantCulture);

        var single = await PostTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(9), price: 750m) with { ListPrice = list });
        var bulk = await PostBulkAsync(
            admin.Client, BulkRequest(fleet.Bus.Id, InDays(9), InDays(12), [DayOfWeek.Monday, DayOfWeek.Friday], price: 750m) with { ListPrice = list });

        foreach (var response in new[] { single, bulk })
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("validation_failed", await ReadErrorCodeAsync(response));
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
            Assert.True(body.RootElement.GetProperty("errors").TryGetProperty("ListPrice", out _));
        }

        Assert.Empty(await LoadTripsOfBusAsync(factory, fleet.Bus.Id));
    }

    [Fact]
    public async Task A_bulk_schedule_puts_the_list_price_on_every_trip()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client);

        var response = await PostBulkAsync(
            admin.Client,
            BulkRequest(fleet.Bus.Id, InDays(14), InDays(20), Enum.GetValues<DayOfWeek>(), price: 480m) with { ListPrice = 560m });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var result = await ReadAsync<BulkCreateTripsResultDto>(response);
        Assert.Equal(7, result.CreatedCount);
        Assert.All(result.Trips, t => Assert.Equal((480m, 560m), (t.Price, t.ListPrice)));
    }

    [Fact]
    public async Task An_edit_sets_or_ends_the_discount_and_the_audit_log_records_it()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client);
        var request = TripRequest(fleet.Bus.Id, InDays(11), "09:00", 34, 35, 480, 720m);
        var trip = await CreateTripAsync(admin.Client, request);

        var discounted = await PutTripAsync(admin.Client, trip.Id, request with { Price = 640m, ListPrice = 720m });
        var ended = await PutTripAsync(admin.Client, trip.Id, request with { Price = 640m });

        Assert.Equal((640m, 720m), (discounted.Price, discounted.ListPrice));
        Assert.Equal((640m, (decimal?)null), (ended.Price, ended.ListPrice));

        var history = await HistoryAsync(admin.Client, AuditNames.Trip, trip.Id);
        Assert.Equal([AuditNames.Created, AuditNames.Updated, AuditNames.Updated], history.Select(h => h.Action));
        Assert.DoesNotContain(history[0].Changes, c => c.Property == "ListPrice"); // created without a discount
        Assert.Equal(new AuditChangeDto("ListPrice", null, "720"), history[1].Change("ListPrice"));
        Assert.Equal(new AuditChangeDto("Price", "720", "640"), history[1].Change("Price"));
        Assert.Equal(new AuditChangeDto("ListPrice", "720", null), Assert.Single(history[2].Changes));
    }

    [Fact]
    public async Task Tickets_of_a_discounted_trip_cost_the_price_not_the_list_price()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client, TwoPlusOne(4));
        var trip = await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(10), price: 500m) with { ListPrice = 620m });
        var passenger = await PassengerAsync(factory);

        var booking = await BuyAsync(
            passenger.Client, Request(trip.Id, Success, P(1, GenderDto.Female), P(4, GenderDto.Male)));

        Assert.Equal(1_000m, booking.TotalAmount);
        Assert.All(booking.Tickets, t => Assert.Equal(500m, t.Price));
    }

    private static async Task<CompanyTripDto> PutTripAsync(HttpClient client, Guid tripId, SaveTripRequest request)
    {
        var response = await client.PutAsJsonAsync($"/api/company/trips/{tripId}", request, Json, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync<CompanyTripDto>(response);
    }
}
