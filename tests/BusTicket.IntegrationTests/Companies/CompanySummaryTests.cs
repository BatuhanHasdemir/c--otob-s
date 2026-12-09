using System.Net;
using System.Net.Http.Json;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Companies;
using BusTicket.Contracts.Fleet;
using BusTicket.Domain.Common;
using BusTicket.IntegrationTests.Infrastructure;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.BookingTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.FleetTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.TicketTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.TripTestHelpers;

namespace BusTicket.IntegrationTests.Companies;

/// <summary>
/// <c>GET /api/company/summary</c> (phase 14): the company panel's first screen. Every test uses a fresh company, so
/// the figures are exact; the clock is moved only inside a test and reset afterwards.
/// </summary>
public sealed class CompanySummaryTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    private const string Url = "/api/company/summary";

    private static Task<CompanySummaryDto> SummaryAsync(HttpClient client) => GetAsync<CompanySummaryDto>(client, Url);

    private DateOnly ServerToday => TurkeyTime.ToLocalDate(factory.Clock.UtcNow);

    [Fact]
    public async Task Only_a_company_admin_gets_the_summary()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync(Url, Ct)).StatusCode);

        var passenger = await PassengerAsync(factory);
        Assert.Equal(HttpStatusCode.Forbidden, (await passenger.Client.GetAsync(Url, Ct)).StatusCode);

        var platformAdmin = await PlatformAdminClientAsync(factory);
        Assert.Equal(HttpStatusCode.Forbidden, (await platformAdmin.GetAsync(Url, Ct)).StatusCode);
    }

    [Fact]
    public async Task A_new_company_starts_with_nothing_to_report()
    {
        var admin = await CompanyAdminAsync(factory);

        var summary = await SummaryAsync(admin.Client);

        Assert.StartsWith("Test Firma ", summary.CompanyName, StringComparison.Ordinal);
        Assert.Equal(ServerToday, summary.Today);
        Assert.Equal(new CompanyUpcomingWeekDto(0, 0, 0, 0, 0), summary.UpcomingWeek);
        Assert.Equal(new CompanySalesDto(0, 0m, 0, 0m, 0m, 0), summary.LastSevenDays);
        Assert.Empty(summary.Departures);
        Assert.Equal(0, summary.DepartureCount);
        Assert.Empty(summary.Attention.LowOccupancyTrips);
        Assert.Empty(summary.Attention.CancelledTrips);
        Assert.Empty(summary.Attention.InactiveBuses);
        Assert.Equal((0, 0, 0, 0), (
            summary.Attention.LowOccupancyTripCount, summary.Attention.CancelledTripCount,
            summary.Attention.InactiveBusCount, summary.Attention.ActiveBusCount));
        Assert.Equal((30, 48), (summary.Attention.LowOccupancyPercent, summary.Attention.DepartingSoonHours));
    }

    [Fact]
    public async Task The_week_counts_scheduled_trips_from_today_and_lists_today_and_tomorrow()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client, TwoPlusOne(4)); // 12 seats
        var tomorrow = await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(1), "10:00"));
        var inThreeDays = await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(3), "10:00"));
        var cancelled = await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(4), "10:00"));
        await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(7), "10:00")); // the eighth day
        await CancelTripAsync(admin.Client, cancelled.Id);
        foreach (var seat in new[] { 1, 2, 3 })
        {
            await MarkSeatTakenAsync(factory, tomorrow.Id, seat, Gender.Female);
        }

        var summary = await SummaryAsync(admin.Client);

        // 3 of 24 seats is 12.5 %, rounded up.
        Assert.Equal(new CompanyUpcomingWeekDto(2, 24, 3, 13, 1), summary.UpcomingWeek);
        var departure = Assert.Single(summary.Departures);
        Assert.Equal((tomorrow.Id, 12, 3), (departure.Id, departure.TotalSeatCount, departure.TakenSeatCount));
        Assert.Equal(1, summary.DepartureCount);

        // Two days later "tomorrow's" trip has left the list and the one in three days is tomorrow's.
        factory.Clock.Advance(TimeSpan.FromDays(2));
        try
        {
            var later = await SummaryAsync(admin.Client);
            Assert.Equal(ServerToday, later.Today);
            Assert.Equal([inThreeDays.Id], later.Departures.Select(t => t.Id));
            Assert.Equal((2, 1), (later.UpcomingWeek.TripCount, later.UpcomingWeek.CancelledTripCount)); // + the eighth day
        }
        finally
        {
            factory.Clock.Reset();
        }
    }

    [Fact]
    public async Task Sales_and_refunds_of_the_last_seven_days_are_added_up_for_the_own_company_only()
    {
        var trip = await CreateBookableTripAsync(factory, price: 500m);
        var passenger = await PassengerAsync(factory);
        var booking = await BuyAsync(
            passenger.Client, Request(trip.TripId, Success, P(1, GenderDto.Female), P(2, GenderDto.Female), P(3, GenderDto.Female)));
        var other = await CompanyAdminAsync(factory);

        var passengerCancel = await CancelTicketAsync(passenger.Client, booking.Seat(1).TicketId);
        factory.Payments.RejectRefunds = true;
        try
        {
            // The company cancels the trip: seat 2 and 3 are refunded in full, but the provider refuses both.
            var tripCancel = await CancelTripAsync(trip.Admin.Client, trip.TripId);
            Assert.Equal(2, tripCancel.FailedRefundCount);
        }
        finally
        {
            factory.Payments.RejectRefunds = false;
        }

        var summary = await SummaryAsync(trip.Admin.Client);

        Assert.Equal(
            new CompanySalesDto(3, 1500m, 1, passengerCancel.RefundAmount, 1500m - passengerCancel.RefundAmount, 2),
            summary.LastSevenDays);
        var cancelled = Assert.Single(summary.Attention.CancelledTrips);
        Assert.Equal(trip.TripId, cancelled.Id);
        Assert.Equal(1, summary.Attention.CancelledTripCount);

        var otherSummary = await SummaryAsync(other.Client);
        Assert.Equal(new CompanySalesDto(0, 0m, 0, 0m, 0m, 0), otherSummary.LastSevenDays);
        Assert.Empty(otherSummary.Attention.CancelledTrips);
    }

    [Fact]
    public async Task Sales_older_than_seven_days_are_not_counted()
    {
        var trip = await CreateBookableTripAsync(factory, price: 250m, daysAhead: 20);
        var passenger = await PassengerAsync(factory);
        await BuyAsync(passenger.Client, Request(trip.TripId, Success, P(1, GenderDto.Male)));

        Assert.Equal(1, (await SummaryAsync(trip.Admin.Client)).LastSevenDays.SoldTicketCount);

        // Today and the six days before it: a purchase made today drops out on the seventh day after.
        factory.Clock.Advance(TimeSpan.FromDays(6));
        try
        {
            Assert.Equal(1, (await SummaryAsync(trip.Admin.Client)).LastSevenDays.SoldTicketCount);
            factory.Clock.Advance(TimeSpan.FromDays(1));
            Assert.Equal(new CompanySalesDto(0, 0m, 0, 0m, 0m, 0), (await SummaryAsync(trip.Admin.Client)).LastSevenDays);
        }
        finally
        {
            factory.Clock.Reset();
        }
    }

    [Fact]
    public async Task Trips_soon_to_depart_with_few_seats_taken_and_inactive_buses_need_attention()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client, TwoPlusOne(4)); // 12 seats
        var empty = await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(1), "08:00"));
        var quarter = await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(1), "15:00", durationMinutes: 120));
        var third = await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(1), "18:00", durationMinutes: 120));
        await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(4), "10:00")); // empty, but not soon
        foreach (var seat in new[] { 1, 2, 3 })
        {
            await MarkSeatTakenAsync(factory, quarter.Id, seat, Gender.Female); // 25 %
        }

        foreach (var seat in new[] { 1, 2, 3, 4 })
        {
            await MarkSeatTakenAsync(factory, third.Id, seat, Gender.Female); // 33 %
        }

        var spare = await CreateBusAsync(admin.Client, fleet.BusType.Id);
        var response = await admin.Client.PutAsJsonAsync(
            $"/api/company/buses/{spare.Id}", new UpdateBusRequest(spare.PlateNumber, spare.BusTypeId, IsActive: false), Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var attention = (await SummaryAsync(admin.Client)).Attention;

        Assert.Equal([empty.Id, quarter.Id], attention.LowOccupancyTrips.Select(t => t.Id));
        Assert.Equal(2, attention.LowOccupancyTripCount);
        var inactive = Assert.Single(attention.InactiveBuses);
        Assert.Equal((spare.Id, false), (inactive.Id, inactive.IsActive));
        Assert.Equal((1, 1), (attention.InactiveBusCount, attention.ActiveBusCount));

        // Once departed, a trip no longer needs sales and leaves the departures.
        factory.Clock.TravelTo(quarter.DepartureUtc, TimeSpan.FromMinutes(-1));
        try
        {
            var later = await SummaryAsync(admin.Client);
            Assert.DoesNotContain(later.Attention.LowOccupancyTrips, t => t.Id == empty.Id || t.Id == quarter.Id);
            Assert.Equal([third.Id], later.Departures.Select(t => t.Id));
        }
        finally
        {
            factory.Clock.Reset();
        }
    }
}
