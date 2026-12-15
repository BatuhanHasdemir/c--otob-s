using BusTicket.Contracts.Trips;
using BusTicket.Web.Ui;

namespace BusTicket.Web.Tests;

public class TripDateCardTests
{
    private static readonly DateOnly Today = new(2026, 12, 8); // a Tuesday

    [Fact]
    public void Card_shows_weekday_day_trip_count_and_lowest_fare()
    {
        var card = TripDateCard.From(new TripDateDto(new DateOnly(2026, 12, 16), 3, 590m, 41), 34, 6, Today);

        Assert.Equal(("Çar", "16 Ara", "3 sefer", "₺590", false), (card.Weekday, card.DayAndMonth, card.Trips, card.Price, card.IsFull));
        Assert.Equal("16 Aralık 2026 Çarşamba: 3 sefer, en düşük fiyat ₺590,00", card.AccessibleName);
    }

    [Theory]
    [InlineData(0, "Bugün")]
    [InlineData(1, "Yarın")]
    [InlineData(2, "Per")]
    [InlineData(5, "Paz")]
    public void Today_and_tomorrow_are_named(int daysAhead, string expected) =>
        Assert.Equal(expected, TripDateCard.From(new TripDateDto(Today.AddDays(daysAhead), 1, 500m, 10), 34, 6, Today).Weekday);

    [Fact]
    public void Spoken_name_starts_with_today_or_tomorrow()
    {
        var card = TripDateCard.From(new TripDateDto(Today.AddDays(1), 1, 650m, 10), 34, 6, Today);

        Assert.Equal("Yarın, 9 Aralık 2026 Çarşamba: 1 sefer, en düşük fiyat ₺650,00", card.AccessibleName);
    }

    [Fact]
    public void A_day_with_no_free_seats_says_full_instead_of_a_fare()
    {
        var card = TripDateCard.From(new TripDateDto(new DateOnly(2026, 12, 20), 2, 450m, 0), 34, 6, Today);

        Assert.Equal(("2 sefer", "Dolu", true), (card.Trips, card.Price, card.IsFull));
        Assert.Equal("20 Aralık 2026 Pazar: 2 sefer, hepsi dolu", card.AccessibleName);
    }

    [Fact]
    public void Card_links_to_the_results_of_that_day()
    {
        var card = TripDateCard.From(new TripDateDto(new DateOnly(2027, 1, 5), 1, 500m, 10), 35, 7, Today);

        Assert.Equal("seferler?kalkis=35&varis=7&tarih=2027-01-05", card.Href);
    }

    [Theory]
    [InlineData(2026, 12, 12, "date-card date-card--weekend")] // Saturday
    [InlineData(2026, 12, 13, "date-card date-card--weekend")] // Sunday
    [InlineData(2026, 12, 14, "date-card")] // Monday
    [InlineData(2026, 12, 18, "date-card")] // Friday
    public void Weekend_days_are_marked(int year, int month, int day, string expected) =>
        Assert.Equal(expected, TripDateCard.From(new TripDateDto(new DateOnly(year, month, day), 1, 500m, 10), 34, 6, Today).ClassName);

    [Fact]
    public void A_full_weekend_day_is_both_full_and_weekend()
    {
        var card = TripDateCard.From(new TripDateDto(new DateOnly(2026, 12, 20), 2, 450m, 0), 34, 6, Today);

        Assert.Equal("date-card date-card--full date-card--weekend", card.ClassName);
    }

    [Fact]
    public void A_day_of_connecting_journeys_counts_them_and_gives_the_cheapest_fare_for_both_trips()
    {
        var day = new TripDateDto(new DateOnly(2026, 12, 16), 2, 1240m, 3, JourneyKind.Connecting);

        var card = TripDateCard.From(day, 35, 61, Today);

        Assert.Equal(("2 aktarmalı", "₺1.240", false, true), (card.Trips, card.Price, card.IsFull, card.IsConnecting));
        Assert.Equal("16 Aralık 2026 Çarşamba: doğrudan sefer yok, 2 aktarmalı sefer, en düşük fiyat ₺1.240,00", card.AccessibleName);
        Assert.Equal("date-card date-card--connecting", card.ClassName);
        Assert.Equal("seferler?kalkis=35&varis=61&tarih=2026-12-16", card.Href);
    }

    [Fact]
    public void A_day_of_connecting_journeys_on_a_weekend_is_marked_as_both()
    {
        var day = new TripDateDto(new DateOnly(2026, 12, 19), 1, 980m, 1, JourneyKind.Connecting);

        Assert.Equal("date-card date-card--connecting date-card--weekend", TripDateCard.From(day, 35, 61, Today).ClassName);
    }

    [Theory]
    [InlineData("650", "₺650")]
    [InlineData("1300", "₺1.300")]
    [InlineData("499.90", "₺499,90")]
    [InlineData("0.5", "₺0,50")]
    public void Short_money_drops_kurus_only_when_there_are_none(string amount, string expected) =>
        Assert.Equal(expected, Display.MoneyShort(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture)));
}
