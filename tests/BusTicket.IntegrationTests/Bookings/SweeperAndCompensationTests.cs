using System.Net;
using System.Net.Http.Json;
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

/// <summary>PLAN.md §6.1-g: the sweeper releases seats of bookings stuck in PendingPayment.</summary>
public sealed class SweeperTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task A_booking_left_pending_by_a_crash_is_expired_and_its_seats_released()
    {
        var trip = await CreateBookableTripAsync(factory);
        var bookingId = await SimulateCrashedPurchaseAsync(trip.TripId, DateTime.UtcNow.AddMinutes(-3), seat: 2);

        Assert.Equal(SeatAvailability.Unavailable, (await SeatMapAsync(factory, trip.TripId)).Seats[1].Status);
        Assert.True(await SweepAsync(factory) >= 1);

        var (booking, seat) = await QueryAsync(factory, async db => (
            await db.Bookings.SingleAsync(b => b.Id == bookingId, Ct),
            await db.TripSeats.SingleAsync(s => s.TripId == trip.TripId && s.SeatNumber == 2, Ct)));
        Assert.Equal((BookingStatus.Failed, "booking_expired"), (booking.Status, booking.FailureCode));
        Assert.Equal((TripSeatStatus.Available, (Guid?)null, (Gender?)null), (seat.Status, seat.BookingId, seat.OccupantGender));
        Assert.Equal(SeatAvailability.Available, (await SeatMapAsync(factory, trip.TripId)).Seats[1].Status);
    }

    [Fact]
    public async Task A_recent_pending_booking_is_left_alone_until_it_is_old_enough()
    {
        var trip = await CreateBookableTripAsync(factory);
        var bookingId = await SimulateCrashedPurchaseAsync(trip.TripId, DateTime.UtcNow.AddSeconds(-30), seat: 1);

        await SweepAsync(factory);
        Assert.Equal(BookingStatus.PendingPayment, await StatusAsync(bookingId));

        factory.Clock.Advance(TimeSpan.FromMinutes(2));
        try
        {
            await SweepAsync(factory);
        }
        finally
        {
            factory.Clock.Reset();
        }

        Assert.Equal(BookingStatus.Failed, await StatusAsync(bookingId));
    }

    [Fact]
    public async Task Confirmed_bookings_are_never_swept()
    {
        var trip = await CreateBookableTripAsync(factory);
        var booking = await BuyAsync((await PassengerAsync(factory)).Client, Request(trip.TripId, Success, P(1, GenderDto.Male)));

        factory.Clock.Advance(TimeSpan.FromHours(1));
        try
        {
            await SweepAsync(factory);
        }
        finally
        {
            factory.Clock.Reset();
        }

        Assert.Equal(BookingStatus.Confirmed, await StatusAsync(booking.BookingId));
    }

    private Task<BookingStatus> StatusAsync(Guid bookingId) =>
        QueryAsync(factory, db => db.Bookings.Where(b => b.Id == bookingId).Select(b => b.Status).SingleAsync(Ct));

    /// <summary>TX-1 committed, then the process "died" before paying: the booking stays pending.</summary>
    private async Task<Guid> SimulateCrashedPurchaseAsync(Guid tripId, DateTime createdAtUtc, int seat)
    {
        var passenger = await PassengerAsync(factory);
        return await QueryAsync(factory, async db =>
        {
            var seats = await db.TripSeats.Where(s => s.TripId == tripId).ToListAsync(Ct);
            var booking = Booking.Start(passenger.Auth.User.Id, tripId, NewKey(), "TEST-HASH", 500m, createdAtUtc);
            db.Bookings.Add(booking);
            SeatClaims.Claim(booking.Id, seats, [new SeatRequest(seat, Gender.Female)]);
            await db.SaveChangesAsync(Ct);
            return booking.Id;
        });
    }
}

