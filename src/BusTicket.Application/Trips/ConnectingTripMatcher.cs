using BusTicket.Contracts.Trips;

namespace BusTicket.Application.Trips;

public static class ConnectingTripMatcher
{
    public static List<ConnectingJourneyDto> Match(
        IEnumerable<ConnectingTripLegDto> firstLegs, IEnumerable<ConnectingTripLegDto> secondLegs,
        ConnectingTripSearchOptions options, CancellationToken cancellationToken)
    {
        var byHub = secondLegs.DistinctBy(s => s.TripId).GroupBy(s => s.OriginCityId)
            .ToDictionary(g => g.Key, g => g.OrderBy(s => s.DepartureUtc).ToArray());
        var results = new List<ConnectingJourneyDto>();
        foreach (var first in firstLegs.DistinctBy(f => f.TripId))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (first.OriginCityId == first.DestinationCityId || !byHub.TryGetValue(first.DestinationCityId, out var departures))
                continue;

            // Tick bounds also represent instants just past DateTime.MaxValue without wrapping.
            var earliest = first.ArrivalUtc.Ticks + options.MinimumTransferMinutes * TimeSpan.TicksPerMinute;
            var latest = first.ArrivalUtc.Ticks + options.MaximumTransferMinutes * TimeSpan.TicksPerMinute;
            for (var i = LowerBound(departures, earliest); i < departures.Length && departures[i].DepartureUtc.Ticks <= latest; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var second = departures[i];
                if (second.TripId == first.TripId || second.DestinationCityId == first.OriginCityId
                    || second.DestinationCityId == first.DestinationCityId)
                    continue;
                if (results.Count == ConnectingTripSearchOptions.CombinationLimit)
                    throw ConnectingTripSearchOptions.LimitExceeded();

                results.Add(new(first, second, (int)(second.DepartureUtc - first.ArrivalUtc).TotalMinutes,
                    (int)(second.ArrivalUtc - first.DepartureUtc).TotalMinutes, first.PricePerPassenger + second.PricePerPassenger));
            }
        }

        return results.OrderBy(r => r.SecondLeg.ArrivalUtc).ThenBy(r => r.FirstLeg.DepartureUtc)
            .ThenBy(r => r.FirstLeg.TripId).ThenBy(r => r.SecondLeg.TripId).ToList();
    }

    private static int LowerBound(ConnectingTripLegDto[] departures, long ticks)
    {
        var low = 0;
        var high = departures.Length;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (departures[middle].DepartureUtc.Ticks < ticks)
                low = middle + 1;
            else
                high = middle;
        }
        return low;
    }
}
