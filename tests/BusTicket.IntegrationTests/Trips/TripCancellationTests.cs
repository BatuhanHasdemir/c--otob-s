using System.Net;
using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Trips;
using BusTicket.Domain.Bookings;
using BusTicket.Domain.Common;
using BusTicket.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.BookingTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.FleetTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.TicketTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.TripTestHelpers;

namespace BusTicket.IntegrationTests.Trips;

/// <summary>
/// PLAN.md §5.4: the company cancels a trip; every active ticket becomes CancelledByCompany with a 100 %
/// refund. Purchases still paying are compensated by the purchase flow itself (§6.1-f).
/// </summary>
public sealed class TripCancellationTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    private static readonly TicketRefundDto FullRefund480 =
        new(480m, 100, RefundReasonDto.TripCancellation, RefundStatusDto.Succeeded);

    [Fact]
    public async Task Cancelling_a_trip_refunds_every_active_ticket_in_full()
    {
        var trip = await CreateBookableTripAsync(factory, price: 480m);
        var first = await PassengerAsync(factory);
        var second = await PassengerAsync(factory);
        var family = await BuyAsync(first.Client, Request(trip.TripId, Success, P(2, GenderDto.Female), P(3, GenderDto.Female)));
        var single = await BuyAsync(second.Client, Request(trip.TripId, Success, P(1, GenderDto.Male)));
        var early = await CancelTicketAsync(first.Client, family.Seat(3).TicketId);
        var refundsBefore = factory.Payments.RefundCount;

        var result = await CancelTripAsync(trip.Admin.Client, trip.TripId);

        Assert.Equal(
            (TripStatusDto.Cancelled, 2, 960m, 0),
            (result.Trip.Status, result.CancelledTicketCount, result.RefundedAmount, result.FailedRefundCount));
        Assert.Equal(refundsBefore + 2, factory.Payments.RefundCount);

        var familyAfter = await GetBookingAsync(first.Client, family.Pnr!);
        var singleAfter = await GetBookingAsync(second.Client, single.Pnr!);
        Assert.Equal((TripStatusDto.Cancelled, TripStatusDto.Cancelled), (familyAfter.Trip.Status, singleAfter.Trip.Status));
        Assert.Equal((TicketStatusDto.CancelledByCompany, FullRefund480), (familyAfter.Seat(2).Status, familyAfter.Seat(2).Refund));
        Assert.Equal((TicketStatusDto.CancelledByCompany, FullRefund480), (singleAfter.Seat(1).Status, singleAfter.Seat(1).Refund));

        // The ticket the passenger had already cancelled keeps its own, single refund.
        Assert.Equal((TicketStatusDto.CancelledByPassenger, early.Refund), (familyAfter.Seat(3).Status, familyAfter.Seat(3).Refund));
        Assert.Equal(3, await RefundCountAsync(trip.TripId));
    }

    [Fact]
    public async Task A_cancelled_trip_is_no_longer_listed_or_sold_but_the_company_still_sees_it()
    {
        var trip = await CreateBookableTripAsync(factory);
        await CancelTripAsync(trip.Admin.Client, trip.TripId);

        var purchase = await PostBookingAsync((await PassengerAsync(factory)).Client, Request(trip.TripId, Success, P(1, GenderDto.Male)));
        Assert.Equal(HttpStatusCode.Conflict, purchase.StatusCode);
        Assert.Equal(ErrorCodes.TripUnavailable, await ReadErrorCodeAsync(purchase));

        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateClient().GetAsync($"/api/trips/{trip.TripId}/seats", Ct)).StatusCode);
        var day = TurkeyTime.ToLocalDate(trip.Trip.DepartureUtc);
        var search = await GetAsync<PagedResult<TripSummaryDto>>(
            factory.CreateClient(),
            $"/api/trips?originCityId={trip.Trip.OriginCityId}&destinationCityId={trip.Trip.DestinationCityId}&date={day:yyyy-MM-dd}");
        Assert.DoesNotContain(search.Items, t => t.TripId == trip.TripId);

        var own = await GetAsync<CompanyTripDto>(trip.Admin.Client, $"/api/company/trips/{trip.TripId}");
        Assert.Equal(TripStatusDto.Cancelled, own.Status);
    }

    [Fact]
    public async Task A_trip_is_cancelled_only_once()
    {
        var trip = await CreateBookableTripAsync(factory);

        var result = await CancelTripAsync(trip.Admin.Client, trip.TripId);
        var again = await PostCancelTripAsync(trip.Admin.Client, trip.TripId);

        Assert.Equal((0, 0m, 0), (result.CancelledTicketCount, result.RefundedAmount, result.FailedRefundCount));
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal(ErrorCodes.TripAlreadyCancelled, await ReadErrorCodeAsync(again));
    }

    [Fact]
    public async Task A_departed_trip_cannot_be_cancelled()
    {
        var trip = await CreateBookableTripAsync(factory, daysAhead: 1);
        var passenger = await PassengerAsync(factory);
        var booking = await BuyAsync(passenger.Client, Request(trip.TripId, Success, P(1, GenderDto.Male)));

        factory.Clock.TravelTo(trip.Trip.DepartureUtc, TimeSpan.FromHours(-1));
        HttpResponseMessage response;
        try
        {
            response = await PostCancelTripAsync(trip.Admin.Client, trip.TripId);
        }
        finally
        {
            factory.Clock.Reset();
        }

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(ErrorCodes.TripDeparted, await ReadErrorCodeAsync(response));
        var after = await GetBookingAsync(passenger.Client, booking.Pnr!);
        Assert.Equal((TripStatusDto.Scheduled, TicketStatusDto.Active), (after.Trip.Status, after.Seat(1).Status));
    }

    [Fact]
    public async Task Only_the_owning_company_can_cancel_its_trip()
    {
        var trip = await CreateBookableTripAsync(factory);
        var otherCompany = await CompanyAdminAsync(factory);

        Assert.Equal(HttpStatusCode.NotFound, (await PostCancelTripAsync(otherCompany.Client, trip.TripId)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostCancelTripAsync(trip.Admin.Client, Guid.NewGuid())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PostCancelTripAsync((await PassengerAsync(factory)).Client, trip.TripId)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PostCancelTripAsync(await PlatformAdminClientAsync(factory), trip.TripId)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostCancelTripAsync(factory.CreateClient(), trip.TripId)).StatusCode);

        var own = await GetAsync<CompanyTripDto>(trip.Admin.Client, $"/api/company/trips/{trip.TripId}");
        Assert.Equal(TripStatusDto.Scheduled, own.Status);
    }

    [Fact]
    public async Task Tickets_of_a_cancelled_trip_cannot_be_cancelled_again_or_printed()
    {
        var trip = await CreateBookableTripAsync(factory);
        var passenger = await PassengerAsync(factory);
        var ticketId = (await BuyAsync(passenger.Client, Request(trip.TripId, Success, P(1, GenderDto.Male)))).Seat(1).TicketId;
        await CancelTripAsync(trip.Admin.Client, trip.TripId);

        var cancel = await PostCancelTicketAsync(passenger.Client, ticketId);
        var pdf = await GetPdfAsync(passenger.Client, ticketId);

        Assert.Equal((HttpStatusCode.Conflict, HttpStatusCode.Conflict), (cancel.StatusCode, pdf.StatusCode));
        Assert.Equal(ErrorCodes.TicketNotActive, await ReadErrorCodeAsync(cancel));
        Assert.Equal(1, await RefundCountAsync(trip.TripId));
    }

    [Fact]
    public async Task Rejected_refunds_are_counted_and_the_trip_stays_cancelled()
    {
        var trip = await CreateBookableTripAsync(factory);
        var passenger = await PassengerAsync(factory);
        var booking = await BuyAsync(passenger.Client, Request(trip.TripId, Success, P(1, GenderDto.Male)));

        factory.Payments.RejectRefunds = true;
        TripCancellationDto result;
        try
        {
            result = await CancelTripAsync(trip.Admin.Client, trip.TripId);
        }
        finally
        {
            factory.Payments.RejectRefunds = false;
        }

        Assert.Equal((TripStatusDto.Cancelled, 1, 1), (result.Trip.Status, result.CancelledTicketCount, result.FailedRefundCount));
        var after = await GetBookingAsync(passenger.Client, booking.Pnr!);
        Assert.Equal((TicketStatusDto.CancelledByCompany, RefundStatusDto.Failed), (after.Seat(1).Status, after.Seat(1).Refund?.Status));
    }

    [Fact]
    public async Task A_trip_cancelled_while_a_payment_is_in_flight_compensates_the_payment()
    {
        var trip = await CreateBookableTripAsync(factory, price: 520m);
        var passenger = await PassengerAsync(factory);
        HttpStatusCode? tripCancel = null;
        factory.Payments.DuringNextCharge(async _ =>
            tripCancel = (await PostCancelTripAsync(trip.Admin.Client, trip.TripId)).StatusCode);

        var response = await PostBookingAsync(passenger.Client, Request(trip.TripId, Success, P(1, GenderDto.Male)));

        Assert.Equal(HttpStatusCode.OK, tripCancel);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.TripUnavailable, await ReadErrorCodeAsync(response));
        var (booking, refund, tickets) = await QueryAsync(factory, async db =>
        {
            var b = await db.Bookings.SingleAsync(x => x.UserId == passenger.Auth.User.Id, Ct);
            var p = await db.Payments.SingleAsync(x => x.BookingId == b.Id, Ct);
            return (b, await db.Refunds.SingleAsync(r => r.PaymentId == p.Id, Ct), await db.Tickets.CountAsync(t => t.BookingId == b.Id, Ct));
        });
        Assert.Equal((BookingStatus.Failed, ErrorCodes.TripUnavailable, 0), (booking.Status, booking.FailureCode, tickets));
        Assert.Equal((RefundReason.Compensation, 520m, RefundStatus.Succeeded), (refund.Reason, refund.Amount, refund.Status));
    }

    [Fact]
    public async Task Passenger_and_company_cancelling_at_once_refund_each_ticket_once()
    {
        // A few rounds so both orders get a chance; each must end consistent either way.
        for (var round = 0; round < 4; round++)
        {
            var trip = await CreateBookableTripAsync(factory, price: 500m);
            var passenger = await PassengerAsync(factory);
            var booking = await BuyAsync(passenger.Client, Request(trip.TripId, Success, P(1, GenderDto.Male), P(4, GenderDto.Male)));

            var passengerCancel = PostCancelTicketAsync(passenger.Client, booking.Seat(1).TicketId);
            var companyCancel = PostCancelTripAsync(trip.Admin.Client, trip.TripId);
            var (passengerResponse, companyResponse) = (await passengerCancel, await companyCancel);

            Assert.Equal(HttpStatusCode.OK, companyResponse.StatusCode);
            Assert.Contains(passengerResponse.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict });

            var passengerWon = passengerResponse.StatusCode == HttpStatusCode.OK;
            if (!passengerWon)
            {
                Assert.Equal(ErrorCodes.TicketNotActive, await ReadErrorCodeAsync(passengerResponse));
            }

            var after = await GetBookingAsync(passenger.Client, booking.Pnr!);
            Assert.Equal(
                passengerWon ? (TicketStatusDto.CancelledByPassenger, 90) : (TicketStatusDto.CancelledByCompany, 100),
                (after.Seat(1).Status, after.Seat(1).Refund!.RatePercent));
            Assert.Equal((TicketStatusDto.CancelledByCompany, 100), (after.Seat(4).Status, after.Seat(4).Refund!.RatePercent));
            Assert.Equal(2, await RefundCountAsync(trip.TripId));
        }
    }

    /// <summary>Ticket refunds of all bookings of the trip.</summary>
    private Task<int> RefundCountAsync(Guid tripId) =>
        QueryAsync(factory, db => (
                from refund in db.Refunds
                join ticket in db.Tickets on refund.TicketId equals ticket.Id
                join booking in db.Bookings on ticket.BookingId equals booking.Id
                where booking.TripId == tripId
                select refund.Id)
            .CountAsync(Ct));
}
