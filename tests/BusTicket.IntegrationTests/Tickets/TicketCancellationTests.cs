using System.Globalization;
using System.Net;
using System.Text;
using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Trips;
using BusTicket.Domain.Bookings;
using BusTicket.Domain.Common;
using BusTicket.Domain.Trips;
using BusTicket.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.BookingTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.FleetTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.TicketTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.TripTestHelpers;

namespace BusTicket.IntegrationTests.Tickets;

/// <summary>
/// PLAN.md §5.3: a passenger cancels one of their tickets; the seat is freed and the policy's share of the
/// price is refunded (default ≥ 12 h: 90 %, 2–12 h: 50 %, under 2 h: nothing).
/// </summary>
public sealed class TicketCancellationTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task Cancelling_early_refunds_90_percent_and_frees_the_seat()
    {
        var trip = await CreateBookableTripAsync(factory, price: 500m);
        var passenger = await PassengerAsync(factory);
        var booking = await BuyAsync(
            passenger.Client, Request(trip.TripId, Success, P(2, GenderDto.Female, "Ayşe Yılmaz"), P(3, GenderDto.Female, "Elif Yılmaz")));
        var refundsBefore = factory.Payments.RefundCount;

        var result = await CancelTicketAsync(passenger.Client, booking.Seat(2).TicketId);

        Assert.Equal((TicketStatusDto.CancelledByPassenger, 90, 450m), (result.Status, result.RatePercent, result.RefundAmount));
        Assert.Equal(new TicketRefundDto(450m, 90, RefundReasonDto.PassengerCancellation, RefundStatusDto.Succeeded), result.Refund);
        Assert.Equal(refundsBefore + 1, factory.Payments.RefundCount);

        var (seat, refund) = await QueryAsync(factory, async db => (
            await db.TripSeats.SingleAsync(s => s.TripId == trip.TripId && s.SeatNumber == 2, Ct),
            await db.Refunds.SingleAsync(r => r.TicketId == result.TicketId, Ct)));
        Assert.Equal((TripSeatStatus.Available, (Guid?)null, (Gender?)null), (seat.Status, seat.BookingId, seat.OccupantGender));
        Assert.Equal((450m, RefundStatus.Succeeded), (refund.Amount, refund.Status));

        // The booking keeps both tickets: the cancelled one with its refund, the other untouched.
        var after = await GetBookingAsync(passenger.Client, booking.Pnr!);
        Assert.Equal((TicketStatusDto.CancelledByPassenger, result.Refund), (after.Seat(2).Status, after.Seat(2).Refund));
        Assert.Equal((TicketStatusDto.Active, (TicketRefundDto?)null), (after.Seat(3).Status, after.Seat(3).Refund));
        Assert.Equal(TripStatusDto.Scheduled, after.Trip.Status);

        // The freed seat is on sale again (its neighbour is a woman, so a woman buys it).
        Assert.Equal(SeatAvailability.Available, (await SeatMapAsync(factory, trip.TripId)).Seats[1].Status);
        await BuyAsync((await PassengerAsync(factory)).Client, Request(trip.TripId, Success, P(2, GenderDto.Female)));
    }

    [Theory]
    [InlineData(6, 50, "325.03")] // 650.05 × 50 % = 325.025, rounded half away from zero
    [InlineData(1, 0, "0")]
    public async Task The_refund_rate_follows_the_time_left(int hoursLeft, int rate, string amount)
    {
        var trip = await CreateBookableTripAsync(factory, price: 650.05m, daysAhead: 2);
        var passenger = await PassengerAsync(factory);
        var booking = await BuyAsync(passenger.Client, Request(trip.TripId, Success, P(1, GenderDto.Male)));
        var refundsBefore = factory.Payments.RefundCount;

        factory.Clock.TravelTo(trip.Trip.DepartureUtc, TimeSpan.FromHours(hoursLeft));
        TicketCancellationDto result;
        try
        {
            result = await CancelTicketAsync(passenger.Client, booking.Seat(1).TicketId);
        }
        finally
        {
            factory.Clock.Reset();
        }

        var refunded = rate > 0;
        Assert.Equal((rate, decimal.Parse(amount, CultureInfo.InvariantCulture)), (result.RatePercent, result.RefundAmount));
        Assert.Equal(refunded, result.Refund is not null);
        Assert.Equal(refunded ? refundsBefore + 1 : refundsBefore, factory.Payments.RefundCount);

        var (refundRows, seatStatus) = await QueryAsync(factory, async db => (
            await db.Refunds.CountAsync(r => r.TicketId == result.TicketId, Ct),
            await db.TripSeats.Where(s => s.TripId == trip.TripId && s.SeatNumber == 1).Select(s => s.Status).SingleAsync(Ct)));
        Assert.Equal(refunded ? 1 : 0, refundRows);
        Assert.Equal(TripSeatStatus.Available, seatStatus); // freed even without a refund
    }

    [Fact]
    public async Task The_quote_shows_what_the_cancellation_refunds_and_changes_nothing()
    {
        var trip = await CreateBookableTripAsync(factory, price: 640m);
        var passenger = await PassengerAsync(factory);
        var booking = await BuyAsync(passenger.Client, Request(trip.TripId, Success, P(1, GenderDto.Male)));
        var ticketId = booking.Seat(1).TicketId;

        var response = await GetQuoteAsync(passenger.Client, ticketId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var quote = await ReadAsync<RefundQuoteDto>(response);
        Assert.Equal(
            (ticketId, 640m, 90, 576m, trip.Trip.DepartureUtc),
            (quote.TicketId, quote.Price, quote.RatePercent, quote.RefundAmount, quote.DepartureUtc));
        Assert.Equal(0, await QueryAsync(factory, db => db.Refunds.CountAsync(r => r.TicketId == ticketId, Ct)));
        Assert.Equal(TicketStatusDto.Active, (await GetBookingAsync(passenger.Client, booking.Pnr!)).Seat(1).Status);

        Assert.Equal(quote.RefundAmount, (await CancelTicketAsync(passenger.Client, ticketId)).RefundAmount);

        var afterCancel = await GetQuoteAsync(passenger.Client, ticketId);
        Assert.Equal(HttpStatusCode.Conflict, afterCancel.StatusCode);
        Assert.Equal(ErrorCodes.TicketNotActive, await ReadErrorCodeAsync(afterCancel));
    }

    [Fact]
    public async Task A_second_cancellation_is_a_conflict_and_refunds_nothing_more()
    {
        var trip = await CreateBookableTripAsync(factory);
        var passenger = await PassengerAsync(factory);
        var ticketId = (await BuyAsync(passenger.Client, Request(trip.TripId, Success, P(1, GenderDto.Male)))).Seat(1).TicketId;
        await CancelTicketAsync(passenger.Client, ticketId);
        var refundsBefore = factory.Payments.RefundCount;

        var response = await PostCancelTicketAsync(passenger.Client, ticketId);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.TicketNotActive, await ReadErrorCodeAsync(response));
        Assert.Equal(refundsBefore, factory.Payments.RefundCount);
        Assert.Equal(1, await QueryAsync(factory, db => db.Refunds.CountAsync(r => r.TicketId == ticketId, Ct)));
    }

    [Fact]
    public async Task Simultaneous_cancellations_of_one_ticket_refund_it_once()
    {
        var trip = await CreateBookableTripAsync(factory);
        var passenger = await PassengerAsync(factory);
        var ticketId = (await BuyAsync(passenger.Client, Request(trip.TripId, Success, P(1, GenderDto.Male)))).Seat(1).TicketId;
        var refundsBefore = factory.Payments.RefundCount;

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => PostCancelTicketAsync(passenger.Client, ticketId)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        // The losers waited for the winner's write lock and then saw a cancelled ticket: a clean business
        // answer, not a concurrency failure of the save.
        foreach (var loser in responses.Where(r => r.StatusCode != HttpStatusCode.OK))
        {
            Assert.Equal(HttpStatusCode.Conflict, loser.StatusCode);
            Assert.Equal(ErrorCodes.TicketNotActive, await ReadErrorCodeAsync(loser));
        }

        Assert.Equal(refundsBefore + 1, factory.Payments.RefundCount);
        Assert.Equal(1, await QueryAsync(factory, db => db.Refunds.CountAsync(r => r.TicketId == ticketId, Ct)));
    }

    [Fact]
    public async Task The_database_refuses_a_second_refund_for_one_ticket()
    {
        var trip = await CreateBookableTripAsync(factory);
        var passenger = await PassengerAsync(factory);
        var ticketId = (await BuyAsync(passenger.Client, Request(trip.TripId, Success, P(1, GenderDto.Male)))).Seat(1).TicketId;
        await CancelTicketAsync(passenger.Client, ticketId);

        // The service never does this; the unique index on Refunds.TicketId is the net if a bug ever did.
        await Assert.ThrowsAsync<DbUpdateException>(() => QueryAsync(factory, async db =>
        {
            var ticket = await db.Tickets.SingleAsync(t => t.Id == ticketId, Ct);
            var payment = await db.Payments.SingleAsync(p => p.BookingId == ticket.BookingId, Ct);
            db.Refunds.Add(Refund.ForTicket(payment, ticket, 100, RefundReason.TripCancellation, DateTime.UtcNow));
            return await db.SaveChangesAsync(Ct);
        }));
    }

    [Fact]
    public async Task A_refund_the_provider_rejects_is_recorded_as_failed_and_the_ticket_stays_cancelled()
    {
        var trip = await CreateBookableTripAsync(factory);
        var passenger = await PassengerAsync(factory);
        var booking = await BuyAsync(passenger.Client, Request(trip.TripId, Success, P(1, GenderDto.Male)));

        factory.Payments.RejectRefunds = true;
        TicketCancellationDto result;
        try
        {
            result = await CancelTicketAsync(passenger.Client, booking.Seat(1).TicketId);
        }
        finally
        {
            factory.Payments.RejectRefunds = false;
        }

        Assert.Equal((TicketStatusDto.CancelledByPassenger, RefundStatusDto.Failed), (result.Status, result.Refund?.Status));
        var after = await GetBookingAsync(passenger.Client, booking.Pnr!);
        Assert.Equal((TicketStatusDto.CancelledByPassenger, RefundStatusDto.Failed), (after.Seat(1).Status, after.Seat(1).Refund?.Status));
    }

    [Fact]
    public async Task Another_passengers_ticket_is_not_found()
    {
        var trip = await CreateBookableTripAsync(factory);
        var owner = await PassengerAsync(factory);
        var booking = await BuyAsync(owner.Client, Request(trip.TripId, Success, P(1, GenderDto.Male)));
        var ticketId = booking.Seat(1).TicketId;
        var stranger = await PassengerAsync(factory);

        HttpResponseMessage[] responses =
        [
            await PostCancelTicketAsync(stranger.Client, ticketId),
            await GetQuoteAsync(stranger.Client, ticketId),
            await GetPdfAsync(stranger.Client, ticketId),
            await PostCancelTicketAsync(owner.Client, Guid.NewGuid()),
        ];

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        Assert.Equal(TicketStatusDto.Active, (await GetBookingAsync(owner.Client, booking.Pnr!)).Seat(1).Status);
    }

    [Fact]
    public async Task Only_passengers_use_the_ticket_endpoints()
    {
        var trip = await CreateBookableTripAsync(factory);
        var passenger = await PassengerAsync(factory);
        var ticketId = (await BuyAsync(passenger.Client, Request(trip.TripId, Success, P(1, GenderDto.Male)))).Seat(1).TicketId;

        Assert.Equal(HttpStatusCode.Unauthorized, (await PostCancelTicketAsync(factory.CreateClient(), ticketId)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PostCancelTicketAsync(trip.Admin.Client, ticketId)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await GetPdfAsync(await PlatformAdminClientAsync(factory), ticketId)).StatusCode);
    }

    [Fact]
    public async Task After_departure_a_ticket_cannot_be_cancelled_but_still_prints()
    {
        var trip = await CreateBookableTripAsync(factory, daysAhead: 1);
        var passenger = await PassengerAsync(factory);
        var ticketId = (await BuyAsync(passenger.Client, Request(trip.TripId, Success, P(1, GenderDto.Male)))).Seat(1).TicketId;

        factory.Clock.TravelTo(trip.Trip.DepartureUtc, TimeSpan.FromMinutes(-30));
        HttpResponseMessage cancel, quote, pdf;
        try
        {
            cancel = await PostCancelTicketAsync(passenger.Client, ticketId);
            quote = await GetQuoteAsync(passenger.Client, ticketId);
            pdf = await GetPdfAsync(passenger.Client, ticketId);
        }
        finally
        {
            factory.Clock.Reset();
        }

        Assert.Equal((HttpStatusCode.UnprocessableEntity, HttpStatusCode.UnprocessableEntity), (cancel.StatusCode, quote.StatusCode));
        Assert.Equal(ErrorCodes.TripDeparted, await ReadErrorCodeAsync(cancel));
        Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
    }
}

