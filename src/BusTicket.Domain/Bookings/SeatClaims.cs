using BusTicket.Domain.Common;
using BusTicket.Domain.Trips;

namespace BusTicket.Domain.Bookings;

/// <summary>
/// The claim step of a purchase (PLAN.md §6 step 3 and §6.1-b), on seats loaded by the caller:
/// every requested seat becomes Pending for the booking, and every neighbour that is not itself
/// requested is touched (version bump). Saved in one SaveChanges, a concurrent change to any of
/// these rows makes the whole claim fail, which closes the adjacent-seat write skew.
/// </summary>
public static class SeatClaims
{
    /// <returns>The claimed seats, in the order of <paramref name="requests"/>.</returns>
    public static IReadOnlyList<TripSeat> Claim(
        Guid bookingId, IReadOnlyCollection<TripSeat> tripSeats, IReadOnlyCollection<SeatRequest> requests)
    {
        var seatsByNumber = tripSeats.ToDictionary(s => s.SeatNumber);
        var requestedNumbers = requests.Select(r => r.SeatNumber).ToHashSet();
        var claimed = new List<TripSeat>();

        foreach (var request in requests)
        {
            if (!seatsByNumber.TryGetValue(request.SeatNumber, out var seat))
            {
                throw new DomainException("seat_not_found", $"Seat {request.SeatNumber} does not exist on this trip.");
            }

            seat.Claim(bookingId, request.Gender);
            claimed.Add(seat);
        }

        var neighbours = claimed
            .Where(s => s.AdjacentSeatNumber is { } n && !requestedNumbers.Contains(n))
            .Select(s => s.AdjacentSeatNumber!.Value)
            .Distinct();
        foreach (var neighbourNumber in neighbours)
        {
            if (seatsByNumber.TryGetValue(neighbourNumber, out var neighbour))
            {
                neighbour.Touch();
            }
        }

        return claimed;
    }
}
