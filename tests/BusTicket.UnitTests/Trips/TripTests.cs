using BusTicket.Domain.Common;
using BusTicket.Domain.Fleet;
using BusTicket.Domain.Trips;
using BusTicket.UnitTests.Fleet;

namespace BusTicket.UnitTests.Trips;

public sealed class TripTests
{
    private static readonly Guid CompanyId = Guid.NewGuid();
    private static readonly DateTime Now = new(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);
    private static readonly TripSlot Slot = new(
        new DateOnly(2027, 1, 4), new DateTime(2027, 1, 4, 7, 0, 0, DateTimeKind.Utc), new DateTime(2027, 1, 4, 13, 0, 0, DateTimeKind.Utc));

    [Fact]
    public void Scheduling_copies_the_template_into_available_seats()
    {
        var (bus, busType) = Fleet(TestLayouts.TwoPlusOne(3));

        var trip = Trip.Schedule(CompanyId, bus, busType, 34, 6, Slot, 750m, Now);

        Assert.Equal(TripStatus.Scheduled, trip.Status);
        Assert.Equal(busType.Seats.Count, trip.Seats.Count);
        Assert.All(trip.Seats, s =>
        {
            Assert.Equal(trip.Id, s.TripId);
            Assert.Equal(TripSeatStatus.Available, s.Status);
            Assert.Equal(0, s.Version);
            Assert.Null(s.OccupantGender);
        });
        Assert.Equal(
            busType.Seats.Select(s => (s.SeatNumber, s.Row, s.Column, s.AdjacentSeatNumber)),
            trip.Seats.Select(s => (s.SeatNumber, s.Row, s.Column, s.AdjacentSeatNumber)));
        Assert.False(trip.HasTakenSeats);
    }

    [Fact]
    public void Later_template_changes_do_not_touch_existing_trips()
    {
        var (bus, busType) = Fleet(TestLayouts.TwoPlusOne(3));
        var trip = Trip.Schedule(CompanyId, bus, busType, 34, 6, Slot, 750m, Now);

        busType.Update("Yeni Düzen", TestLayouts.TwoPlusTwo(5));

        Assert.Equal(9, trip.Seats.Count);
        Assert.Equal(20, busType.Seats.Count);
    }

    [Fact]
    public void Reschedule_copies_the_new_bus_layout()
    {
        var (bus, busType) = Fleet(TestLayouts.TwoPlusOne(3));
        var (otherBus, otherType) = Fleet(TestLayouts.TwoPlusTwo(4));
        var trip = Trip.Schedule(CompanyId, bus, busType, 34, 6, Slot, 750m, Now);

        trip.Reschedule(otherBus, otherType, 34, 35, Slot, 900m);

        Assert.Equal(otherBus.Id, trip.BusId);
        Assert.Equal(35, trip.DestinationCityId);
        Assert.Equal(900m, trip.Price);
        Assert.Equal(16, trip.Seats.Count);
    }

    [Fact]
    public void Inactive_bus_is_rejected()
    {
        var (bus, busType) = Fleet(TestLayouts.TwoPlusOne(1));
        bus.Update("34 ABC 123", busType, isActive: false);

        AssertRejected(() => Trip.Schedule(CompanyId, bus, busType, 34, 6, Slot, 750m, Now), "bus_inactive");
    }

    [Fact]
    public void Same_origin_and_destination_is_rejected()
    {
        var (bus, busType) = Fleet(TestLayouts.TwoPlusOne(1));

        AssertRejected(() => Trip.Schedule(CompanyId, bus, busType, 34, 34, Slot, 750m, Now), "same_origin_and_destination");
    }

