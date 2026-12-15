using System.Globalization;
using BusTicket.Contracts.Trips;

namespace BusTicket.Web.Ui;

/// <summary>
/// One day in the date strip under the search box (phase 10): what the card shows, where it leads and what a screen
/// reader announces for it.
/// </summary>
/// <param name="Weekday">"Bugün", "Yarın" or the short weekday ("Çar").</param>
/// <param name="DayAndMonth">"9 Ara".</param>
/// <param name="Trips">"3 sefer", or "2 aktarmalı" on a day without a direct trip (phase 20).</param>
/// <param name="Price">Lowest fare ("₺590"), or "Dolu" when every trip of the day is full.</param>
/// <param name="IsConnecting">The day has no direct trip, only connecting journeys (phase 20).</param>
/// <param name="AccessibleName">
/// The whole card in words, starting with what the card shows first: "Yarın, 9 Aralık 2026 Çarşamba: 3 sefer, en düşük
/// fiyat ₺590,00".
/// </param>
public sealed record TripDateCard(
    DateOnly Date,
    string Weekday,
    string DayAndMonth,
    string Trips,
    string Price,
    bool IsFull,
    bool IsConnecting,
    string Href,
    string AccessibleName)
{
    /// <summary>Saturday or Sunday: the strip writes the weekday in coral, as calendars do (phase 18).</summary>
    public bool IsWeekend => Date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

    /// <summary>
    /// The card's classes: a full day is greyed out, a day of connecting journeys has its count in violet, a weekend day
    /// has its weekday in coral.
    /// </summary>
    public string ClassName =>
        "date-card" + (IsFull ? " date-card--full" : string.Empty) + (IsConnecting ? " date-card--connecting" : string.Empty)
        + (IsWeekend ? " date-card--weekend" : string.Empty);

    public static TripDateCard From(TripDateDto day, int originCityId, int destinationCityId, DateOnly today)
    {
        var isConnecting = day.Kind == JourneyKind.Connecting;

        // A connecting journey always has a free seat on both its trips, so such a day is never full.
        var isFull = !isConnecting && day.AvailableSeatCount == 0;
        var relative = day.Date == today ? "Bugün" : day.Date == today.AddDays(1) ? "Yarın" : null;
        var trips = isConnecting
            ? string.Create(Display.Turkish, $"{day.TripCount} aktarmalı")
            : string.Create(Display.Turkish, $"{day.TripCount} sefer");
        var details = isConnecting
            ? $"doğrudan sefer yok, {day.TripCount.ToString(Display.Turkish)} aktarmalı sefer, en düşük fiyat {Display.Money(day.LowestPrice)}"
            : isFull ? $"{trips}, hepsi dolu"
            : $"{trips}, en düşük fiyat {Display.Money(day.LowestPrice)}";

        return new TripDateCard(
            day.Date,
            relative ?? day.Date.ToString("ddd", Display.Turkish),
            day.Date.ToString("d MMM", Display.Turkish),
            trips,
            isFull ? "Dolu" : Display.MoneyShort(day.LowestPrice),
            isFull,
            isConnecting,
            SearchHref(originCityId, destinationCityId, day.Date),
            relative is null ? $"{Display.Day(day.Date)}: {details}" : $"{relative}, {Display.Day(day.Date)}: {details}");
    }

    /// <summary>Address of the results page for a route and day (the same one the search used before phase 10).</summary>
    public static string SearchHref(int originCityId, int destinationCityId, DateOnly date) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"seferler?kalkis={originCityId}&varis={destinationCityId}&tarih={date:yyyy-MM-dd}");
}
