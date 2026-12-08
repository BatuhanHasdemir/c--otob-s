using BusTicket.Contracts.Common;
using BusTicket.Contracts.Trips;
using BusTicket.Web.Purchase;
using BusTicket.Web.Ui;

namespace BusTicket.Web.Tests;

public class SeatMapShapeTests
{
    private static SeatMapDto Bus(int rows, params int[] seatColumns)
    {
        var seats = new List<SeatMapSeatDto>();
        for (var row = 1; row <= rows; row++)
        {
            foreach (var column in seatColumns)
            {
                seats.Add(new SeatMapSeatDto(seats.Count + 1, row, column, null, SeatAvailability.Available, null, null));
            }
        }

        var trip = new TripSummaryDto(
            Guid.Parse("01a25634-393f-78fa-a96b-072bd9c67aaa"), "Karadeniz Hatları", 6, "Ankara", 34, "İstanbul",
            new DateTime(2026, 12, 10, 9, 0, 0, DateTimeKind.Utc), new DateTime(2026, 12, 10, 14, 30, 0, DateTimeKind.Utc),
            540m, null, seats.Count, seats.Count);
        return new SeatMapDto(trip, seats);
    }

    [Fact]
    public void A_two_plus_two_coach_has_its_aisle_as_a_column()
    {
        var map = Bus(11, 1, 2, 4, 5);

        Assert.Equal(11, SeatMapShape.Rows(map));
        Assert.Equal(5, SeatMapShape.Columns(map));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(13, true)]
    [InlineData(SeatMapShape.MaxTurnedRows, true)]
    [InlineData(SeatMapShape.MaxTurnedRows + 1, false)]
    [InlineData(30, false)]
    public void Only_a_bus_short_enough_to_fit_sideways_is_turned(int rows, bool turns) =>
        Assert.Equal(turns, SeatMapShape.CanTurn(Bus(rows, 1, 2, 4, 5)));

    [Fact]
    public void A_map_without_seats_keeps_a_shape_and_stays_upright()
    {
        var map = Bus(0);

        Assert.Equal(1, SeatMapShape.Rows(map));
        Assert.Equal(1, SeatMapShape.Columns(map));
        Assert.False(SeatMapShape.CanTurn(map));
    }

    [Theory]
    [InlineData(1, 5, 5)] // the driver's side goes to the bottom line
    [InlineData(2, 5, 4)]
    [InlineData(3, 5, 3)] // the aisle stays in the middle
    [InlineData(5, 5, 1)] // the door side goes to the top line
    [InlineData(1, 4, 4)] // 2+1: the single seat is on the driver's side
    [InlineData(1, 1, 1)]
    public void Turning_left_puts_the_first_column_at_the_bottom(int column, int columns, int line) =>
        Assert.Equal(line, SeatMapShape.TurnedLine(column, columns));
}

public class PasswordRulesTests
{
    [Fact]
    public void Length_rule_is_the_contract_minimum()
    {
        var shortest = new string('a', ContractLimits.PasswordMinLength);

        Assert.True(PasswordRules.IsLongEnough(shortest));
        Assert.False(PasswordRules.IsLongEnough(shortest[1..]));
        Assert.False(PasswordRules.IsLongEnough(string.Empty));
    }

    [Theory]
    [InlineData("parola-uzun-1", "parola-uzun-1", true)]
    [InlineData("parola-uzun-1", "parola-uzun-2", false)]
    [InlineData("parola-uzun-1", "Parola-uzun-1", false)] // case matters, as it does on the server
    [InlineData("", "", false)] // nothing typed in the second field yet
    [InlineData("parola-uzun-1", "", false)]
    public void Confirmation_matches_only_once_typed_and_exactly_the_same(string password, string confirmation, bool matches) =>
        Assert.Equal(matches, PasswordRules.Matches(password, confirmation));
}
