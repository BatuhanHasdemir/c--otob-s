using BusTicket.Application.Trips;

namespace BusTicket.UnitTests.Trips;

/// <summary>
/// The routes the search box offers with a transfer (phase 20): paired as <see cref="ConnectingTripMatcher"/> pairs a
/// day's trips, so a city offered there always has journeys the search then lists.
/// </summary>
public sealed class ConnectingRoutesTests
{
    private static readonly DateTime Start = new(2030, 1, 1, 20, 0, 0, DateTimeKind.Utc);

    /// <summary>Trabzon → Ankara, arriving twelve hours later.</summary>
    private static readonly TripTimes First = new(61, 6, Start, Start.AddHours(12));

    /// <summary>Ankara → İstanbul, leaving <paramref name="wait"/> minutes after <see cref="First"/> arrives.</summary>
    private static TripTimes Onward(int wait, int destination = 34) =>
        new(6, destination, First.ArrivalUtc.AddMinutes(wait), First.ArrivalUtc.AddMinutes(wait + 330));

    private static HashSet<(int OriginCityId, int DestinationCityId)> Find(params TripTimes[] trips) =>
        ConnectingRoutes.Find(trips, new ConnectingTripSearchOptions(), TestContext.Current.CancellationToken);

    [Theory]
    [InlineData(-1, false)]
    [InlineData(29, false)]
    [InlineData(30, true)]
    [InlineData(360, true)]
    [InlineData(361, false)]
    public void The_wait_must_fit_the_transfer_window_bounds_included(int wait, bool reached)
    {
        var routes = Find(First, Onward(wait));

        Assert.Equal(reached, routes.Contains((61, 34)));
    }

    [Fact]
    public void A_tick_outside_the_window_is_outside()
    {
        Assert.Empty(Find(First, Onward(30) with { DepartureUtc = Onward(30).DepartureUtc.AddTicks(-1) }));
        Assert.Empty(Find(First, Onward(360) with { DepartureUtc = Onward(360).DepartureUtc.AddTicks(1) }));
    }

    [Fact]
    public void Back_to_where_the_journey_started_is_no_route()
    {
        Assert.Empty(Find(First, Onward(60, destination: 61)));
    }

    [Fact]
    public void Only_a_trip_from_the_city_the_first_one_ends_in_continues_it()
    {
        Assert.Empty(Find(First, Onward(60) with { OriginCityId = 5 }));
    }

    [Fact]
    public void Each_route_is_found_once_and_every_hub_counts()
    {
        var viaSamsun = new TripTimes(61, 55, Start, Start.AddHours(5));
        var onFromSamsun = new TripTimes(55, 34, viaSamsun.ArrivalUtc.AddHours(1), viaSamsun.ArrivalUtc.AddHours(10));

        var routes = Find(First, Onward(30), Onward(90), Onward(200, destination: 35), viaSamsun, onFromSamsun);

        Assert.Equal([(61, 34), (61, 35)], routes.Order());
    }

    [Fact]
    public void A_window_past_the_last_representable_moment_does_not_wrap_around()
    {
        var late = new TripTimes(61, 6, DateTime.MaxValue.AddHours(-3), DateTime.MaxValue.AddMinutes(-1));
        var early = new TripTimes(6, 34, DateTime.MinValue.AddHours(1), DateTime.MinValue.AddHours(2));

        Assert.Empty(Find(late, early));
    }
}
