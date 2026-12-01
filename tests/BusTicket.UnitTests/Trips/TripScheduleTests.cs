using BusTicket.Domain.Common;
using BusTicket.Domain.Trips;

namespace BusTicket.UnitTests.Trips;

/// <summary>PLAN.md §11: bulk trip date generation (weekdays, 90-day limit, time zone conversion).</summary>
public sealed class TripScheduleTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);
    private static readonly TimeOnly TenAm = new(10, 0);

    // 2027-01-04 is a Monday.
    private static readonly DateOnly Monday = new(2027, 1, 4);

    [Fact]
    public void Only_selected_weekdays_in_the_inclusive_range_are_generated()
    {
        var schedule = new RecurringSchedule(Monday, Monday.AddDays(13), [DayOfWeek.Monday, DayOfWeek.Friday], TenAm, 300);

        var slots = TripSchedule.Generate(schedule, TurkeyTime.Zone, Now);

        Assert.Equal(
            [new DateOnly(2027, 1, 4), new DateOnly(2027, 1, 8), new DateOnly(2027, 1, 11), new DateOnly(2027, 1, 15)],
            slots.Select(s => s.LocalDate));
    }

    [Fact]
    public void Istanbul_local_time_is_converted_to_utc()
    {
        var slot = Assert.Single(TripSchedule.Generate(RecurringSchedule.SingleDay(Monday, TenAm, 330), TurkeyTime.Zone, Now));

        Assert.Equal(new DateTime(2027, 1, 4, 7, 0, 0, DateTimeKind.Utc), slot.DepartureUtc);
        Assert.Equal(new DateTime(2027, 1, 4, 12, 30, 0, DateTimeKind.Utc), slot.ArrivalUtc);
        Assert.Equal(DateTimeKind.Utc, slot.DepartureUtc.Kind);
    }

    [Fact]
    public void Daylight_saving_change_is_respected_in_a_zone_that_has_one()
    {
        // Europe/Berlin switches to summer time on 2027-03-28: 10:00 local is 09:00Z before, 08:00Z after.
        var berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
        var schedule = new RecurringSchedule(
            new DateOnly(2027, 3, 27), new DateOnly(2027, 3, 29), [DayOfWeek.Saturday, DayOfWeek.Monday], TenAm, 60);

        var slots = TripSchedule.Generate(schedule, berlin, Now);

        Assert.Equal(
            [new DateTime(2027, 3, 27, 9, 0, 0, DateTimeKind.Utc), new DateTime(2027, 3, 29, 8, 0, 0, DateTimeKind.Utc)],
            slots.Select(s => s.DepartureUtc));
    }

    [Fact]
    public void A_local_time_skipped_by_the_clock_change_is_rejected()
    {
        var berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
        var schedule = RecurringSchedule.SingleDay(new DateOnly(2027, 3, 28), new TimeOnly(2, 30), 60);

        var exception = Assert.Throws<DomainException>(() => TripSchedule.Generate(schedule, berlin, Now));
        Assert.Equal("invalid_local_time", exception.Code);
    }

    [Fact]
    public void A_range_of_exactly_ninety_days_is_allowed()
    {
        var schedule = new RecurringSchedule(Monday, Monday.AddDays(90), Enum.GetValues<DayOfWeek>(), TenAm, 60);

        Assert.Equal(91, TripSchedule.Generate(schedule, TurkeyTime.Zone, Now).Count);
    }

    [Fact]
    public void A_range_longer_than_ninety_days_is_rejected() =>
        AssertRejected(new RecurringSchedule(Monday, Monday.AddDays(91), [DayOfWeek.Monday], TenAm, 60), "date_range_too_long");

    [Fact]
    public void End_before_start_is_rejected() =>
        AssertRejected(new RecurringSchedule(Monday, Monday.AddDays(-1), [DayOfWeek.Monday], TenAm, 60), "invalid_date_range");

    [Fact]
    public void No_selected_weekday_is_rejected() =>
        AssertRejected(new RecurringSchedule(Monday, Monday.AddDays(7), [], TenAm, 60), "no_days_selected");

    [Fact]
    public void A_range_without_any_selected_weekday_is_rejected() =>
        AssertRejected(new RecurringSchedule(Monday, Monday, [DayOfWeek.Sunday], TenAm, 60), "no_trips_in_range");

    [Theory]
    [InlineData(9)]
    [InlineData(2881)]
    public void Duration_outside_the_limits_is_rejected(int minutes) =>
        AssertRejected(RecurringSchedule.SingleDay(Monday, TenAm, minutes), "invalid_duration");

    [Fact]
    public void Departures_in_the_past_are_rejected_with_their_dates()
    {
        // 2026-12-01 12:00 Istanbul is exactly "now" (09:00Z) and counts as past, like the day before.
        var schedule = new RecurringSchedule(
            new DateOnly(2026, 11, 30), new DateOnly(2026, 12, 2), Enum.GetValues<DayOfWeek>(), new TimeOnly(12, 0), 60);

        var exception = Assert.Throws<DomainException>(() => TripSchedule.Generate(schedule, TurkeyTime.Zone, Now));

        Assert.Equal("departure_in_past", exception.Code);
        Assert.Equal(["2026-11-30", "2026-12-01"], Assert.IsAssignableFrom<IEnumerable<string>>(exception.Details["pastDates"]));
    }

    [Fact]
    public void Overlap_with_an_existing_trip_is_a_conflict()
    {
        var slots = TripSchedule.Generate(
            new RecurringSchedule(Monday, Monday.AddDays(2), Enum.GetValues<DayOfWeek>(), TenAm, 120), TurkeyTime.Zone, Now);
        var existing = new[] { (slots[1].DepartureUtc.AddMinutes(30), slots[1].ArrivalUtc.AddHours(1)) };

        Assert.Equal([Monday.AddDays(1)], TripSchedule.FindConflicts(slots, existing));
    }

    [Fact]
    public void Back_to_back_trips_do_not_conflict()
    {
        var slot = TripSchedule.Generate(RecurringSchedule.SingleDay(Monday, TenAm, 120), TurkeyTime.Zone, Now)[0];
        var before = (slot.DepartureUtc.AddHours(-2), slot.DepartureUtc);
        var after = (slot.ArrivalUtc, slot.ArrivalUtc.AddHours(3));

        Assert.Empty(TripSchedule.FindConflicts([slot], [before, after]));
    }

    [Fact]
    public void Requested_trips_overlapping_each_other_are_conflicts()
    {
        // Daily trips lasting 25 hours: every trip overlaps the next one on the same bus.
        var slots = TripSchedule.Generate(
            new RecurringSchedule(Monday, Monday.AddDays(2), Enum.GetValues<DayOfWeek>(), TenAm, 25 * 60), TurkeyTime.Zone, Now);

        Assert.Equal([Monday, Monday.AddDays(1), Monday.AddDays(2)], TripSchedule.FindConflicts(slots, []));
    }

    private static void AssertRejected(RecurringSchedule schedule, string code)
    {
        var exception = Assert.Throws<DomainException>(() => TripSchedule.Generate(schedule, TurkeyTime.Zone, Now));
        Assert.Equal(code, exception.Code);
    }
}
