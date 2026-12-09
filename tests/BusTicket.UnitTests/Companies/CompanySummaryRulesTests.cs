using BusTicket.Application.Companies;
using BusTicket.Domain.Trips;

namespace BusTicket.UnitTests.Companies;

/// <summary>A trip needs sales when it is scheduled, departs within 48 hours and is less than 30 % full.</summary>
public sealed class CompanySummaryRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 9, 9, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(1, 0, 12, true)]
    [InlineData(47, 3, 12, true)] // 25 %
    [InlineData(48, 0, 10, true)] // exactly 48 hours ahead
    [InlineData(49, 0, 10, false)] // not soon yet
    [InlineData(1, 4, 12, false)] // 33 %
    [InlineData(1, 3, 10, false)] // exactly 30 %
    public void Soon_and_nearly_empty_trips_need_sales(int hoursAhead, int taken, int total, bool expected) =>
        Assert.Equal(expected, CompanySummaryRules.NeedsSales(TripStatus.Scheduled, Now.AddHours(hoursAhead), taken, total, Now));

    [Fact]
    public void Departed_and_cancelled_trips_do_not_need_sales()
    {
        Assert.False(CompanySummaryRules.NeedsSales(TripStatus.Scheduled, Now, 0, 12, Now));
        Assert.False(CompanySummaryRules.NeedsSales(TripStatus.Scheduled, Now.AddMinutes(-1), 0, 12, Now));
        Assert.False(CompanySummaryRules.NeedsSales(TripStatus.Cancelled, Now.AddHours(5), 0, 12, Now));
    }
}
