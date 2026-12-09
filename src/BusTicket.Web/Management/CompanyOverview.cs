using BusTicket.Contracts.Companies;
using BusTicket.Contracts.Trips;
using BusTicket.Web.Ui;

namespace BusTicket.Web.Management;

/// <summary>One day of the departures list on the company overview.</summary>
public sealed record DepartureDay(DateOnly Day, string Label, IReadOnlyList<CompanyTripDto> Trips);

/// <summary>How full a trip looks on the overview's bars: empty-ish, filling, or nearly full.</summary>
public enum FillTone
{
    Low,
    Filling,
    High,
}

/// <summary>
/// Display helpers for the company overview (Pages/CompanyPanel/Overview.razor). The figures and the "needs sales" rule
/// come from the server (<c>GET api/company/summary</c>); this only words and groups them.
/// </summary>
public static class CompanyOverview
{
    /// <summary>"Bugün", "Yarın" or the day itself, as the server's <paramref name="today"/> sees it.</summary>
    public static string DayLabel(DateOnly day, DateOnly today) =>
        day == today ? "Bugün"
        : day == today.AddDays(1) ? "Yarın"
        : day.ToString("d MMMM dddd", Display.Turkish);

    /// <summary>The departures by Turkey calendar day, in order; days without departures are left out.</summary>
    public static IReadOnlyList<DepartureDay> ByDay(IEnumerable<CompanyTripDto> departures, DateOnly today) =>
        departures
            .OrderBy(t => t.DepartureUtc)
            .GroupBy(t => Display.TurkeyDay(t.DepartureUtc))
            .Select(g => new DepartureDay(g.Key, DayLabel(g.Key, today), g.ToList()))
            .ToList();

    /// <summary>Seats taken as a whole percentage, for the width of a bar (the same rounding as the server's figures).</summary>
    public static int FillPercent(int taken, int total) =>
        total <= 0 ? 0 : Math.Min(taken == total ? 100 : 99, (int)Math.Round(taken * 100m / total, MidpointRounding.AwayFromZero));

    public static FillTone Tone(int percent, int lowBelowPercent) =>
        percent < lowBelowPercent ? FillTone.Low : percent >= 80 ? FillTone.High : FillTone.Filling;

    public static string ToneClass(FillTone tone) => tone switch
    {
        FillTone.Low => "fill--low",
        FillTone.High => "fill--high",
        _ => "fill--filling",
    };

    /// <example>3 / 12 koltuk dolu</example>
    public static string SeatsTaken(int taken, int total) => $"{taken} / {total} koltuk dolu";

    /// <example>48 saat içinde kalkacak, doluluğu %30 altında</example>
    public static string NeedsSalesRule(CompanyAttentionDto attention) =>
        $"{attention.DepartingSoonHours} saat içinde kalkacak, doluluğu {Display.Percent(attention.LowOccupancyPercent)} altında";

    /// <summary>"3 sefer daha" when a list is cut short; null when everything is listed.</summary>
    public static string? More(int listed, int total, string noun) =>
        total > listed ? $"{total - listed} {noun} daha" : null;

    /// <summary>True when nothing on the attention card needs the company.</summary>
    public static bool AllClear(CompanyAttentionDto attention) =>
        attention.LowOccupancyTripCount == 0 && attention.CancelledTripCount == 0 && attention.InactiveBusCount == 0;
}
