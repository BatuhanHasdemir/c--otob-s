using BusTicket.Contracts.Trips;

namespace BusTicket.Web.Ui;

/// <summary>
/// The search box's day (phase 12): where it starts, how far the calendar reaches, which days of a month the calendar
/// asks the server about and how it marks them.
/// </summary>
public static class SearchDate
{
    /// <summary>Shown in the date field.</summary>
    /// <example>9 Aralık 2026 Çar</example>
    public const string FieldFormat = "d MMMM yyyy ddd";

    /// <summary>The last day the calendar offers: as far as the date strip reaches.</summary>
    public static DateOnly LastDay(DateOnly today) => today.AddDays(TripDateWindow.MaxDays - 1);

    /// <summary>The day the form starts with: the page's day if it can still be searched, otherwise today.</summary>
    public static DateOnly Initial(DateOnly? pageDate, DateOnly today) =>
        pageDate is { } day && day >= today && day <= LastDay(today) ? day : today;

    /// <summary>
    /// The days of <paramref name="month"/> the calendar asks <c>GET api/trips/dates</c> about: from today or the 1st,
    /// whichever is later, to the month's end or <see cref="LastDay"/>. Null when none of them can be searched.
    /// </summary>
    public static (DateOnly From, int Days)? MonthRequest(DateOnly month, DateOnly today)
    {
        var first = new DateOnly(month.Year, month.Month, 1);
        var from = first < today ? today : first;
        var monthEnd = first.AddMonths(1).AddDays(-1);
        var to = monthEnd < LastDay(today) ? monthEnd : LastDay(today);
        return from > to ? null : (from, to.DayNumber - from.DayNumber + 1);
    }

    /// <summary>
    /// The CSS classes of a calendar day: marked when it has trips, differently when all of them are full, and differently
    /// again when it has no direct trip, only connecting journeys (phase 20).
    /// </summary>
    public static string DayClass(DateOnly day, IReadOnlyDictionary<DateOnly, TripDateDto> tripDays) =>
        !tripDays.TryGetValue(day, out var trips) ? string.Empty
        : trips.Kind == JourneyKind.Connecting ? "trip-day trip-day--connecting"
        : trips.AvailableSeatCount == 0 ? "trip-day trip-day--full"
        : "trip-day";
}
