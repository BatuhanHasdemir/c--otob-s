using BusTicket.Contracts.Trips;

namespace BusTicket.Web.Purchase;

/// <summary>
/// The size of a seat map and whether it may be turned sideways (Components/SeatMap.razor). Upright, the front of the
/// bus is at the top and a seat sits at (row, column). Turned a quarter to the left, the front is on the left and the
/// driver's side (column 1) at the bottom: a seat's row becomes its column and its column counts up from the bottom.
/// </summary>
public static class SeatMapShape
{
    /// <summary>The longest bus that is turned on a wide screen; a longer one would not fit and stays upright.</summary>
    public const int MaxTurnedRows = 14;

    /// <summary>Number of rows (at least 1, so an empty map still has a shape).</summary>
    public static int Rows(SeatMapDto map) => map.Seats.Count == 0 ? 1 : map.Seats.Max(s => s.Row);

    /// <summary>Number of columns, aisle included (at least 1).</summary>
    public static int Columns(SeatMapDto map) => map.Seats.Count == 0 ? 1 : map.Seats.Max(s => s.Column);

    /// <summary>Whether the bus has seats and is short enough to be turned sideways where there is room.</summary>
    public static bool CanTurn(SeatMapDto map) => map.Seats.Count > 0 && Rows(map) <= MaxTurnedRows;

    /// <summary>The line, counted from the top, of a seat in <paramref name="column"/> once the bus is turned.</summary>
    public static int TurnedLine(int column, int columns) => columns - column + 1;
}
