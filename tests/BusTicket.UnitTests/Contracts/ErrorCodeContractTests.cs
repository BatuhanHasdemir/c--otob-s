using BusTicket.Contracts.Common;
using BusTicket.Domain.Bookings;
using BusTicket.Domain.Fleet;
using BusTicket.Domain.Trips;

namespace BusTicket.UnitTests.Contracts;

/// <summary>Error codes the domain exposes as constants must match the ones published in the contract.</summary>
public sealed class ErrorCodeContractTests
{
    [Fact]
    public void Domain_constants_match_the_contract()
    {
        Assert.Equal(ErrorCodes.InvalidSeatLayout, SeatLayout.ErrorCode);
        Assert.Equal(ErrorCodes.InvalidPlateNumber, PlateNumbers.ErrorCode);
        Assert.Equal(ErrorCodes.SeatUnavailable, TripSeat.UnavailableCode);
        Assert.Equal(ErrorCodes.GenderRuleViolation, SeatSelectionPolicy.GenderRuleCode);
        Assert.Equal(ErrorCodes.TicketNotActive, Ticket.NotActiveCode);
        Assert.Equal(ErrorCodes.TripAlreadyCancelled, Trip.AlreadyCancelledCode);
        Assert.Equal(ErrorCodes.TripDeparted, Trip.DepartedCode);
        Assert.Equal(ErrorCodes.InvalidListPrice, Trip.InvalidListPriceCode);
    }

    [Fact]
    public void Codes_are_unique_lower_snake_case()
    {
        var codes = typeof(ErrorCodes).GetFields()
            .Where(f => f.IsLiteral)
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToList();

        Assert.Equal(codes.Count, codes.Distinct().Count());
        Assert.All(codes, c => Assert.Matches("^[a-z]+(_[a-z]+)*$", c));
    }
}
