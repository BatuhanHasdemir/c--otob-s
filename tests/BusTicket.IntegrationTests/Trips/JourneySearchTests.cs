using System.Net;
using BusTicket.Contracts.Trips;
using BusTicket.Domain.Common;
using BusTicket.Infrastructure.Persistence;
using BusTicket.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.FleetTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.TripTestHelpers;

namespace BusTicket.IntegrationTests.Trips;

/// <summary>
/// The search as one (phase 20): <c>GET /api/journeys</c> lists a day's direct trips or, on a day without one, the
/// connecting journeys that still get there; the date strip (<c>GET /api/trips/dates</c>) and the city lists
/// (<c>GET /api/trips/connections</c>) offer exactly what it then finds. Each test uses its own cities, so results never
/// mix within the shared database.
/// </summary>
public sealed class JourneySearchTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task A_day_with_a_direct_trip_lists_only_its_direct_trips()
    {
        var bus = await BusAsync();
        var direct = await CreateTripAsync(bus.Client, TripRequest(bus.Id, InDays(3), "14:00", 1, 3, 120, 900m));
        await CreateTripAsync(bus.Client, TripRequest(bus.Id, InDays(3), "08:00", 1, 2, 120));
        await CreateTripAsync(bus.Client, TripRequest(bus.Id, InDays(3), "11:00", 2, 3, 120)); // a journey too

        var result = await SearchAsync(1, 3, InDays(3));

        Assert.Equal(JourneyKind.Direct, result.Kind);
        Assert.Equal(direct.Id, Assert.Single(result.Trips.Items).TripId);
        Assert.Equal(0, result.Connections.TotalCount);
        Assert.Empty(result.Connections.Items);
    }

    [Fact]
    public async Task A_day_whose_direct_trips_are_all_full_still_lists_only_them()
    {
        var bus = await BusAsync();
        var small = (await CreateFleetAsync(bus.Client, TwoPlusOne(1))).Bus.Id; // 3 seats
        var full = await CreateTripAsync(bus.Client, TripRequest(small, InDays(3), "14:00", 4, 6, 120));
        foreach (var seat in new[] { 1, 2, 3 })
        {
            await MarkSeatTakenAsync(factory, full.Id, seat, Gender.Female);
        }

        await CreateTripAsync(bus.Client, TripRequest(bus.Id, InDays(3), "08:00", 4, 5, 120));
        await CreateTripAsync(bus.Client, TripRequest(bus.Id, InDays(3), "11:00", 5, 6, 120));

        var result = await SearchAsync(4, 6, InDays(3));

        // The rule the user chose: connecting journeys only on a day without any direct trip, full ones included.
        Assert.Equal(JourneyKind.Direct, result.Kind);
        Assert.Equal(0, Assert.Single(result.Trips.Items).AvailableSeatCount);
        Assert.Empty(result.Connections.Items);
    }

    [Fact]
    public async Task A_day_without_a_direct_trip_lists_the_connecting_journeys()
    {
        var bus = await BusAsync();
        var other = await BusAsync();
        await CreateTripAsync(bus.Client, TripRequest(bus.Id, InDays(2), "14:00", 7, 9, 120)); // another day's direct trip
        var first = await CreateTripAsync(bus.Client, TripRequest(bus.Id, InDays(4), "08:00", 7, 8, 120, 400.50m));
        var second = await CreateTripAsync(other.Client, TripRequest(other.Id, InDays(4), "11:00", 8, 9, 180, 350m));

        var result = await SearchAsync(7, 9, InDays(4));

        Assert.Equal(JourneyKind.Connecting, result.Kind);
        Assert.Equal(0, result.Trips.TotalCount);
        var journey = Assert.Single(result.Connections.Items);
        Assert.Equal((first.Id, second.Id), (journey.FirstLeg.TripId, journey.SecondLeg.TripId));
        Assert.Equal((60, 360, 750.50m), (journey.TransferWaitMinutes, journey.TotalDurationMinutes, journey.TotalPricePerPassenger));
        Assert.NotEqual(journey.FirstLeg.CompanyName, journey.SecondLeg.CompanyName);
    }

    [Fact]
    public async Task A_day_with_neither_lists_nothing()
    {
        var bus = await BusAsync();
        await CreateTripAsync(bus.Client, TripRequest(bus.Id, InDays(4), "08:00", 10, 11, 120));
        await CreateTripAsync(bus.Client, TripRequest(bus.Id, InDays(5), "10:30", 11, 12, 120)); // a minute past the window

        var result = await SearchAsync(10, 12, InDays(4));

        Assert.Equal(JourneyKind.Connecting, result.Kind);
        Assert.Equal((0, 0), (result.Trips.TotalCount, result.Connections.TotalCount));
    }

    [Fact]
    public async Task An_overnight_transfer_is_offered_everywhere()
    {
        // As İstanbul → Ankara → Kırşehir in the demo data: the first trip arrives at 21:30, the second leaves at 10:00
        // the next morning, 750 minutes later.
        var bus = await BusAsync();
        var other = await BusAsync();
        var first = await CreateTripAsync(bus.Client, TripRequest(bus.Id, InDays(3), "16:00", 33, 34, 330, 650m));
        var second = await CreateTripAsync(other.Client, TripRequest(other.Id, InDays(4), "10:00", 34, 35, 180, 350m));

        var result = await SearchAsync(33, 35, InDays(3));

        Assert.Equal(JourneyKind.Connecting, result.Kind);
        var journey = Assert.Single(result.Connections.Items);
        Assert.Equal((first.Id, second.Id), (journey.FirstLeg.TripId, journey.SecondLeg.TripId));
        Assert.Equal((750, 1260, 1000m), (journey.TransferWaitMinutes, journey.TotalDurationMinutes, journey.TotalPricePerPassenger));
        Assert.Equal([new TripDateDto(InDays(3), 1, 1000m, 9, JourneyKind.Connecting)], await DatesAsync(33, 35));
        var connections = await GetAsync<List<RouteConnectionDto>>(factory.CreateClient(), "/api/trips/connections");
        Assert.Equal([35], connections.Single(c => c.OriginCityId == 33).ConnectingDestinationCityIds);
    }

    [Fact]
    public async Task Connecting_journeys_are_paged_earliest_arrival_first()
    {
        var bus = await BusAsync();
        var other = await BusAsync();
        await CreateTripAsync(bus.Client, TripRequest(bus.Id, InDays(5), "08:00", 13, 14, 120));
        var later = await CreateTripAsync(bus.Client, TripRequest(bus.Id, InDays(5), "12:00", 14, 15, 120));
        var earlier = await CreateTripAsync(other.Client, TripRequest(other.Id, InDays(5), "11:00", 14, 15, 120));

        var page1 = await SearchAsync(13, 15, InDays(5), page: 1, size: 1);
        var page2 = await SearchAsync(13, 15, InDays(5), page: 2, size: 1);

        Assert.Equal((2, 2), (page1.Connections.TotalCount, page2.Connections.TotalCount));
        Assert.Equal((1, 2), (page1.Connections.Page, page2.Connections.Page));
        Assert.Equal(earlier.Id, Assert.Single(page1.Connections.Items).SecondLeg.TripId);
        Assert.Equal(later.Id, Assert.Single(page2.Connections.Items).SecondLeg.TripId);
    }

    [Theory]
    [InlineData("originCityId=16&destinationCityId=16&date=2099-01-01")]
    [InlineData("originCityId=16&destinationCityId=17")]
    [InlineData("originCityId=0&destinationCityId=17&date=2099-01-01")]
    [InlineData("originCityId=16&destinationCityId=17&date=2099-01-01&size=51")]
    [InlineData("originCityId=16&destinationCityId=17&date=2099-01-01&page=0")]
    [InlineData("originCityId=16&destinationCityId=17&date=9999-12-31")]
    public async Task Invalid_search_is_400(string query)
    {
        var response = await factory.CreateClient().GetAsync($"/api/journeys?{query}", Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_failed", await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task The_answer_needs_no_sign_in_and_is_not_stored()
    {
        var response = await factory.CreateClient().GetAsync(
            $"/api/journeys?originCityId=16&destinationCityId=17&date={InDays(1):yyyy-MM-dd}", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task The_date_strip_adds_the_days_only_connecting_journeys_fill()
    {
        var bus = await BusAsync();
        var other = await BusAsync();
        var small = (await CreateFleetAsync(bus.Client, TwoPlusOne(1))).Bus.Id; // 3 seats

        // Day 2: a direct trip, and a journey that does not make the day a connecting one.
        await CreateTripAsync(bus.Client, TripRequest(bus.Id, InDays(2), "14:00", 18, 20, 120, 900m));
        await CreateTripAsync(bus.Client, TripRequest(bus.Id, InDays(2), "08:00", 18, 19, 120));
        await CreateTripAsync(other.Client, TripRequest(other.Id, InDays(2), "11:00", 19, 20, 120));

        // Day 4: two journeys through 19, the cheaper one with fewer free seats on its second trip.
        await CreateTripAsync(bus.Client, TripRequest(bus.Id, InDays(4), "08:00", 18, 19, 120, 400m));
        var cheap = await CreateTripAsync(other.Client, TripRequest(other.Id, InDays(4), "10:30", 19, 20, 120, 300m));
        await CreateTripAsync(bus.Client, TripRequest(bus.Id, InDays(4), "16:00", 19, 20, 120, 500m));
        await MarkSeatTakenAsync(factory, cheap.Id, 1, Gender.Male);

        // Day 6: the transfer would take a minute past the window. Day 8: the first trip is full.
        await CreateTripAsync(bus.Client, TripRequest(bus.Id, InDays(6), "08:00", 18, 19, 120));
        await CreateTripAsync(other.Client, TripRequest(other.Id, InDays(7), "10:30", 19, 20, 120));
        var full = await CreateTripAsync(bus.Client, TripRequest(small, InDays(8), "08:00", 18, 19, 120));
        await CreateTripAsync(other.Client, TripRequest(other.Id, InDays(8), "11:00", 19, 20, 120));
        foreach (var seat in new[] { 1, 2, 3 })
        {
            await MarkSeatTakenAsync(factory, full.Id, seat, Gender.Female);
        }

        var dates = await DatesAsync(18, 20);

        Assert.Equal(
            [
                new TripDateDto(InDays(2), 1, 900m, 9),
                new TripDateDto(InDays(4), 2, 700m, 9, JourneyKind.Connecting),
            ],
            dates);

        // Every day it offers, the search finds what the day said.
        var day4 = await SearchAsync(18, 20, InDays(4));
        Assert.Equal((JourneyKind.Connecting, 2), (day4.Kind, day4.Connections.TotalCount));
        Assert.Equal(700m, day4.Connections.Items.Min(j => j.TotalPricePerPassenger));
        Assert.Empty((await SearchAsync(18, 20, InDays(6))).Connections.Items);
        Assert.Empty((await SearchAsync(18, 20, InDays(8))).Connections.Items);
    }

    [Fact]
    public async Task The_date_strip_keeps_to_its_range_for_connecting_days_too()
    {
        var bus = await BusAsync();
        await CreateTripAsync(bus.Client, TripRequest(bus.Id, InDays(3), "08:00", 21, 22, 120));
        await CreateTripAsync(bus.Client, TripRequest(bus.Id, InDays(3), "11:00", 22, 23, 120));
        await CreateTripAsync(bus.Client, TripRequest(bus.Id, InDays(9), "08:00", 21, 22, 120));
        await CreateTripAsync(bus.Client, TripRequest(bus.Id, InDays(9), "11:00", 22, 23, 120));

        Assert.Equal([InDays(3), InDays(9)], (await DatesAsync(21, 23)).Select(d => d.Date));
        Assert.Equal([InDays(9)], (await DatesAsync(21, 23, $"&from={InDays(4):yyyy-MM-dd}&days=10")).Select(d => d.Date));
        Assert.Empty(await DatesAsync(21, 23, $"&from={InDays(4):yyyy-MM-dd}&days=5"));
    }

    [Fact]
    public async Task The_city_lists_add_the_cities_reached_only_with_a_transfer()
    {
        var bus = await BusAsync();
        var other = await BusAsync();
        var small = (await CreateFleetAsync(bus.Client, TwoPlusOne(1))).Bus.Id; // 3 seats
        await CreateTripAsync(bus.Client, TripRequest(bus.Id, InDays(3), "08:00", 24, 25, 120));
        await CreateTripAsync(other.Client, TripRequest(other.Id, InDays(3), "11:00", 25, 26, 120)); // 60 minutes later
        await CreateTripAsync(other.Client, TripRequest(other.Id, InDays(4), "10:30", 25, 27, 120)); // a minute past the window
        await CreateTripAsync(other.Client, TripRequest(other.Id, InDays(3), "14:00", 25, 24, 120)); // back to the start
        var full = await CreateTripAsync(bus.Client, TripRequest(small, InDays(5), "08:00", 24, 28, 120));
        await CreateTripAsync(other.Client, TripRequest(other.Id, InDays(5), "11:00", 28, 29, 120));
        foreach (var seat in new[] { 1, 2, 3 })
        {
            await MarkSeatTakenAsync(factory, full.Id, seat, Gender.Female);
        }

        var connections = (await GetAsync<List<RouteConnectionDto>>(factory.CreateClient(), "/api/trips/connections"))
            .ToDictionary(c => c.OriginCityId);

        // 24 reaches 26 through 25; 27 is too long a wait, 29 only after a full trip; a direct route is never repeated.
        Assert.Equal([25, 28], connections[24].DestinationCityIds);
        Assert.Equal([26], connections[24].ConnectingDestinationCityIds);
        Assert.Equal([24, 26, 27], connections[25].DestinationCityIds);
        Assert.DoesNotContain(connections[25].ConnectingDestinationCityIds, c => c is >= 24 and <= 29);

        // The route the list offers has a day the search fills.
        var day = await SearchAsync(24, 26, InDays(3));
        Assert.Equal((JourneyKind.Connecting, 1), (day.Kind, day.Connections.TotalCount));
    }

    [Fact]
    public async Task Too_many_trips_to_pair_are_422_for_the_day_and_leave_the_strip_its_direct_days()
    {
        var bus = await BusAsync();
        var first = await CreateTripAsync(bus.Client, TripRequest(bus.Id, InDays(3), "08:00", 30, 31, 120));
        await CreateTripAsync(bus.Client, TripRequest(bus.Id, InDays(3), "11:00", 31, 32, 120));
        await CreateTripAsync(bus.Client, TripRequest(bus.Id, InDays(5), "08:00", 30, 32, 120, 650m));
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await CloneTripsAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), first.Id, 2000);
        }

        var response = await factory.CreateClient().GetAsync(
            $"/api/journeys?originCityId=30&destinationCityId=32&date={InDays(3):yyyy-MM-dd}", Ct);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(ConnectingTripErrors.SearchLimit, await ReadErrorCodeAsync(response));
        Assert.Equal([new TripDateDto(InDays(5), 1, 650m, 9)], await DatesAsync(30, 32));
    }

    private async Task<(HttpClient Client, Guid Id)> BusAsync()
    {
        var admin = await CompanyAdminAsync(factory);
        return (admin.Client, (await CreateFleetAsync(admin.Client)).Bus.Id); // 9 seats
    }

    private async Task<JourneySearchResultDto> SearchAsync(int origin, int destination, DateOnly date, int page = 1, int size = 20) =>
        await GetAsync<JourneySearchResultDto>(
            factory.CreateClient(),
            $"/api/journeys?originCityId={origin}&destinationCityId={destination}&date={date:yyyy-MM-dd}&page={page}&size={size}");

    private async Task<List<TripDateDto>> DatesAsync(int origin, int destination, string extra = "") =>
        await GetAsync<List<TripDateDto>>(
            factory.CreateClient(), $"/api/trips/dates?originCityId={origin}&destinationCityId={destination}{extra}");
}
