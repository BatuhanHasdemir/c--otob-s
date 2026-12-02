using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BusTicket.Application.Contracts.Bookings;
using BusTicket.Application.Contracts.Common;
using BusTicket.Application.Contracts.Companies;
using BusTicket.Application.Contracts.Trips;
using BusTicket.Domain.Bookings;
using BusTicket.Domain.Common;
using BusTicket.Domain.Trips;
using BusTicket.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.BookingTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.FleetTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.TripTestHelpers;

namespace BusTicket.IntegrationTests.Bookings;

/// <summary>PLAN.md §6 / §11 "Satın alma": the purchase flow end to end over real HTTP.</summary>
public sealed class PurchaseTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task Successful_purchase_confirms_the_booking_issues_tickets_and_sells_the_seats()
    {
        var trip = await CreateBookableTripAsync(factory, price: 450m);
        var passenger = await PassengerAsync(factory);

        // A family may sit side by side regardless of gender.
        var response = await PostBookingAsync(passenger.Client, Request(trip.TripId, Success,
            P(2, GenderDto.Female, "Ayşe Yılmaz"), P(3, GenderDto.Male, "Ali Yılmaz")));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var booking = await ReadAsync<BookingDto>(response);
        Assert.True(BookingReference.IsWellFormed(booking.Pnr), booking.Pnr);
        Assert.EndsWith($"/api/bookings/{booking.Pnr}", response.Headers.Location!.ToString(), StringComparison.Ordinal);
        Assert.Equal((BookingStatusDto.Confirmed, 900m, trip.TripId), (booking.Status, booking.TotalAmount, booking.Trip.TripId));
        Assert.Equal(
            [(2, "Ayşe Yılmaz", GenderDto.Female, 450m, TicketStatusDto.Active), (3, "Ali Yılmaz", GenderDto.Male, 450m, TicketStatusDto.Active)],
            booking.Tickets.Select(t => (t.SeatNumber, t.PassengerName, t.PassengerGender, t.Price, t.Status)));
        Assert.True(response.Headers.CacheControl?.NoStore);

        var (seats, payments) = await QueryAsync(factory, async db => (
            await db.TripSeats.Where(s => s.TripId == trip.TripId).ToListAsync(Ct),
            await db.Payments.Where(p => p.BookingId == booking.BookingId).ToListAsync(Ct)));
        Assert.All(seats.Where(s => s.SeatNumber is 2 or 3), s =>
            Assert.Equal((TripSeatStatus.Sold, booking.BookingId), (s.Status, s.BookingId!.Value)));
        Assert.All(seats.Where(s => s.SeatNumber is not (2 or 3)), s => Assert.Equal(TripSeatStatus.Available, s.Status));
        var payment = Assert.Single(payments);
        Assert.Equal((PaymentStatus.Succeeded, 900m), (payment.Status, payment.Amount));

        // The public view shows the sale without personal data.
        var map = await SeatMapAsync(factory, trip.TripId);
        Assert.Equal(10, map.Trip.AvailableSeatCount);
        Assert.Equal((SeatAvailability.Unavailable, GenderDto.Female), (map.Seats[1].Status, map.Seats[1].OccupantGender!.Value));
    }

    [Theory]
    [InlineData("tok_declined", HttpStatusCode.PaymentRequired, "payment_declined", PaymentStatus.Declined)]
    [InlineData("tok_insufficient_funds", HttpStatusCode.PaymentRequired, "payment_insufficient_funds", PaymentStatus.Declined)]
    [InlineData("tok_gateway_error", HttpStatusCode.BadGateway, "payment_gateway_error", PaymentStatus.Failed)]
    public async Task Failed_payment_releases_the_seats_and_fails_the_booking(
        string token, HttpStatusCode status, string code, PaymentStatus paymentStatus)
    {
        var trip = await CreateBookableTripAsync(factory);
        var passenger = await PassengerAsync(factory);

        var response = await PostBookingAsync(passenger.Client, Request(trip.TripId, token, P(2, GenderDto.Male), P(5, GenderDto.Female)));

        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, await ReadErrorCodeAsync(response));

        var (seats, booking, payment, ticketCount) = await QueryAsync(factory, async db =>
        {
            var b = await db.Bookings.SingleAsync(x => x.UserId == passenger.Auth.User.Id, Ct);
            return (
                await db.TripSeats.Where(s => s.TripId == trip.TripId).ToListAsync(Ct),
                b,
                await db.Payments.SingleAsync(p => p.BookingId == b.Id, Ct),
                await db.Tickets.CountAsync(t => t.BookingId == b.Id, Ct));
        });
        Assert.All(seats, s => Assert.Equal((TripSeatStatus.Available, (Guid?)null, (Gender?)null), (s.Status, s.BookingId, s.OccupantGender)));
        Assert.Equal((BookingStatus.Failed, code, (string?)null), (booking.Status, booking.FailureCode, booking.Pnr));
        Assert.Equal((paymentStatus, code), (payment.Status, payment.FailureCode));
        Assert.Equal(0, ticketCount);
    }

    [Fact]
    public async Task One_taken_seat_among_several_fails_the_whole_request()
    {
        var trip = await CreateBookableTripAsync(factory);
        await BuyAsync((await PassengerAsync(factory)).Client, Request(trip.TripId, Success, P(5, GenderDto.Female)));
        var passenger = await PassengerAsync(factory);

        var response = await PostBookingAsync(passenger.Client,
            Request(trip.TripId, Success, P(1, GenderDto.Female), P(4, GenderDto.Female), P(5, GenderDto.Female)));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        Assert.Equal("seat_unavailable", body.RootElement.GetProperty("code").GetString());
        Assert.Equal([5], body.RootElement.GetProperty("seatNumbers").EnumerateArray().Select(e => e.GetInt32()));
        var seats = await QueryAsync(factory, db => db.TripSeats.Where(s => s.TripId == trip.TripId && (s.SeatNumber == 1 || s.SeatNumber == 4)).ToListAsync(Ct));
        Assert.All(seats, s => Assert.Equal((TripSeatStatus.Available, 0), (s.Status, s.Version)));
        Assert.False(await QueryAsync(factory, db => db.Bookings.AnyAsync(b => b.UserId == passenger.Auth.User.Id, Ct)));
    }

    [Fact]
    public async Task Adjacent_seat_of_the_other_gender_is_refused_and_of_the_same_gender_allowed()
    {
        var trip = await CreateBookableTripAsync(factory);
        await BuyAsync((await PassengerAsync(factory)).Client, Request(trip.TripId, Success, P(2, GenderDto.Male)));

        var refused = await PostBookingAsync((await PassengerAsync(factory)).Client, Request(trip.TripId, Success, P(3, GenderDto.Female)));
        var allowed = await PostBookingAsync((await PassengerAsync(factory)).Client, Request(trip.TripId, Success, P(3, GenderDto.Male)));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
        Assert.Equal("gender_rule_violation", await ReadErrorCodeAsync(refused));
        Assert.Equal(HttpStatusCode.Created, allowed.StatusCode);
    }

    public static TheoryData<string, Func<Guid, CreateBookingRequest>> InvalidRequests => new()
    {
        { "duplicate seat", t => Request(t, Success, P(1, GenderDto.Male), P(1, GenderDto.Female)) },
        { "six passengers", t => Request(t, Success, Enumerable.Range(1, 6).Select(s => P(s, GenderDto.Male)).ToArray()) },
        { "no passengers", t => Request(t, Success) },
        { "missing gender", t => Request(t, Success, new PassengerRequest(1, "Ali Veli", null)) },
        { "one-letter name", t => Request(t, Success, P(1, GenderDto.Male, "A")) },
        { "blank name", t => Request(t, Success, P(1, GenderDto.Male, "    ")) },
        { "missing token", t => new CreateBookingRequest(t, [P(1, GenderDto.Male)], null!) },
        { "seat out of range", t => Request(t, Success, P(120, GenderDto.Male)) },
    };

    [Theory]
    [MemberData(nameof(InvalidRequests))]
    public async Task Malformed_request_is_400(string description, Func<Guid, CreateBookingRequest> build)
    {
        var trip = await CreateBookableTripAsync(factory);
        var passenger = await PassengerAsync(factory);

        var response = await PostBookingAsync(passenger.Client, build(trip.TripId));

        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, description);
        Assert.Equal("validation_failed", await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task Idempotency_key_header_is_required()
    {
        var trip = await CreateBookableTripAsync(factory);
        var passenger = await PassengerAsync(factory);

        var missing = await PostBookingAsync(passenger.Client, Request(trip.TripId, Success, P(1, GenderDto.Male)), idempotencyKey: "");
        var tooShort = await PostBookingAsync(passenger.Client, Request(trip.TripId, Success, P(1, GenderDto.Male)), idempotencyKey: "abc");

        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooShort.StatusCode);
    }

    [Fact]
    public async Task Seat_that_does_not_exist_on_the_trip_is_422()
    {
        var trip = await CreateBookableTripAsync(factory, rows: 2);
        var passenger = await PassengerAsync(factory);

        var response = await PostBookingAsync(passenger.Client, Request(trip.TripId, Success, P(50, GenderDto.Male)));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("seat_not_found", await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task Unknown_departed_and_closed_company_trips_cannot_be_bought()
    {
        var passenger = await PassengerAsync(factory);
        var unknown = await PostBookingAsync(passenger.Client, Request(Guid.NewGuid(), Success, P(1, GenderDto.Male)));
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);

        var departing = await CreateBookableTripAsync(factory, daysAhead: 1);
        factory.Clock.Advance(TimeSpan.FromDays(2));
        try
        {
            var departed = await PostBookingAsync(passenger.Client, Request(departing.TripId, Success, P(1, GenderDto.Male)));
            Assert.Equal(HttpStatusCode.UnprocessableEntity, departed.StatusCode);
            Assert.Equal("trip_departed", await ReadErrorCodeAsync(departed));
        }
        finally
        {
            factory.Clock.Reset();
        }

        var closing = await CreateBookableTripAsync(factory);
        var platform = await PlatformAdminClientAsync(factory);
        var company = await GetAsync<CompanyDto>(platform, $"/api/admin/companies/{closing.Admin.CompanyId}");
        await platform.PutAsJsonAsync($"/api/admin/companies/{company.Id}", new UpdateCompanyRequest(company.Name, false), Ct);
        var closed = await PostBookingAsync(passenger.Client, Request(closing.TripId, Success, P(1, GenderDto.Male)));
        Assert.Equal(HttpStatusCode.Conflict, closed.StatusCode);
        Assert.Equal("trip_unavailable", await ReadErrorCodeAsync(closed));
    }

    [Fact]
    public async Task Only_passengers_can_buy()
    {
        var trip = await CreateBookableTripAsync(factory);

        var asCompanyAdmin = await PostBookingAsync(trip.Admin.Client, Request(trip.TripId, Success, P(1, GenderDto.Male)));
        var anonymous = await PostBookingAsync(factory.CreateClient(), Request(trip.TripId, Success, P(1, GenderDto.Male)));

        Assert.Equal(HttpStatusCode.Forbidden, asCompanyAdmin.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    [Fact]
    public async Task Passengers_see_only_their_own_bookings()
    {
        var trip = await CreateBookableTripAsync(factory);
        var passenger = await PassengerAsync(factory);
        var stranger = await PassengerAsync(factory);
        await PostBookingAsync(passenger.Client, Request(trip.TripId, "tok_declined", P(4, GenderDto.Male)));
        var confirmed = await BuyAsync(passenger.Client, Request(trip.TripId, Success, P(1, GenderDto.Male)));

        var mine = await GetAsync<List<BookingDto>>(passenger.Client, "/api/bookings");
        var byPnr = await GetAsync<BookingDto>(passenger.Client, $"/api/bookings/{confirmed.Pnr!.ToLowerInvariant()}");
        var strangersView = await stranger.Client.GetAsync($"/api/bookings/{confirmed.Pnr}", Ct);
        var malformed = await passenger.Client.GetAsync("/api/bookings/not-a-pnr", Ct);

        Assert.Equal([BookingStatusDto.Confirmed, BookingStatusDto.Failed], mine.Select(b => b.Status));
        AssertSameBooking(confirmed, byPnr);
        Assert.Equal(HttpStatusCode.NotFound, strangersView.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, malformed.StatusCode);
        Assert.Empty(await GetAsync<List<BookingDto>>(stranger.Client, "/api/bookings"));
    }

    [Fact]
    public async Task A_trip_with_bookings_can_be_neither_changed_nor_deleted()
    {
        var sold = await CreateBookableTripAsync(factory);
        await BuyAsync((await PassengerAsync(factory)).Client, Request(sold.TripId, Success, P(1, GenderDto.Male)));
        var failedOnly = await CreateBookableTripAsync(factory);
        await PostBookingAsync((await PassengerAsync(factory)).Client, Request(failedOnly.TripId, "tok_declined", P(1, GenderDto.Male)));

        var edit = await sold.Admin.Client.PutAsJsonAsync(
            $"/api/company/trips/{sold.TripId}", TripRequest(sold.Trip.BusId, InDays(11)), Json, Ct);
        var deleteSold = await sold.Admin.Client.DeleteAsync($"/api/company/trips/{sold.TripId}", Ct);
        var deleteFailedOnly = await failedOnly.Admin.Client.DeleteAsync($"/api/company/trips/{failedOnly.TripId}", Ct);

        Assert.Equal("trip_has_sales", await ReadErrorCodeAsync(edit));
        Assert.Equal(HttpStatusCode.Conflict, deleteSold.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, deleteFailedOnly.StatusCode);
    }
}
