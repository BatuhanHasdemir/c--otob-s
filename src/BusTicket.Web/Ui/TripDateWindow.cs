using BusTicket.Contracts.Common;

namespace BusTicket.Web.Ui;

/// <summary>
/// The days the date strip covers: from today, growing 30 days at a time ("Sonraki 30 gün") up to <see cref="MaxDays"/>.
/// Trips can be planned any distance ahead, so the strip needs its own end; a year is far more than a bus timetable
/// is planned for.
/// </summary>
/// <param name="Start">First day, today in Turkey.</param>
/// <param name="Days">How many days from <paramref name="Start"/> the strip covers.</param>
public sealed record TripDateWindow(DateOnly Start, int Days)
{
    public const int Step = ContractLimits.TripDatesDefaultDays;

    public const int MaxDays = 12 * Step;

    public static TripDateWindow First(DateOnly today) => new(today, Step);

    /// <summary>The day after the last covered day.</summary>
    public DateOnly End => Start.AddDays(Days);

    public bool CanGrow => Days < MaxDays;

    public bool Contains(DateOnly day) => day >= Start && day < End;

    /// <summary>The window after "Sonraki 30 gün".</summary>
    public TripDateWindow Grow() => this with { Days = Math.Min(Days + Step, MaxDays) };

    /// <summary>
    /// Grown in whole steps until it covers <paramref name="day"/> (a results page opened on a later day), or
    /// unchanged when the day is already covered, in the past or beyond <see cref="MaxDays"/>.
    /// </summary>
    public TripDateWindow Covering(DateOnly day)
    {
        var offset = day.DayNumber - Start.DayNumber;
        if (offset < Days || offset >= MaxDays)
        {
            return this;
        }

        return this with { Days = (offset / Step + 1) * Step };
    }

    /// <summary>
    /// The API calls that fetch the days from <paramref name="loadedEnd"/> (the end already on screen) to
    /// <see cref="End"/>, each at most <see cref="ContractLimits.TripDatesMaxDays"/> long.
    /// </summary>
    public IReadOnlyList<(DateOnly From, int Days)> RequestsAfter(DateOnly loadedEnd)
    {
        var requests = new List<(DateOnly From, int Days)>();
        for (var from = loadedEnd < Start ? Start : loadedEnd; from < End; from = from.AddDays(ContractLimits.TripDatesMaxDays))
        {
            requests.Add((from, Math.Min(ContractLimits.TripDatesMaxDays, End.DayNumber - from.DayNumber)));
        }

        return requests;
    }

    /// <summary>"Önümüzdeki 30 gün".</summary>
    public string Label => string.Create(Display.Turkish, $"Önümüzdeki {Days} gün");

    /// <summary>The days "Sonraki 30 gün" would add, for the button: "7 Oca – 5 Şub".</summary>
    public string NextRange =>
        $"{End.ToString("d MMM", Display.Turkish)} – {LastAfterGrowing.ToString("d MMM", Display.Turkish)}";

    /// <summary>The same in words, for screen readers and notes: "7 Ocak – 5 Şubat 2027".</summary>
    public string NextRangeInWords =>
        $"{End.ToString("d MMMM", Display.Turkish)} – {LastAfterGrowing.ToString("d MMMM yyyy", Display.Turkish)}";

    private DateOnly LastAfterGrowing => Grow().End.AddDays(-1);
}
