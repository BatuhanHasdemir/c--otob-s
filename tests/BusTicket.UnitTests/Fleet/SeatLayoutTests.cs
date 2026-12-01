using BusTicket.Domain.Common;
using BusTicket.Domain.Fleet;

namespace BusTicket.UnitTests.Fleet;

/// <summary>PLAN.md §4 / §11: seat template validation (symmetry, duplicates, positions, aisle).</summary>
public sealed class SeatLayoutTests
{
    [Fact]
    public void Two_plus_one_layout_is_valid() => Assert.Empty(SeatLayout.Validate(TestLayouts.TwoPlusOne(13)));

    [Fact]
    public void Two_plus_two_layout_is_valid() => Assert.Empty(SeatLayout.Validate(TestLayouts.TwoPlusTwo(12)));

    [Fact]
    public void Seats_without_neighbours_are_valid() =>
        Assert.Empty(SeatLayout.Validate([new SeatDefinition(1, 1, 1, null), new SeatDefinition(2, 1, 3, null)]));

    [Fact]
    public void Empty_layout_is_invalid() =>
        Assert.Contains("at least one seat", Assert.Single(SeatLayout.Validate([])));

    [Fact]
    public void Too_many_seats_is_invalid()
    {
        var seats = Enumerable.Range(1, SeatLayout.MaxSeats + 1)
            .Select(n => new SeatDefinition(n % 99 + 1, n / 9 + 1, n % 9 + 1, null))
            .ToList();

        Assert.Contains(SeatLayout.Validate(seats), e => e.Contains("at most", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(100, 1, 1)]
    [InlineData(1, 0, 1)]
    [InlineData(1, 31, 1)]
    [InlineData(1, 1, 0)]
    [InlineData(1, 1, 10)]
    public void Out_of_range_number_or_position_is_invalid(int seatNumber, int row, int column) =>
        Assert.NotEmpty(SeatLayout.Validate([new SeatDefinition(seatNumber, row, column, null)]));

    [Fact]
    public void Duplicate_seat_number_is_invalid()
    {
        var errors = SeatLayout.Validate([new SeatDefinition(1, 1, 1, null), new SeatDefinition(1, 2, 1, null)]);

        Assert.Contains(errors, e => e.Contains("Seat number 1 is used more than once", StringComparison.Ordinal));
    }

    [Fact]
    public void Two_seats_in_the_same_position_is_invalid()
    {
        var errors = SeatLayout.Validate([new SeatDefinition(1, 1, 1, null), new SeatDefinition(2, 1, 1, null)]);

        Assert.Contains(errors, e => e.Contains("share row 1, column 1", StringComparison.Ordinal));
    }

    [Fact]
    public void One_sided_adjacency_is_invalid()
    {
        var errors = SeatLayout.Validate([new SeatDefinition(1, 1, 1, 2), new SeatDefinition(2, 1, 2, null)]);

        Assert.Contains(errors, e => e.Contains("not the other way round", StringComparison.Ordinal));
    }

    [Fact]
    public void A_seat_cannot_have_two_neighbours()
    {
        // 1 <-> 2 is a valid pair; 3 also claims 2, but 2 can only point back to one seat.
        var errors = SeatLayout.Validate(
        [
            new SeatDefinition(1, 1, 1, 2),
            new SeatDefinition(2, 1, 2, 1),
            new SeatDefinition(3, 1, 3, 2),
        ]);

        Assert.Contains(errors, e => e.Contains("Seat 3 names 2 as neighbour", StringComparison.Ordinal));
    }

    [Fact]
    public void Missing_neighbour_is_invalid()
    {
        var errors = SeatLayout.Validate([new SeatDefinition(1, 1, 1, 7)]);

        Assert.Contains(errors, e => e.Contains("neighbour seat 7 does not exist", StringComparison.Ordinal));
    }

    [Fact]
    public void Seat_cannot_be_its_own_neighbour() =>
        Assert.Contains(
            SeatLayout.Validate([new SeatDefinition(1, 1, 1, 1)]),
            e => e.Contains("own neighbour", StringComparison.Ordinal));

    [Fact]
    public void Neighbours_must_be_in_the_same_row() =>
        Assert.Contains(
            SeatLayout.Validate([new SeatDefinition(1, 1, 1, 2), new SeatDefinition(2, 2, 2, 1)]),
            e => e.Contains("same row", StringComparison.Ordinal));

    [Fact]
    public void Neighbours_cannot_sit_across_the_aisle()
    {
        // Columns 2 and 4 with the aisle (column 3) between them.
        var errors = SeatLayout.Validate([new SeatDefinition(1, 1, 2, 2), new SeatDefinition(2, 1, 4, 1)]);

        Assert.Single(errors);
        Assert.Contains("neighbouring columns", errors[0]);
    }

    [Fact]
    public void All_problems_are_reported_at_once()
    {
        var errors = SeatLayout.Validate(
        [
            new SeatDefinition(1, 1, 1, 9),
            new SeatDefinition(1, 1, 1, null),
        ]);

        Assert.True(errors.Count >= 3, string.Join(" | ", errors));
    }

    [Fact]
    public void EnsureValid_throws_with_code_and_error_list()
    {
        var exception = Assert.Throws<DomainException>(() => SeatLayout.EnsureValid([new SeatDefinition(1, 1, 1, 1)]));

        Assert.Equal(SeatLayout.ErrorCode, exception.Code);
        var errors = Assert.IsAssignableFrom<IReadOnlyList<string>>(exception.Details["errors"]);
        Assert.NotEmpty(errors);
    }
}
