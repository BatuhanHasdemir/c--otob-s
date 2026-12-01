using BusTicket.Domain.Fleet;

namespace BusTicket.UnitTests.Fleet;

/// <summary>Typical intercity layouts. The aisle is an empty column.</summary>
internal static class TestLayouts
{
    /// <summary>2+1: single seat in column 1, aisle in column 2, pair in columns 3–4.</summary>
    public static List<SeatDefinition> TwoPlusOne(int rows) =>
        Enumerable.Range(1, rows).SelectMany(row => new[]
        {
            new SeatDefinition(3 * row - 2, row, 1, null),
            new SeatDefinition(3 * row - 1, row, 3, 3 * row),
            new SeatDefinition(3 * row, row, 4, 3 * row - 1),
        }).ToList();

    /// <summary>2+2: pair in columns 1–2, aisle in column 3, pair in columns 4–5.</summary>
    public static List<SeatDefinition> TwoPlusTwo(int rows) =>
        Enumerable.Range(1, rows).SelectMany(row => new[]
        {
            new SeatDefinition(4 * row - 3, row, 1, 4 * row - 2),
            new SeatDefinition(4 * row - 2, row, 2, 4 * row - 3),
            new SeatDefinition(4 * row - 1, row, 4, 4 * row),
            new SeatDefinition(4 * row, row, 5, 4 * row - 1),
        }).ToList();
}