    [Fact]
    public void Bus_of_another_company_is_rejected()
    {
        var foreignType = BusType.Create(Guid.NewGuid(), "2+1", TestLayouts.TwoPlusOne(1));
        var foreignBus = Bus.Create(foreignType.CompanyId, "06 XY 1234", foreignType);

        AssertRejected(() => Trip.Schedule(CompanyId, foreignBus, foreignType, 34, 6, Slot, 750m, Now), "bus_of_another_company");
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("100000.01")]
    [InlineData("10.005")]
    public void Invalid_price_is_rejected(string price)
    {
        var (bus, busType) = Fleet(TestLayouts.TwoPlusOne(1));

        AssertRejected(
            () => Trip.Schedule(CompanyId, bus, busType, 34, 6, Slot, decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture), Now),
            "invalid_price");
    }

    [Theory]
    [InlineData("0.01")]
    [InlineData("100000")]
    public void Price_at_the_limits_is_accepted(string price)
    {
        var (bus, busType) = Fleet(TestLayouts.TwoPlusOne(1));

        var trip = Trip.Schedule(
            CompanyId, bus, busType, 34, 6, Slot, decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture), Now);

        Assert.Equal(decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture), trip.Price);
    }

    [Fact]
    public void A_trip_without_a_list_price_is_not_discounted()
    {
        var (bus, busType) = Fleet(TestLayouts.TwoPlusOne(1));

        var trip = Trip.Schedule(CompanyId, bus, busType, 34, 6, Slot, 750m, Now);

        Assert.Null(trip.ListPrice);
        Assert.False(trip.IsDiscounted);
    }

    [Theory]
    [InlineData("750.01")]
    [InlineData("100000")]
    public void A_list_price_above_the_price_makes_the_trip_discounted(string listPrice)
    {
        var (bus, busType) = Fleet(TestLayouts.TwoPlusOne(1));
        var list = decimal.Parse(listPrice, System.Globalization.CultureInfo.InvariantCulture);

        var trip = Trip.Schedule(CompanyId, bus, busType, 34, 6, Slot, 750m, Now, list);

        Assert.Equal(750m, trip.Price);
        Assert.Equal(list, trip.ListPrice);
        Assert.True(trip.IsDiscounted);
    }

    [Theory]
    [InlineData("750")]
    [InlineData("600")]
    [InlineData("100000.01")]
    [InlineData("900.005")]
    public void Invalid_list_price_is_rejected(string listPrice)
    {
        var (bus, busType) = Fleet(TestLayouts.TwoPlusOne(1));
        var list = decimal.Parse(listPrice, System.Globalization.CultureInfo.InvariantCulture);

        AssertRejected(() => Trip.Schedule(CompanyId, bus, busType, 34, 6, Slot, 750m, Now, list), Trip.InvalidListPriceCode);
    }

    [Fact]
    public void Reschedule_sets_or_ends_the_discount()
    {
        var (bus, busType) = Fleet(TestLayouts.TwoPlusOne(1));
        var trip = Trip.Schedule(CompanyId, bus, busType, 34, 6, Slot, 750m, Now);

        trip.Reschedule(bus, busType, 34, 6, Slot, 650m, 750m);
        Assert.Equal((650m, 750m), (trip.Price, trip.ListPrice));

        trip.Reschedule(bus, busType, 34, 6, Slot, 650m, listPrice: null);
        Assert.Null(trip.ListPrice);
        Assert.False(trip.IsDiscounted);
    }

    [Fact]
    public void A_rejected_reschedule_keeps_the_old_prices()
    {
        var (bus, busType) = Fleet(TestLayouts.TwoPlusOne(1));
        var trip = Trip.Schedule(CompanyId, bus, busType, 34, 6, Slot, 650m, Now, 750m);

        AssertRejected(() => trip.Reschedule(bus, busType, 34, 6, Slot, 800m, 750m), Trip.InvalidListPriceCode);

        Assert.Equal((650m, 750m), (trip.Price, trip.ListPrice));
    }

    private static (Bus Bus, BusType BusType) Fleet(List<SeatDefinition> layout)
    {
        var busType = BusType.Create(CompanyId, $"Tip {Guid.NewGuid():N}"[..12], layout);
        return (Bus.Create(CompanyId, "34 ABC 123", busType), busType);
    }

    private static void AssertRejected(Action action, string code) =>
        Assert.Equal(code, Assert.Throws<DomainException>(action).Code);
}

public sealed class TurkeyTimeTests
{
    [Fact]
    public void A_local_day_maps_to_the_utc_interval_three_hours_earlier()
    {
        var (start, end) = TurkeyTime.DayRangeUtc(new DateOnly(2026, 12, 24));

        Assert.Equal(new DateTime(2026, 12, 23, 21, 0, 0, DateTimeKind.Utc), start);
        Assert.Equal(new DateTime(2026, 12, 24, 21, 0, 0, DateTimeKind.Utc), end);
    }

    [Fact]
    public void Late_evening_utc_is_already_the_next_local_day() =>
        Assert.Equal(new DateOnly(2026, 12, 24), TurkeyTime.ToLocalDate(new DateTime(2026, 12, 23, 21, 30, 0, DateTimeKind.Utc)));

    [Fact]
    public void Local_time_converts_to_utc() =>
        Assert.Equal(
            new DateTime(2026, 12, 24, 7, 0, 0, DateTimeKind.Utc),
            TurkeyTime.ToUtc(new DateOnly(2026, 12, 24), new TimeOnly(10, 0)));
}