/// <summary>
/// PLAN.md §6.1-f: a successful payment for a booking that can no longer be confirmed is recorded and
/// refunded in full. The test payment gateway runs the interfering event while the charge is in flight.
/// </summary>
public sealed class CompensationTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task Payment_arriving_after_the_sweeper_expired_the_booking_is_refunded()
    {
        var trip = await CreateBookableTripAsync(factory, price: 640m);
        var passenger = await PassengerAsync(factory);
        factory.Payments.DuringNextCharge(async _ =>
        {
            factory.Clock.Advance(TimeSpan.FromMinutes(3));
            await SweepAsync(factory);
        });

        HttpResponseMessage response;
        try
        {
            response = await PostBookingAsync(passenger.Client, Request(trip.TripId, Success, P(1, GenderDto.Male), P(4, GenderDto.Male)));
        }
        finally
        {
            factory.Clock.Reset();
        }

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("booking_expired", await ReadErrorCodeAsync(response));
        await AssertRefundedAsync(passenger.Auth.User.Id, trip.TripId, "booking_expired", 1280m);
    }

    [Fact]
    public async Task Payment_arriving_after_departure_is_refunded()
    {
        var trip = await CreateBookableTripAsync(factory, daysAhead: 1);
        var passenger = await PassengerAsync(factory);
        factory.Payments.DuringNextCharge(_ =>
        {
            factory.Clock.Advance(TimeSpan.FromDays(2));
            return Task.CompletedTask;
        });

        HttpResponseMessage response;
        try
        {
            response = await PostBookingAsync(passenger.Client, Request(trip.TripId, Success, P(2, GenderDto.Female)));
        }
        finally
        {
            factory.Clock.Reset();
        }

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("trip_unavailable", await ReadErrorCodeAsync(response));
        await AssertRefundedAsync(passenger.Auth.User.Id, trip.TripId, "trip_unavailable", 500m);
    }

    [Fact]
    public async Task Payment_arriving_after_the_company_was_closed_is_refunded()
    {
        var trip = await CreateBookableTripAsync(factory);
        var passenger = await PassengerAsync(factory);
        var platform = await PlatformAdminClientAsync(factory);
        var company = await GetAsync<CompanyDto>(platform, $"/api/admin/companies/{trip.Admin.CompanyId}");
        factory.Payments.DuringNextCharge(async _ =>
            await platform.PutAsJsonAsync($"/api/admin/companies/{company.Id}", new UpdateCompanyRequest(company.Name, false), Ct));

        var response = await PostBookingAsync(passenger.Client, Request(trip.TripId, Success, P(1, GenderDto.Male)));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("trip_unavailable", await ReadErrorCodeAsync(response));
        await AssertRefundedAsync(passenger.Auth.User.Id, trip.TripId, "trip_unavailable", 500m);
    }

    private async Task AssertRefundedAsync(Guid userId, Guid tripId, string failureCode, decimal amount)
    {
        var (booking, payment, refund, tickets, takenSeats) = await QueryAsync(factory, async db =>
        {
            var b = await db.Bookings.SingleAsync(x => x.UserId == userId, Ct);
            var p = await db.Payments.SingleAsync(x => x.BookingId == b.Id, Ct);
            return (
                b,
                p,
                await db.Refunds.SingleAsync(r => r.PaymentId == p.Id, Ct),
                await db.Tickets.CountAsync(t => t.BookingId == b.Id, Ct),
                await db.TripSeats.CountAsync(s => s.TripId == tripId && s.Status != TripSeatStatus.Available, Ct));
        });

        Assert.Equal((BookingStatus.Failed, failureCode), (booking.Status, booking.FailureCode));
        Assert.Equal((PaymentStatus.Succeeded, amount), (payment.Status, payment.Amount));
        Assert.Equal((RefundReason.Compensation, 100, amount, RefundStatus.Succeeded, (Guid?)null),
            (refund.Reason, refund.RatePercent, refund.Amount, refund.Status, refund.TicketId));
        Assert.Equal((0, 0), (tickets, takenSeats));
    }
}

/// <summary>PLAN.md §6.3: a PNR collision is retried with a new code.</summary>
public sealed class PnrTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task A_colliding_pnr_is_replaced_by_a_fresh_one()
    {
        var trip = await CreateBookableTripAsync(factory);
        factory.Pnrs.Enqueue("AAAAAA");
        var first = await BuyAsync((await PassengerAsync(factory)).Client, Request(trip.TripId, Success, P(1, GenderDto.Male)));

        factory.Pnrs.Enqueue("AAAAAA", "BBBBBB");
        var second = await BuyAsync((await PassengerAsync(factory)).Client, Request(trip.TripId, Success, P(4, GenderDto.Male)));

        Assert.Equal(("AAAAAA", "BBBBBB"), (first.Pnr, second.Pnr));
    }
}
