using BusTicket.Domain.Bookings;
using BusTicket.Domain.Common;

namespace BusTicket.UnitTests.Bookings;

/// <summary>PLAN.md §5.1 / §11: the adjacent-seat gender rule as a table.</summary>
public sealed class SeatSelectionPolicyTests
{
    // Seats 1 and 2 are neighbours; seat 3 has no neighbour.
    private static SeatSnapshot[] Seats(bool neighbourTaken, Gender? neighbourGender) =>
    [
        new(1, 2, IsTaken: false, OccupantGender: null),
        new(2, 1, neighbourTaken, neighbourGender),
        new(3, null, IsTaken: false, OccupantGender: null),
    ];

    public static TheoryData<string, bool, Gender?, Gender, bool> Cases => new()
    {
        // description,                                neighbour taken, neighbour gender, passenger, allowed
        { "empty neighbour",                           false, null,          Gender.Female, true },
        { "same gender neighbour (sold or pending)",   true,  Gender.Female, Gender.Female, true },
        { "other gender neighbour",                    true,  Gender.Male,   Gender.Female, false },
        { "other gender neighbour, male passenger",    true,  Gender.Female, Gender.Male,   false },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void Neighbour_rule(string description, bool neighbourTaken, Gender? neighbourGender, Gender passenger, bool allowed)
    {
        var result = SeatSelectionPolicy.Evaluate(Seats(neighbourTaken, neighbourGender), [new SeatRequest(1, passenger)]);

        Assert.True(allowed == result.IsAllowed, description);
        Assert.Equal(allowed ? [] : [1], result.GenderViolations);
    }

    [Fact]
    public void Neighbour_requested_in_the_same_booking_is_allowed_regardless_of_gender()
    {
        SeatSnapshot[] seats = [new(1, 2, false, null), new(2, 1, false, null)];

        var result = SeatSelectionPolicy.Evaluate(seats, [new SeatRequest(1, Gender.Female), new SeatRequest(2, Gender.Male)]);

        Assert.True(result.IsAllowed);
    }

    [Fact]
    public void Seat_without_neighbour_has_no_rule() =>
        Assert.True(SeatSelectionPolicy.Evaluate(Seats(true, Gender.Male), [new SeatRequest(3, Gender.Female)]).IsAllowed);

    [Fact]
    public void Taken_requested_seat_is_unavailable_not_a_gender_violation()
    {
        var result = SeatSelectionPolicy.Evaluate(Seats(true, Gender.Male), [new SeatRequest(2, Gender.Male)]);

        Assert.Equal([2], result.UnavailableSeats);
        Assert.Empty(result.GenderViolations);
    }

    [Fact]
    public void Unknown_seat_is_reported_as_missing()
    {
        var result = SeatSelectionPolicy.Evaluate(Seats(false, null), [new SeatRequest(9, Gender.Male)]);

        Assert.Equal([9], result.MissingSeats);
        Assert.False(result.IsAllowed);
    }

    /// <summary>The seat map's "women only / men only" marker must agree with the purchase-time rule.</summary>
    [Theory]
    [MemberData(nameof(Cases))]
    public void Required_gender_agrees_with_the_purchase_rule(
        string description, bool neighbourTaken, Gender? neighbourGender, Gender passenger, bool allowed)
    {
        var seats = Seats(neighbourTaken, neighbourGender).ToDictionary(s => s.SeatNumber);

        var required = SeatSelectionPolicy.RequiredGender(seats[1], seats);

        Assert.True(allowed == (required is null || required == passenger), description);
        Assert.Equal(neighbourTaken ? neighbourGender : null, required);
    }

    [Fact]
    public void Taken_seats_and_seats_without_neighbour_have_no_required_gender()
    {
        var seats = Seats(true, Gender.Male).ToDictionary(s => s.SeatNumber);

        Assert.Null(SeatSelectionPolicy.RequiredGender(seats[2], seats));
        Assert.Null(SeatSelectionPolicy.RequiredGender(seats[3], seats));
    }

    [Fact]
    public void Taken_neighbour_with_unknown_gender_counts_as_a_violation()
    {
        // Defensive: inconsistent data must not let a mixed pair through.
        var result = SeatSelectionPolicy.Evaluate(Seats(true, null), [new SeatRequest(1, Gender.Male)]);

        Assert.Equal([1], result.GenderViolations);
    }
}
