using BusTicket.Application.Bookings;
using BusTicket.Domain.Bookings;
using BusTicket.Domain.Common;
using BusTicket.Domain.Trips;

namespace BusTicket.UnitTests.Bookings;

public sealed class TripSeatTransitionTests
{
    private static readonly Guid BookingId = Guid.NewGuid();

    [Fact]
    public void Claim_sell_and_release_bump_the_version_each_time()
    {
        var seat = TestTrips.TwoPlusOne().Seat(2);

        seat.Claim(BookingId, Gender.Female);
        Assert.Equal((TripSeatStatus.Pending, Gender.Female, BookingId, 1), (seat.Status, seat.OccupantGender, seat.BookingId, seat.Version));

        seat.MarkSold(BookingId);
        Assert.Equal((TripSeatStatus.Sold, 2), (seat.Status, seat.Version));
    }

    [Fact]
    public void Release_returns_a_pending_seat_to_available()
    {
        var seat = TestTrips.TwoPlusOne().Seat(2);
        seat.Claim(BookingId, Gender.Male);

        seat.Release(BookingId);

        Assert.Equal((TripSeatStatus.Available, (Gender?)null, (Guid?)null, 2), (seat.Status, seat.OccupantGender, seat.BookingId, seat.Version));
    }

    [Fact]
    public void A_taken_seat_cannot_be_claimed_again()
    {
        var seat = TestTrips.TwoPlusOne().Seat(2);
        seat.Claim(BookingId, Gender.Male);

        Assert.Equal(TripSeat.UnavailableCode, Assert.Throws<DomainException>(() => seat.Claim(Guid.NewGuid(), Gender.Male)).Code);
    }

    [Fact]
    public void Only_the_claiming_booking_can_sell_or_release()
    {
        var seat = TestTrips.TwoPlusOne().Seat(2);
        seat.Claim(BookingId, Gender.Male);

        Assert.Throws<DomainException>(() => seat.MarkSold(Guid.NewGuid()));
        Assert.Throws<DomainException>(() => seat.Release(Guid.NewGuid()));
    }

    [Fact]
    public void Available_or_sold_seats_cannot_be_sold_or_released()
    {
        var available = TestTrips.TwoPlusOne().Seat(1);
        Assert.Throws<DomainException>(() => available.MarkSold(BookingId));
        Assert.Throws<DomainException>(() => available.Release(BookingId));

        var sold = TestTrips.TwoPlusOne().Seat(1);
        sold.Claim(BookingId, Gender.Male);
        sold.MarkSold(BookingId);
        Assert.Throws<DomainException>(() => sold.Release(BookingId));
    }

    [Fact]
    public void Touch_only_bumps_the_version()
    {
        var seat = TestTrips.TwoPlusOne().Seat(3);

        seat.Touch();

        Assert.Equal((TripSeatStatus.Available, 1), (seat.Status, seat.Version));
    }
}

public sealed class SeatClaimsTests
{
    [Fact]
    public void Claiming_a_seat_touches_its_unrequested_neighbour()
    {
        var trip = TestTrips.TwoPlusOne();
        var bookingId = Guid.NewGuid();

        var claimed = SeatClaims.Claim(bookingId, trip.Seats, [new SeatRequest(2, Gender.Female)]);

        Assert.Equal(trip.Seat(2), Assert.Single(claimed));
        Assert.Equal((TripSeatStatus.Pending, 1), (trip.Seat(2).Status, trip.Seat(2).Version));
        Assert.Equal((TripSeatStatus.Available, 1), (trip.Seat(3).Status, trip.Seat(3).Version));
        Assert.All(trip.Seats.Where(s => s.SeatNumber is not (2 or 3)), s => Assert.Equal(0, s.Version));
    }

    [Fact]
    public void A_requested_neighbour_is_claimed_not_touched()
    {
        var trip = TestTrips.TwoPlusOne();

        SeatClaims.Claim(Guid.NewGuid(), trip.Seats, [new SeatRequest(2, Gender.Female), new SeatRequest(3, Gender.Male)]);

        Assert.Equal(1, trip.Seat(2).Version);
        Assert.Equal(1, trip.Seat(3).Version);
    }

    [Fact]
    public void A_seat_without_neighbour_touches_nothing()
    {
        var trip = TestTrips.TwoPlusOne();

        SeatClaims.Claim(Guid.NewGuid(), trip.Seats, [new SeatRequest(1, Gender.Male)]);

        Assert.Equal(1, trip.Seats.Sum(s => s.Version));
    }

    [Fact]
    public void Claiming_a_taken_seat_fails()
    {
        var trip = TestTrips.TwoPlusOne();
        SeatClaims.Claim(Guid.NewGuid(), trip.Seats, [new SeatRequest(1, Gender.Male)]);

        Assert.Throws<DomainException>(() => SeatClaims.Claim(Guid.NewGuid(), trip.Seats, [new SeatRequest(1, Gender.Male)]));
    }
}

