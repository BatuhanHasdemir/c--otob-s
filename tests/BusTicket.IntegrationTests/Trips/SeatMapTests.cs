using System.Net;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Trips;
using BusTicket.Domain.Common;
using BusTicket.Domain.Trips;
using BusTicket.IntegrationTests.Infrastructure;
using static BusTicket.IntegrationTests.Infrastructure.FleetTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.TripTestHelpers;

namespace BusTicket.IntegrationTests.Trips;

public sealed class SeatMapTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task Seat_map_shows_layout_availability_and_only_the_occupants_gender()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client, TwoPlusOne(2));
        var trip = await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(15), "10:00", 12, 13, 120));
        await MarkSeatTakenAsync(factory, trip.Id, 2, Gender.Female);
        await MarkSeatTakenAsync(factory, trip.Id, 4, Gender.Male, TripSeatStatus.Pending);

        var response = await factory.CreateClient().GetAsync($"/api/trips/{trip.Id}/seats", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadAsStringAsync(Ct);
        var map = await ReadAsync<SeatMapDto>(response);

        Assert.Equal(trip.Id, map.Trip.TripId);
        Assert.Equal(4, map.Trip.AvailableSeatCount);
        // Seat 3 sits next to a woman: only a woman may buy it (the server evaluates the rule).
        Assert.Equal(
        [
            new SeatMapSeatDto(1, 1, 1, null, SeatAvailability.Available, null, null),
            new SeatMapSeatDto(2, 1, 3, 3, SeatAvailability.Unavailable, GenderDto.Female, null),
            new SeatMapSeatDto(3, 1, 4, 2, SeatAvailability.Available, null, GenderDto.Female),
            new SeatMapSeatDto(4, 2, 1, null, SeatAvailability.Unavailable, GenderDto.Male, null),
            new SeatMapSeatDto(5, 2, 3, 6, SeatAvailability.Available, null, null),
            new SeatMapSeatDto(6, 2, 4, 5, SeatAvailability.Available, null, null),
        ],
            map.Seats);

        // Pending and sold look the same to the public, and nothing personal or internal is exposed.
        Assert.Contains("\"Unavailable\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("Pending", json, StringComparison.Ordinal);
        Assert.DoesNotContain("bookingId", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("version", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Unknown_trip_is_404()
    {
        var response = await factory.CreateClient().GetAsync($"/api/trips/{Guid.NewGuid()}/seats", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;
}
