using BusTicket.Application.Trips;
using BusTicket.Contracts.Trips;

namespace BusTicket.UnitTests.Trips;

public sealed class ConnectingTripMatcherTests
{
    private static readonly DateTime Start = new(2030, 1, 1, 20, 0, 0, DateTimeKind.Utc);
    private static readonly ConnectingTripLegDto First = new(Guid.Empty, "A", 61, "Trabzon", 6, "Ankara",
        Start, Start.AddHours(12), 700.25m, 3);

    private static ConnectingTripLegDto Second(int wait) => new(Guid.Parse("00000000-0000-0000-0000-000000000002"),
        "B", 6, "Ankara", 34, "İstanbul", First.ArrivalUtc.AddMinutes(wait),
        First.ArrivalUtc.AddMinutes(wait + 330), 799.75m, 1);

    [Theory]
    [InlineData(-1, false)]
    [InlineData(29, false)]
    [InlineData(30, true)]
    [InlineData(750, true)] // arriving at 21:30 for a trip that leaves at 10:00 the next morning
    [InlineData(1455, true)] // a daily trip that leaves 15 minutes after the arrival, caught the next day
    [InlineData(1469, true)]
    [InlineData(1470, false)] // the next day's trip after a 30-minute transfer, already caught the day before
    public void Exact_window_and_overnight_totals(int wait, bool valid)
    {
        var second = Second(wait);
        var matches = ConnectingTripMatcher.Match([First, First], [second, second], new(), TestContext.Current.CancellationToken);
        if (!valid)
        {
            Assert.Empty(matches);
            return;
        }
        Assert.Equal(new ConnectingJourneyDto(First, second, wait, 1050 + wait, 1500m), Assert.Single(matches));
    }

    [Fact]
    public void A_daily_trip_is_matched_once()
    {
        // As İzmir → İstanbul → Trabzon: the onward trip leaves every day 30 minutes after the arrival.
        var nextDay = Second(30 + 1440) with { TripId = Guid.Parse("00000000-0000-0000-0000-000000000003") };
        var match = Assert.Single(ConnectingTripMatcher.Match([First], [Second(30), nextDay], new(),
            TestContext.Current.CancellationToken));
        Assert.Equal(30, match.TransferWaitMinutes);
    }

    [Fact]
    public void Rejects_loops_wrong_hubs_same_id_and_fractional_outside_bounds()
    {
        foreach (var invalid in new[] {
            Second(30) with { DepartureUtc = Second(30).DepartureUtc.AddTicks(-1) },
            Second(1469) with { DepartureUtc = Second(1469).DepartureUtc.AddTicks(1) },
            Second(30) with { DestinationCityId = 61 }, Second(30) with { DestinationCityId = 6 },
            Second(30) with { OriginCityId = 5 }, Second(30) with { TripId = First.TripId } })
        {
            Assert.Empty(ConnectingTripMatcher.Match([First], [invalid], new(), TestContext.Current.CancellationToken));
        }
    }

    [Fact]
    public void Tie_breaks_by_both_ids_after_arrival_and_departure()
    {
        var first2 = First with { TripId = Guid.Parse("00000000-0000-0000-0000-000000000001") };
        var b = Second(30);
        var c = b with { TripId = Guid.Parse("00000000-0000-0000-0000-000000000003") };
        var rows = ConnectingTripMatcher.Match([first2, First], [c, b], new(), TestContext.Current.CancellationToken);
        Assert.Equal([(First, b), (First, c), (first2, b), (first2, c)], rows.Select(r => (r.FirstLeg, r.SecondLeg)));
    }
}
