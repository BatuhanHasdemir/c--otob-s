using BusTicket.Web.Ui;

namespace BusTicket.Web.Tests;

/// <summary>The words and numbers around the map and the discounted fares (phase 11).</summary>
public sealed class RouteTextTests
{
    [Theory]
    [InlineData("İstanbul", "İstanbul'dan")]
    [InlineData("Ankara", "Ankara'dan")]
    [InlineData("İzmir", "İzmir'den")]
    [InlineData("Rize", "Rize'den")]
    [InlineData("Çanakkale", "Çanakkale'den")]
    [InlineData("Hakkari", "Hakkari'den")]
    [InlineData("Iğdır", "Iğdır'dan")]
    [InlineData("Elazığ", "Elazığ'dan")]
    [InlineData("Muş", "Muş'tan")]
    [InlineData("Kilis", "Kilis'ten")]
    [InlineData("Uşak", "Uşak'tan")]
    [InlineData("Tokat", "Tokat'tan")]
    [InlineData("Sinop", "Sinop'tan")]
    [InlineData("Düzce", "Düzce'den")]
    [InlineData("Ağrı", "Ağrı'dan")]
    public void A_city_is_written_with_the_from_suffix_that_fits_it(string city, string expected)
    {
        Assert.Equal(expected, TurkishGrammar.Ablative(city));
    }

    [Theory]
    [InlineData("2026-12-08", "2026-12-14", "8–14 Aralık")]
    [InlineData("2026-11-28", "2026-12-04", "28 Kasım – 4 Aralık")]
    [InlineData("2026-12-29", "2027-01-04", "29 Aralık 2026 – 4 Ocak 2027")]
    public void A_week_is_written_with_its_month_once_where_it_can_be(string from, string to, string expected)
    {
        Assert.Equal(expected, Display.DayRange(DateOnly.Parse(from), DateOnly.Parse(to)));
    }

    [Fact]
    public void Times_are_shown_in_turkey()
    {
        var utc = new DateTime(2026, 12, 9, 13, 0, 0, DateTimeKind.Utc);

        Assert.Equal("Çar 9 Ara 16:00", Display.ShortDayAndTime(utc));
        Assert.Equal(new DateOnly(2026, 12, 9), Display.TurkeyDay(new DateTime(2026, 12, 8, 22, 30, 0, DateTimeKind.Utc)));
    }

    [Theory]
    [InlineData(590, 650, 9)] // 9.2 %: rounded down, never overstated
    [InlineData(480, 560, 14)]
    [InlineData(890, 1050, 15)]
    [InlineData(500, 1000, 50)]
    [InlineData(999.99, 1000, 0)]
    [InlineData(650, 650, 0)]
    [InlineData(650, 600, 0)]
    public void The_saving_is_a_whole_percent_of_the_undiscounted_price(decimal price, decimal listPrice, int expected)
    {
        Assert.Equal(expected, Display.DiscountPercent(price, listPrice));
    }

    [Fact]
    public void Without_an_undiscounted_price_there_is_no_saving()
    {
        Assert.Equal(0, Display.DiscountPercent(650, null));
    }

    [Theory]
    [InlineData(590, 650, "%9 indirim")]
    [InlineData(999.99, 1000, "İndirimli")] // under one percent
    public void A_discount_is_labelled_with_its_saving(decimal price, decimal listPrice, string expected)
    {
        Assert.Equal(expected, Display.DiscountLabel(price, listPrice));
    }

    [Theory]
    [InlineData(320, "₺320")]
    [InlineData(1150, "₺1.150")]
    [InlineData(99.5, "₺99,50")]
    public void Fares_on_the_map_drop_kurus_when_there_are_none(decimal amount, string expected)
    {
        Assert.Equal(expected, Display.MoneyShort(amount));
    }
}
