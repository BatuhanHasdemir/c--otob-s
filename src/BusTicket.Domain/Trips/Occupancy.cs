namespace BusTicket.Domain.Trips;

/// <summary>How full a trip (or a set of trips) is: taken seats as a whole percentage of all seats.</summary>
public static class Occupancy
{
    /// <summary>
    /// Rounded half away from zero, so a trip is only reported as 100 % when every seat is taken
    /// (149 of 150 is 99 %). No seats at all count as 0 %.
    /// </summary>
    public static int Percent(int takenSeats, int totalSeats)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(takenSeats);
        ArgumentOutOfRangeException.ThrowIfNegative(totalSeats);
        if (takenSeats > totalSeats)
        {
            throw new ArgumentOutOfRangeException(nameof(takenSeats), "More seats taken than the trip has.");
        }

        if (totalSeats == 0)
        {
            return 0;
        }

        var percent = (int)Math.Round(takenSeats * 100m / totalSeats, MidpointRounding.AwayFromZero);
        return percent == 100 && takenSeats < totalSeats ? 99 : percent;
    }
}
