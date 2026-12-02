using BusTicket.Domain.Bookings;
using BusTicket.Domain.Common;
using BusTicket.Domain.Trips;

namespace BusTicket.UnitTests.Bookings;

public sealed class RefundPolicyTests
{
    private static readonly DateTime Departure = new(2027, 1, 4, 7, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(48 * 60, 90)]
    [InlineData(12 * 60, 90)] // exactly 12 h: the boundary belongs to the higher rate
    [InlineData(12 * 60 - 1, 50)]
    [InlineData(2 * 60, 50)] // exactly 2 h
    [InlineData(2 * 60 - 1, 0)]
    [InlineData(1, 0)]
    public void Default_schedule_follows_the_plan(int minutesBeforeDeparture, int expectedRate)
    {
        var now = Departure.AddMinutes(-minutesBeforeDeparture);

        Assert.Equal(expectedRate, RefundPolicy.Default.RateFor(Departure, now));
    }

    [Fact]
    public void One_tick_before_the_boundary_is_already_the_lower_rate()
    {
        var now = Departure - TimeSpan.FromHours(12) + TimeSpan.FromTicks(1);

        Assert.Equal(50, RefundPolicy.Default.RateFor(Departure, now));
    }

    [Theory]
    [InlineData("500.00", 90, "450.00")]
    [InlineData("650.05", 50, "325.03")] // 325.025 → half rounds away from zero
    [InlineData("0.01", 50, "0.01")] // 0.005 → 0.01
    [InlineData("333.33", 90, "300.00")] // 299.997
    [InlineData("1234.56", 100, "1234.56")]
    [InlineData("750.00", 0, "0.00")]
    public void Amounts_are_rounded_to_kurus_half_away_from_zero(string price, int rate, string expected)
    {
        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture),
            RefundPolicy.Amount(decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture), rate));
    }

    [Fact]
    public void Tiers_are_ordered_from_the_longest_notice()
    {
        var policy = new RefundPolicy([new RefundTier(TimeSpan.FromHours(2), 50), new RefundTier(TimeSpan.FromHours(24), 100)]);

        Assert.Equal([TimeSpan.FromHours(24), TimeSpan.FromHours(2)], policy.Tiers.Select(t => t.MinTimeBeforeDeparture));
        Assert.Equal(100, policy.RateFor(Departure, Departure.AddDays(-2)));
    }

    public static TheoryData<RefundTier[]> BrokenSchedules => new()
    {
        new[] { new RefundTier(TimeSpan.Zero, 50) },
        new[] { new RefundTier(TimeSpan.FromHours(-1), 50) },
        new[] { new RefundTier(TimeSpan.FromHours(2), 101) },
        new[] { new RefundTier(TimeSpan.FromHours(2), -1) },
        new[] { new RefundTier(TimeSpan.FromHours(2), 50), new RefundTier(TimeSpan.FromHours(2), 40) },
        // Shorter notice refunding more than a longer one.
        new[] { new RefundTier(TimeSpan.FromHours(12), 50), new RefundTier(TimeSpan.FromHours(2), 90) },
    };

    [Theory]
    [MemberData(nameof(BrokenSchedules))]
    public void Broken_schedules_are_rejected(RefundTier[] tiers)
    {
        Assert.Throws<ArgumentException>(() => new RefundPolicy(tiers));
    }

    [Fact]
    public void An_empty_schedule_never_refunds()
    {
        Assert.Equal(0, new RefundPolicy([]).RateFor(Departure, Departure.AddDays(-30)));
    }

    [Theory]
    [InlineData(-1, 50)]
    [InlineData(100, 101)]
    [InlineData(100, -1)]
    public void Amount_rejects_impossible_inputs(int price, int rate)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => RefundPolicy.Amount(price, rate));
    }
}

