using BusTicket.Domain.Common;

namespace BusTicket.Domain.Trips;

/// <summary>Bulk trip input (PLAN.md §5.5): one bus, one local departure time, selected weekdays in a date range.</summary>
public sealed record RecurringSchedule(
    DateOnly DateFrom,
    DateOnly DateTo,
    IReadOnlyCollection<DayOfWeek> DaysOfWeek,
    TimeOnly LocalDepartureTime,
    int DurationMinutes)
{
    /// <summary>A single trip is a one-day schedule.</summary>
    public static RecurringSchedule SingleDay(DateOnly date, TimeOnly localDepartureTime, int durationMinutes) =>
        new(date, date, [date.DayOfWeek], localDepartureTime, durationMinutes);
}

/// <summary>One generated departure: its local calendar date and its UTC interval.</summary>
public sealed record TripSlot(DateOnly LocalDate, DateTime DepartureUtc, DateTime ArrivalUtc)
{
    /// <summary>Half-open intervals: a trip may start exactly when the previous one arrives.</summary>
    public bool Overlaps(DateTime departureUtc, DateTime arrivalUtc) =>
        DepartureUtc < arrivalUtc && departureUtc < ArrivalUtc;
}

/// <summary>
/// Pure rules for generating trip dates and detecting bus schedule conflicts. No clock, database or
/// time zone is read implicitly; everything is passed in, so the rules are unit-testable.
/// </summary>
public static class TripSchedule
{
    public const int MaxRangeDays = 90;
    public const int MaxTrips = 500;
    public const int MinDurationMinutes = 10;
    public const int MaxDurationMinutes = 48 * 60;

    public static IReadOnlyList<TripSlot> Generate(RecurringSchedule schedule, TimeZoneInfo zone, DateTime nowUtc)
    {
        if (schedule.DateTo < schedule.DateFrom)
        {
            throw new DomainException("invalid_date_range", "The end date is before the start date.");
        }

        if (schedule.DateTo.DayNumber - schedule.DateFrom.DayNumber > MaxRangeDays)
        {
            throw new DomainException("date_range_too_long", $"A bulk schedule can span at most {MaxRangeDays} days.");
        }

        if (schedule.DaysOfWeek.Count == 0)
        {
            throw new DomainException("no_days_selected", "Select at least one day of the week.");
        }

        if (schedule.DurationMinutes is < MinDurationMinutes or > MaxDurationMinutes)
        {
            throw new DomainException(
                "invalid_duration", $"Duration must be between {MinDurationMinutes} and {MaxDurationMinutes} minutes.");
        }

        var days = schedule.DaysOfWeek.ToHashSet();
        var duration = TimeSpan.FromMinutes(schedule.DurationMinutes);
        var slots = new List<TripSlot>();
        for (var date = schedule.DateFrom; date <= schedule.DateTo; date = date.AddDays(1))
        {
            if (days.Contains(date.DayOfWeek))
            {
                var departure = TurkeyTime.ToUtc(date, schedule.LocalDepartureTime, zone);
                slots.Add(new TripSlot(date, departure, departure + duration));
            }
        }

        if (slots.Count == 0)
        {
            throw new DomainException("no_trips_in_range", "No selected weekday falls within the date range.");
        }

        if (slots.Count > MaxTrips)
        {
            throw new DomainException("too_many_trips", $"A bulk schedule can create at most {MaxTrips} trips.");
        }

        var past = slots.Where(s => s.DepartureUtc <= nowUtc).Select(s => s.LocalDate).ToList();
        if (past.Count > 0)
        {
            throw new DomainException(
                "departure_in_past",
                "Trips cannot be created in the past.",
                new Dictionary<string, object?> { ["pastDates"] = past.Select(d => d.ToString("yyyy-MM-dd")).ToList() });
        }

        return slots;
    }

    /// <summary>
    /// Local dates of the requested slots that overlap an existing scheduled trip of the same bus
    /// or another requested slot (e.g. a daily schedule with a duration over 24 hours).
    /// </summary>
    public static IReadOnlyList<DateOnly> FindConflicts(
        IReadOnlyList<TripSlot> requested,
        IReadOnlyCollection<(DateTime DepartureUtc, DateTime ArrivalUtc)> existing)
    {
        var conflicts = new SortedSet<DateOnly>();
        for (var i = 0; i < requested.Count; i++)
        {
            var slot = requested[i];
            if (existing.Any(e => slot.Overlaps(e.DepartureUtc, e.ArrivalUtc)))
            {
                conflicts.Add(slot.LocalDate);
            }

            for (var j = i + 1; j < requested.Count; j++)
            {
                if (slot.Overlaps(requested[j].DepartureUtc, requested[j].ArrivalUtc))
                {
                    conflicts.Add(slot.LocalDate);
                    conflicts.Add(requested[j].LocalDate);
                }
            }
        }

        return conflicts.ToList();
    }
}
