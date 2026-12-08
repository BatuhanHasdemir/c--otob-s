using BusTicket.Web.Ui;

namespace BusTicket.Web.Tests;

public class TripDateWindowTests
{
    private static readonly DateOnly Today = new(2026, 12, 8);

    [Fact]
    public void The_first_window_is_thirty_days_from_today()
    {
        var window = TripDateWindow.First(Today);

        Assert.Equal((new DateOnly(2027, 1, 7), "Önümüzdeki 30 gün", true), (window.End, window.Label, window.CanGrow));
        Assert.True(window.Contains(Today));
        Assert.True(window.Contains(new DateOnly(2027, 1, 6)));
        Assert.False(window.Contains(new DateOnly(2027, 1, 7)));
        Assert.False(window.Contains(Today.AddDays(-1)));
    }

    [Fact]
    public void The_window_grows_thirty_days_at_a_time_up_to_a_year()
    {
        var window = TripDateWindow.First(Today);
        for (var i = 0; i < 11; i++)
        {
            window = window.Grow();
        }

        Assert.Equal((360, "Önümüzdeki 360 gün", false), (window.Days, window.Label, window.CanGrow));
        Assert.Equal(window, window.Grow());
    }

    [Fact]
    public void The_next_range_names_the_days_the_button_adds()
    {
        var window = TripDateWindow.First(Today);

        Assert.Equal("7 Oca – 5 Şub", window.NextRange);
        Assert.Equal("7 Ocak – 5 Şubat 2027", window.NextRangeInWords);
    }

    [Theory]
    [InlineData(0, 30)]
    [InlineData(29, 30)]
    [InlineData(30, 60)]
    [InlineData(59, 60)]
    [InlineData(75, 90)]
    [InlineData(359, 360)]
    [InlineData(360, 30)] // beyond the year: left as it is, the day is just not marked
    [InlineData(-1, 30)] // a past day
    public void A_later_chosen_day_grows_the_window_in_whole_steps(int daysAhead, int expectedDays) =>
        Assert.Equal(expectedDays, TripDateWindow.First(Today).Covering(Today.AddDays(daysAhead)).Days);

    [Fact]
    public void Requests_are_cut_to_the_longest_range_the_api_accepts()
    {
        var window = TripDateWindow.First(Today).Covering(Today.AddDays(100));

        Assert.Equal(120, window.Days);
        Assert.Equal(
            [(Today, 60), (new DateOnly(2027, 2, 6), 60)],
            window.RequestsAfter(Today));
        Assert.Equal(
            [(new DateOnly(2027, 1, 7), 60), (new DateOnly(2027, 3, 8), 30)],
            window.RequestsAfter(TripDateWindow.First(Today).End));
        Assert.Empty(window.RequestsAfter(window.End));
    }
}
