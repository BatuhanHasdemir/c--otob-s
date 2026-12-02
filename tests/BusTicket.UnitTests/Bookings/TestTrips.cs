using BusTicket.Domain.Fleet;
using BusTicket.Domain.Trips;
using BusTicket.UnitTests.Fleet;

namespace BusTicket.UnitTests.Bookings;

internal static class TestTrips
{
    private static readonly DateTime Now = new(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// A scheduled trip on a 2+1 layout: per row r, seat 3r-2 is single, 3r-1 and 3r are neighbours.
    /// </summary>
    public static Trip TwoPlusOne(int rows = 3, decimal price = 500m)
    {
        var companyId = Guid.NewGuid();
        var busType = BusType.Create(companyId, "2+1", TestLayouts.TwoPlusOne(rows));
        var bus = Bus.Create(companyId, "34 ABC 123", busType);
        var slot = new TripSlot(
            new DateOnly(2027, 1, 4),
            new DateTime(2027, 1, 4, 7, 0, 0, DateTimeKind.Utc),
            new DateTime(2027, 1, 4, 13, 0, 0, DateTimeKind.Utc));
        return Trip.Schedule(companyId, bus, busType, 34, 6, slot, price, Now);
    }

    public static TripSeat Seat(this Trip trip, int seatNumber) => trip.Seats.Single(s => s.SeatNumber == seatNumber);
}