public sealed class BookingTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void A_new_booking_waits_for_payment()
    {
        var booking = Booking.Start(Guid.NewGuid(), Guid.NewGuid(), "key-12345678", "HASH", 1000m, Now);

        Assert.Equal((BookingStatus.PendingPayment, (string?)null, 0), (booking.Status, booking.Pnr, booking.Version));
        Assert.Empty(booking.Tickets);
    }

    [Fact]
    public void Confirm_assigns_the_pnr_and_issues_active_tickets()
    {
        var booking = Booking.Start(Guid.NewGuid(), Guid.NewGuid(), "key-12345678", "HASH", 1000m, Now);

        booking.Confirm(
            "ABC234",
            [new TicketDraft(Guid.NewGuid(), 2, "  Ayşe   Yılmaz ", Gender.Female), new TicketDraft(Guid.NewGuid(), 3, "Ali Veli", Gender.Male)],
            500m,
            Now);

        Assert.Equal((BookingStatus.Confirmed, "ABC234", Now, 1), (booking.Status, booking.Pnr, booking.ConfirmedAtUtc!.Value, booking.Version));
        Assert.Equal(["Ayşe Yılmaz", "Ali Veli"], booking.Tickets.Select(t => t.PassengerName));
        Assert.All(booking.Tickets, t => Assert.Equal((TicketStatus.Active, 500m, booking.Id), (t.Status, t.Price, t.BookingId)));
    }

    [Fact]
    public void Tickets_must_add_up_to_the_total()
    {
        var booking = Booking.Start(Guid.NewGuid(), Guid.NewGuid(), "key-12345678", "HASH", 1000m, Now);

        Assert.Throws<DomainException>(() =>
            booking.Confirm("ABC234", [new TicketDraft(Guid.NewGuid(), 2, "Ali Veli", Gender.Male)], 500m, Now));
    }

    [Fact]
    public void Fail_records_the_reason()
    {
        var booking = Booking.Start(Guid.NewGuid(), Guid.NewGuid(), "key-12345678", "HASH", 500m, Now);

        booking.Fail("payment_declined");

        Assert.Equal((BookingStatus.Failed, "payment_declined", 1), (booking.Status, booking.FailureCode, booking.Version));
    }

    [Fact]
    public void Only_a_pending_booking_can_change()
    {
        var confirmed = Booking.Start(Guid.NewGuid(), Guid.NewGuid(), "key-12345678", "HASH", 500m, Now);
        confirmed.Confirm("ABC234", [new TicketDraft(Guid.NewGuid(), 1, "Ali Veli", Gender.Male)], 500m, Now);
        var failed = Booking.Start(Guid.NewGuid(), Guid.NewGuid(), "key-12345678", "HASH", 500m, Now);
        failed.Fail("booking_expired");

        Assert.Throws<DomainException>(() => confirmed.Fail("booking_expired"));
        Assert.Throws<DomainException>(() => failed.Confirm("ABC234", [new TicketDraft(Guid.NewGuid(), 1, "Ali Veli", Gender.Male)], 500m, Now));
        Assert.Throws<DomainException>(() => failed.Fail("payment_declined"));
    }

    [Fact]
    public void Compensation_refunds_the_whole_successful_payment_once()
    {
        var payment = Payment.Succeeded(Guid.NewGuid(), 1500m, "fake_ch_1", Now);

        var refund = Refund.Compensation(payment, Now);

        Assert.Equal((1500m, 100, RefundReason.Compensation, RefundStatus.Pending, (Guid?)null),
            (refund.Amount, refund.RatePercent, refund.Reason, refund.Status, refund.TicketId));
        refund.MarkSucceeded();
        Assert.Throws<InvalidOperationException>(refund.MarkFailed);
        Assert.Throws<InvalidOperationException>(() => Refund.Compensation(Payment.Declined(Guid.NewGuid(), 10m, "payment_declined", Now), Now));
    }
}

public sealed class BookingReferenceTests
{
    [Fact]
    public void Generated_pnrs_use_six_unambiguous_characters()
    {
        var generator = new RandomPnrGenerator();

        var pnrs = Enumerable.Range(0, 2000).Select(_ => generator.Generate()).ToList();

        Assert.All(pnrs, p => Assert.True(BookingReference.IsWellFormed(p), p));
        Assert.DoesNotContain(pnrs, p => p.IndexOfAny(['0', 'O', '1', 'I']) >= 0);
        Assert.True(pnrs.Distinct().Count() > 1990);
    }

    [Theory]
    [InlineData("ABC234", true)]
    [InlineData("abc234", false)]
    [InlineData("ABC23", false)]
    [InlineData("ABCO34", false)]
    [InlineData("ABC1I4", false)]
    [InlineData(null, false)]
    public void Well_formedness(string? value, bool expected) => Assert.Equal(expected, BookingReference.IsWellFormed(value));

    [Fact]
    public void Lookup_input_is_trimmed_and_upper_cased() => Assert.Equal("ABC234", BookingReference.Normalize("  abc234 "));
}

public sealed class BookingRequestHashTests
{
    private static readonly Guid TripId = Guid.NewGuid();

    [Fact]
    public void Same_request_in_any_passenger_order_has_the_same_hash() =>
        Assert.Equal(
            BookingRequestHash.Compute(TripId, [(2, Gender.Female, "Ayşe"), (3, Gender.Male, "Ali")]),
            BookingRequestHash.Compute(TripId, [(3, Gender.Male, "Ali"), (2, Gender.Female, " Ayşe ")]));

    [Fact]
    public void Any_change_gives_another_hash()
    {
        var original = BookingRequestHash.Compute(TripId, [(2, Gender.Female, "Ayşe")]);

        Assert.NotEqual(original, BookingRequestHash.Compute(TripId, [(3, Gender.Female, "Ayşe")]));
        Assert.NotEqual(original, BookingRequestHash.Compute(TripId, [(2, Gender.Male, "Ayşe")]));
        Assert.NotEqual(original, BookingRequestHash.Compute(TripId, [(2, Gender.Female, "Ayşe Yılmaz")]));
        Assert.NotEqual(original, BookingRequestHash.Compute(Guid.NewGuid(), [(2, Gender.Female, "Ayşe")]));
        Assert.Equal(64, original.Length);
    }
}
