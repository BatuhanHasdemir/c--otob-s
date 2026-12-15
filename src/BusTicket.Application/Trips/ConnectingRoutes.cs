namespace BusTicket.Application.Trips;

/// <summary>Between which cities and when a trip runs: all <see cref="ConnectingRoutes"/> needs of it.</summary>
public readonly record struct TripTimes(int OriginCityId, int DestinationCityId, DateTime DepartureUtc, DateTime ArrivalUtc);

/// <summary>
/// The routes a connecting journey can take (phase 20), for the cities the search box offers: an origin and a destination
/// joined by two trips, the first ending in the city where the second starts and the wait between them inside the
/// transfer window, both bounds included, as <see cref="ConnectingTripMatcher"/> pairs them. Any future day counts.
/// Whether a route also has direct trips is for the caller to decide.
/// </summary>
public static class ConnectingRoutes
{
    public static HashSet<(int OriginCityId, int DestinationCityId)> Find(
        IReadOnlyCollection<TripTimes> trips, ConnectingTripSearchOptions options, CancellationToken cancellationToken)
    {
        var departuresFrom = trips
            .GroupBy(t => t.OriginCityId)
            .ToDictionary(city => city.Key, city => city.OrderBy(t => t.DepartureUtc).ToArray());
        var routes = new HashSet<(int OriginCityId, int DestinationCityId)>();
        foreach (var first in trips)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!departuresFrom.TryGetValue(first.DestinationCityId, out var onward))
            {
                continue;
            }

            // In ticks, as the matcher does: an arrival near DateTime.MaxValue plus the window must not wrap around.
            var earliest = first.ArrivalUtc.Ticks + options.MinimumTransferMinutes * TimeSpan.TicksPerMinute;
            var latest = first.ArrivalUtc.Ticks + options.MaximumTransferMinutes * TimeSpan.TicksPerMinute;
            for (var i = FirstAtOrAfter(onward, earliest); i < onward.Length && onward[i].DepartureUtc.Ticks <= latest; i++)
            {
                // Back to where the journey started is no journey.
                if (onward[i].DestinationCityId != first.OriginCityId)
                {
                    routes.Add((first.OriginCityId, onward[i].DestinationCityId));
                }
            }
        }

        return routes;
    }

    /// <summary>Index of the first departure at or after <paramref name="ticks"/> (the departures are in time order).</summary>
    private static int FirstAtOrAfter(TripTimes[] departures, long ticks)
    {
        var low = 0;
        var high = departures.Length;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (departures[middle].DepartureUtc.Ticks < ticks)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }
}
