namespace BusTicket.Domain.Common;

/// <summary>
/// Conversions between UTC (stored) and Europe/Istanbul local time (entered and shown).
/// Every method also accepts an explicit zone so the rules can be tested with a zone that has
/// daylight saving time (Turkey currently has none).
/// </summary>
public static class TurkeyTime
{
    public const string ZoneId = "Europe/Istanbul";

    public static TimeZoneInfo Zone { get; } = TimeZoneInfo.FindSystemTimeZoneById(ZoneId);

    /// <summary>Converts a local date and time to UTC. A time skipped by a DST change is rejected.</summary>
    public static DateTime ToUtc(DateOnly date, TimeOnly time, TimeZoneInfo? zone = null)
    {
        zone ??= Zone;
        var local = date.ToDateTime(time, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(local))
        {
            throw new DomainException(
                "invalid_local_time", $"{date:yyyy-MM-dd} {time:HH\\:mm} does not exist in {zone.Id} (clock change).");
        }

        return TimeZoneInfo.ConvertTimeToUtc(local, zone);
    }

    /// <summary>The UTC interval [start, end) covering the given local calendar day.</summary>
    public static (DateTime StartUtc, DateTime EndUtc) DayRangeUtc(DateOnly date, TimeZoneInfo? zone = null)
    {
        zone ??= Zone;
        var start = TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), zone);
        var end = TimeZoneInfo.ConvertTimeToUtc(date.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), zone);
        return (start, end);
    }

    /// <summary>The local calendar date of a UTC instant.</summary>
    public static DateOnly ToLocalDate(DateTime utc, TimeZoneInfo? zone = null) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone ?? Zone));
}