/// <summary>The ticket as a PDF with a QR code (active tickets only).</summary>
public sealed class TicketPdfTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task An_active_ticket_downloads_as_a_pdf()
    {
        var trip = await CreateBookableTripAsync(factory);
        var passenger = await PassengerAsync(factory);
        var booking = await BuyAsync(passenger.Client, Request(trip.TripId, Success, P(4, GenderDto.Female, "Çağla Öztürk")));

        var response = await GetPdfAsync(passenger.Client, booking.Seat(4).TicketId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
        var disposition = response.Content.Headers.ContentDisposition;
        Assert.Equal($"bilet-{booking.Pnr}-koltuk-4.pdf", disposition?.FileNameStar ?? disposition?.FileName?.Trim('"'));
        Assert.True(response.Headers.CacheControl?.NoStore);

        var bytes = await response.Content.ReadAsByteArrayAsync(Ct);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
        Assert.InRange(bytes.Length, 1_000, 2_000_000);
    }

    [Fact]
    public async Task A_cancelled_ticket_has_no_pdf()
    {
        var trip = await CreateBookableTripAsync(factory);
        var passenger = await PassengerAsync(factory);
        var ticketId = (await BuyAsync(passenger.Client, Request(trip.TripId, Success, P(1, GenderDto.Male)))).Seat(1).TicketId;
        await CancelTicketAsync(passenger.Client, ticketId);

        var response = await GetPdfAsync(passenger.Client, ticketId);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.TicketNotActive, await ReadErrorCodeAsync(response));
    }
}
