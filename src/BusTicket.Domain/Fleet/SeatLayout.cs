using BusTicket.Domain.Common;

namespace BusTicket.Domain.Fleet;

/// <summary>One seat of a bus type template as entered by a company admin.</summary>
public sealed record SeatDefinition(int SeatNumber, int Row, int Column, int? AdjacentSeatNumber);

/// <summary>
/// Validation of a seat layout template (PLAN.md §4). The layout is a grid of rows and columns;
/// the aisle is an empty column. Rules:
/// <list type="bullet">
/// <item>at least one seat and at most <see cref="MaxSeats"/>; numbers and positions within bounds;</item>
/// <item>seat numbers are unique and no two seats share a (row, column) position;</item>
/// <item>adjacency is symmetric (A next to B ⇔ B next to A), so every seat has at most one neighbour;</item>
/// <item>neighbours sit in the same row in neighbouring columns, i.e. on the same side of the aisle.</item>
/// </list>
/// </summary>
public static class SeatLayout
{
    public const string ErrorCode = "invalid_seat_layout";
    public const int MaxSeats = 80;
    public const int MaxSeatNumber = 99;
    public const int MaxRow = 30;
    public const int MaxColumn = 9;

    /// <summary>Returns every problem found (empty when the layout is valid).</summary>
    public static IReadOnlyList<string> Validate(IReadOnlyCollection<SeatDefinition> seats)
    {
        var errors = new List<string>();

        if (seats.Count == 0)
        {
            errors.Add("A layout must have at least one seat.");
            return errors;
        }

        if (seats.Count > MaxSeats)
        {
            errors.Add($"A layout can have at most {MaxSeats} seats.");
        }

        foreach (var seat in seats)
        {
            if (seat.SeatNumber is < 1 or > MaxSeatNumber)
            {
                errors.Add($"Seat {seat.SeatNumber}: seat numbers must be between 1 and {MaxSeatNumber}.");
            }

            if (seat.Row is < 1 or > MaxRow || seat.Column is < 1 or > MaxColumn)
            {
                errors.Add($"Seat {seat.SeatNumber}: row must be 1-{MaxRow} and column 1-{MaxColumn}.");
            }
        }

        foreach (var duplicate in seats.GroupBy(s => s.SeatNumber).Where(g => g.Count() > 1))
        {
            errors.Add($"Seat number {duplicate.Key} is used more than once.");
        }

        foreach (var shared in seats.GroupBy(s => (s.Row, s.Column)).Where(g => g.Count() > 1))
        {
            errors.Add(
                $"Seats {string.Join(", ", shared.Select(s => s.SeatNumber))} share row {shared.Key.Row}, column {shared.Key.Column}.");
        }

        var byNumber = seats.GroupBy(s => s.SeatNumber).ToDictionary(g => g.Key, g => g.First());
        foreach (var seat in seats.Where(s => s.AdjacentSeatNumber is not null))
        {
            var neighbourNumber = seat.AdjacentSeatNumber!.Value;
            if (neighbourNumber == seat.SeatNumber)
            {
                errors.Add($"Seat {seat.SeatNumber} cannot be its own neighbour.");
                continue;
            }

            if (!byNumber.TryGetValue(neighbourNumber, out var neighbour))
            {
                errors.Add($"Seat {seat.SeatNumber}: neighbour seat {neighbourNumber} does not exist.");
                continue;
            }

            if (neighbour.AdjacentSeatNumber != seat.SeatNumber)
            {
                errors.Add($"Seat {seat.SeatNumber} names {neighbourNumber} as neighbour, but not the other way round.");
            }

            if (neighbour.Row != seat.Row || Math.Abs(neighbour.Column - seat.Column) != 1)
            {
                // Ordered pair, so the problem is reported once even though both seats point at each other.
                var (first, second) = seat.SeatNumber < neighbourNumber
                    ? (seat.SeatNumber, neighbourNumber)
                    : (neighbourNumber, seat.SeatNumber);
                errors.Add($"Seats {first} and {second} must be in the same row and in neighbouring columns.");
            }
        }

        // Symmetric pairs are reported from both sides; keep each message once.
        return errors.Distinct().ToList();
    }

    public static void EnsureValid(IReadOnlyCollection<SeatDefinition> seats)
    {
        var errors = Validate(seats);
        if (errors.Count > 0)
        {
            throw new DomainException(
                ErrorCode,
                "The seat layout is invalid.",
                new Dictionary<string, object?> { ["errors"] = errors });
        }
    }
}
