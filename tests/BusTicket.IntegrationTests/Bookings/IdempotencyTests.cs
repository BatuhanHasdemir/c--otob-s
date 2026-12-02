using System.Net;
using BusTicket.Application.Contracts.Bookings;
using BusTicket.Application.Contracts.Common;
using BusTicket.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.BookingTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.TripTestHelpers;

namespace BusTicket.IntegrationTests.Bookings;

/// <summary>PLAN.md §6.2 / §11: one booking per (user, Idempotency-Key).</summary>
public sealed class IdempotencyTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task Repeating_a_request_returns_the_first_result_without_a_second_charge()
    {
        var trip = await CreateBookableTripAsync(factory);
        var passenger = await PassengerAsync(factory);
        var key = NewKey();
        var request = Request(trip.TripId, Success, P(2, GenderDto.Female, "Ayşe"), P(3, GenderDto.Male, "Ali"));
        var chargesBefore = factory.Payments.ChargeCount;

        var first = await PostBookingAsync(passenger.Client, request, key);
        // Same request, passengers listed in another order: still the same purchase.
        var second = await PostBookingAsync(passenger.Client, Request(trip.TripId, Success, P(3, GenderDto.Male, "Ali"), P(2, GenderDto.Female, "Ayşe")), key);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.False(first.Headers.Contains("Idempotent-Replayed"));
        Assert.Equal("true", Assert.Single(second.Headers.GetValues("Idempotent-Replayed")));
        AssertSameBooking(await ReadAsync<BookingDto>(first), await ReadAsync<BookingDto>(second));
        Assert.Equal(chargesBefore + 1, factory.Payments.ChargeCount);
        Assert.Equal(1, await QueryAsync(factory, db => db.Bookings.CountAsync(b => b.UserId == passenger.Auth.User.Id, Ct)));
    }

    [Fact]
    public async Task Same_key_with_a_different_request_is_422()
    {
        var trip = await CreateBookableTripAsync(factory);
        var passenger = await PassengerAsync(factory);
        var key = NewKey();
        await BuyAsync(passenger.Client, Request(trip.TripId, Success, P(1, GenderDto.Male)), key);

        var response = await PostBookingAsync(passenger.Client, Request(trip.TripId, Success, P(4, GenderDto.Male)), key);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("idempotency_key_reuse", await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task A_failed_booking_gives_the_same_error_again_and_needs_a_new_key_to_retry()
    {
        var trip = await CreateBookableTripAsync(factory);
        var passenger = await PassengerAsync(factory);
        var key = NewKey();
        var first = await PostBookingAsync(passenger.Client, Request(trip.TripId, "tok_insufficient_funds", P(1, GenderDto.Male)), key);
        var chargesAfterFirst = factory.Payments.ChargeCount;

        var repeated = await PostBookingAsync(passenger.Client, Request(trip.TripId, "tok_insufficient_funds", P(1, GenderDto.Male)), key);
        // Changing only the payment token does not change the request fingerprint: still the failed booking.
        var otherToken = await PostBookingAsync(passenger.Client, Request(trip.TripId, Success, P(1, GenderDto.Male)), key);
        var newKey = await PostBookingAsync(passenger.Client, Request(trip.TripId, Success, P(1, GenderDto.Male)), NewKey());

        Assert.Equal(HttpStatusCode.PaymentRequired, first.StatusCode);
        Assert.Equal(HttpStatusCode.PaymentRequired, repeated.StatusCode);
        Assert.Equal("payment_insufficient_funds", await ReadErrorCodeAsync(repeated));
        Assert.Equal("payment_insufficient_funds", await ReadErrorCodeAsync(otherToken));
        Assert.Equal(chargesAfterFirst + 1, factory.Payments.ChargeCount);
        Assert.Equal(HttpStatusCode.Created, newKey.StatusCode);
    }

    [Fact]
    public async Task A_repeat_while_the_first_request_is_still_paying_is_409()
    {
        var trip = await CreateBookableTripAsync(factory);
        var passenger = await PassengerAsync(factory);
        var key = NewKey();
        var request = Request(trip.TripId, Success, P(1, GenderDto.Male));
        HttpResponseMessage? duringPayment = null;
        factory.Payments.DuringNextCharge(async _ => duringPayment = await PostBookingAsync(passenger.Client, request, key));

        var first = await PostBookingAsync(passenger.Client, request, key);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.NotNull(duringPayment);
        Assert.Equal(HttpStatusCode.Conflict, duringPayment.StatusCode);
        Assert.Equal("request_in_progress", await ReadErrorCodeAsync(duringPayment));
    }

    [Fact]
    public async Task Keys_belong_to_one_user()
    {
        var trip = await CreateBookableTripAsync(factory);
        var key = NewKey();

        var first = await PostBookingAsync((await PassengerAsync(factory)).Client, Request(trip.TripId, Success, P(1, GenderDto.Male)), key);
        var second = await PostBookingAsync((await PassengerAsync(factory)).Client, Request(trip.TripId, Success, P(4, GenderDto.Male)), key);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
    }
}
