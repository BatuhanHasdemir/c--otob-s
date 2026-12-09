using BusTicket.Domain.Trips;

namespace BusTicket.UnitTests.Trips;

public sealed class OccupancyTests
{
    [Theory]
    [InlineData(0, 12, 0)]
    [InlineData(3, 12, 25)]
    [InlineData(3, 24, 13)] // 12.5 rounds up
    [InlineData(1, 3, 33)]
    [InlineData(2, 3, 67)]
    [InlineData(12, 12, 100)]
    [InlineData(0, 0, 0)] // no seats at all
    public void Percent_is_rounded_to_a_whole_number(int taken, int total, int expected) =>
        Assert.Equal(expected, Occupancy.Percent(taken, total));

    [Fact]
    public void Only_a_full_trip_is_reported_as_full() =>
        Assert.Equal(99, Occupancy.Percent(199, 200));

    [Theory]
    [InlineData(-1, 10)]
    [InlineData(1, -1)]
    [InlineData(11, 10)]
    public void Impossible_counts_are_rejected(int taken, int total) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Occupancy.Percent(taken, total));
}