public sealed class TicketCancellationTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);

    internal static (Booking Booking, Payment Payment) ConfirmedBooking(int seats = 1, decimal price = 500m)
    {
        var booking = Booking.Start(Guid.NewGuid(), Guid.NewGuid(), "key-12345678", "HASH", price * seats, Now);
        var drafts = Enumerable.Range(1, seats)
            .Select(n => new TicketDraft(Guid.NewGuid(), n, $"Yolcu {(char)('A' + n)}", Gender.Female))
            .ToList();
        booking.Confirm("ABC234", drafts, price, Now);
        return (booking, Payment.Succeeded(booking.Id, booking.TotalAmount, "fake_ch_1", Now));
    }

    [Fact]
    public void A_passenger_cancellation_records_status_and_time()
    {
        var ticket = ConfirmedBooking().Booking.Tickets.Single();

        ticket.CancelByPassenger(Now.AddHours(1));

        Assert.Equal((TicketStatus.CancelledByPassenger, Now.AddHours(1), false), (ticket.Status, ticket.CancelledAtUtc, ticket.IsActive));
    }

    [Fact]
    public void A_company_cancellation_has_its_own_status()
    {
        var ticket = ConfirmedBooking().Booking.Tickets.Single();

        ticket.CancelByCompany(Now);

        Assert.Equal(TicketStatus.CancelledByCompany, ticket.Status);
    }

    [Fact]
    public void A_cancelled_ticket_cannot_be_cancelled_again_by_anyone()
    {
        var ticket = ConfirmedBooking().Booking.Tickets.Single();
        ticket.CancelByPassenger(Now);

        Assert.Equal(Ticket.NotActiveCode, Assert.Throws<DomainException>(() => ticket.CancelByPassenger(Now)).Code);
        Assert.Equal(Ticket.NotActiveCode, Assert.Throws<DomainException>(() => ticket.CancelByCompany(Now)).Code);
        Assert.Equal(Now, ticket.CancelledAtUtc);
    }

    [Fact]
    public void A_ticket_refund_takes_its_rate_of_the_ticket_price_not_of_the_booking()
    {
        var (booking, payment) = ConfirmedBooking(seats: 3, price: 650.05m);
        var ticket = booking.Tickets[1];
        ticket.CancelByPassenger(Now);

        var refund = Refund.ForTicket(payment, ticket, 50, RefundReason.PassengerCancellation, Now);

        Assert.Equal(
            (payment.Id, (Guid?)ticket.Id, 325.03m, 50, RefundReason.PassengerCancellation, RefundStatus.Pending),
            (refund.PaymentId, refund.TicketId, refund.Amount, refund.RatePercent, refund.Reason, refund.Status));
    }

    [Fact]
    public void A_ticket_refund_needs_a_cancelled_ticket_of_the_same_paid_booking()
    {
        var (booking, payment) = ConfirmedBooking();
        var ticket = booking.Tickets.Single();

        Assert.Throws<InvalidOperationException>(() => Refund.ForTicket(payment, ticket, 90, RefundReason.PassengerCancellation, Now));

        ticket.CancelByPassenger(Now);
        var otherPayment = Payment.Succeeded(Guid.NewGuid(), 500m, "fake_ch_2", Now);
        var declined = Payment.Declined(booking.Id, 500m, "payment_declined", Now);
        Assert.Throws<InvalidOperationException>(() => Refund.ForTicket(otherPayment, ticket, 90, RefundReason.PassengerCancellation, Now));
        Assert.Throws<InvalidOperationException>(() => Refund.ForTicket(declined, ticket, 90, RefundReason.PassengerCancellation, Now));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public void A_ticket_refund_rate_is_between_1_and_100(int rate)
    {
        var (booking, payment) = ConfirmedBooking();
        var ticket = booking.Tickets.Single();
        ticket.CancelByPassenger(Now);

        Assert.Throws<ArgumentOutOfRangeException>(() => Refund.ForTicket(payment, ticket, rate, RefundReason.PassengerCancellation, Now));
    }

    [Fact]
    public void A_ticket_refund_is_never_a_compensation()
    {
        var (booking, payment) = ConfirmedBooking();
        var ticket = booking.Tickets.Single();
        ticket.CancelByCompany(Now);

        Assert.Throws<ArgumentException>(() => Refund.ForTicket(payment, ticket, 100, RefundReason.Compensation, Now));
    }

    [Fact]
    public void A_refund_completes_once()
    {
        var (booking, payment) = ConfirmedBooking();
        var ticket = booking.Tickets.Single();
        ticket.CancelByCompany(Now);
        var refund = Refund.ForTicket(payment, ticket, 100, RefundReason.TripCancellation, Now);

        refund.MarkSucceeded();

        Assert.Equal(RefundStatus.Succeeded, refund.Status);
        Assert.Throws<InvalidOperationException>(refund.MarkFailed);
    }
}

public sealed class SeatVacateAndTripCancelTests
{
    private static readonly Guid BookingId = Guid.NewGuid();

    [Fact]
    public void Vacating_a_sold_seat_makes_it_available_and_bumps_the_version()
    {
        var seat = TestTrips.TwoPlusOne().Seat(2);
        seat.Claim(BookingId, Gender.Female);
        seat.MarkSold(BookingId);

        seat.Vacate(BookingId);

        Assert.Equal(
            (TripSeatStatus.Available, (Gender?)null, (Guid?)null, 3),
            (seat.Status, seat.OccupantGender, seat.BookingId, seat.Version));
    }

    [Fact]
    public void Only_the_owning_booking_can_vacate_a_sold_seat()
    {
        var seat = TestTrips.TwoPlusOne().Seat(2);
        seat.Claim(BookingId, Gender.Female);

        Assert.Throws<DomainException>(() => seat.Vacate(BookingId)); // pending, not sold

        seat.MarkSold(BookingId);
        Assert.Throws<DomainException>(() => seat.Vacate(Guid.NewGuid()));
        Assert.Throws<DomainException>(() => TestTrips.TwoPlusOne().Seat(1).Vacate(BookingId));
    }

    [Fact]
    public void A_scheduled_trip_can_be_cancelled_until_departure()
    {
        var trip = TestTrips.TwoPlusOne();

        trip.Cancel(trip.DepartureUtc.AddTicks(-1));

        Assert.Equal(TripStatus.Cancelled, trip.Status);
    }

    [Fact]
    public void A_cancelled_trip_cannot_be_cancelled_again()
    {
        var trip = TestTrips.TwoPlusOne();
        trip.Cancel(trip.DepartureUtc.AddDays(-1));

        Assert.Equal(Trip.AlreadyCancelledCode, Assert.Throws<DomainException>(() => trip.Cancel(trip.DepartureUtc.AddDays(-1))).Code);
    }

    [Fact]
    public void A_departed_trip_cannot_be_cancelled()
    {
        var trip = TestTrips.TwoPlusOne();

        Assert.Equal(Trip.DepartedCode, Assert.Throws<DomainException>(() => trip.Cancel(trip.DepartureUtc)).Code);
        Assert.Equal(TripStatus.Scheduled, trip.Status);
    }
}
